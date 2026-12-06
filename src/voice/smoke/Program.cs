using Concentus;
using Concentus.Enums;
using Jibbers.Playtest.Voice;

await using var client = new VoiceClient();
try
{
    await client.ConnectAsync(1, new string('0', 64), false);
    throw new Exception("Opt-in was bypassed.");
}
catch (InvalidOperationException) when (!client.Connected && !client.Transmitting)
{
    Console.WriteLine("PASS: disabled voice does not connect or open capture");
}

using var encoder = OpusCodecFactory.CreateEncoder(16000, 1, OpusApplication.OPUS_APPLICATION_VOIP);
using var decoder = OpusCodecFactory.CreateDecoder(16000, 1);
encoder.Bitrate = 24000;
encoder.UseVBR = true;
var pcm = new short[320];
var decoded = new short[320];
var packet = new byte[240];
long bytes = 0, energy = 0;
var watch = System.Diagnostics.Stopwatch.StartNew();
for (int frame = 0; frame < 100; frame++)
{
    for (int i = 0; i < pcm.Length; i++)
        pcm[i] = (short)(6000 * Math.Sin(2 * Math.PI * 440 * (frame * 320 + i) / 16000));
    int size = encoder.Encode(pcm.AsSpan(), 320, packet.AsSpan(), packet.Length);
    if (size is < 1 or > 240) throw new Exception("Opus packet bounds");
    int samples = decoder.Decode(packet.AsSpan(0, size), decoded.AsSpan(), 320, false);
    if (samples != 320) throw new Exception("Decode sample count");
    bytes += size;
    energy += decoded.Sum(x => (long)x*x);
}
if (energy <= 0) throw new Exception("Decoded silence");
Console.WriteLine($"PASS: 100 generated tone frames encoded/decoded; {bytes * 8 / 2000.0:F1} kbit/s payload; {watch.Elapsed.TotalMilliseconds:F1} ms CPU wall time");
