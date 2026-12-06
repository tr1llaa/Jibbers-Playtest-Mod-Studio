using BepInEx;
using BepInEx.Unity.IL2CPP;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// Startup is config-only. No AddComponent<T> for managed IL2CPP types, no Harmony
// detour, no Unity/native calls. G invokes Frame/Reset from the verified game hook.
[BepInPlugin("local.jibbers.playtest.textchat","Jibbers Community Text Chat","0.1.1")]
[BepInDependency("local.jibbers.playtest.demoport")]
public sealed class PlaytestChatPlugin : BasePlugin {
 static bool enabled,observe,frameReady,scanned,failed;
 static int frame=-1;
 static readonly PlaytestChatOwnership ownership=new();
 static readonly PlaytestChatView view=new();
 static BepInEx.Logging.ManualLogSource? log;
 public static bool OverlayAvailable=>enabled&&frameReady&&!failed&&ownership.Configured;
 public static bool IsOpen=>ownership.IsOpen;
 public static string InputStatus=>!enabled?"Disabled":failed?"Chat UI unavailable":!frameReady?"Waiting for loaded game":!ownership.Configured?"Waiting for verified input and overlay ownership":"F10 opens community chat";
 public override void Load(){
  log=Log;
  enabled=Config.Bind("Chat","Enabled",false,"Enable community chat transport; F10 requires coordinator input and overlay leases.").Value;
  observe=Config.Bind("Chat","ProbeNative",false,"Loaded-scene metadata diagnostics only; no speculative native detours.").Value;
  Log.LogInfo("PLAYTEST_CHAT_CONFIG_READY; deferred managed frame hook required");
 }
 // G supplies real, main-thread, mutually exclusive ownership and input suppression.
 // Never supply no-op leases. Both must be acquired before any text is accepted.
 public static void ConfigureOwnership(Func<IDisposable?>? acquireExclusiveChat,Func<IDisposable?>? acquireGameplayInput){
  CloseForExternalOverlay();
  ownership.Configure(acquireExclusiveChat,acquireGameplayInput);
 }
 public static void CloseForExternalOverlay(){
  try{view.Hide();}catch(Exception ex){log?.LogWarning("CHAT_VIEW_HIDE "+ex.GetType().Name);}
  try{ownership.Close();}catch(Exception ex){failed=true;log?.LogWarning("CHAT_LEASE_RELEASE "+ex.GetType().Name);}
 }
 public static void Reset(){
  CloseForExternalOverlay();
  try{view.Destroy();}catch(Exception ex){log?.LogWarning("CHAT_VIEW_DESTROY "+ex.GetType().Name);}
  MenuPlugin.ChatReset();MenuPlugin.ChatResetHotkey();frameReady=false;frame=-1;scanned=false;
 }
 // Invoke once per frame from PortTick, before F7 dispatch, after scene determination.
 // Call Reset on scene exit, map unload and plugin teardown. G/C close chat synchronously
 // before opening F7/F8; input provider drains held keys before restoring gameplay maps.
 public static void Frame(bool main){
  if(!enabled&&!observe)return;
  try{
   if(!main){if(frameReady)Reset();return;}
   if(frame==Time.frameCount)return;
   frame=Time.frameCount;frameReady=true;
   if(observe&&!scanned){scanned=true;try{PlaytestChatProbe.Scan(log);}catch(Exception ex){log?.LogWarning("CHAT_PROBE_METADATA_FAILED "+ex.GetType().Name);}}
   if(!enabled||failed)return;
   MenuPlugin.ChatTick();
   bool toggle=MenuPlugin.ChatTogglePressed();
   if(!MenuPlugin.ChatConnected||!MenuPlugin.ChatCanFocus()||MenuPlugin.ChatExternalOverlayKey()){
    if(IsOpen)CloseForExternalOverlay();return;
   }
   if(toggle){
    if(IsOpen){CloseForExternalOverlay();return;}
    if(!ownership.TryOpen()){log?.LogInfo("CHAT_OPEN_BLOCKED no verified exclusive input lease");return;}
    view.Show();return; // No input on the opening frame.
   }
   if(!IsOpen)return;
   if(!view.Tick())CloseForExternalOverlay();
  }catch(Exception ex){
   failed=true;CloseForExternalOverlay();try{view.Destroy();}catch{}
   MenuPlugin.ChatReset();log?.LogWarning("CHAT_FRAME_DISABLED "+ex.GetType().Name);
  }
 }
 public override bool Unload(){
  enabled=observe=false;
  // No Unity calls at startup; unload is invoked by integrator on the game thread.
  if(frameReady)Reset();
  try{ownership.Configure(null,null);}catch(Exception ex){log?.LogWarning("CHAT_UNLOAD_LEASE "+ex.GetType().Name);}
  log=null;return true;
 }
}
public sealed partial class MenuPlugin {
 static bool chatHotkeyPrimed,chatHotkeyDown;
 internal static void ChatResetHotkey(){chatHotkeyPrimed=false;chatHotkeyDown=false;}
 internal static bool ChatTogglePressed(){
  bool down=(GetAsyncKeyState(0x79)&0x8000)!=0;
  if(!BrowserFocus()){ChatResetHotkey();return false;}
  bool pressed=chatHotkeyPrimed&&down&&!chatHotkeyDown;
  chatHotkeyPrimed=true;chatHotkeyDown=down;return pressed;
 }
 internal static bool ChatCanFocus()=>BrowserFocus()&&!browserOpen;
 // Read-only, never consumes F7/F8 edges from the owners.
 internal static bool ChatExternalOverlayKey()=>(GetAsyncKeyState(0x76)&0x8000)!=0||(GetAsyncKeyState(0x77)&0x8000)!=0;
}

