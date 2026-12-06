using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using System.Runtime.InteropServices;
using System.Text.Json;
using Object=UnityEngine.Object;

[BepInPlugin("local.jibbers.playtest.skybox","Jibbers Playtest Skybox","0.5.0")]
public sealed class SkyPlugin : BasePlugin {
 internal static ManualLogSource L=null!;
 static SkyController? controller;
 static int frame=-1,environmentId,mainThreadId;
 static string lastScene="";
 internal static SkyController? ApiController=>Environment.CurrentManagedThreadId==mainThreadId?controller:null;
 Harmony? harmony;
 public override void Load(){
   L=Log;
   if(!Application.productName.Contains("Jibbers",StringComparison.OrdinalIgnoreCase)){L.LogWarning("Not a Jibbers build; plugin disabled.");return;}
   var update=AccessTools.Method(typeof(EnvironmentManager),"Update",Type.EmptyTypes);
   var destroy=AccessTools.Method(typeof(EnvironmentManager),"OnDestroy",Type.EmptyTypes);
   if(update==null||destroy==null){L.LogWarning("Playtest environment methods unavailable; plugin disabled.");return;}
   harmony=new Harmony("local.jibbers.playtest.skybox");
   controller=new SkyController();
   try{
     harmony.Patch(update,postfix:new HarmonyMethod(typeof(SkyPlugin),nameof(Tick)));
     harmony.Patch(destroy,postfix:new HarmonyMethod(typeof(SkyPlugin),nameof(Leave)));
     L.LogInfo("PLAYTEST_SKYBOX_LOAD (visual-only, managed frame callback)");
   }catch(Exception e){harmony.UnpatchSelf();controller=null;L.LogError("PLAYTEST_SKY_HOOK_FAILED "+e);}
 }
 static void Tick(EnvironmentManager __instance){
   if(controller==null||__instance==null||!__instance.isActiveAndEnabled||frame==Time.frameCount)return;
   mainThreadId=Environment.CurrentManagedThreadId;
   frame=Time.frameCount;int id=__instance.GetInstanceID();var scene=SceneManager.GetActiveScene();string key=scene.handle+":"+scene.name;
   if(environmentId!=0&&(environmentId!=id||lastScene!=key))controller.LeaveScene();
   environmentId=id;lastScene=key;
   controller.PotatoFrame();controller.Update();controller.LateUpdate();controller.SampleAfterFrame();
 }
 static void Leave(EnvironmentManager __instance){if(__instance!=null&&__instance.GetInstanceID()==environmentId){controller?.LeaveScene();environmentId=0;}}
 public override bool Unload(){harmony?.UnpatchSelf();controller?.LeaveScene();controller=null;return true;}
}
internal sealed partial class SkyController {
 static readonly string[] Names={"Map default","Purple Galaxy","Blue Nebula","Milky Way","Crimson Cosmos","Deep Space","Aurora Night","Real Star Map (NASA)","Alpine Blue","Golden Sunrise","Rose Dusk","Winter Overcast","Moonlit Alpine","Emerald Nebula","Solar Ember","Violet Horizon"};
 static readonly string Folder=Path.Combine(Paths.ConfigPath,"JibbersPlaytestSkybox");
 static readonly string PrefPath=Path.Combine(Folder,"settings.json");
 sealed class Pref {public int Schema{get;set;}public List<string> Favorites{get;set;}=new();public int Choice{get;set;}public float Rotation{get;set;}public float Brightness{get;set;}=1;public string Custom{get;set;}="";public string Scene{get;set;}="";}
 Pref pref=new();string[] custom=Array.Empty<string>();int cursor;bool open,failed,initialized,wasForeground;
 string status="Choose a panorama to change your sky instantly.";
 GameObject? canvas,panel,dome;Mesh? mesh;Material? mat;Texture2D? tex;
 string appliedScene=""; int appliedChoice=-1;string appliedFile="";
 readonly Dictionary<int,bool> held=new();
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out uint p);
 bool Press(int k){bool n=(GetAsyncKeyState(k)&0x8000)!=0;held.TryGetValue(k,out bool o);held[k]=n;return n&&!o;}
 static readonly int[] Keys={0x77,0x26,0x28,0x25,0x27,0x0D,0x24,0x21,0x22,0x52,0x1B};
 bool Focus(){GetWindowThreadProcessId(GetForegroundWindow(),out uint p);return p==(uint)Environment.ProcessId;}
 void Initialize(){
   Directory.CreateDirectory(Folder);
   if(File.Exists(PrefPath))try{pref=JsonSerializer.Deserialize<Pref>(File.ReadAllText(PrefPath))??new();}catch(Exception e){SkyPlugin.L.LogWarning("Sky preferences: "+e.Message);}
   pref.Choice=JibbersGraphics.SkyCatalog.MigrateChoice(pref.Schema,pref.Choice,pref.Custom,Names.Length);
   pref.Schema=2;pref.Favorites=(pref.Favorites??new()).Where(x=>x!=null&&x.Length<=280).Distinct(StringComparer.OrdinalIgnoreCase).Take(64).ToList();
   pref.Choice=Math.Clamp(pref.Choice,0,Names.Length);
   pref.Rotation=float.IsFinite(pref.Rotation)?Mathf.Repeat(pref.Rotation,360):0;
   pref.Brightness=float.IsFinite(pref.Brightness)?Math.Clamp(pref.Brightness,.25f,1.5f):1;
   pref.Custom=Path.GetFileName(pref.Custom??"");pref.Scene??="";
   initialized=true;SkyPlugin.L.LogInfo("PLAYTEST_SKYBOX_READY F8");
 }
 void Save(){try{var tmp=PrefPath+".tmp";File.WriteAllText(tmp,JsonSerializer.Serialize(pref));File.Move(tmp,PrefPath,true);}catch(Exception e){SkyPlugin.L.LogWarning("Sky save: "+e.Message);}}
 void RefreshCustom(){custom=Directory.EnumerateFiles(Folder,"*.png").Select(Path.GetFileName).Where(x=>!string.IsNullOrEmpty(x)).Select(x=>x!).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).Take(32).ToArray();}
 static string SceneKey(){var s=SceneManager.GetActiveScene();return s.path.Length>0?s.path:s.name+"#"+s.buildIndex;}
 static bool ValidCamera(Camera? c)=>c!=null&&c.isActiveAndEnabled&&!c.orthographic&&c.targetTexture==null&&c.cameraType==CameraType.Game&&c.farClipPlane>100&&c.rect.width>.8f&&c.rect.height>.8f;
 static Camera? FindCamera(){var main=Camera.main;if(ValidCamera(main))return main;Camera? best=null;foreach(var c in Camera.allCameras)if(ValidCamera(c)&&(best==null||c.farClipPlane>best.farClipPlane))best=c;return best;}
 void Clear(){if(dome!=null){dome.SetActive(false);Object.Destroy(dome);}if(mesh!=null)Object.Destroy(mesh);if(mat!=null)Object.Destroy(mat);if(tex!=null)Object.Destroy(tex);dome=null;mesh=null;mat=null;tex=null;appliedScene="";appliedChoice=-1;appliedFile="";}
 byte[] Bytes(){
   if(pref.Choice==Names.Length){
     if(string.IsNullOrEmpty(pref.Custom)||Path.GetFileName(pref.Custom)!=pref.Custom)throw new InvalidDataException("Invalid custom panorama filename");
     var p=Path.Combine(Folder,pref.Custom);var fi=new FileInfo(p);
     if(!fi.Exists||fi.Length<24||fi.Length>12*1024*1024||(fi.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("PNG missing, linked, or exceeds 12 MB");
     var data=File.ReadAllBytes(p);
     if(!data.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10})||!data.AsSpan(12,4).SequenceEqual(new byte[]{73,72,68,82}))throw new InvalidDataException("Custom panorama must be PNG");
     int w=System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(16,4)),h=System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(20,4));
     if(w<256||w>4096||h<128||w!=h*2)throw new InvalidDataException("Use a 2:1 PNG, 256-4096 pixels wide");return data;
   }
   using var s=typeof(SkyPlugin).Assembly.GetManifestResourceStream($"JibbersSky.{pref.Choice}.jpg")??throw new InvalidDataException("Missing preset");
   using var m=new MemoryStream();s.CopyTo(m);return m.ToArray();
 }
 static Mesh Sphere(){
   const int nx=96,ny=48;var v=new Il2CppStructArray<Vector3>((nx+1)*(ny+1));var uv=new Il2CppStructArray<Vector2>(v.Length);var t=new Il2CppStructArray<int>(nx*ny*6);int k=0;
   for(int y=0;y<=ny;y++){float a=Mathf.PI*y/ny,r=Mathf.Sin(a);for(int x=0;x<=nx;x++){float b=2*Mathf.PI*x/nx;int i=y*(nx+1)+x;v[i]=new(r*Mathf.Cos(b),Mathf.Cos(a),r*Mathf.Sin(b));uv[i]=new((float)x/nx,1f-(float)y/ny);if(y<ny&&x<nx){int j=i+nx+1;t[k++]=i;t[k++]=j;t[k++]=i+1;t[k++]=i+1;t[k++]=j;t[k++]=j+1;}}}
   var m=new Mesh();m.name="Playtest panorama";m.vertices=v;m.uv=uv;m.triangles=t;m.RecalculateBounds();return m;
 }
 void Create(Camera cam,string scene){
   var shader=Shader.Find("Universal Render Pipeline/Unlit");if(shader==null||!shader.isSupported)throw new InvalidOperationException("URP Unlit unavailable");
   tex=new Texture2D(2,2,TextureFormat.RGB24,true);
   if(!ImageConversion.LoadImage(tex,new Il2CppStructArray<byte>(Bytes()),true)||tex.width>4096||tex.width!=tex.height*2)throw new InvalidDataException("Panorama decode or dimensions invalid");
   tex.wrapModeU=TextureWrapMode.Repeat;tex.wrapModeV=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;
   mat=new Material(shader);mat.name="Playtest visual sky";mat.SetTexture("_BaseMap",tex);mat.SetFloat("_Cull",0);mat.SetFloat("_ZWrite",1);mat.renderQueue=2499;
   dome=new GameObject("Playtest custom sky");dome.SetActive(false);mesh=Sphere();dome.AddComponent<MeshFilter>().sharedMesh=mesh;var r=dome.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;r.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;r.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.Off;
   appliedScene=scene;appliedChoice=pref.Choice;appliedFile=pref.Custom;PositionSky(cam);
   SkyPlugin.L.LogInfo($"PLAYTEST_SKY_APPLIED scene={scene} camera={cam.name} choice={pref.Choice} {tex.width}x{tex.height}");if(open)RefreshTiles();
 }
 void PositionSky(Camera cam){
   if(dome==null||mat==null)return;int layer=0;while(layer<32&&(cam.cullingMask&(1<<layer))==0)layer++;if(layer==32||!float.IsFinite(cam.farClipPlane)){dome.SetActive(false);return;}
   dome.layer=layer;dome.transform.position=cam.transform.position;dome.transform.rotation=Quaternion.Euler(0,pref.Rotation,0);dome.transform.localScale=Vector3.one*(cam.farClipPlane*.97f);mat.SetColor("_BaseColor",new Color(pref.Brightness,pref.Brightness,pref.Brightness,1));dome.SetActive(true);
 }
 void Select(int i){
   if(i<0||i>=Names.Length+custom.Length)return;
   if(i>0&&FindCamera()==null){status="No world camera. Enter a mountain first.";return;}
   int next=i<Names.Length?i:Names.Length;string file=i<Names.Length?"":custom[i-Names.Length];if(!failed&&next==pref.Choice&&file==pref.Custom&&pref.Scene==SceneKey()&&appliedChoice==next)return;
   Clear();failed=false;pref.Choice=i<Names.Length?i:Names.Length;pref.Custom=i<Names.Length?"":custom[i-Names.Length];pref.Scene=i==0?"":SceneKey();Save();status=i==0?"Native map sky restored.":"Sky selected for this scene.";
 }
 static void Rect(RectTransform r,float x,float y,float w,float h){r.anchorMin=new(0,1);r.anchorMax=new(0,1);r.pivot=new(0,1);r.anchoredPosition=new(x,-y);r.sizeDelta=new(w,h);}
 internal void LateUpdate(){
   if(!initialized)return;
   try{
     var scene=SceneKey();if(pref.Choice==0||failed||scene!=pref.Scene){if(dome!=null)Clear();return;}
     var cam=FindCamera();if(cam==null){if(dome!=null)dome.SetActive(false);return;}
     if(dome==null||appliedScene!=scene||appliedChoice!=pref.Choice||appliedFile!=pref.Custom){Clear();Create(cam,scene);}else PositionSky(cam);
   }catch(Exception e){Clear();failed=true;status="Custom sky failed; native map sky restored.";SkyPlugin.L.LogWarning("PLAYTEST_SKY_FAILED "+e);if(open){RefreshTiles();Paint();}}
 }
 internal void PotatoFrame(){PotatoTick();FilterTick();}
 internal void SampleAfterFrame()=>SampleFrame();
 internal void LeaveScene(){DisposeFilters();DisposePerformance();Clear();DisposeStudio();ResetBenchmark();wasForeground=false;}
}
