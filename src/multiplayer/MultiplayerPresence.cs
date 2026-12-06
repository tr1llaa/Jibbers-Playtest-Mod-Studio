using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

public sealed partial class MenuPlugin {
 static double MpClock=>System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency;
 sealed class MpSample {
   public readonly double time;
   public readonly Vector3 pos;
   public readonly Quaternion rot;
   public readonly string? rig; public readonly Dictionary<uint,(Vector3 p,Quaternion q)> bones;
   public MpSample(Pose p,double t,MpSample? previous=null){time=t;pos=new(p.position[0],p.position[1],p.position[2]);rot=new(p.rotation[0],p.rotation[1],p.rotation[2],p.rotation[3]);rig=p.rig2??p.rig;bones=previous!=null&&previous.rig==rig?previous.bones:MpDecodeRig(rig);}
 }
 sealed class MpTrack {
   public readonly List<MpSample> frames=new();
   public Peer? last; public double interval=.12,jitter=.03,playout=double.NaN,lastRender;
   double sourceOffset=double.NaN,lastSource=double.NaN,lastArrival;
   public Text? label;
   public readonly MultiplayerProtocol.VisualChangeGate visualGate=new();
   public float nextAppearance,nextGarments,nextBuildAttempt;
   public string? displayedLook;
   public Peer? visualKeyPeer;
   public string visualKey="";
   public string VisualKey(Peer peer){
     if(!ReferenceEquals(visualKeyPeer,peer)){
       visualKeyPeer=peer;
       var pose=peer.pose!;
       visualKey=MpVisualKey(pose.rig2??pose.rig,pose.parts,pose.look);
     }
     return visualKey;
   }
   public void Push(Peer peer){
     if(ReferenceEquals(last,peer))return;
     var previousPeer=last;
     if(!MultiplayerProtocol.MultiplayerQuality.IsNewer(peer.pose!.seq,previousPeer?.pose?.seq))return;
     last=peer;
     double arrival=peer.received,sampleTime=arrival;
     // Clock offset is estimated from the minimum recent transit, not clock synchronization.
     if(peer.pose.tick is long tick&&tick>=0){
       double sender=tick*.001;
       if(double.IsNaN(sourceOffset)||double.IsNaN(lastSource)||sender<=lastSource||sender-lastSource>2||Math.Abs((arrival-lastArrival)-(sender-lastSource))>2){
         frames.Clear();playout=double.NaN;sourceOffset=arrival-sender;
       }else{
         double transit=arrival-sender;
         sourceOffset=Math.Min(transit,sourceOffset+Math.Max(0,arrival-lastArrival)*.02);
         jitter=.95*jitter+.05*Math.Abs((arrival-lastArrival)-(sender-lastSource));
       }
       sampleTime=Math.Min(arrival,sender+sourceOffset);
       if(frames.Count>0)sampleTime=Math.Max(frames[^1].time+.0001,sampleTime);
       lastSource=sender;lastArrival=arrival;
     }
     var sample=new MpSample(peer.pose,sampleTime,frames.Count==0?null:frames[^1]);
     if(frames.Count>0){
       var previous=frames[^1];if(sample.time<=previous.time)return;
       double elapsed=sample.time-previous.time;
       if(elapsed<1.2){if(!peer.pose.tick.HasValue)jitter=.90*jitter+.10*Math.Abs(elapsed-interval);interval=.90*interval+.10*elapsed;}
       if(elapsed>1.2||(sample.pos-previous.pos).magnitude>Math.Max(15,elapsed*90)){frames.Clear();playout=double.NaN;}

     }
     frames.Add(sample);while(frames.Count>24)frames.RemoveAt(0);
   }
   public readonly Dictionary<int,UnityEngine.Rendering.ShadowCastingMode> portShadowModes=new(); public float nextDetailRig; public void Render(GameObject go,double clock,float rigPeriod=0){
     if(frames.Count==0)return;
     double delay=last?.pose?.tick!=null?Math.Clamp(interval*2+jitter*2.5,.075,.30):Math.Clamp(interval*2.5+jitter*3,.18,.65);double wanted=clock-delay;
     double dt=Math.Clamp(clock-lastRender,0,.1);lastRender=clock;
     if(double.IsNaN(playout))playout=wanted;
     else{double rate=Math.Clamp(1+(wanted-playout)*2,.80,1.20);playout+=dt*rate;}
     double target=playout;
     while(frames.Count>2&&frames[1].time<=target)frames.RemoveAt(0);
     var a=frames[0];var b=frames.Count>1?frames[1]:a;
     float t=a==b?0:Math.Clamp((float)((target-a.time)/(b.time-a.time)),0,1);
     var pos=Vector3.Lerp(a.pos,b.pos,t);
     if(a!=b&&target>b.time){
       var span=b.time-a.time;
       if(span>.01&&span<.5){var velocity=(b.pos-a.pos)/(float)span;
         if(velocity.magnitude<90)pos=b.pos+velocity*(float)Math.Min(target-b.time,.08);
       }
     }
     go.transform.position=pos;
     go.transform.rotation=Quaternion.Slerp(a.rot,b.rot,t);
     if(rigPeriod<=0||Time.realtimeSinceStartup>=nextDetailRig){nextDetailRig=Time.realtimeSinceStartup+rigPeriod;MpInterpolateRig(go,a.bones,b.bones,t);}
   }
 }
 static readonly Dictionary<string,MpTrack> mpTracks=new();
 static void MpClearTrack(string id){
   if(mpTracks.Remove(id,out var track)&&track.label!=null)Object.Destroy(track.label.gameObject);
 }
 static void MpClearTracks(){foreach(var id in mpTracks.Keys.ToArray())MpClearTrack(id);}
 static bool mpShowNames=true;
 static Camera? mpGameplayCamera;
 static bool mpCameraLogged;
 static float mpCameraScan;
 static Camera? MpCamera(){
   if(mpGameplayCamera!=null&&mpGameplayCamera.isActiveAndEnabled)return mpGameplayCamera;
   if(Time.realtimeSinceStartup<mpCameraScan)return null;
   mpCameraScan=Time.realtimeSinceStartup+.5f;
   foreach(var follow in Resources.FindObjectsOfTypeAll<FollowCam>()){
     if(follow==null||!follow.isActiveAndEnabled||!follow.gameObject.scene.IsValid())continue;
     var c=follow.vbj;if(c!=null&&c.isActiveAndEnabled){mpGameplayCamera=c;break;}
   }
   if(mpGameplayCamera==null||!mpGameplayCamera.isActiveAndEnabled)foreach(var spawner in Resources.FindObjectsOfTypeAll<RagdollSpawner>()){
     if(spawner==null||!spawner.isActiveAndEnabled||!spawner.gameObject.scene.IsValid())continue;
     var c=spawner.uko;if(c!=null&&c.isActiveAndEnabled){mpGameplayCamera=c;break;}
   }
   if(mpGameplayCamera==null||!mpGameplayCamera.isActiveAndEnabled)mpGameplayCamera=Camera.main;
   if(mpGameplayCamera!=null&&!mpCameraLogged){mpCameraLogged=true;L.LogInfo("MP_NAME_CAMERA "+mpGameplayCamera.name);}
   return mpGameplayCamera;
 }
 static void MpNameplate(MpTrack track,GameObject go,string name){
   if(canvas==null||font==null)return;
   if(track.label==null){
     track.label=Label(canvas.transform,"MP Nameplate","",0,0,250,34,19,white,TextAnchor.MiddleCenter);

     var outline=track.label.gameObject.AddComponent<Outline>();outline.effectColor=new Color(0,0,0,.9f);outline.effectDistance=new Vector2(1.5f,-1.5f);
     if(panel!=null)track.label.transform.SetSiblingIndex(panel.transform.GetSiblingIndex());
   }
   var camera=MpCamera();var label=track.label;
   if(!mpShowNames||camera==null){label.gameObject.SetActive(false);return;}
   var point=camera.WorldToScreenPoint(go.transform.position+Vector3.up*1.05f);
   float distance=Vector3.Distance(camera.transform.position,go.transform.position);
   bool visible=point.z>0&&distance<300&&point.x>10&&point.x<Screen.width-10&&point.y>10&&point.y<Screen.height-10;
   label.gameObject.SetActive(visible);
   if(!visible)return;
   if(label.text!=name){label.text=name;L.LogInfo("MP_NAME_VISIBLE "+name);}
   Position(label.rectTransform,point.x/uiScale-125,(Screen.height-point.y)/uiScale-17,250,34);
 }
 static string mpNameDraft="";
 static bool mpEditingName;
 static string MpNamePath=>Path.Combine(MpConfig,"name.txt");
 static string MpPlayerName(){
   try{var name=File.ReadAllText(MpNamePath).Trim();if(MpValidName(name))return name;}catch(IOException){}
   return "Rider";
 }
 static bool MpValidName(string s)=>s.Length is >=1 and <=24&&s.All(c=>c is >= 'A' and <= 'Z'||c is >= 'a' and <= 'z'||c is >= '0' and <= '9'||c==' '||c=='_'||c=='-');
 static void MpEditName(){
   mpNameDraft=MpPlayerName();mpEditingName=true;
   for(int k=0x30;k<=0x5A;k++)Press(k);
   foreach(int k in new[]{0x08,0x1B,0x0D,0x20,0xBD,0x2E})Press(k);
   message="Type your name. Delete clears, Enter saves, Esc cancels.";Refresh();
 }
 static bool MpNameTick(){
   if(!mpEditingName)return false;
   if(Press(0x1B)){mpEditingName=false;message="Name edit cancelled.";Refresh();return true;}
   if(Press(0x0D)){
     var name=mpNameDraft.Trim();
     if(!MpValidName(name)){message="Use 1–24 letters, digits, spaces, underscores or hyphens.";Refresh();return true;}
     Directory.CreateDirectory(MpConfig);
     var tmp=MpNamePath+".tmp";File.WriteAllText(tmp,name);File.Move(tmp,MpNamePath,true);
     mpEditingName=false;message=mpTask!=null&&!mpTask.IsCompleted?"Name saved. Leave and rejoin to apply it.":"Player name saved.";
     L.LogInfo("MP_NAME_SAVED");Refresh();return true;
   }
   bool changed=false;bool shift=(GetAsyncKeyState(0x10)&0x8000)!=0;
   if(Press(0x2E)){mpNameDraft="";changed=true;}
   if(Press(0x08)&&mpNameDraft.Length>0){mpNameDraft=mpNameDraft[..^1];changed=true;}
   void Append(char c){if(mpNameDraft.Length<24){mpNameDraft+=c;changed=true;}}
   for(int k=65;k<=90;k++)if(Press(k))Append((char)(shift?k:k+32));
   for(int k=48;k<=57;k++)if(Press(k)&&!shift)Append((char)k);
   if(Press(0x20))Append(' ');if(Press(0xBD))Append(shift?'_':'-');
   if(changed)Refresh();
   return true;
 }
 // Main-thread UI adapter: immutable text for the integrator's Players page.
 static string QualityPlayerStatus(Peer peer){
   var outfit=ParseOutfit(peer.pose?.native_outfit);
   if(outfit==null)return "Outfit manifest unavailable";
   if(outfit.mods.Length==0)return "No declared mod dependencies";
   var missing=outfit.mods.Where(id=>!RegistryHasMod(id)).ToArray();
   if(missing.Length==0)return "Declared mods present ("+outfit.mods.Length+")";
   int id=missing[0];return missing.Length+"/"+outfit.mods.Length+" missing; #"+id+" "+PortModStatus(id);
 }
 static Vector3 mpTeleportTarget;
 static float mpTeleportVerify; static RagdollSpawner? mpTeleportSpawner; static float mpTeleportRespawnAt;
 static void MpVerifyTeleport(){
   // Not ported yet.
 }
 static void MpTeleport(string id){
   message="Teleport is not ported yet.";
 }
}
