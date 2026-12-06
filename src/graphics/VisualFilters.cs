using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object=UnityEngine.Object;

internal sealed partial class SkyController {
 static readonly string[] FilterNames={"Native","Warm","Vibrant","Cinematic","Cool","Realistic"};
 static readonly string[] FilterDescriptions={"Original mountain colours and lighting.","Golden highlights and a softer alpine warmth.","Rich colour with crisp, lively contrast.","Muted colour, deep contrast and a film-like tone.","Icy blue tones and a fresh winter atmosphere.","Subtle contrast and balanced, natural colours."};
 // Exposure, contrast, saturation, temperature, tint; URP parameters are blended by Volume.weight.
 static readonly float[][] Grades={new float[]{0,0,0,0,0},new float[]{.08f,7,5,24,3},new float[]{.03f,14,26,3,0},new float[]{-.12f,22,-18,7,-4},new float[]{.03f,8,-5,-24,-2},new float[]{0,5,-6,2,0}};
 int filterChoice,filterApplied=-1,filterLayer=-1;
 float filterStrength=1,filterNext;
 bool filterPage,filterFailed;
 GameObject? filterRoot,gradeObject;
 Volume? gradeVolume;VolumeProfile? gradeProfile;
 ColorAdjustments? gradeColor;WhiteBalance? gradeWhite;
 UniversalAdditionalCameraData? gradeCamera;
 bool gradeChangedPost,gradeRestorePending;
 Hit? filterTab;
 readonly List<Hit> filterCards=new();
 Text? filterTitle,filterDetail,filterState,filterValue;
 Image? filterFill,filterKnob;
 string FilterState=>gradeRestorePending?"RESTORE PENDING":filterChoice==0||filterStrength<=.001f?"NATIVE":preset==JibbersGraphics.GraphicsPreset.Potato||potatoRestorePending?"PAUSED / POTATO":filterFailed?"UNAVAILABLE":gradeVolume!=null?"LIVE":"PENDING";
 void FilterRelease(){
   // Deactivate before delayed destruction, then restore only the camera setting we changed.
   try{if(gradeObject!=null){gradeObject.SetActive(false);Object.Destroy(gradeObject);}}catch(Exception e){SkyPlugin.L.LogWarning("PLAYTEST_FILTER_CLEANUP "+e.Message);}
   try{
     if(gradeChangedPost&&gradeCamera!=null){if(gradeCamera.renderPostProcessing)gradeCamera.renderPostProcessing=false;if(gradeCamera.renderPostProcessing)throw new InvalidOperationException("Post-processing restore mismatch");}
     gradeRestorePending=false;
   }catch(Exception e){if(!gradeRestorePending)SkyPlugin.L.LogWarning("PLAYTEST_FILTER_RESTORE "+e.Message);gradeRestorePending=true;}
   try{if(gradeColor!=null)Object.Destroy(gradeColor);if(gradeWhite!=null)Object.Destroy(gradeWhite);if(gradeProfile!=null)Object.Destroy(gradeProfile);}catch(Exception e){SkyPlugin.L.LogWarning("PLAYTEST_FILTER_CLEANUP "+e.Message);}
   gradeObject=null;gradeVolume=null;gradeProfile=null;gradeColor=null;gradeWhite=null;if(!gradeRestorePending){gradeCamera=null;gradeChangedPost=false;}filterApplied=-1;filterLayer=-1;
 }
 void FilterSelect(int choice){
   filterChoice=Math.Clamp(choice,0,FilterNames.Length-1);filterFailed=false;filterNext=0;
   if(filterChoice==0){FilterRelease();status=gradeRestorePending?"Filter restoration pending.":"Native mountain colours restored.";if(!gradeRestorePending)SkyPlugin.L.LogInfo("PLAYTEST_FILTER_RESTORED");return;}
   FilterTick();status=FilterNames[filterChoice]+" / "+FilterState+". Local colour grading only.";
 }
 void FilterTick(){
   if(gradeRestorePending){FilterRelease();if(gradeRestorePending)return;}
   if(filterChoice==0||filterStrength<=.001f||preset==JibbersGraphics.GraphicsPreset.Potato||potatoRestorePending){if(gradeObject!=null||gradeCamera!=null)FilterRelease();return;}
   if(filterFailed)return;
   try{
     var now=Time.realtimeSinceStartup;
     if(filterApplied==filterChoice&&now<filterNext){if(gradeVolume!=null&&Math.Abs(gradeVolume.weight-filterStrength)>.001f)gradeVolume.weight=filterStrength;return;}
     filterNext=now+.5f;
     if(GraphicsSettings.currentRenderPipeline?.TryCast<UniversalRenderPipelineAsset>()==null){if(gradeObject!=null)FilterRelease();filterFailed=true;status="Filters unavailable: non-URP pipeline.";return;}
     var camera=FindCamera();var data=camera!=null?camera.GetComponent<UniversalAdditionalCameraData>():null;
     if(data==null){if(gradeObject!=null)FilterRelease();filterApplied=filterChoice;return;}
     int mask=data.volumeLayerMask.value,layer=0;while(layer<32&&(mask&(1<<layer))==0)layer++;
     if(layer==32){FilterRelease();throw new InvalidOperationException("World camera has no volume layer");}
     if(gradeVolume==null||gradeCamera!=data||filterLayer!=layer){
       FilterRelease();if(gradeRestorePending)return;gradeCamera=data;filterLayer=layer;
       gradeObject=new GameObject("Visual Studio local colour grade");gradeObject.SetActive(false);gradeObject.layer=layer;
       gradeVolume=gradeObject.AddComponent<Volume>();gradeVolume.isGlobal=true;gradeVolume.priority=10000;gradeVolume.weight=0;
       gradeProfile=ScriptableObject.CreateInstance(Il2CppInterop.Runtime.Il2CppType.Of<VolumeProfile>()).Cast<VolumeProfile>();gradeProfile.name="Visual Studio runtime profile";
       gradeColor=gradeProfile.Add(Il2CppInterop.Runtime.Il2CppType.Of<ColorAdjustments>(),false).Cast<ColorAdjustments>();gradeWhite=gradeProfile.Add(Il2CppInterop.Runtime.Il2CppType.Of<WhiteBalance>(),false).Cast<WhiteBalance>();
       gradeVolume.sharedProfile=gradeProfile;
       if(!data.renderPostProcessing){gradeChangedPost=true;data.renderPostProcessing=true;if(!data.renderPostProcessing)throw new InvalidOperationException("Camera post-processing unavailable");}
       gradeObject.SetActive(true);
     }
     if(filterApplied!=filterChoice){
       var g=Grades[filterChoice];var c=gradeColor!;var w=gradeWhite!;
       c.active=true;w.active=true;
       c.postExposure.overrideState=true;c.postExposure.value=g[0];
       c.contrast.overrideState=true;c.contrast.value=g[1];
       c.saturation.overrideState=true;c.saturation.value=g[2];
       w.temperature.overrideState=true;w.temperature.value=g[3];
       w.tint.overrideState=true;w.tint.value=g[4];
       filterApplied=filterChoice;
       SkyPlugin.L.LogInfo($"PLAYTEST_FILTER_APPLIED {FilterNames[filterChoice]} camera={camera!.name} layer={layer} strength={filterStrength:F2}");
     }
     gradeVolume!.weight=filterStrength;
   }catch(Exception e){FilterRelease();filterFailed=true;status="Filter unavailable. Original colours restored.";SkyPlugin.L.LogWarning("PLAYTEST_FILTER_FAILED "+e);}
 }
 void FilterUi(){
   filterTab=Button("VISUAL FILTERS",754,27,180,44,Card,()=>ShowFilters(!filterPage));filterTab.shared=true;
   filterRoot=Box(panel!.transform,"Visual filters page",0,154,W,506,Panel,false).gameObject;
   var r=filterRoot.transform;
   Txt(r,"COLOUR LAB  /  LIVE POST-PROCESSING",28,10,840,26,15,Cyan,true);
   Txt(r,"Find your mountain's mood.",28,40,900,56,34,Ink,true);
   Txt(r,"Six curated looks. Blend with the original atmosphere using the intensity control.",28,100,1240,37,18,Muted);
   for(int i=0;i<FilterNames.Length;i++){
     int j=i;float x=26+(i%3)*288,y=150+(i/3)*161;
     var card=Box(r,"Filter card",x,y,276,149,Card);
     var preview=Picture(card.transform,7,7,262,84);preview.texture=Art("filter"+i);
     Txt(card.transform,FilterNames[i],12,94,246,30,20,Ink,true);
     Txt(card.transform,i==0?"ORIGINAL":"COLOUR GRADE",12,124,248,18,12,Cyan,true);
     var hit=new Hit{bounds=new Rect(x,y+154,276,149),background=card,baseColor=Card,action=()=>FilterSelect(j),filterOnly=true};hits.Add(hit);filterCards.Add(hit);
   }
   Box(r,"Filter detail",910,150,384,310,Card);
   filterTitle=Txt(r,"Native",930,166,344,42,28,Ink,true);
   filterState=Txt(r,"NATIVE",930,210,344,28,15,Cyan,true);
   filterDetail=Txt(r,"",930,246,344,66,18,Muted);
   Txt(r,"INTENSITY",930,319,226,28,16,Ink,true);
   filterValue=Txt(r,"100%",1166,319,108,28,17,Cyan,true,TextAnchor.MiddleRight);
   Box(r,"Filter track",934,363,342,8,Line,false);
   filterFill=Box(r,"Filter fill",934,363,342,8,Accent,false);filterKnob=Box(r,"Filter knob",1265,354,22,26,Ink,false);
   var reset=Box(r,"Restore original",930,399,344,44,Accent);Txt(reset.transform,"RESTORE NATIVE LOOK",0,0,344,44,17,Ink,true,TextAnchor.MiddleCenter);
   hits.Add(new Hit{bounds=new Rect(930,553,344,44),background=reset,baseColor=Accent,action=()=>FilterSelect(0),filterOnly=true});
   filterRoot.SetActive(false);
 }
 void ShowFilters(bool show){
   if(show&&performancePage)ShowPerformance(false);
   filterPage=show;drag=0;if(filterRoot!=null)filterRoot.SetActive(show);if(filterTab!=null)filterTab.baseColor=show?Accent:Card;
   status=show?"Select a look. Drag intensity to blend with the original.":"Choose a panorama to change your sky instantly.";
 }
 void PaintFilters(){
   for(int i=0;i<filterCards.Count;i++)filterCards[i].baseColor=i==filterChoice?Mix(Card,Accent,.58f):Card;
   Set(filterTitle,FilterNames[filterChoice]);Set(filterState,FilterState);Set(filterValue,$"{filterStrength*100:0}%");
   Set(filterDetail,preset==JibbersGraphics.GraphicsPreset.Potato||potatoRestorePending?"Filters pause while Potato Mode is active.":FilterDescriptions[filterChoice]);
   if(filterFill!=null)Rect(filterFill.rectTransform,934,363,Math.Max(1,342*filterStrength),8);
   if(filterKnob!=null)Rect(filterKnob.rectTransform,924+342*filterStrength,354,22,26);
   Set(notice,status);
 }
 void DisposeFilters(){FilterRelease();filterChoice=0;filterFailed=false;filterPage=false;filterRoot=null;filterTab=null;filterCards.Clear();filterTitle=filterState=filterDetail=filterValue=null;filterFill=filterKnob=null;}
}
