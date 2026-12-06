using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using JibbersGraphics;

internal sealed partial class SkyController {
 readonly GraphicsOverrides potatoOverrides=new();
 readonly HashSet<string> potatoApplied=new(),potatoWarnings=new();
 GraphicsPreset preset=GraphicsPreset.Native;
 bool potatoEnabled,potatoRestorePending,performancePage;
 float potatoNext;
 GameObject? performanceRoot;
 Hit? performanceTab,potatoButton;
 Text? potatoStatus,potatoAction,potatoDetails,potatoFps,potatoFrameTime,potatoCount;
 string PotatoState=>potatoRestorePending?"RESTORE PENDING":!potatoEnabled?"NATIVE":preset.ToString().ToUpperInvariant()+(potatoWarnings.Count>0?" / PARTIAL":"");
 void PotatoWarn(string key,Exception e){if(potatoWarnings.Add(key))SkyPlugin.L.LogWarning("PLAYTEST_POTATO_UNAVAILABLE "+key+" "+e.GetBaseException().Message);}
 void PotatoSet<T>(string key,Func<bool> alive,Func<T> read,Action<T> write,Func<T,T> limit){
   try{potatoOverrides.Apply(key,alive,read,write,limit);if(potatoApplied.Add(key))SkyPlugin.L.LogInfo("PLAYTEST_POTATO_APPLIED "+key+"="+read());potatoWarnings.Remove(key);}
   catch(Exception e){PotatoWarn(key,e);}
 }
 void PotatoApply(){
   potatoOverrides.Prune();
   bool low=preset==GraphicsPreset.Potato;
   PotatoSet("lodBias",()=>true,()=>QualitySettings.lodBias,v=>QualitySettings.lodBias=v,v=>Math.Min(v,low?.45f:.8f));
   PotatoSet("textureMipLimit",()=>true,()=>QualitySettings.globalTextureMipmapLimit,v=>QualitySettings.globalTextureMipmapLimit=v,v=>Math.Max(v,1));
   if(low)PotatoSet("anisotropic",()=>true,()=>QualitySettings.anisotropicFiltering,v=>QualitySettings.anisotropicFiltering=v,v=>low?AnisotropicFiltering.Disable:v);
   PotatoSet("reflectionProbes",()=>true,()=>QualitySettings.realtimeReflectionProbes,v=>QualitySettings.realtimeReflectionProbes=v,v=>false);
   var pipeline=GraphicsSettings.currentRenderPipeline;
   if(pipeline==null){
     if(low)PotatoSet("builtinShadows",()=>true,()=>QualitySettings.shadows,v=>QualitySettings.shadows=v,v=>low?UnityEngine.ShadowQuality.Disable:v);
     PotatoSet("builtinMSAA",()=>true,()=>QualitySettings.antiAliasing,v=>QualitySettings.antiAliasing=v,v=>low?0:Math.Min(v,2));
     return;
   }
   var urp=pipeline.TryCast<UniversalRenderPipelineAsset>();
   if(urp==null){PotatoWarn("pipeline",new NotSupportedException("Not a URP asset"));return;}
   potatoWarnings.Remove("pipeline");
   string prefix="urp/"+urp.GetInstanceID()+"/";
   PotatoSet(prefix+"renderScale",()=>urp!=null,()=>urp.renderScale,v=>urp.renderScale=v,v=>Math.Min(v,low?.5f:.8f));
   PotatoSet(prefix+"shadowDistance",()=>urp!=null,()=>urp.shadowDistance,v=>urp.shadowDistance=v,v=>low?0f:Math.Min(v,70f));
   PotatoSet(prefix+"msaa",()=>urp!=null,()=>urp.msaaSampleCount,v=>urp.msaaSampleCount=v,v=>low?1:Math.Min(v,2));
   if(!low)return; // Balanced must not own camera post-processing (used by filters).
   foreach(var camera in Camera.allCameras){
     if(camera==null||!ValidCamera(camera))continue;
     var data=camera.GetComponent<UniversalAdditionalCameraData>();if(data==null)continue;
     string c="camera/"+data.GetInstanceID()+"/";
     PotatoSet(c+"shadows",()=>data!=null,()=>data.renderShadows,v=>data.renderShadows=v,v=>low?false:v);
     PotatoSet(c+"postProcessing",()=>data!=null,()=>data.renderPostProcessing,v=>data.renderPostProcessing=v,v=>low?false:v);
     PotatoSet(c+"antialiasing",()=>data!=null,()=>data.antialiasing,v=>data.antialiasing=v,v=>low?AntialiasingMode.None:v);
   }
 }
 void PotatoRestore(){
   potatoEnabled=false;preset=GraphicsPreset.Native;potatoOverrides.Restore(PotatoWarn);potatoRestorePending=potatoOverrides.Count>0;
   if(!potatoRestorePending){potatoApplied.Clear();potatoWarnings.Clear();SkyPlugin.L.LogInfo("PLAYTEST_POTATO_RESTORED");}
 }
 void PotatoToggle()=>SetPreset(preset==GraphicsPreset.Potato||potatoRestorePending?GraphicsPreset.Native:GraphicsPreset.Potato);
 internal bool SetPreset(GraphicsPreset value){
   if(!Enum.IsDefined(typeof(GraphicsPreset),value))return false;
   if(value!=GraphicsPreset.Native&&(!initialized||FindCamera()==null)){status="Enter a mountain first.";return false;}
   if(value==preset&&!potatoRestorePending)return true;
   if(potatoEnabled||potatoRestorePending)PotatoRestore();
   if(potatoRestorePending){status="Restoration incomplete. Retry Native.";return false;}
   ResetBenchmark();
   if(value==GraphicsPreset.Native){status="Original graphics restored.";return true;}
   if(value==GraphicsPreset.Potato){FilterRelease();if(gradeRestorePending){status="Filter restoration pending; retry first.";return false;}}
   preset=value;potatoEnabled=true;potatoWarnings.Clear();potatoNext=0;PotatoTick();status=PotatoState+" / session-only; Native restores original.";return potatoEnabled;
 }
 void PotatoTick(){
   try{
     float now=Time.realtimeSinceStartup;
     if(!potatoEnabled&&!potatoRestorePending)return;
     if(now<potatoNext)return;potatoNext=now+2f;
     if(potatoRestorePending){PotatoRestore();return;}
     if(FindCamera()==null){PotatoRestore();return;}
     PotatoApply();
   }catch(Exception e){PotatoWarn("tick",e);}
 }
 void PerformanceUi(){
   var parent=panel!;
   performanceTab=Button("PERFORMANCE",948,27,196,44,Card,()=>ShowPerformance(!performancePage));performanceTab.shared=true;
   // Draw over the gallery; shared header and footer remain visible.
   performanceRoot=Box(parent.transform,"Performance page",0,154,W,506,Panel,false).gameObject;
   var root=performanceRoot.transform;
   Txt(root,"PERFORMANCE  /  LOCAL GRAPHICS",28,9,850,27,15,Cyan,true);
   Txt(root,"More frames. Less overhead.",28,42,900,58,38,Ink,true);
   Txt(root,"Reversible local presets. No network, rider models, physics or map data changes.",28,108,1225,40,19,Muted);
   var main=Box(root,"Performance main",26,162,778,214,Card);
   Txt(main.transform,"RENDERING PRESETS",22,18,520,32,24,Ink,true);
   potatoStatus=Txt(main.transform,"OFF",560,18,188,32,18,Cyan,true,TextAnchor.MiddleRight);
   Txt(main.transform,"Potato: up to 50% render scale, shadows and MSAA off.\nBalanced: up to 80%, shorter shadows, filters available.",22,65,728,70,18,Muted);
   // Create action at absolute menu coordinates, parented inside page.
   var action=Box(root,"Potato toggle",48,302,360,54,Accent);
   potatoAction=Txt(action.transform,"ENABLE POTATO MODE",0,0,360,54,17,Ink,true,TextAnchor.MiddleCenter);
   potatoButton=new Hit{bounds=new Rect(48,456,360,54),background=action,baseColor=Accent,action=PotatoToggle,performanceOnly=true};hits.Add(potatoButton);
   var balanced=Box(root,"Balanced toggle",420,302,362,54,Card);Txt(balanced.transform,"BALANCED / NATIVE",0,0,362,54,17,Ink,true,TextAnchor.MiddleCenter);
   hits.Add(new Hit{bounds=new Rect(420,456,362,54),background=balanced,baseColor=Card,action=()=>SetPreset(preset==GraphicsPreset.Balanced?GraphicsPreset.Native:GraphicsPreset.Balanced),performanceOnly=true});
   var stats=Box(root,"Live diagnostics",824,162,470,214,Card);
   Txt(stats.transform,"LIVE FRAME SAMPLE",20,17,430,25,15,Cyan,true);
   potatoFps=Txt(stats.transform,"-- FPS",20,54,430,58,40,Ink,true);
   potatoFrameTime=Txt(stats.transform,"-- ms per frame",20,116,430,32,21,Muted);
   potatoCount=Txt(stats.transform,"No overrides active",20,162,430,32,17,Muted);
   var info=Box(root,"Session note",26,394,1268,93,Card);
   potatoDetails=Txt(info.transform,"Native graphics are active. Your existing quality settings will be captured before enabling.",20,10,1228,73,18,Muted);
   performanceRoot.SetActive(false);
 }
 void ShowPerformance(bool show){
   if(show&&filterPage)ShowFilters(false);performancePage=show;drag=0;if(performanceRoot!=null)performanceRoot.SetActive(show);
   if(performanceTab!=null)performanceTab.baseColor=show?Accent:Card;
   status=show?"Performance controls only affect your local rendering.":"Choose a panorama to change your sky instantly.";
 }
 void PaintPerformance(){
   if(!performancePage)return;
   Set(potatoStatus,PotatoState);
   Set(potatoAction,potatoRestorePending?"RETRY RESTORE":preset==GraphicsPreset.Potato?"DISABLE / RESTORE":"ENABLE POTATO MODE");
   if(potatoButton!=null)potatoButton.baseColor=potatoEnabled?new Color(.25f,.58f,.49f,1):Accent;
   var metrics=Snapshot();Set(potatoFps,metrics!=null&&metrics.Samples>0?$"{metrics.Fps:0} FPS":"-- FPS");Set(potatoFrameTime,metrics!=null&&metrics.Samples>0?$"{metrics.MeanMs:0.0} ms mean / {metrics.P95Ms:0.0} p95":"-- ms per frame");
   Set(potatoCount,metrics!=null?$"{(metrics.WorkingSetBytes>=0?$"{metrics.WorkingSetBytes/1048576} MiB RAM":"RAM unavailable")} / {potatoWarnings.Count} warnings":$"{potatoApplied.Count} settings verified");
   Set(potatoDetails,potatoRestorePending?"Some settings could not be restored. Retry, or restart the game.":potatoEnabled?"Local preset active. Disable to restore original settings. Avoid changing native graphics while enabled.":"Native graphics are active. Settings are captured at activation and restored when disabled or leaving the scene.");
   Set(notice,status);
 }
 void DisposePerformance(){
   if(potatoEnabled||potatoRestorePending)PotatoRestore();
   performanceRoot=null;performanceTab=potatoButton=null;potatoStatus=potatoAction=potatoDetails=potatoFps=potatoFrameTime=potatoCount=null;
   performancePage=false;
 }
}
