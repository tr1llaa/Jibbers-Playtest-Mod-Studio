using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Text;
using System.Text.Json;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using Object=UnityEngine.Object;
[BepInPlugin("local.jibbers.playtest.demoport","Jibbers Demo Multiplayer Port","0.2.3")]
public sealed partial class MenuPlugin : BasePlugin {
 internal static ManualLogSource L=null!;
 Harmony? harmony;
 static string Root=>MpConfig;
 static string Bridge=>throw new NotSupportedException("Demo launcher integration not ported");
 static string Python=>throw new NotSupportedException("Demo launcher integration not ported");
 static Process? storeProcess;
 static int lastScene,index,scroll,tab;
 static bool open,uiMpTools;
 static string message="",confirm="";
 static float confirmAt;
 static GameObject? canvas,panel;
 static Font? font;
 static Color white=Color.white;
 static float uiScale=1;
 static readonly Dictionary<string,Entry> session=new();
 static readonly Dictionary<string,JsonElement> installed=new();
 static readonly List<Entry> entries=new();
 static Entry? clothSessionChoice; static bool fittingModel;
 static readonly Dictionary<string,List<MatChange>> mats=new();
 sealed class MatChange {public Material mat=null!;public string prop="";public Texture old=null!;public Texture2D tex=null!;}
 sealed class Entry {public int id{get;set;} public string name{get;set;}="";public string kind{get;set;}="";public string slot{get;set;}="";public string path{get;set;}="";public string compatibility{get;set;}="live";public string reason{get;set;}="";public string package{get;set;}="";public string parent{get;set;}="";public string geometry{get;set;}="";public string choice{get;set;}="";public string color{get;set;}="#FFFFFF";public float roughness{get;set;}=1;public float metallic{get;set;}=0;}
 static readonly Dictionary<string,string[]> targets=new(){
 ["board"]=new[]{"Board_Base_Red","Board_Base_Cat","Board_Base_Wave","Board_Base_Striped","Board_Base_Striped_Black","Board_Base_RisingSun","Board_Base_Striped_Red","Board_Base_Trees"},
 ["helmet"]=new[]{"Helmet_Base_Black"},["mittens"]=new[]{"Mittens_Base_Black"},["skis"]=new[]{"Skis_Base_Red"},["bindings"]=new[]{"Bindings_Base_Black"},["poles"]=new[]{"Poles_Base_Brown"},["pants"]=new[]{"Black_BaseColor","Ouites_BaseColor"},["top"]=new[]{"Oakley_Bark_Top_Base"},["goggles"]=new[]{"RimlessGoggles_Base","Goggles_Base_Blue"},["boots"]=new[]{"blackouts_BaseColor"}};
 static bool InstalledEnabled(string slot)=>false;
 static int InstalledId(string slot)=>0;
 static string InstalledName(string slot)=>"";
 static bool IsTarget(Texture? tex,string[] names)=>tex!=null&&names.Contains(tex.name);
 static void SaveCosmetic(Entry e)=>throw new NotSupportedException();
 static void ResetSkins()=>throw new NotSupportedException();
 static void ResetPhysics()=>throw new NotSupportedException();
 static void Add(string s,Action a){}
 static void AddStatus(string s,string status,Action a){}
 static void Refresh(){}
 static void Position(RectTransform r,float x,float y,float w,float h){r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
 static Text Label(Transform parent,string name,string value,float x,float y,float w,float h,int size,Color color,TextAnchor align){
 var g=new GameObject(name);g.transform.SetParent(parent,false);var t=g.AddComponent<Text>();t.font=font;t.text=value;t.fontSize=size;t.color=color;t.alignment=align;t.raycastTarget=false;Position(t.rectTransform,x,y,w,h);return t;}
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 static readonly Dictionary<int,bool> keys=new();
 static bool Press(int key){bool now=(GetAsyncKeyState(key)&0x8000)!=0;keys.TryGetValue(key,out var before);keys[key]=now;return now&&!before;}
 static ClothManager? LocalCloth(){
 var hips=MpFindRider();var rider=hips==null?null:hips.GetComponentInParent<RagdollController>();if(rider==null)return null;
 return Resources.FindObjectsOfTypeAll<ClothManager>().FirstOrDefault(m=>m!=null&&m.gameObject.activeInHierarchy&&m.gameObject.scene.IsValid()&&m.syi==rider);}
 sealed class PortSettings{public string host{get;set;}="127.0.0.1";public int port{get;set;}=21762;public string pin_sha256{get;set;}="";public string invite{get;set;}="";public string name{get;set;}="Rider";public int seconds{get;set;}=120;public int audit_mod{get;set;}}
 static PortSettings? portSettings;
 static string? portMapHash,portMapId,portMapName,portName;
 static string Request=>Path.Combine(Paths.ConfigPath,"JibbersDemoPort.once.json");
 static string Leave=>Path.Combine(Paths.ConfigPath,"JibbersDemoPort.leave");
 static int lastFrame=-1;
 static bool wasMain,tickFailed;
  static float deadline, nextOutfitAudit;
 static string outfitFingerprint="";
 static string PortOutfitKey()=>outfitFingerprint;
 public override void Load(){
 L=Log;LoadVisualOptions();harmony=new Harmony("local.jibbers.playtest.demoport");
 try{
 harmony.Patch(AccessTools.Method(typeof(EnvironmentManager),"Update",Type.EmptyTypes),postfix:new HarmonyMethod(typeof(MenuPlugin),nameof(PortTick)));
 harmony.Patch(AccessTools.Method(typeof(EnvironmentManager),"gji",new[]{typeof(MapLoadEvent)}),postfix:new HarmonyMethod(typeof(MenuPlugin),nameof(PortMapLoaded)));
 L.LogInfo("PT_DEMO_PORT_READY");
 }catch(Exception e){harmony.UnpatchSelf();L.LogError("PT_DEMO_PORT_HOOK_ERROR "+e.GetType().Name);}
 }
 static void PortMapLoaded(MapLoadEvent __0){
 try{
 var map=__0?.map;if(map==null||string.IsNullOrWhiteSpace(map.id)||string.IsNullOrWhiteSpace(map.name))return;
 if(mpTask!=null&&!mpTask.IsCompleted)MpLeave();
 portMapId=map.id;portMapName=new string(map.name.Where(c=>!char.IsControl(c)).Take(100).ToArray());
 portMapHash=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(new[]{Application.version,map.id,map.version??"",map.modVersion??""})))).ToLowerInvariant();
 L.LogInfo("PT_DEMO_PORT_MAP "+portMapName);
 }catch(Exception e){L.LogWarning("PT_DEMO_PORT_MAP_ERROR "+e.GetType().Name);}
 }
 static bool StartPortSession(PortSettings settings,string? expected){
  if(lastScene!=3||portMapHash==null||mpTask!=null&&!mpTask.IsCompleted||MpFindRider()==null||!PortValidEndpoint(settings))return false;
  if(expected!=null&&expected!=portMapHash)return false;
  portJoinOutfit=CaptureJoinOutfit();if(portJoinOutfit==null)return false;CaptureNativeClothLook();outfitFingerprint=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(portJoinOutfit))).ToLowerInvariant();peerOutfits.Clear();
  portSettings=settings;if(settings.audit_mod>0&&RegistryHasMod(settings.audit_mod))StartCatalogAudit(settings.audit_mod);mpPoseLogged=false;mpCancel=new CancellationTokenSource();
  var ct=mpCancel.Token;deadline=settings.host=="45.151.153.75"?float.PositiveInfinity:Time.realtimeSinceStartup+settings.seconds;
  lock(mpLock){mpStatus="Connecting";mpPeers=Array.Empty<Peer>();}
  mpTask=Task.Run(()=>MpConnect(ct,expected));return true;
 }
 static void StartPortJoin(string? expected){
  if(lastScene!=3||portMapHash==null||!File.Exists(Request)||mpTask!=null&&!mpTask.IsCompleted)return;
  if(new FileInfo(Request).Length>4096)throw new IOException("Oversized config");
  var settings=System.Text.Json.JsonSerializer.Deserialize<PortSettings>(File.ReadAllText(Request))??throw new IOException("Missing config");
  if(!PortValidEndpoint(settings,true))throw new IOException("Invalid local test config");
  settings.pin_sha256=settings.pin_sha256.ToUpperInvariant();
  if(StartPortSession(settings,expected))File.Delete(Request);
 }
 static void PortTick(){
 if(lastFrame==Time.frameCount)return;lastFrame=Time.frameCount;
 try{
 bool main=SceneManager.GetActiveScene().name=="Main";lastScene=main?3:0;
 if(!main){if(wasMain){ClearBrowser();ClearPortGearProbe();MpLeave();if(canvas!=null)Object.Destroy(canvas);canvas=null;mpRider=null;mpRigHips=null;}wasMain=false;return;}
 wasMain=true;ExportStockFixture();PortSearchTick();PortGearProbeTick();PortBrowserTick();
 if(File.Exists(Leave)){File.Delete(Leave);MpLeave();}
 if(mpTask!=null&&!mpTask.IsCompleted&&Time.realtimeSinceStartup>=deadline)MpLeave();
 if(File.Exists(Request)&&portMapHash!=null&&(mpTask==null||mpTask.IsCompleted)&&MpFindRider()!=null)StartPortJoin(null);
 if(mpTask==null&&mpMarkers.Count==0)return;
 if(canvas==null){canvas=new GameObject("Community nameplates");var cv=canvas.AddComponent<Canvas>();cv.renderMode=RenderMode.ScreenSpaceOverlay;cv.sortingOrder=20000;font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");}
 MpTick();Peer[] active;lock(mpLock)active=mpPeers;foreach(var id in peerOutfits.Keys.Where(id=>!active.Any(p=>p.id==id)).ToArray())peerOutfits.Remove(id);foreach(var peer in active)ObservePeerOutfit(peer);PortDownloadTick();
 }catch(Exception e){if(!tickFailed){tickFailed=true;L.LogWarning("PT_DEMO_PORT_TICK_ERROR "+e.GetType().Name+" "+e.Message);}MpLeave();}
 }
 public override bool Unload(){ClearBrowser();ClearPortGearProbe();MpLeave();if(canvas!=null)Object.Destroy(canvas);harmony?.UnpatchSelf();return true;}
}
