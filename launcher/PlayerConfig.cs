using System.Text.Json;
using System.Text.RegularExpressions;
namespace PlaytestLauncher;
internal static class PlayerConfig
{
    internal const string Relative="BepInEx/config/JibbersDemoPort.browser.json";
    internal static bool Exists(string root)=>File.Exists(Paths.Safe(root,Relative));
    internal static void ValidateName(string name) {
        if(!Regex.IsMatch(name,@"\A[A-Za-z0-9 _-]{1,24}\z")||string.IsNullOrWhiteSpace(name))
            throw new InvalidDataException("Player name: 1–24 letters, digits, spaces, underscores or hyphens.");
    }
    internal static void Initialize(string root,string name) {
        var dest=Paths.Safe(root,Relative);
        if(File.Exists(dest))return;
        ValidateName(name);
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        var temp=dest+".jps-"+Guid.NewGuid().ToString("N");
        try {
            var cfg=new {host="45.151.153.75",port=47650,pin_sha256="917346D193FF2F5C755389DFC5ABCAA2148A8FAE07E744FDA6ED91A5A15D116A",name,seconds=3600};
            File.WriteAllText(temp,JsonSerializer.Serialize(cfg,Release.Json));
            // Never overwrite a configuration created by the game or an existing beta installation.
            try { File.Move(temp,dest,false); } catch(IOException) when(File.Exists(dest)) {}
        } finally {if(File.Exists(temp))File.Delete(temp);}
    }
}