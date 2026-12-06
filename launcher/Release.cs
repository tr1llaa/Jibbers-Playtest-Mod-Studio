using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Reflection;

namespace PlaytestLauncher;
internal sealed record Manifest(int Schema,string Channel,string AppId,string BuildId,string Version,long Sequence,string LoaderSha256,Dictionary<string,string> Plugins,bool AllowBaselineInterop=false,bool AllowFreshBootstrap=false);
internal static class Release
{
    internal const string LoaderHash="5B63D7D0E92A2448CCD13B738FF95FF1CC1026C6D718555D4DF8E6C824953AC4";
    internal const string LoaderUrl="https://builds.bepinex.dev/projects/bepinex_be/793/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0.zip";
    internal static readonly JsonSerializerOptions Json=new(){PropertyNameCaseInsensitive=false,PropertyNamingPolicy=JsonNamingPolicy.CamelCase,WriteIndented=true};
    internal static string Endpoint(string channel) => channel is "stable" or "beta" ?
        "https://github.com/tr1llaa/Jibbers-Playtest-Mod-Studio/releases/download/"+channel+"/" : throw new InvalidDataException("Unknown channel.");
    internal static string PublicKey() {
        using var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("JibbersPlaytestModStudio.ReleasePublicKey.txt")
            ?? throw new InvalidOperationException("Release trust key missing.");
        using var r=new StreamReader(s); return r.ReadToEnd();
    }
    internal static bool IsHash(string? s) => s?.Length==64 && s.All(Uri.IsHexDigit);
    internal static Manifest Verify(byte[] raw,byte[] signature,string channel,string key) {
        if(raw.Length>65536 || signature.Length>1024 || !key.Contains("BEGIN PUBLIC KEY"))
            throw new InvalidDataException("Release signing is not configured or manifest exceeds limits.");
        using var rsa=RSA.Create(); rsa.ImportFromPem(key);
        if(rsa.KeySize<3072 || !rsa.VerifyData(raw,signature,HashAlgorithmName.SHA256,RSASignaturePadding.Pss))
            throw new InvalidDataException("Release signature invalid.");
        var m=JsonSerializer.Deserialize<Manifest>(raw,Json) ?? throw new InvalidDataException("Empty manifest.");
        if(m.Schema!=1 || m.Channel!=channel || m.AppId!=Steam.AppId || m.BuildId!=Steam.BuildId ||
            !System.Version.TryParse(m.Version,out var version) || version < new Version(0,2,3) || m.Sequence<1 || !string.Equals(m.LoaderSha256,LoaderHash,StringComparison.OrdinalIgnoreCase) ||
            m.Plugins==null || m.Plugins.Count!=2 || m.Plugins.Any(p=>!Paths.Plugin(p.Key)||!IsHash(p.Value)))
            throw new InvalidDataException("Manifest is incompatible or contains unsupported files.");
        return m;
    }
    static bool AllowedHost(Uri uri) => uri.Scheme=="https" && uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo) &&
        uri.Host is "github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com" or "builds.bepinex.dev";
    internal static async Task Download(string url,string destination,long limit,CancellationToken ct) {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(3)); ct=timeout.Token;
        using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromMinutes(3)};
        http.DefaultRequestHeaders.UserAgent.ParseAdd("JibbersPlaytestModStudio/0.3");
        var uri=new Uri(url);
        for(int i=0;i<5;i++) {
            if(!AllowedHost(uri)) throw new InvalidDataException("Download host is not approved.");
            using var response=await http.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,ct);
            if((int)response.StatusCode is >=300 and <400) {
                uri=new Uri(uri,response.Headers.Location ?? throw new IOException("Invalid redirect.")); continue;
            }
            response.EnsureSuccessStatusCode();
            if(response.Content.Headers.ContentLength>limit) throw new IOException("Download too large.");
            using var input=await response.Content.ReadAsStreamAsync(ct);
            using var output=new FileStream(destination,FileMode.CreateNew);
            var buffer=new byte[65536]; long total=0; int n;
            while((n=await input.ReadAsync(buffer,ct))>0) {
                total+=n; if(total>limit) throw new IOException("Download exceeds size limit.");
                await output.WriteAsync(buffer.AsMemory(0,n),ct);
            }
            return;
        }
        throw new IOException("Too many download redirects.");
    }
    internal static void Check(string path,string hash) {
        if(!string.Equals(Paths.Hash(path),hash,StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("SHA256 mismatch: "+Path.GetFileName(path));
    }
    internal static Dictionary<string,string> ExtractLoader(string archive,string stage) {
        var result=new Dictionary<string,string>(Paths.Comparer);
        using var zip=ZipFile.OpenRead(archive);
        long bytes=0; int count=0;
        foreach(var e in zip.Entries) {
            if(++count>5000) throw new InvalidDataException("Too many archive entries.");
            var name=e.FullName;
            if(name.EndsWith('/')) { Paths.Safe(stage,name.TrimEnd('/')); continue; }
            var dest=Paths.Safe(stage,name);
            if(((e.ExternalAttributes>>16)&0xF000)==0xA000) throw new InvalidDataException("Archive symlink rejected.");
            // Non-runtime notices remain in the verified upstream archive; never install scripts or unrelated files.
            if(!Paths.Loader(name)) {
                if(name.Contains('/') || !new[]{"changelog.txt","README.md","LICENSE","LICENSE.txt","doorstop_config.ini"}.Contains(name,StringComparer.OrdinalIgnoreCase))
                    throw new InvalidDataException("Unexpected loader entry: "+name);
                continue;
            }
            if(!result.TryAdd(name,dest) || (bytes+=e.Length)>500_000_000) throw new InvalidDataException("Duplicate or oversized loader archive.");
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            e.ExtractToFile(dest,false);
        }
        foreach(var anchor in Anchors)
            if(!result.ContainsKey(anchor)) throw new InvalidDataException("Incomplete loader: "+anchor);
        return result;
    }
    internal static readonly string[] Anchors={"winhttp.dll","doorstop_config.ini",".doorstop_version","BepInEx/core/BepInEx.Unity.IL2CPP.dll","BepInEx/core/Il2CppInterop.Runtime.dll"};
    // Exact candidate profile observed in the working v0.2.3 local install.
    // The integrator must audit its provenance before authorizing it in a signed manifest.
    static readonly Dictionary<string,string> BaselineInterop=new(StringComparer.Ordinal) {
        {"BepInEx/core/Il2CppInterop.HarmonySupport.dll","62F8E9449AC0DA6F6A05EFB3168EC605FEA37746B157DE587CDDC82FA6B73CFE"},
        {"BepInEx/core/Il2CppInterop.Runtime.dll","085372739E94CF78DBB2D885143FC6DA2C9A19E8E9A499E4176A7E25DF3CBE4F"},
        {"BepInEx/core/Il2CppInterop.Common.dll","1C7AA949854337CFA984553BC29D2A0A42BF11C40B35E80DA95A88E7C4B9ABB1"}
    };
    internal static bool ExistingLoader(string root,Dictionary<string,string> loader,bool allowBaselineInterop=false) {
        var present=Anchors.Count(a=>File.Exists(Paths.Safe(root,a)));
        if(present==0) {
            if(new[]{"BepInEx/core","dotnet"}.Any(p=>Directory.Exists(Paths.Safe(root,p)) && Directory.EnumerateFiles(Paths.Safe(root,p),"*",new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint}).Any()))
                throw new InvalidDataException("Partial or unrelated loader present. No files changed.");
            return false;
        }
        if(present!=Anchors.Length) throw new InvalidDataException("Partial loader. No files changed.");
        bool approvedBaseline=allowBaselineInterop && BaselineInterop.All(p=>{
            var file=Paths.Safe(root,p.Key);
            return File.Exists(file)&&Paths.Comparer.Equals(Paths.Hash(file),p.Value);
        });
        foreach(var p in loader) {
            if(p.Key=="doorstop_config.ini" || (approvedBaseline && BaselineInterop.ContainsKey(p.Key))) continue;
            var dest=Paths.Safe(root,p.Key);
            if(!File.Exists(dest) || !Paths.Comparer.Equals(Paths.Hash(dest),Paths.Hash(p.Value)))
                throw new InvalidDataException("Different existing loader file: "+p.Key);
        }
        var config=File.ReadAllText(Paths.Safe(root,"doorstop_config.ini"));
        if(!System.Text.RegularExpressions.Regex.IsMatch(config,@"(?im)^\s*enabled\s*=\s*true\s*$") ||
           !System.Text.RegularExpressions.Regex.IsMatch(config,@"(?im)^\s*target_assembly\s*=\s*BepInEx[\\/]core[\\/]BepInEx\.Unity\.IL2CPP\.dll\s*$"))
            throw new InvalidDataException("Existing loader configuration is disabled or incompatible.");
        return true;
    }
    internal static Manifest VerifyBundle(string directory,string channel) {
        var m=Verify(File.ReadAllBytes(Path.Combine(directory,"manifest.json")),
            File.ReadAllBytes(Path.Combine(directory,"manifest.sig")),channel,PublicKey());
        foreach(var p in m.Plugins) Check(Path.Combine(directory,Path.GetFileName(p.Key)),p.Value);
        return m;
    }
    internal static async Task VerifyChannel(string channel,CancellationToken ct) {
        var stage=Path.Combine(Path.GetTempPath(),"JibbersPlaytestVerify-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try {
            var endpoint=Endpoint(channel);
            await Download(endpoint+"manifest.json",Path.Combine(stage,"manifest.json"),65536,ct);
            await Download(endpoint+"manifest.sig",Path.Combine(stage,"manifest.sig"),1024,ct);
            var m=Verify(File.ReadAllBytes(Path.Combine(stage,"manifest.json")),File.ReadAllBytes(Path.Combine(stage,"manifest.sig")),channel,PublicKey());
            foreach(var p in m.Plugins) {
                var name=Path.GetFileName(p.Key);
                await Download(endpoint+name,Path.Combine(stage,name),100_000_000,ct);
            }
            VerifyBundle(stage,channel);
        } finally {Directory.Delete(stage,true);}
    }
    internal static async Task Apply(string root,string channel,string playerName,CancellationToken ct) {
        Steam.Validate(root); Steam.Idle();
        if(!PlayerConfig.Exists(root)) PlayerConfig.ValidateName(playerName);
        var key=PublicKey();
        if(!key.Contains("BEGIN PUBLIC KEY")) throw new InvalidOperationException("Development build: integrator signing key not configured. Installation disabled.");
        var stage=Path.Combine(Path.GetTempPath(),"JibbersPlaytest-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try {
            var endpoint=Endpoint(channel);
            var manifest=Path.Combine(stage,"manifest.json"); var sig=Path.Combine(stage,"manifest.sig");
            await Download(endpoint+"manifest.json",manifest,65536,ct);
            await Download(endpoint+"manifest.sig",sig,1024,ct);
            var m=Verify(File.ReadAllBytes(manifest),File.ReadAllBytes(sig),channel,key);
            var archive=Path.Combine(stage,"loader.zip");
            await Download(LoaderUrl,archive,200_000_000,ct); Check(archive,m.LoaderSha256);
            var loader=ExtractLoader(archive,Path.Combine(stage,"loader"));
            var desired=new Dictionary<string,string>(Paths.Comparer);
            foreach(var p in m.Plugins) {
                var local=Path.Combine(stage,Path.GetFileName(p.Key));
                await Download(endpoint+Path.GetFileName(p.Key),local,100_000_000,ct); Check(local,p.Value); desired.Add(p.Key,local);
            }
            Steam.Validate(root); Steam.Idle();
            using var tx=new Transactions(root);
            tx.Recover();
            if(File.Exists(Paths.Safe(root,"BepInEx/plugins/JibbersPlaytestCommunity.dll"))) throw new InvalidDataException("Old experimental plugin detected; contact support.");
            if(!ExistingLoader(root,loader,m.AllowBaselineInterop)) {
                if(!m.AllowFreshBootstrap) throw new InvalidOperationException("This beta requires the existing working Playtest beta loader. Fresh installs are not supported yet.");
                foreach(var p in loader) desired.Add(p.Key,p.Value);
            }
            if(!m.AllowFreshBootstrap && !File.Exists(Paths.Safe(root,"BepInEx/interop/Assembly-CSharp.dll"))) throw new InvalidOperationException("This beta requires an existing working Playtest mod loader and locally generated interop. Clean install is not supported yet."); tx.Install(m,desired); Steam.Idle(); PlayerConfig.Initialize(root,playerName); tx.ResumeUpdates();
        } finally { Directory.Delete(stage,true); }
    }
}