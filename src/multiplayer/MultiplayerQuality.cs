using System.Text.Json;
namespace MultiplayerProtocol;

// Pure validation helpers; no game or relay dependency.
public static class MultiplayerQuality {
    const long MaxSafeInteger=9007199254740991;
    public static bool ValidPose(float[]? position,float[]? rotation,long? seq,long? tick)=>
        position is {Length:3} && rotation is {Length:4} &&
        position.All(x=>float.IsFinite(x)&&Math.Abs(x)<=100000) &&
        rotation.All(x=>float.IsFinite(x)&&Math.Abs(x)<=1.01) &&
        Math.Abs(rotation.Sum(x=>x*x)-1)<.11 &&
        (seq==null||seq is >=0 and <=MaxSafeInteger) &&
        (tick==null||tick is >=0 and <=MaxSafeInteger);
    public static bool IsNewer(long? seq,long? previous)=>seq==null||previous==null||seq>previous;
    public static bool CanRetry(string stage)=>stage=="tcp"||stage=="sync";
    public static int RetryDelayMs(int attempt)=>1000<<Math.Clamp(attempt,0,2);
    public static bool CanReserveMod(long archive,long unpacked,long reserved,long perMod,long total)=>
        archive>0&&unpacked>0&&archive<=perMod&&unpacked<=perMod&&reserved>=0&&reserved<=total&&Math.Max(archive,unpacked)<=total-reserved;
    public static T[] ReadPeers<T>(JsonElement root,Func<T,string?> id,Func<T,bool> valid) where T:class {
        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("players",out var rows)||
           rows.ValueKind!=JsonValueKind.Array||rows.GetArrayLength()>7)
            throw new InvalidDataException("Invalid snapshot membership");
        var result=new List<T>(7);var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var row in rows.EnumerateArray()){
            if(row.ValueKind!=JsonValueKind.Object)continue;
            T? peer;try{peer=row.Deserialize<T>();}catch(JsonException){continue;}
            if(peer==null||!valid(peer))continue;
            var key=id(peer);
            if(key==null||key.Length!=12||!key.All(c=>c is >= '0' and <= '9'||c is >= 'a' and <= 'f')||!seen.Add(key))continue;
            result.Add(peer);
        }
        return result.ToArray();
    }
}
