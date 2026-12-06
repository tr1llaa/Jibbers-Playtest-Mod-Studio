using System.Text.Json;
namespace PlaytestLauncher;
internal sealed record Change(string Path,string? Before,string After);
internal sealed record Journal(string Id,string? Previous,string Channel,string Version,long Sequence,List<Change> Files,string? Fingerprint=null);
internal sealed class Transactions : IDisposable
{
    readonly string root, store;
    readonly FileStream gate; readonly Action idle;
    internal Transactions(string root, Action? testIdle=null) {
        this.root=Steam.Validate(root); idle=testIdle??Steam.Idle; idle();
        store=Paths.Safe(root,".jibbers-playtest-studio");
        Directory.CreateDirectory(store);
        gate=new FileStream(Paths.Safe(store,"lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
    }
    internal void DisposeGate()=>gate.Dispose();
    public void Dispose()=>DisposeGate();
    string Pointer(string name) => Paths.Safe(store,name);
    string? ReadPointer(string name) {
        var p=Pointer(name); if(!File.Exists(p)) return null;
        var id=File.ReadAllText(p).Trim();
        if(!Guid.TryParseExact(id,"N",out _)) throw new InvalidDataException("Invalid recovery pointer.");
        return id;
    }
    void WritePointer(string name,string? value) {
        var p=Pointer(name);
        if(value==null) { File.Delete(p); return; }
        var temp=Paths.Safe(store,"pointer-"+Guid.NewGuid().ToString("N"));
        File.WriteAllText(temp,value); File.Move(temp,p,true);
    }
    string TxPath(string id) {
        if(!Guid.TryParseExact(id,"N",out _)) throw new InvalidDataException("Invalid transaction ID.");
        return Paths.Safe(store,id);
    }
    Journal Load(string id) {
        var j=JsonSerializer.Deserialize<Journal>(File.ReadAllText(Paths.Safe(TxPath(id),"journal.json")),Release.Json)
            ?? throw new InvalidDataException("Missing journal.");
        if(j.Id!=id || j.Files==null || j.Files.Count>5000 || j.Files.Select(x=>x.Path).Distinct(Paths.Comparer).Count()!=j.Files.Count ||
            j.Files.Any(x=>!Paths.Owned(x.Path)||!Release.IsHash(x.After)||(x.Before!=null&&!Release.IsHash(x.Before))))
            throw new InvalidDataException("Invalid journal.");
        return j;
    }
    internal Journal? Current() { var id=ReadPointer("current"); return id==null?null:Load(id); }
    static string? HashOrNull(string p)=>File.Exists(p)?Paths.Hash(p):null;
    static bool Equal(string? a,string? b)=>Paths.Comparer.Equals(a,b);
    void Restore(Journal j) {
        idle();
        // Preflight all paths and backups before changing anything.
        foreach(var f in j.Files) {
            var dst=Paths.Safe(root,f.Path); var actual=HashOrNull(dst);
            if(!Equal(actual,f.After)&&!Equal(actual,f.Before))
                throw new IOException("File changed outside launcher; preserved: "+f.Path);
            if(f.Before!=null) Release.Check(Paths.Safe(TxPath(j.Id),"before/"+f.Path),f.Before);
        }
        foreach(var f in j.Files.AsEnumerable().Reverse()) {
            idle();
            var dst=Paths.Safe(root,f.Path);
            if(Equal(HashOrNull(dst),f.Before)) continue;
            if(f.Before==null) File.Delete(dst);
            else Paths.AtomicCopy(Paths.Safe(TxPath(j.Id),"before/"+f.Path),dst);
        }
    }
    internal void Recover() {
        var pending=ReadPointer("pending");
        if(pending!=null) {
            var j=Load(pending);
            if(ReadPointer("current")!=pending) Restore(j);
            WritePointer("pending",null);
        }
        var rollback=ReadPointer("rollback");
        if(rollback!=null) {
            var j=Load(rollback); Restore(j); WritePointer("current",j.Previous); WritePointer("rollback",null);
        }
    }
    internal void Install(Manifest m,Dictionary<string,string> files,Action<int>? testFault=null) {
        idle(); Recover();
        var current=Current();
        var fingerprint=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(
            m.Version+"|"+m.LoaderSha256+"|"+string.Join("|",m.Plugins.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>p.Key+"="+p.Value.ToUpperInvariant()))+
            "|"+m.AllowBaselineInterop+"|"+m.AllowFreshBootstrap)));
        // Reject replay within the active channel. Channel changes are explicit GUI choices.
        if(current?.Channel==m.Channel && (m.Sequence<current.Sequence ||
            (m.Sequence==current.Sequence && (m.Version!=current.Version || current.Fingerprint!=fingerprint))))
            throw new InvalidDataException("Older or conflicting release rejected.");
        var id=Guid.NewGuid().ToString("N");
        var dir=TxPath(id); Directory.CreateDirectory(dir);
        var changes=new List<Change>();
        foreach(var p in files) {
            if(!Paths.Owned(p.Key)) throw new InvalidDataException("Not an owned path.");
            var dest=Paths.Safe(root,p.Key);
            var before=HashOrNull(dest); var after=Paths.Hash(p.Value);
            if(Equal(before,after)) continue;
            if(before!=null) Paths.AtomicCopy(dest,Paths.Safe(dir,"before/"+p.Key));
            Paths.AtomicCopy(p.Value,Paths.Safe(dir,"after/"+p.Key));
            changes.Add(new(p.Key,before,after));
        }
        if(changes.Count==0 && current?.Channel==m.Channel && current.Sequence==m.Sequence) return;
        var j=new Journal(id,current?.Id,m.Channel,m.Version,m.Sequence,changes,fingerprint);
        File.WriteAllText(Paths.Safe(dir,"journal.json"),JsonSerializer.Serialize(j,Release.Json));
        WritePointer("pending",id);
        try {
            int n=0;
            foreach(var f in changes) {
                idle();
                var dst=Paths.Safe(root,f.Path);
                if(!Equal(HashOrNull(dst),f.Before)) throw new IOException("Concurrent file change: "+f.Path);
                Paths.AtomicCopy(Paths.Safe(dir,"after/"+f.Path),dst); Release.Check(dst,f.After);
                testFault?.Invoke(++n);
            }
            WritePointer("current",id); WritePointer("pending",null);
        } catch { Recover(); throw; }
    }
    internal static bool UpdatesPaused(string root)=>File.Exists(Paths.Safe(root,".jibbers-playtest-studio/updates-paused"));
    internal void ResumeUpdates()=>File.Delete(Pointer("updates-paused"));
    internal void Rollback() {
        Recover(); var j=Current() ?? throw new InvalidOperationException("No launcher transaction to roll back.");
        File.WriteAllText(Pointer("updates-paused"),"Rollback requested; explicit install/update resumes automatic updates.");
        WritePointer("rollback",j.Id); Recover();
    }
    internal void Uninstall() {
        Recover();
        // Revert in reverse order, restoring the pre-launcher beta rather than deleting its files.
        while(Current()!=null) Rollback();
    }
}