// Managed view using built-in Unity Canvas/Image/Text (same pattern as verified F7).
// No injected MonoBehaviour, custom native type, IMGUI or EventSystem modification.
// Keyboard-only provisional fallback; uses legacy input only with verified input lease.
internal sealed class PlaytestChatView {
 GameObject? root,panel;
 Canvas? canvas;
 Text? header,history,entry;
 string draft="";
 int firstLine=-1;
 float lastPaint;
 static Color Ink=>new(.92f,.96f,1,1);
 static Color Muted=>new(.63f,.75f,.83f,1);
 static void Place(RectTransform r,float x,float y,float w,float h){
  r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);
  r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);
 }
 static Image Box(Transform parent,string name,float x,float y,float w,float h,Color color){
  var g=new GameObject(name);g.transform.SetParent(parent,false);
  var im=g.AddComponent<Image>();im.color=color;im.raycastTarget=false;Place(im.rectTransform,x,y,w,h);return im;
 }
 static Text Label(Transform parent,Font font,string name,float x,float y,float w,float h,int size,Color color){
  var g=new GameObject(name);g.transform.SetParent(parent,false);var t=g.AddComponent<Text>();
  t.font=font;t.fontSize=size;t.color=color;t.supportRichText=false;t.raycastTarget=false;
  t.alignment=TextAnchor.UpperLeft;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;
  Place(t.rectTransform,x,y,w,h);return t;
 }
 internal void Show(){
  if(root==null){
   var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
   root=new GameObject("Community text chat");root.SetActive(false);
   canvas=root.AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=28000;
   panel=Box(root.transform,"Chat panel",0,0,620,330,new Color(.035f,.06f,.10f,.96f)).gameObject;
   Box(panel.transform,"Accent",0,0,620,3,new Color(.20f,.80f,.83f,1));
   header=Label(panel.transform,font,"Status",14,12,592,45,16,Muted);
   history=Label(panel.transform,font,"History",14,64,592,194,17,Ink);
   Box(panel.transform,"Entry background",10,264,600,56,new Color(.09f,.15f,.21f,1));
   entry=Label(panel.transform,font,"Draft",20,272,580,45,17,Ink);
  }
  draft="";firstLine=-1;lastPaint=0;root.SetActive(true);Paint();
 }
 internal void Hide(){draft="";firstLine=-1;if(root!=null)root.SetActive(false);}
 internal void Destroy(){Hide();if(root!=null)Object.Destroy(root);root=panel=null;canvas=null;header=history=entry=null;}
 internal bool Tick(){
  if(root==null)return false;
  // Input.inputString is tested in the coordinated Unity runtime; if legacy
  // input is disabled, caller catches and releases leases, never types unsafely.
  if(Input.GetKeyDown(KeyCode.Escape))return false;
  string input=Input.inputString??"";
  bool send=false;
  foreach(char c in input){
   if(c=='\b'){if(draft.Length>0){int n=draft.Length-1;if(n>0&&char.IsLowSurrogate(draft[n])&&char.IsHighSurrogate(draft[n-1]))n--;draft=draft[..n];}}
   else if(c=='\r'||c=='\n')send=true;
   else if(!char.IsControl(c)&&draft.Length<240)draft+=c;
  }
  if(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter))send=true;
  if(send&&MenuPlugin.ChatQueue(draft))draft="";
  var lines=MenuPlugin.ChatHistory();
  if(Input.GetKeyDown(KeyCode.PageUp))firstLine=Math.Max(0,(firstLine<0?Math.Max(0,lines.Length-6):firstLine)-6);
  if(Input.GetKeyDown(KeyCode.PageDown)){firstLine+=6;if(firstLine>=Math.Max(0,lines.Length-6))firstLine=-1;}
  if(input.Length>0||send||Time.realtimeSinceStartup>=lastPaint){Paint();lastPaint=Time.realtimeSinceStartup+.15f;}
  return true;
 }
 void Paint(){
  if(root==null||canvas==null||panel==null)return;
  float scale=Math.Max(.1f,Math.Min(1f,Math.Min(Screen.width/644f,Screen.height/354f)));
  canvas.scaleFactor=scale;Place(panel.GetComponent<RectTransform>(),12,Math.Max(12,Screen.height/scale-342),620,330);
  header!.text="COMMUNITY CHAT   /   F10 or Esc to close\n"+MenuPlugin.ChatStatus;
  var lines=MenuPlugin.ChatHistory();
  int start=firstLine<0?Math.Max(0,lines.Length-6):Math.Clamp(firstLine,0,Math.Max(0,lines.Length-6));
  history!.text=string.Join("\n",lines.Skip(start).Take(6));
  entry!.text=(draft.Length==0?"Type message  |  Enter to send  |  PgUp/PgDn history":draft)+"_";
 }
}
