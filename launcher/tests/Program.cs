using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using PlaytestLauncher;

int passed=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label); Console.WriteLine("PASS "+label);passed++;}
void Reject(Action a,string label){bool rejected=false;try{a();}catch(Exception){rejected=true;}Check(rejected,label);}
var workspace=Path.GetFullPath(args[0]);
var temp=Path.Combine(workspace,"launcher","bin","fixture-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(temp);
try {
    var apps=Path.Combine(temp,"steamapps");
    var game=Path.Combine(apps,"common","Jibbers Playtest");
    Directory.CreateDirectory(game);File.WriteAllText(Path.Combine(game,"Jibbers.exe"),"synthetic");
    var acf=Path.Combine(apps,"appmanifest_4397910.acf");
    void Acf(string build)=>File.WriteAllText(acf,"\"AppState\" { \"appid\" \"4397910\" \"buildid\" \""+build+"\" \"installdir\" \"Jibbers Playtest\" }");
    Acf(Steam.BuildId);Check(Steam.Validate(game)==game,"compatible build");
    Acf("999");Reject(()=>Steam.Validate(game),"wrong build");Acf(Steam.BuildId);
    Reject(()=>Steam.Validate(Path.Combine(apps,"common","Jibbers Demo")),"wrong Steam folder");
    foreach(var bad in new[]{"../escape","BepInEx/../x","C:/evil","a\\b","a/NUL.txt","a/b. ","a//b"})
        Reject(()=>Paths.Safe(game,bad),"path rejected "+bad);
    using var rsa=RSA.Create(3072);var pub=rsa.ExportSubjectPublicKeyInfoPem();
    var plugins=new Dictionary<string,string>{{"BepInEx/plugins/JibbersPlaytestDemoPort.dll",new string('A',64)},{"BepInEx/plugins/JibbersPlaytestSkybox.dll",new string('B',64)}};
    var m=new Manifest(1,"beta",Steam.AppId,Steam.BuildId,"0.2.3",1,Release.LoaderHash,plugins);
    byte[] Bytes(Manifest x)=>JsonSerializer.SerializeToUtf8Bytes(x,Release.Json);
    byte[] Sign(byte[] x)=>rsa.SignData(x,HashAlgorithmName.SHA256,RSASignaturePadding.Pss);
    var raw=Bytes(m); var sig=Sign(raw);
    Check(Release.Verify(raw,sig,"beta",pub).Version=="0.2.3","signed manifest");
    Reject(()=>Release.Verify(raw,sig,"stable",pub),"channel mismatch");
    Reject(()=>Release.Verify(raw,sig,"beta","UNCONFIGURED"),"missing trust root");
    var tampered=Bytes(m with{Version="0.2.4"});Reject(()=>Release.Verify(tampered,sig,"beta",pub),"signature tamper");
    var wrong=Bytes(m with{BuildId="999"});Reject(()=>Release.Verify(wrong,Sign(wrong),"beta",pub),"signed wrong build");
    var malicious=Bytes(m with{Plugins=new(){{"../Jibbers.exe",new string('A',64)},{plugins.Keys.Last(),new string('B',64)}}});
    Reject(()=>Release.Verify(malicious,Sign(malicious),"beta",pub),"signed malicious path");
    var wrongHash=Bytes(m with{LoaderSha256=new string('0',64)});Reject(()=>Release.Verify(wrongHash,Sign(wrongHash),"beta",pub),"signed unpinned loader");
    var zip=Path.Combine(temp,"evil.zip");using(var z=ZipFile.Open(zip,ZipArchiveMode.Create)){z.CreateEntry("../escape");}
    Reject(()=>Release.ExtractLoader(zip,Path.Combine(temp,"evil")),"zip traversal");
    var upstream=Path.Combine(workspace,"launcher","bin","loader.zip");
    Release.Check(upstream,Release.LoaderHash);Check(true,"upstream archive SHA256");
    var loader=Release.ExtractLoader(upstream,Path.Combine(temp,"loader"));
    Check(loader.Count>100,"pinned loader extraction");
    Check(!Release.ExistingLoader(game,loader),"clean loader detection");
    using(var fresh=new Transactions(game,()=>{})) {
        fresh.Install(m,loader);
        Check(Release.ExistingLoader(game,loader),"clean fixture loader transaction");
        fresh.Uninstall();
        Check(!File.Exists(Paths.Safe(game,"winhttp.dll")),"clean fixture loader uninstall");
    }
    PlayerConfig.Initialize(game,"Test Player");
    Check(File.ReadAllText(Paths.Safe(game,PlayerConfig.Relative)).Contains("Test Player"),"fresh endpoint configuration");
    PlayerConfig.Initialize(game,"Different");
    Check(File.ReadAllText(Paths.Safe(game,PlayerConfig.Relative)).Contains("Test Player"),"existing player name preserved");
    Reject(()=>PlayerConfig.ValidateName("x!"),"invalid player name rejected");
    foreach(var p in loader)Paths.AtomicCopy(p.Value,Paths.Safe(game,p.Key));
    Check(Release.ExistingLoader(game,loader),"existing compatible loader");
    Check(Release.ExistingLoader(game,loader,true),"upstream loader also accepted with profile opt-in");
    using(var cts=new CancellationTokenSource()) {
        cts.Cancel();
        Reject(()=>Release.Download(Release.LoaderUrl,Path.Combine(temp,"offline"),1024,cts.Token).GetAwaiter().GetResult(),"cancelled download fails before installation");
    }
    Reject(()=>Release.Download("https://example.com/file",Path.Combine(temp,"unapproved"),1024,CancellationToken.None).GetAwaiter().GetResult(),"unapproved download host");
    Check(Release.ExistingLoader(game,loader),"download failures leave fixture unchanged");
    var anchor=Paths.Safe(game,"winhttp.dll");File.AppendAllText(anchor,"modified");
    Reject(()=>Release.ExistingLoader(game,loader),"different existing loader rejected");
    Paths.AtomicCopy(loader["winhttp.dll"],anchor);
    var old=Paths.Safe(game,plugins.Keys.First());Directory.CreateDirectory(Path.GetDirectoryName(old)!);File.WriteAllText(old,"baseline");
    var unrelated=Paths.Safe(game,"BepInEx/plugins/Other.dll");File.WriteAllText(unrelated,"other");
    var cfg=Paths.Safe(game,"BepInEx/config/JibbersDemoPort.browser.json");Directory.CreateDirectory(Path.GetDirectoryName(cfg)!);File.WriteAllText(cfg,"name");
    var src=Path.Combine(temp,"v1");var src2=Path.Combine(temp,"v2");File.WriteAllText(src,"update1");File.WriteAllText(src2,"update2");
    var desired=new Dictionary<string,string>{{plugins.Keys.First(),src},{plugins.Keys.Last(),src2}};
    // Test guard is injected only into this test assembly, never used by production UI.
    using(var tx=new Transactions(game,()=>{})) {
        Reject(()=>tx.Install(m,desired,n=>throw new IOException("simulated write failure")),"failure injected");
        Check(File.ReadAllText(old)=="baseline"&&!File.Exists(Paths.Safe(game,plugins.Keys.Last()))&&tx.Current()==null,"failed transaction rolled back");
        tx.Install(m,desired);Check(File.ReadAllText(old)=="update1"&&tx.Current()?.Version=="0.2.3","install commits");
        var m2=m with{Version="0.2.4",Sequence=2};tx.Install(m2,new(){{plugins.Keys.First(),src2}});
        Check(File.ReadAllText(old)=="update2","update commits");
        Reject(()=>tx.Install(m2 with{Plugins=new(plugins){{"unexpected","hash"}}},desired),"conflicting sequence rejected");
        Reject(()=>tx.Install(m,desired),"replayed sequence rejected");
        tx.Rollback();Check(File.ReadAllText(old)=="update1","explicit rollback");
        Check(Transactions.UpdatesPaused(game),"rollback pauses auto-update");tx.ResumeUpdates();Check(!Transactions.UpdatesPaused(game),"explicit update resumes auto-update");
        File.AppendAllText(old,"external");Reject(()=>tx.Rollback(),"external modification preserved");
        Check(File.ReadAllText(old)=="update1external","external file unchanged");
        File.WriteAllText(old,"update1");tx.Recover();Check(File.ReadAllText(old)=="baseline","recovery retries rollback");
        Check(File.ReadAllText(cfg)=="name"&&File.ReadAllText(unrelated)=="other","settings and other mods preserved");
        tx.Install(m,desired);tx.Uninstall();
        Check(File.ReadAllText(old)=="baseline"&&!File.Exists(Paths.Safe(game,plugins.Keys.Last())),"uninstall restores baseline");
    }
    if(System.Diagnostics.Process.GetProcessesByName("Jibbers").Length>0)Reject(Steam.Idle,"live-game guard refuses changes");
    else Console.WriteLine("SKIP live-game process guard (not running)");
    if(args.Length>1) {
        var actual=Steam.Validate(args[1]);
        Reject(()=>Release.ExistingLoader(actual,loader),"modified actual loader rejected without approval (read-only)");
        Check(Release.ExistingLoader(actual,loader,true),"exact approved baseline profile matches actual Playtest loader (read-only)");
    }
    Console.WriteLine("TOTAL PASS "+passed);
} finally {Directory.Delete(temp,true);}
