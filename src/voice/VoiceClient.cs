using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Concentus;
using Concentus.Enums;

using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace Jibbers.Playtest.Voice;

// Standalone managed prototype. Call from a non-Unity worker; no IL2CPP hooks yet.
public sealed class VoiceClient : IAsyncDisposable
{
    const int Samples = 320; // 20ms, 16kHz mono
    static readonly WaveFormat Format = new(16000, 16, 1);
    readonly TcpClient tcp = new() { NoDelay = true };
    readonly CancellationTokenSource stop = new();
    readonly SemaphoreSlim writeGate = new(1);
    readonly object audioLock = new();
    readonly MixingSampleProvider mix = new(WaveFormat.CreateIeeeFloatWaveFormat(16000, 1)) { ReadFully = true };
    readonly Dictionary<string, Speaker> speakers = new();
    readonly HashSet<string> muted = new();
    readonly IOpusEncoder encoder = OpusCodecFactory.CreateEncoder(16000, 1, OpusApplication.OPUS_APPLICATION_VOIP);
    readonly System.Threading.Channels.Channel<(int Generation, byte[] Frame)> outgoing =
        System.Threading.Channels.Channel.CreateBounded<(int Generation, byte[] Frame)>(new System.Threading.Channels.BoundedChannelOptions(3) {
            FullMode = System.Threading.Channels.BoundedChannelFullMode.DropOldest, SingleReader = false
        });
    WaveInEvent? mic;
    WaveOutEvent? output;
    NetworkStream? stream;
    Task? worker;
    bool ptt, deaf, connected, disposed;
    int device = -1;
    uint seq; int pttGeneration;
    float volume = 1;
    public string? Id { get; private set; }
    public bool Connected { get { lock (audioLock) return connected; } }
    public bool Transmitting { get { lock (audioLock) return ptt; } }
    public static string[] InputDevices() => Enumerable.Range(0, WaveInEvent.DeviceCount)
        .Select(i => WaveInEvent.GetCapabilities(i).ProductName).ToArray();

    sealed class Speaker
    {
        public readonly IOpusDecoder Decoder = OpusCodecFactory.CreateDecoder(16000, 1);
        public readonly BufferedWaveProvider Buffer = new(Format) {
            BufferDuration = TimeSpan.FromMilliseconds(120), DiscardOnBufferOverflow = true
        };
        public readonly ISampleProvider Input;
        public uint? Last;
        public Speaker() { Input = Buffer.ToSampleProvider(); }
    }

    public VoiceClient()
    {
        encoder.Bitrate = 24000;
        encoder.UseVBR = true;
    }

    // Explicit opt-in is required. No mic is opened by connect.
    public async Task ConnectAsync(int port, string ticket, bool userOptIn, CancellationToken ct = default)
    {
        if (!userOptIn) throw new InvalidOperationException("Voice requires opt-in.");
        if (disposed || stream != null) throw new InvalidOperationException("Create a new voice client.");
        if (ticket.Length != 64 || !ticket.All(Uri.IsHexDigit)) throw new ArgumentException("Invalid voice ticket.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct, stop.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            await tcp.ConnectAsync(IPAddress.Loopback, port, timeout.Token);
            stream = tcp.GetStream();
            await SendAsync(System.Text.Encoding.ASCII.GetBytes("J" + ticket), timeout.Token);
            var reply = await ReadAsync(timeout.Token);
            if (reply.Length != 7 || reply[0] != (byte)'K') throw new IOException("Voice join rejected.");
            Id = Convert.ToHexString(reply.AsSpan(1)).ToLowerInvariant();
            lock (audioLock)
            {
                output = new WaveOutEvent { DesiredLatency = 80, NumberOfBuffers = 3 };
                output.Init(mix); output.Play(); connected = true;
            }
            worker = RunAsync();
        }
        catch { await DisposeAsync(); throw; }
    }

