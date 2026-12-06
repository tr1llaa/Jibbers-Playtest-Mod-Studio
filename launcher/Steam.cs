using Microsoft.Win32;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace PlaytestLauncher;
internal static class Steam
{
    internal const string AppId = "4397910", BuildId = "26701377";
    static string Field(string text, string key) {
        var matches = Regex.Matches(text, "\"" + Regex.Escape(key) + "\"\\s+\"([^\"]*)\"", RegexOptions.IgnoreCase);
        if (matches.Count != 1) throw new InvalidDataException("Invalid Steam manifest field: " + key);
        return matches[0].Groups[1].Value;
    }
    internal static string Validate(string path) {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var apps = Directory.GetParent(root)?.Parent;
        if (apps == null || !string.Equals(apps.Name,"steamapps",StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(Directory.GetParent(root)?.Name,"common",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Select the Steam Playtest folder under steamapps/common.");
        var text = File.ReadAllText(Path.Combine(apps.FullName,"appmanifest_"+AppId+".acf"));
        if (Field(text,"appid") != AppId || Field(text,"buildid") != BuildId)
            throw new InvalidDataException("Unsupported Steam Playtest build. Required: "+BuildId);
        if (!string.Equals(Field(text,"installdir"),Path.GetFileName(root),StringComparison.OrdinalIgnoreCase)
            || !File.Exists(Path.Combine(root,"Jibbers.exe"))) throw new InvalidDataException("Steam installation does not match the selected folder.");
        Paths.NoLinks(root);
        return root;
    }
    internal static IEnumerable<string> Detect() {
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var steam = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")?.GetValue("SteamPath") as string;
        if (steam != null) roots.Add(steam);
        var fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
        roots.Add(fallback);
        foreach(var s in roots.ToArray()) {
            var vdf = Path.Combine(s,"steamapps","libraryfolders.vdf");
            if (!File.Exists(vdf)) continue;
            foreach(Match m in Regex.Matches(File.ReadAllText(vdf),"\"path\"\\s+\"([^\"]+)\""))
                roots.Add(m.Groups[1].Value.Replace(@"\\",@"\"));
        }
        foreach(var s in roots) {
            string? game = null;
            try {
                var apps = Path.Combine(s,"steamapps");
                var text = File.ReadAllText(Path.Combine(apps,"appmanifest_"+AppId+".acf"));
                var dir = Field(text,"installdir");
                if(dir == Path.GetFileName(dir)) game = Validate(Path.Combine(apps,"common",dir));
            } catch(Exception) {}
            if(game != null) yield return game;
        }
    }
    internal static void Idle() {
        var processes = Process.GetProcessesByName("Jibbers");
        try { if(processes.Length != 0) throw new InvalidOperationException("Close Jibbers completely before changing installed mods."); }
        finally { foreach(var p in processes) p.Dispose(); }
    }
    internal static void Launch(string root) {
        Validate(root);
        foreach(var p in new[]{".jibbers-playtest-studio/pending",".jibbers-playtest-studio/rollback"})
            if(File.Exists(Paths.Safe(root,p))) throw new IOException("Interrupted update: close the game and repair or roll back before launching.");
        Process.Start(new ProcessStartInfo("steam://rungameid/"+AppId) {UseShellExecute=true});
    }
}