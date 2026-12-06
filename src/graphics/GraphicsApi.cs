namespace JibbersGraphics;

// Optional, versioned main-thread API. No multiplayer or UI assembly dependency.
public enum GraphicsPreset { Native, Balanced, Potato }
public sealed record GraphicsSnapshot(GraphicsPreset Preset, bool RestorePending, string Status,
    int Filter, float FilterStrength, string FilterState, int Sky, string SkyState, int VerifiedOverrides, int Warnings,
    int Samples, double MeanMs, double P95Ms, double Fps, long ManagedBytes, long WorkingSetBytes,
    long PrivateBytes);
public static class GraphicsApi {
    public const int Version=1;
    public static bool IsAvailable=>SkyPlugin.ApiController!=null;
    public static string[] SkyPresets=>SkyController.PresetNames();
    public static string[] Filters=>SkyController.GradeNames();
    public static GraphicsSnapshot? Snapshot()=>SkyPlugin.ApiController?.Snapshot();
    public static bool SetPreset(GraphicsPreset preset)=>SkyPlugin.ApiController?.SetPreset(preset)??false;
    public static bool SetFilter(int index,float strength=1)=>SkyPlugin.ApiController?.ApiFilter(index,strength)??false;
    public static bool SetWarm(bool enabled)=>SkyPlugin.ApiController?.ApiFilter(enabled?1:0,1)??false;
    public static bool SetSky(int index)=>SkyPlugin.ApiController?.ApiSky(index)??false;
    public static bool ResetBenchmark(){
        var c=SkyPlugin.ApiController;if(c==null)return false;c.ResetBenchmark();return true;
    }
    public static bool OpenStudio(){
        return SkyPlugin.ApiController?.OpenFromHub()??false;
    }
}
