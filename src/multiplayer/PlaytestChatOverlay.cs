using BepInEx;
using BepInEx.Unity.IL2CPP;
using UnityEngine;
using Object=UnityEngine.Object;

[BepInPlugin("local.jibbers.playtest.textchat","Jibbers Community Text Chat","0.1.0")]
[BepInDependency("local.jibbers.playtest.demoport")]
public sealed class PlaytestChatPlugin : BasePlugin {
 internal static bool OverlayAvailable {get;set;}
 PlaytestChatOverlay? overlay;
 PlaytestChatProbe? probe;
 public override void Load(){
  bool enabled=Config.Bind("Chat","Enabled",false,"Enable community-only fallback chat (F10). Requires chat-enabled relay.").Value;
  bool observe=Config.Bind("Chat","ProbeNative",false,"Coordinated test only: log native chat method names, never content. Does not intercept.").Value;
  if(enabled)try{overlay=AddComponent<PlaytestChatOverlay>();OverlayAvailable=overlay!=null;Log.LogInfo("PLAYTEST_CHAT_FALLBACK_READY F10");}
  catch(Exception ex){Log.LogWarning("PLAYTEST_CHAT_OVERLAY_UNAVAILABLE "+ex.GetType().Name);}
  if(observe)try{probe=new PlaytestChatProbe(Log);probe.Start();}
  catch(Exception ex){probe?.Stop();Log.LogWarning("PLAYTEST_CHAT_PROBE_FAILED "+ex.GetType().Name);}
 }
 public override bool Unload(){
  OverlayAvailable=false;
  if(overlay!=null)Object.Destroy(overlay);
  probe?.Stop();MenuPlugin.ChatReset();return true;
 }
}

public sealed partial class MenuPlugin {
 internal static bool ChatTogglePressed()=>BrowserFocus()&&Press(0x79);
 internal static bool ChatCanFocus()=>BrowserFocus()&&!browserOpen;
}

public sealed class PlaytestChatOverlay : MonoBehaviour {
 public PlaytestChatOverlay(IntPtr ptr):base(ptr){}
 const string Field="JibbersCommunityChatInput";
 bool visible,focus;
 string draft="";
 Vector2 scroll;
 long historyVersion=-1;
 void Close(){
  visible=false;focus=false;draft="";
  // Release only our own IMGUI focus, never force global cursor or game input settings.
  if(GUI.GetNameOfFocusedControl()==Field)GUIUtility.keyboardControl=0;
 }
 public void Update(){
  try{
   MenuPlugin.ChatTick();
   bool toggle=MenuPlugin.ChatTogglePressed();
   if(!MenuPlugin.ChatConnected||!MenuPlugin.ChatCanFocus()){
    visible=false;focus=false;draft="";return;
   }
   if(toggle){visible=!visible;focus=visible;if(!visible)draft="";}
  }catch(Exception ex){visible=false;MenuPlugin.ChatReset();MenuPlugin.L.LogWarning("PLAYTEST_CHAT_TICK_FAILED "+ex.GetType().Name);PlaytestChatPlugin.OverlayAvailable=false;enabled=false;}
 }
 public void OnGUI(){
  try{
   if(!visible||!MenuPlugin.ChatConnected){if(GUI.GetNameOfFocusedControl()==Field)GUIUtility.keyboardControl=0;return;}
   float width=Math.Min(650,Screen.width-24),height=Math.Min(340,Screen.height-24);
   if(width<240||height<160)return;
   float x=12,y=Screen.height-height-12;
   GUI.Box(new Rect(x,y,width,height),"Community chat   •   F10 / Esc to close");
   var plain=new GUIStyle(GUI.skin.label){richText=false,wordWrap=true};
   GUI.Label(new Rect(x+12,y+24,width-24,24),MenuPlugin.ChatStatus,plain);
   var lines=MenuPlugin.ChatHistory();
   float viewH=height-106,contentW=width-48;
   var sizes=lines.Select(l=>Math.Max(22,plain.CalcHeight(new GUIContent(l),contentW))).ToArray();
   float total=sizes.Sum();
   long version=MenuPlugin.ChatHistoryVersion;
   if(version!=historyVersion){scroll.y=Math.Max(0,total-viewH);historyVersion=version;}
   scroll=GUI.BeginScrollView(new Rect(x+12,y+50,width-24,viewH),scroll,new Rect(0,0,contentW,Math.Max(viewH,total)));
   try{float row=0;for(int i=0;i<lines.Length;i++){GUI.Label(new Rect(0,row,contentW,sizes[i]),lines[i],plain);row+=sizes[i];}}
   finally{GUI.EndScrollView();}
   var evt=Event.current;
   if(evt.type==EventType.KeyDown&&evt.keyCode==KeyCode.Escape){evt.Use();Close();return;}
   bool enter=evt.type==EventType.KeyDown&&(evt.keyCode==KeyCode.Return||evt.keyCode==KeyCode.KeypadEnter)&&GUI.GetNameOfFocusedControl()==Field;
   if(enter)evt.Use();
   GUI.SetNextControlName(Field);
   draft=GUI.TextField(new Rect(x+12,y+height-46,width-108,32),draft,240);
   if(focus){GUI.FocusControl(Field);focus=false;}
   bool click=GUI.Button(new Rect(x+width-88,y+height-46,76,32),"Send");
   if(enter||click){if(MenuPlugin.ChatQueue(draft))draft="";focus=true;}
  }catch(Exception ex){visible=false;MenuPlugin.ChatReset();MenuPlugin.L.LogWarning("PLAYTEST_CHAT_GUI_FAILED "+ex.GetType().Name);PlaytestChatPlugin.OverlayAvailable=false;enabled=false;}
 }
 public void OnDestroy(){PlaytestChatPlugin.OverlayAvailable=false;MenuPlugin.ChatReset();}
}
