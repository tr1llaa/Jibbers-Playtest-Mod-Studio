namespace PlaytestLauncher;
internal static class Paths
{
    internal static readonly StringComparer Comparer = StringComparer.OrdinalIgnoreCase;
    internal static void NoLinks(string absolute) {
        for(string? p = Path.GetFullPath(absolute); p != null; p = Directory.GetParent(p)?.FullName) {
            try { if((File.GetAttributes(p) & FileAttributes.ReparsePoint)!=0) throw new IOException("Reparse point rejected: "+p); }
            catch(FileNotFoundException) {} catch(DirectoryNotFoundException) {}
        }
    }
    internal static string Safe(string root,string relative) {
        if (string.IsNullOrEmpty(relative) || relative.Contains('\\') || relative.Contains(':') ||
            relative.Split('/').Any(s=>s.Length==0 || s=="." || s==".." || s.EndsWith('.') || s.EndsWith(' ') ||
                s.Any(c=>c<32 || "<>\"|?*".Contains(c)) ||
                new[]{"CON","PRN","AUX","NUL","COM1","COM2","COM3","COM4","COM5","COM6","COM7","COM8","COM9","LPT1","LPT2","LPT3","LPT4","LPT5","LPT6","LPT7","LPT8","LPT9"}.Contains(s.Split('.')[0],StringComparer.OrdinalIgnoreCase)))
            throw new InvalidDataException("Unsafe relative path: "+relative);
        var full=Path.GetFullPath(Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar)));
        if(!full.StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Path outside destination.");
        NoLinks(full); return full;
    }
    internal static bool Plugin(string p) => p is "BepInEx/plugins/JibbersPlaytestDemoPort.dll" or "BepInEx/plugins/JibbersPlaytestSkybox.dll";
    internal static bool Loader(string p) => p is "winhttp.dll" or "doorstop_config.ini" or ".doorstop_version" ||
        p.StartsWith("BepInEx/core/",StringComparison.Ordinal) || p.StartsWith("dotnet/",StringComparison.Ordinal);
    internal static bool Owned(string p) => Plugin(p)||Loader(p);
    internal static string Hash(string path) {
        using var f=File.OpenRead(path);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(f));
    }
    internal static void AtomicCopy(string source,string dest) {
        NoLinks(dest); Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        var temp=dest+".jps-"+Guid.NewGuid().ToString("N");
        try { File.Copy(source,temp); File.Move(temp,dest,true); }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }
}