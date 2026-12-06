using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
public sealed partial class MenuPlugin {
 sealed class VisualOptions{
  public bool distance_detail{get;set;}=true;
  public float full_detail_distance{get;set;}=15;
  public int full_detail_players{get;set;}=3;
  public float low_detail_distance{get;set;}=30;
  public float shadow_distance{get;set;}=25;
  public bool mod_streaming{get;set;}=true;
  public int mod_size_mb{get;set;}=64;
  public int mod_total_mb{get;set;}=384;
  public bool nameplates{get;set;}=true;
  public bool auto_reconnect{get;set;}=true;
 }
 static VisualOptions visualOptions=new();
 static string VisualOptionsPath=>Path.Combine(BepInEx.Paths.ConfigPath,"JibbersDemoPort.visual.json");
 static void LoadVisualOptions(){
  try{
   if(!File.Exists(VisualOptionsPath)||new FileInfo(VisualOptionsPath).Length>4096)return;
   var v=System.Text.Json.JsonSerializer.Deserialize<VisualOptions>(File.ReadAllText(VisualOptionsPath));if(v==null)return;
   if(!float.IsFinite(v.full_detail_distance)||!float.IsFinite(v.low_detail_distance)||!float.IsFinite(v.shadow_distance))return;
   v.full_detail_distance=Math.Clamp(v.full_detail_distance,5,100);v.full_detail_players=Math.Clamp(v.full_detail_players,1,7);
   v.low_detail_distance=Math.Clamp(v.low_detail_distance,v.full_detail_distance,250);v.shadow_distance=Math.Clamp(v.shadow_distance,0,200);
   v.mod_size_mb=Math.Clamp(v.mod_size_mb,8,128);v.mod_total_mb=Math.Clamp(v.mod_total_mb,64,1024);visualOptions=v;
  }catch(Exception e){L.LogWarning("PT_VISUAL_SETTINGS_LOAD "+e.GetType().Name);}
 }
 static void SaveVisualOptions(){
  try{File.WriteAllText(VisualOptionsPath,System.Text.Json.JsonSerializer.Serialize(visualOptions));}
  catch(Exception e){L.LogWarning("PT_VISUAL_SETTINGS_SAVE "+e.GetType().Name);}
 }
 static long PortModSizeLimit=>visualOptions.mod_size_mb*1024L*1024;
 static long PortModTotalLimit=>visualOptions.mod_total_mb*1024L*1024;
 static float PortDistance(GameObject go){var rider=MpFindRider();return rider==null?0:Vector3.Distance(rider.position,go.transform.position);}
 static float PortRigPeriod(Peer peer,Peer[] all){
  if(!visualOptions.distance_detail)return 0;
  var rider=MpFindRider();if(rider==null)return 0;
  var origin=rider.position;
  float Dist(Peer p){var a=p.pose!.position;return (new Vector3(a[0],a[1],a[2])-origin).sqrMagnitude;}
  float d=Dist(peer);
  int rank=all.Count(p=>p.id!=peer.id&&Dist(p)<d);
  if(d<=visualOptions.full_detail_distance*visualOptions.full_detail_distance&&rank<visualOptions.full_detail_players)return 0;
  return d<=visualOptions.low_detail_distance*visualOptions.low_detail_distance?1f/15:1f/8;
 }
 static void PortShadows(GameObject go,MpTrack track){
  bool on=PortDistance(go)<=visualOptions.shadow_distance&&visualOptions.shadow_distance>0;
  foreach(var r in go.GetComponentsInChildren<Renderer>(true)){
   if(r==null)continue;int id=r.GetInstanceID();
   if(!track.portShadowModes.TryGetValue(id,out var original)){original=r.shadowCastingMode;track.portShadowModes[id]=original;}
   var mode=on?original:ShadowCastingMode.Off;if(r.shadowCastingMode!=mode)r.shadowCastingMode=mode;
  }
 }
 static GameObject? normalBrowserPage,settingsBrowserPage,playersBrowserPage;
 static readonly List<(Image bg,Text name,Text detail)> qualityPlayerRows=new();
 static bool qualityPlayersPage;
 static Text? qualityPlayerSummary;
 static float qualityPlayerNextPaint;
 static readonly List<(Text label,Func<string> read)> visualLabels=new();
 static bool visualPage;
 static void VisualRow(Transform p,string label,int index,Func<string> read,Action down,Action up){
  float y=94+index*48;
  BrowserBox(p,"Setting "+label,24,y,752,43,BrowserCard);
  Label(p,"Setting title",label,37,y,400,43,17,BrowserInk,TextAnchor.MiddleLeft);
  var value=Label(p,"Setting value","",438,y,220,43,17,BrowserInk,TextAnchor.MiddleCenter);visualLabels.Add((value,read));
  BrowserButton(p,"-",400,y+4,38,35,()=>{down();SaveVisualOptions();},BrowserAccent);
  BrowserButton(p,"+",658,y+4,38,35,()=>{up();SaveVisualOptions();},BrowserAccent);
 }
 static void BuildVisualSettings(Transform parent){
  var old=Enumerable.Range(0,parent.childCount).Select(i=>parent.GetChild(i)).ToArray();
  normalBrowserPage=BrowserBox(parent,"Room page",0,0,BrowserW,BrowserH,Color.clear).gameObject;
  foreach(var t in old)t.SetParent(normalBrowserPage.transform,false);
  settingsBrowserPage=BrowserBox(parent,"Other players settings",0,0,BrowserW,BrowserH,Color.clear).gameObject;
  var p=settingsBrowserPage.transform;
  Label(p,"Heading","Other players / Settings",24,18,450,50,26,BrowserInk,TextAnchor.MiddleLeft);
  BrowserButton(p,"PLAYERS",490,24,140,44,()=>ToggleQualityPlayers(true),BrowserAccent);
  BrowserButton(p,"BACK",644,24,132,44,()=>ToggleVisualPage(false));
  void ToggleDetail()=>visualOptions.distance_detail=!visualOptions.distance_detail;
  void ToggleStreaming(){visualOptions.mod_streaming=!visualOptions.mod_streaming;if(visualOptions.mod_streaming)foreach(var raw in peerOutfits.Values){var o=ParseOutfit(raw);if(o!=null)QueueMissingPortMods(o);}}
  void ToggleNames()=>visualOptions.nameplates=!visualOptions.nameplates;
  VisualRow(p,"Distance detail",0,()=>visualOptions.distance_detail?"ON":"OFF",ToggleDetail,ToggleDetail);
  VisualRow(p,"Full detail distance",1,()=>visualOptions.full_detail_distance+" m",()=>visualOptions.full_detail_distance=Math.Max(5,visualOptions.full_detail_distance-5),()=>{visualOptions.full_detail_distance=Math.Min(100,visualOptions.full_detail_distance+5);visualOptions.low_detail_distance=Math.Max(visualOptions.low_detail_distance,visualOptions.full_detail_distance);});
  VisualRow(p,"Full detail players",2,()=>visualOptions.full_detail_players.ToString(),()=>visualOptions.full_detail_players=Math.Max(1,visualOptions.full_detail_players-1),()=>visualOptions.full_detail_players=Math.Min(7,visualOptions.full_detail_players+1));
  VisualRow(p,"Low detail distance",3,()=>visualOptions.low_detail_distance+" m",()=>visualOptions.low_detail_distance=Math.Max(visualOptions.full_detail_distance,visualOptions.low_detail_distance-5),()=>visualOptions.low_detail_distance=Math.Min(250,visualOptions.low_detail_distance+5));
  VisualRow(p,"Shadow distance",4,()=>visualOptions.shadow_distance+" m",()=>visualOptions.shadow_distance=Math.Max(0,visualOptions.shadow_distance-5),()=>visualOptions.shadow_distance=Math.Min(200,visualOptions.shadow_distance+5));
  VisualRow(p,"Mod streaming",5,()=>visualOptions.mod_streaming?"ON":"OFF",ToggleStreaming,ToggleStreaming);
  VisualRow(p,"Mod size limit",6,()=>visualOptions.mod_size_mb+" MB",()=>visualOptions.mod_size_mb=Math.Max(8,visualOptions.mod_size_mb-8),()=>visualOptions.mod_size_mb=Math.Min(128,visualOptions.mod_size_mb+8));
  VisualRow(p,"Mod total limit",7,()=>visualOptions.mod_total_mb+" MB",()=>visualOptions.mod_total_mb=Math.Max(64,visualOptions.mod_total_mb-64),()=>visualOptions.mod_total_mb=Math.Min(1024,visualOptions.mod_total_mb+64));
  VisualRow(p,"Nameplates",8,()=>visualOptions.nameplates?"ON":"OFF",ToggleNames,ToggleNames);
  Label(p,"Note","Detail changes joint update frequency; clothes remain visible. Limits apply to new downloads.",24,537,752,42,14,BrowserMuted,TextAnchor.MiddleLeft);
  playersBrowserPage=BrowserBox(parent,"Community players",0,0,BrowserW,BrowserH,Color.clear).gameObject;
  var pp=playersBrowserPage.transform;
  Label(pp,"Heading","Remote riders",24,18,360,50,29,BrowserInk,TextAnchor.MiddleLeft);
  BrowserButton(pp,"AUTO REJOIN",470,24,160,44,()=>{visualOptions.auto_reconnect=!visualOptions.auto_reconnect;SaveVisualOptions();qualityPlayerNextPaint=0;},BrowserAccent);
  qualityPlayerSummary=Label(pp,"Summary","",24,65,752,20,14,BrowserMuted,TextAnchor.MiddleLeft);
  BrowserButton(pp,"BACK",644,24,132,44,()=>ToggleQualityPlayers(false));
  for(int i=0;i<7;i++){
   float y=86+i*63;var bg=BrowserBox(pp,"Player "+i,24,y,752,57,BrowserCard);
   var name=Label(bg.transform,"Name","",12,0,230,57,19,BrowserInk,TextAnchor.MiddleLeft);
   var detail=Label(bg.transform,"Status","",250,0,490,57,15,BrowserMuted,TextAnchor.MiddleLeft);
   qualityPlayerRows.Add((bg,name,detail));
  }
  Label(pp,"Note","Cosmetic status is local registry resolution, not a guarantee of visual fidelity.",24,537,752,42,14,BrowserMuted,TextAnchor.MiddleLeft);
  ToggleVisualPage(false);
 }
 static void ToggleQualityPlayers(bool on){
  qualityPlayersPage=on;qualityPlayerNextPaint=0;
  if(settingsBrowserPage!=null)settingsBrowserPage.SetActive(!on);
  if(playersBrowserPage!=null)playersBrowserPage.SetActive(on);
 }
 static void ToggleVisualPage(bool on){
  visualPage=on;qualityPlayersPage=false;
  if(normalBrowserPage!=null)normalBrowserPage.SetActive(!on);
  if(settingsBrowserPage!=null)settingsBrowserPage.SetActive(on);
  if(playersBrowserPage!=null)playersBrowserPage.SetActive(false);
 }
 static void PaintVisualSettings(){
  if(qualityPlayersPage){
   if(Time.realtimeSinceStartup<qualityPlayerNextPaint)return;
   qualityPlayerNextPaint=Time.realtimeSinceStartup+2;
   Peer[] peers;lock(mpLock)peers=mpPeers;
   if(qualityPlayerSummary!=null)qualityPlayerSummary.text=peers.Length+" riders with valid poses   |   Auto rejoin: "+(visualOptions.auto_reconnect?"ON":"OFF");
   for(int i=0;i<qualityPlayerRows.Count;i++){
    var row=qualityPlayerRows[i];row.bg.gameObject.SetActive(i<peers.Length);
    if(i>=peers.Length)continue;
    var peer=peers[i];row.name.text=peer.name;row.detail.text=QualityPlayerStatus(peer);
   }
   return;
  }
  foreach(var v in visualLabels)if(v.label!=null)v.label.text=v.read();
 }
 static void ResetVisualPage(){normalBrowserPage=null;settingsBrowserPage=null;playersBrowserPage=null;qualityPlayerRows.Clear();qualityPlayerSummary=null;qualityPlayerNextPaint=0;visualLabels.Clear();visualPage=false;qualityPlayersPage=false;}
}