    async Task SendAsync(byte[] body, CancellationToken ct)
    {
        await writeGate.WaitAsync(ct);
        try
        {
            var frame = new byte[body.Length + 2];
            BinaryPrimitives.WriteUInt16BigEndian(frame, (ushort)body.Length);
            body.CopyTo(frame, 2);
            await stream!.WriteAsync(frame, ct);
        }
        finally { writeGate.Release(); }
    }
    async Task<byte[]> ReadAsync(CancellationToken ct)
    {
        var header = new byte[2];
        await ReadExactlyAsync(header, ct);
        int n = BinaryPrimitives.ReadUInt16BigEndian(header);
        if (n is < 1 or > 256) throw new IOException("Invalid voice frame.");
        var body = new byte[n];
        await ReadExactlyAsync(body, ct);
        return body;
    }
    async Task ReadExactlyAsync(byte[] bytes, CancellationToken ct)
    {
        int off = 0;
        while (off < bytes.Length)
        {
            int n = await stream!.ReadAsync(bytes.AsMemory(off), ct);
            if (n == 0) throw new EndOfStreamException();
            off += n;
        }
    }

    async Task RunAsync()
    {
        var read = ReceiveLoop();
        var send = SendLoop();
        var heartbeat = HeartbeatLoop();
        try { await Task.WhenAny(read, send, heartbeat); }
        finally
        {
            stop.Cancel(); tcp.Close();
            try { await Task.WhenAll(read, send, heartbeat); } catch { /* status only, never audio */ }
            StopCapture();
            lock (audioLock) { connected = false; ClearPlayback(); }
        }
    }
    async Task HeartbeatLoop()
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(stop.Token))
            await SendAsync(new byte[] { (byte)'H' }, stop.Token);
    }
    async Task SendLoop()
    {
        await foreach (var item in outgoing.Reader.ReadAllAsync(stop.Token))
        {
            await writeGate.WaitAsync(stop.Token);
            try
            {
                // Recheck after acquiring the wire lock; release/deafen discards queued frames.
                lock (audioLock) { if (!ptt || deaf || !connected || item.Generation != pttGeneration) continue; }
                var frame = item.Frame;
                var packet = new byte[frame.Length + 2];
                BinaryPrimitives.WriteUInt16BigEndian(packet, (ushort)frame.Length);
                frame.CopyTo(packet, 2);
                await stream!.WriteAsync(packet, stop.Token);
            }
            finally { writeGate.Release(); }
        }
    }
    async Task ReceiveLoop()
    {
        while (!stop.IsCancellationRequested)
        {
            var b = await ReadAsync(stop.Token);
            if (b.Length is < 13 or > 252 || b[0] != (byte)'A') throw new IOException("Bad audio frame.");
            var peer = Convert.ToHexString(b.AsSpan(1, 6)).ToLowerInvariant();
            uint number = BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(8, 4));
            lock (audioLock)
            {
                if (deaf || muted.Contains(peer) || volume == 0) continue;
                if (!speakers.TryGetValue(peer, out var s))
                {
                    if (speakers.Count >= 7) continue;
                    s = new Speaker(); speakers.Add(peer, s); mix.AddMixerInput(s.Input);
                }
                if (s.Last.HasValue && number <= s.Last.Value) continue;
                s.Last = number;
                var pcm = new short[Samples];
                int count;
                try { count = s.Decoder.Decode(b.AsSpan(12), pcm.AsSpan(), Samples, false); }
                catch (Exception) { continue; }
                var raw = new byte[count * 2];
                float gain = b[7] / 255f * volume / 2; // leave headroom for mixed talkers
                for (int i = 0; i < count; i++)
                    BinaryPrimitives.WriteInt16LittleEndian(raw.AsSpan(i * 2), (short)(pcm[i] * gain));
                if (s.Buffer.BufferedDuration > TimeSpan.FromMilliseconds(80)) s.Buffer.ClearBuffer();
                s.Buffer.AddSamples(raw, 0, raw.Length);
            }
        }
    }

    // Integrator calls on main thread for input state changes, not every frame.
    public async Task SetPushToTalkAsync(bool pressed)
    {
        if (!pressed)
        {
            lock (audioLock) pttGeneration++;
            StopCapture();
            if (Connected) await SendAsync(new byte[] { (byte)'T', (byte)'0' }, stop.Token);
            return;
        }
        int generation;
        lock (audioLock)
        {
            if (!connected || deaf || ptt || mic != null) return;
            generation = ++pttGeneration;
        }
        await SendAsync(new byte[] { (byte)'T', (byte)'1' }, stop.Token);
        try
        {
            lock (audioLock)
            {
                if (!connected || deaf || ptt || generation != pttGeneration) return;
                mic = new WaveInEvent { DeviceNumber = device, WaveFormat = Format, BufferMilliseconds = 20, NumberOfBuffers = 3 };
                mic.DataAvailable += Capture;
                mic.RecordingStopped += CaptureStopped;
                ptt = true;
                mic.StartRecording();
            }
        }
        catch { StopCapture(); await SendAsync(new byte[] { (byte)'T', (byte)'0' }, stop.Token); throw; }
    }
    void Capture(object? sender, WaveInEventArgs e)
    {
        lock (audioLock)
        {
            if (!ptt || deaf || !connected || !ReferenceEquals(sender, mic)) return;
            // Drop partial buffers instead of sending a malformed frame.
            for (int offset = 0; offset + Samples * 2 <= e.BytesRecorded; offset += Samples * 2)
            {
                var pcm = new short[Samples];
                Buffer.BlockCopy(e.Buffer, offset, pcm, 0, Samples * 2);
                var opus = new byte[240];
                int count;
                try { count = encoder.Encode(pcm.AsSpan(), Samples, opus.AsSpan(), opus.Length); }
                catch (Exception) { continue; }
                if (count <= 0) continue;
                var frame = new byte[5 + count]; frame[0] = (byte)'A';
                BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(1), ++seq);
                Array.Copy(opus, 0, frame, 5, count);
                outgoing.Writer.TryWrite((pttGeneration, frame));
            }
        }
    }
    void CaptureStopped(object? sender, StoppedEventArgs e)
    {
        lock (audioLock)
        {
            if (!ReferenceEquals(sender, mic)) return;
            ptt = false;
            while (outgoing.Reader.TryRead(out _)) { }
        }
    }
    void StopCapture()
    {
        WaveInEvent? old;
        lock (audioLock)
        {
            ptt = false; old = mic; mic = null;
            while (outgoing.Reader.TryRead(out _)) { }
        }
        if (old != null)
        {
            old.DataAvailable -= Capture; old.RecordingStopped -= CaptureStopped;
            try { old.StopRecording(); } finally { old.Dispose(); }
        }
    }
    public async Task SetInputDeviceAsync(int index)
    {
        if (index < -1 || index >= WaveInEvent.DeviceCount) throw new ArgumentOutOfRangeException(nameof(index));
        await SetPushToTalkAsync(false);
        lock (audioLock) device = index; // requires a fresh PTT press
    }
    public async Task SetDeafenedAsync(bool value)
    {
        lock (audioLock) { deaf = value; pttGeneration++; ClearPlayback(); }
        StopCapture();
        if (Connected) await SendAsync(new byte[] { (byte)'D', (byte)(value ? '1' : '0') }, stop.Token);
    }
    public async Task SetMutedAsync(string peer, bool value)
    {
        byte[] id = Convert.FromHexString(peer);
        if (id.Length != 6) throw new ArgumentException("Invalid peer.");
        peer = Convert.ToHexString(id).ToLowerInvariant();
        lock (audioLock)
        {
            if (value && muted.Count < 64) muted.Add(peer);
            else if (!value) muted.Remove(peer);
            RemovePeer(peer);
        }
        var msg = new byte[7]; msg[0] = (byte)(value ? 'M' : 'U'); id.CopyTo(msg, 1);
        if (Connected) await SendAsync(msg, stop.Token);
    }
    public async Task SetDistanceAsync(int meters)
    {
        if (meters is < 5 or > 60) throw new ArgumentOutOfRangeException(nameof(meters));
        if (Connected) await SendAsync(new byte[] { (byte)'R', (byte)meters }, stop.Token);
    }
    public void SetVolume(float value)
    {
        if (!float.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
        lock (audioLock) { volume = Math.Clamp(value, 0, 1); ClearPlayback(); }
    }
    public void RemovePeer(string peer)
    {
        lock (audioLock)
            if (speakers.Remove(peer, out var s)) { s.Buffer.ClearBuffer(); mix.RemoveMixerInput(s.Input); s.Decoder.Dispose(); }
    }
    void ClearPlayback()
    {
        foreach (var s in speakers.Values) { s.Buffer.ClearBuffer(); mix.RemoveMixerInput(s.Input); s.Decoder.Dispose(); }
        speakers.Clear();
    }
    public async ValueTask DisposeAsync()
    {
        if (disposed) return;
        disposed = true; stop.Cancel(); tcp.Close(); StopCapture();
        if (worker != null) await worker;
        lock (audioLock)
        {
            connected = false; ClearPlayback();

        }
        output?.Stop(); output?.Dispose(); output = null;
        encoder.Dispose(); stop.Dispose(); writeGate.Dispose();
    }
}
