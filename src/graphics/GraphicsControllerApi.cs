using UnityEngine;
using JibbersGraphics;

internal sealed partial class SkyController {
 readonly FrameSamples frameSamples=new();
 long managedBytes,workingSetBytes,privateBytes;
 double sampleNext, sampleLast=-1;
 GraphicsSnapshot? snapshot;
 internal static string[] PresetNames()=>(string[])Names.Clone();
 internal static string[] GradeNames()=>(string[])FilterNames.Clone();
 internal void ResetBenchmark(){frameSamples.Reset();sampleLast=-1;sampleNext=0;snapshot=null;}
 void SampleFrame(){
   double now=Time.realtimeSinceStartupAsDouble;
   if(sampleLast>=0)frameSamples.Add((now-sampleLast)*1000d);
   sampleLast=now;
   if(now<sampleNext)return;
   sampleNext=now+1;
   managedBytes=GC.GetTotalMemory(false);
   try{using var process=System.Diagnostics.Process.GetCurrentProcess();workingSetBytes=process.WorkingSet64;privateBytes=process.PrivateMemorySize64;}catch{workingSetBytes=privateBytes=-1;}
   var s=frameSamples.Snapshot();
   snapshot=new GraphicsSnapshot(preset,potatoRestorePending||gradeRestorePending,PotatoState,filterChoice,filterStrength,FilterState,pref.Choice,failed?"UNAVAILABLE":pref.Choice==0?"NATIVE":appliedChoice==pref.Choice?"LIVE":"SELECTED",potatoApplied.Count,potatoWarnings.Count,s.Count,s.MeanMs,s.P95Ms,s.Fps,managedBytes,workingSetBytes,privateBytes);
 }
 internal GraphicsSnapshot? Snapshot()=>snapshot;
 internal bool ApiFilter(int index,float strength){
   if(index<0||index>=FilterNames.Length||!float.IsFinite(strength)||strength<0||strength>1||!initialized)return false;
   if(index!=0&&FindCamera()==null)return false;
   filterStrength=strength;FilterSelect(index);return !filterFailed&&!gradeRestorePending;
 }
 internal bool ApiSky(int index){
   if(!initialized||index<0||index>=Names.Length||(index!=0&&FindCamera()==null))return false;
   Select(index);return true;
 }
 internal bool OpenFromHub(){if(!initialized||!Focus())return false;if(!open)Open();return open;}
}
