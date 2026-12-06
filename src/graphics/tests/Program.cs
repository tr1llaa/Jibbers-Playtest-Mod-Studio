using JibbersGraphics;
int passed=0;
void Check(bool condition,string label){
    if(!condition)throw new Exception("FAIL "+label);
    Console.WriteLine("PASS "+label);passed++;
}
var o=new GraphicsOverrides();
int value=10,failures=0;
void Apply(int limit)=>o.Apply("v",()=>true,()=>value,v=>value=v,v=>Math.Min(v,limit));
Apply(5);Check(value==5&&o.Count==1,"apply");
Apply(2);Check(value==2&&o.Count==1,"reapply keeps first baseline");
o.Restore((_,_)=>failures++);Check(value==10&&o.Count==0&&failures==0,"exact restore");
Apply(20);Check(o.Count==0&&value==10,"no-op does not claim property");
bool alive=true,block=false;
o.Apply("retry",()=>alive,()=>value,v=>{if(block)throw new Exception("blocked");value=v;},_=>3);
block=true;o.Restore((_,_)=>failures++);Check(o.Count==1&&value==3&&failures==1,"failed restore retained");
block=false;o.Restore((_,_)=>failures++);Check(o.Count==0&&value==10,"retry restores original");
o.Apply("dead",()=>alive,()=>value,v=>value=v,_=>4);alive=false;o.Prune();
Check(o.Count==0,"destroyed object pruned");
var f=new FrameSamples(4);Check(f.Snapshot().Count==0,"empty benchmark");
foreach(var x in new double[]{10,20,30,40})f.Add(x);
var s=f.Snapshot();Check(s.Count==4&&s.MeanMs==25&&s.P95Ms==40&&s.Fps==40,"mean p95 FPS");
f.Add(50);s=f.Snapshot();Check(s.Count==4&&s.MeanMs==35&&s.P95Ms==50,"rolling bound");
f.Add(0);f.Add(double.NaN);f.Add(double.PositiveInfinity);Check(f.Snapshot()==s,"invalid sample rejected");
f.Reset();Check(f.Snapshot().Count==0,"reset");
Console.WriteLine($"{passed} checks passed.");
