using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using JibbersGraphics;

internal sealed partial class SkyController {
 readonly GraphicsOverrides potatoOverrides=new();
 readonly HashSet<string> potatoApplied=new(),potatoWarnings=new();
 bool potatoEnabled,potatoRestorePending,performancePage;
 float potatoNext,fpsSince=-1,fpsDisplay;
 int fpsFrame;
 GameObject? performanceRoot;
 Hit? performanceTab,potatoButton;
 Text? potatoStatus,potatoAction,potatoDetails,potatoFps,potatoFrameTime,potatoCount;
 string PotatoState=>potatoRestorePending?"RESTORE PENDING":!potatoEnabled?"OFF":potatoWarnings.Count>0?"ON / PARTIAL":"ON";
 void PotatoWarn(string key,Exception e){if(potatoWarnings.Add(key))SkyPlugin.L.LogWarning("PLAYTEST_POTATO_UNAVAILABLE "+key+" "+e.GetBaseException().Message);}
 void PotatoSet<T>(string key,Func<bool> alive,Func<T> read,Action<T> write,Func<T,T> limit){
   try{potatoOverrides.Apply(key,alive,read,write,limit);if(potatoApplied.Add(key))SkyPlugin.L.LogInfo("PLAYTEST_POTATO_APPLIED "+key+"="+read());potatoWarnings.Remove(key);}
   catch(Exception e){PotatoWarn(key,e);}
 }
 void PotatoApply(){
   potatoOverrides.Prune();
   PotatoSet("lodBias",()=>true,()=>QualitySettings.lodBias,v=>QualitySettings.lodBias=v,v=>Math.Min(v,.45f));
   PotatoSet("textureMipLimit",()=>true,()=>QualitySettings.globalTextureMipmapLimit,v=>QualitySettings.globalTextureMipmapLimit=v,v=>Math.Max(v,1));
   PotatoSet("anisotropic",()=>true,()=>QualitySettings.anisotropicFiltering,v=>QualitySettings.anisotropicFiltering=v,v=>AnisotropicFiltering.Disable);
   PotatoSet("reflectionProbes",()=>true,()=>QualitySettings.realtimeReflectionProbes,v=>QualitySettings.realtimeReflectionProbes=v,v=>false);
   var pipeline=GraphicsSettings.currentRenderPipeline;
   if(pipeline==null){
     PotatoSet("builtinShadows",()=>true,()=>QualitySettings.shadows,v=>QualitySettings.shadows=v,v=>UnityEngine.ShadowQuality.Disable);
     PotatoSet("builtinMSAA",()=>true,()=>QualitySettings.antiAliasing,v=>QualitySettings.antiAliasing=v,v=>0);
     return;
   }
   var urp=pipeline.TryCast<UniversalRenderPipelineAsset>();
   if(urp==null){PotatoWarn("pipeline",new NotSupportedException("Not a URP asset"));return;}
   potatoWarnings.Remove("pipeline");
   string prefix="urp/"+urp.GetInstanceID()+"/";
   PotatoSet(prefix+"renderScale",()=>urp!=null,()=>urp.renderScale,v=>urp.renderScale=v,v=>Math.Min(v,.5f));
   PotatoSet(prefix+"shadowDistance",()=>urp!=null,()=>urp.shadowDistance,v=>urp.shadowDistance=v,v=>0f);
   PotatoSet(prefix+"msaa",()=>urp!=null,()=>urp.msaaSampleCount,v=>urp.msaaSampleCount=v,v=>1);
   foreach(var camera in Camera.allCameras){
     if(camera==null||!ValidCamera(camera))continue;
     var data=camera.GetComponent<UniversalAdditionalCameraData>();if(data==null)continue;
     string c="camera/"+data.GetInstanceID()+"/";
     PotatoSet(c+"shadows",()=>data!=null,()=>data.renderShadows,v=>data.renderShadows=v,v=>false);
     PotatoSet(c+"postProcessing",()=>data!=null,()=>data.renderPostProcessing,v=>data.renderPostProcessing=v,v=>false);
     PotatoSet(c+"antialiasing",()=>data!=null,()=>data.antialiasing,v=>data.antialiasing=v,v=>AntialiasingMode.None);
   }
 }
 void PotatoRestore(){
   potatoEnabled=false;potatoOverrides.Restore(PotatoWarn);potatoRestorePending=potatoOverrides.Count>0;
   if(!potatoRestorePending){potatoApplied.Clear();potatoWarnings.Clear();SkyPlugin.L.LogInfo("PLAYTEST_POTATO_RESTORED");}
 }
 void PotatoToggle(){
   if(potatoEnabled||potatoRestorePending){PotatoRestore();status=potatoRestorePending?"Restoration incomplete. Click retry.":"Original graphics restored.";return;}
   if(FindCamera()==null){status="Enter a mountain before enabling Potato Mode.";return;}
   FilterRelease();potatoEnabled=true;potatoWarnings.Clear();potatoNext=0;PotatoTick();status="Potato Mode "+PotatoState+". Session-only; turn off to restore.";
 }
 void PotatoTick(){
   try{
     float now=Time.realtimeSinceStartup;
     if(fpsSince<0){fpsSince=now;fpsFrame=Time.frameCount;}
     else if(now-fpsSince>=1){fpsDisplay=(Time.frameCount-fpsFrame)/(now-fpsSince);fpsSince=now;fpsFrame=Time.frameCount;}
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
   Txt(root,"A reversible ultra-low rendering preset. Physics, maps and other riders are untouched.",28,108,1225,40,19,Muted);
   var main=Box(root,"Performance main",26,162,778,214,Card);
   Txt(main.transform,"POTATO MODE",22,18,520,32,24,Ink,true);
   potatoStatus=Txt(main.transform,"OFF",560,18,188,32,18,Cyan,true,TextAnchor.MiddleRight);
   Txt(main.transform,"50% maximum render scale  /  Shadows off  /  MSAA off\nLower textures and LOD  /  Reduced camera effects",22,65,728,70,18,Muted);
   // Create action at absolute menu coordinates, parented inside page.
   var action=Box(root,"Potato toggle",48,302,734,54,Accent);
   potatoAction=Txt(action.transform,"ENABLE POTATO MODE",0,0,734,54,20,Ink,true,TextAnchor.MiddleCenter);
   potatoButton=new Hit{bounds=new Rect(48,456,734,54),background=action,baseColor=Accent,action=PotatoToggle,performanceOnly=true};hits.Add(potatoButton);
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
   Set(potatoAction,potatoRestorePending?"RETRY RESTORE":potatoEnabled?"DISABLE  /  RESTORE GRAPHICS":"ENABLE POTATO MODE");
   if(potatoButton!=null)potatoButton.baseColor=potatoEnabled?new Color(.25f,.58f,.49f,1):Accent;
   Set(potatoFps,fpsDisplay>0?$"{fpsDisplay:0} FPS":"-- FPS");
   Set(potatoFrameTime,fpsDisplay>0?$"{1000/fpsDisplay:0.0} ms per frame":"-- ms per frame");
   Set(potatoCount,$"{potatoApplied.Count} settings verified  /  {potatoWarnings.Count} warnings");
   Set(potatoDetails,potatoRestorePending?"Some settings could not be restored. Retry, or restart the game.":potatoEnabled?"Ultra-low preset active. Disable to restore the original settings. Avoid changing native graphics while enabled.":"Native graphics are active. Settings are captured at activation and restored when disabled or leaving the scene.");
   Set(notice,status);
 }
 void DisposePerformance(){
   if(potatoEnabled||potatoRestorePending)PotatoRestore();
   performanceRoot=null;performanceTab=potatoButton=null;potatoStatus=potatoAction=potatoDetails=potatoFps=potatoFrameTime=potatoCount=null;
   performancePage=false;fpsSince=-1;fpsDisplay=0;
 }
}
