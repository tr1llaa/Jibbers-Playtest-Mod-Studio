using UnityEngine;
using UnityEngine.UI;
using System.Runtime.InteropServices;

// Optional providers register on the Unity main thread. No dependency on other plugins.
public static class PlaytestHubBridge {
 public sealed record Row(string Title,string Detail,Action? Activate=null){public Action? Decrease{get;init;}}
 static readonly Dictionary<string,Func<IReadOnlyList<Row>>> providers=new(StringComparer.Ordinal);
 public static bool Register(string page,Func<IReadOnlyList<Row>> provider){
  if(page is not ("Chat" or "Graphics" or "Performance" or "Players" or "Diagnostics")||provider==null)return false;
  providers[page]=provider;return true;
 }
 public static void Unregister(string page,Func<IReadOnlyList<Row>> provider){
  if(providers.TryGetValue(page,out var current)&&current==provider)providers.Remove(page);
 }
 // CLR-only adapter for separate assemblies: callers can invoke via reflection, with no hard dependency.
 public static IDisposable? RegisterExternal(string page,Func<(string Title,string Detail,Action? Activate)[]> provider){
  if(provider==null)return null;
  Func<IReadOnlyList<Row>> adapter=()=>provider().Select(r=>new Row(r.Title,r.Detail,r.Activate)).ToArray();
  return Register(page,adapter)?new Registration(page,adapter):null;
 }
 sealed class Registration:IDisposable {
  readonly string page;readonly Func<IReadOnlyList<Row>> provider;
  public Registration(string page,Func<IReadOnlyList<Row>> provider){this.page=page;this.provider=provider;}
  public void Dispose()=>Unregister(page,provider);
 }
 public static bool IsOpen=>MenuPlugin.HubIsOpen;
 public static void CloseForExternalOverlay()=>MenuPlugin.HubCloseForOverlay();

 internal static IReadOnlyList<Row>? Read(string page)=>providers.TryGetValue(page,out var provider)?provider():null;
}
public sealed partial class MenuPlugin {
 internal static bool HubIsOpen=>browserOpen;
 internal static void HubCloseForOverlay(){if(browserOpen)CloseBrowser();}
 static readonly string[] HubPages={"Sessions","Players","Chat","Graphics","Performance","Settings","Diagnostics"};
 static string hubPage="Sessions";
 static int hubOffset,hubCount,hubFocus=-1;
 static bool hubForeground,hubWheel=true;
 static readonly Dictionary<int,bool> hubKeys=new();
 static readonly List<Image> hubTabs=new();
 static PlaytestHubBridge.Row[] hubRows=Array.Empty<PlaytestHubBridge.Row>();
 static Text? hubListTitle,hubPageNumber,hubHelp;
 static Image? hubPrev,hubNext,hubRefresh,hubJoin,hubLeave,hubScrollTrack,hubScrollThumb; static readonly List<Image> hubMinus=new(),hubPlus=new(),hubActionIcons=new(); static bool hubScrollDrag; const float HubListY=164,HubRowStep=51,HubRowH=46,HubTrackH=454;
 static Image? hubHighlighted;
 static Color hubHighlightBase;
 static readonly int[] HubKeys={0x76,0x1B,0x09,0x26,0x28,0x0D,0x21,0x22,0x25,0x27};
 [StructLayout(LayoutKind.Sequential)] struct HubPad {public uint packet;public ushort buttons;public byte lt,rt;public short lx,ly,rx,ry;}
 [DllImport("xinput1_4.dll",EntryPoint="XInputGetState")]static extern uint HubXInput(uint user,out HubPad pad);
 static ushort hubPadPrevious;
 static bool hubPadAvailable=true;
 static ushort HubPadState(){
  if(!hubPadAvailable)return 0;
  try{for(uint i=0;i<4;i++)if(HubXInput(i,out var pad)==0)return pad.buttons;}
  catch(DllNotFoundException){hubPadAvailable=false;}catch(EntryPointNotFoundException){hubPadAvailable=false;}
  return 0;
 }
 static bool HubKey(int k){bool now=(GetAsyncKeyState(k)&0x8000)!=0;hubKeys.TryGetValue(k,out bool old);hubKeys[k]=now;return now&&!old;}
 static void HubPrime(){foreach(int k in HubKeys)hubKeys[k]=(GetAsyncKeyState(k)&0x8000)!=0;hubPadPrevious=HubPadState();browserMouseDown=(GetAsyncKeyState(1)&0x8000)!=0;}
 static string HubText(string? value,int max=100)=>new string((value??"").Where(c=>!char.IsControl(c)).Take(max).ToArray());
 static void HubPlain(Text t){t.supportRichText=false;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;}
 static void HubUnhighlight(){if(hubHighlighted!=null)hubHighlighted.color=hubHighlightBase;hubHighlighted=null;}
 static void HubSelect(string page){
  HubUnhighlight();hubFocus=-1;hubOffset=0;hubPage=page;
  hubScrollDrag=false;
  ToggleVisualPage(false);HubPaint();
 }
 static void HubChangePage(int delta){
  if(visualPage)return;
  hubOffset=PlaytestHubLayout.MovePage(hubOffset,hubCount,delta);
  HubUnhighlight();hubFocus=-1;HubPaint();
 }
 static IReadOnlyList<PlaytestHubBridge.Row> HubData(string status,Peer[] peers){
  bool busy=mpTask!=null&&!mpTask.IsCompleted;
  if(hubPage=="Settings")return HubSettings(); if(hubPage=="Sessions")return mpRooms.Select(r=>new PlaytestHubBridge.Row(r.map_name,r.players+"/"+r.capacity+(r.players>=r.capacity?"  FULL":r.map==portMapHash?(busy?"  CONNECTED / BUSY":"  JOIN"):"  LOAD MAP FIRST"),!busy&&r.players<r.capacity&&r.map==portMapHash?()=>BrowserJoin(r):null)).ToArray();
  try{var rows=PlaytestHubBridge.Read(hubPage);if(rows!=null)return rows.Where(r=>r!=null).Take(100).ToArray();var integrated=IntegrationRows(hubPage,peers);if(integrated!=null)return integrated;}
  catch(Exception e){L.LogWarning("PT_HUB_PROVIDER "+hubPage+" "+e.GetType().Name);return new[]{new PlaytestHubBridge.Row("Provider unavailable","Try again later.")};}
  return hubPage switch{
   "Players"=>peers.Select(x=>new PlaytestHubBridge.Row(x.name,"In session")).ToArray(),
   "Chat"=>new[]{new PlaytestHubBridge.Row("Community chat","Awaiting chat integration"),new PlaytestHubBridge.Row("Native chat","Remains independent of this hub")},
   "Graphics"=>new[]{new PlaytestHubBridge.Row("Sky Studio","Close hub; press F8"),new PlaytestHubBridge.Row("Graphics bridge","Awaiting integration")},
   "Performance"=>new[]{new PlaytestHubBridge.Row("Other-player detail","Use Settings"),new PlaytestHubBridge.Row("Potato Mode / filters","Close hub; press F8")},
   "Diagnostics"=>new[]{new PlaytestHubBridge.Row("Connection",status),new PlaytestHubBridge.Row("Map",portMapName??"Loading"),new PlaytestHubBridge.Row("Remote players",peers.Length.ToString()),new PlaytestHubBridge.Row("Resolution",Screen.width+" x "+Screen.height),new PlaytestHubBridge.Row("Client baseline","0.2.3")},
   _=>Array.Empty<PlaytestHubBridge.Row>()
  };
 }
 static void HubPaint(){
  string status;Peer[] peers;lock(mpLock){status=mpStatus;peers=mpPeers;}
  browserTitle!.text=hubPage;
  browserCurrent!.text="CURRENT MOUNTAIN  /  "+HubText(portMapName??"Loading mountain",55);
  browserStatus!.text=HubText(status,65)+"  /  "+peers.Length+" remote";
  browserMessage!.text=HubText(browserHint,120);
  bool sessions=hubPage=="Sessions";
  hubRefresh!.gameObject.SetActive(sessions);hubJoin!.gameObject.SetActive(sessions&&(mpTask==null||mpTask.IsCompleted));hubLeave!.gameObject.SetActive(sessions&&mpTask!=null&&!mpTask.IsCompleted);
  for(int i=0;i<hubTabs.Count;i++)if(hubTabs[i]!=hubHighlighted)hubTabs[i].color=HubPages[i]==hubPage?BrowserAccent:HubNav;
  var previousRows=hubRows;var previousOffset=hubOffset;hubRows=HubData(status,peers).ToArray();hubCount=hubRows.Length;int size=browserRows.Count;
  hubOffset=PlaytestHubLayout.ClampOffset(hubOffset,hubCount);
  if(hubHighlighted!=null){
   int slot=browserRows.FindIndex(r=>r.bg==hubHighlighted);
   if(slot<0)slot=hubMinus.IndexOf(hubHighlighted);
   if(slot<0)slot=hubPlus.IndexOf(hubHighlighted);
   if(slot>=0){int oldIndex=previousOffset+slot,newIndex=hubOffset+slot;if(oldIndex>=previousRows.Length||newIndex>=hubRows.Length||previousRows[oldIndex].Title!=hubRows[newIndex].Title||!HubUsable(hubHighlighted))HubUnhighlight();}
  }
  hubListTitle!.text=hubPage switch{"Sessions"=>"AVAILABLE SESSIONS","Players"=>"COMMUNITY RIDERS","Chat"=>"TEXT CHAT","Graphics"=>"WORLD & SKYBOXES","Performance"=>"RENDERING & BENCHMARK","Settings"=>"OTHER PLAYER SETTINGS",_=>"SYSTEM DIAGNOSTICS"};
  hubPageNumber!.text=hubCount==0?"No results":(hubOffset+1)+" - "+Math.Min(hubOffset+size,hubCount)+" / "+hubCount;
  hubPrev!.gameObject.SetActive(hubOffset>0);hubNext!.gameObject.SetActive(hubOffset+size<hubCount);
  bool scroll=hubCount>size;hubScrollTrack!.gameObject.SetActive(scroll);hubScrollThumb!.gameObject.SetActive(scroll);
  if(scroll)Position(hubScrollThumb.rectTransform,1186,HubListY+PlaytestHubLayout.ThumbTop(hubOffset,hubCount,HubTrackH),12,PlaytestHubLayout.ThumbHeight(hubCount,HubTrackH));
  for(int i=0;i<size;i++){
   var r=browserRows[i];int n=hubOffset+i;bool visible=n<hubCount;bool numeric=visible&&hubRows[n].Decrease!=null;
   r.bg.gameObject.SetActive(visible);hubMinus[i].gameObject.SetActive(numeric);hubPlus[i].gameObject.SetActive(numeric);hubActionIcons[i].gameObject.SetActive(visible&&!numeric&&hubRows[n].Activate!=null&&hubActionIcons[i].sprite!=null);
   if(!visible)continue;
   var row=hubRows[n];r.title.text=HubText(row.Title,70);r.detail.text=HubText(row.Detail,100);
   Position(r.detail.rectTransform,465,0,numeric?368:row.Activate!=null?425:450,HubRowH);
   r.detail.color=row.Detail=="ON"?new Color(.43f,.87f,.63f,1):row.Detail=="OFF"?BrowserMuted:row.Activate!=null?HubSoft:BrowserMuted;
   if(r.bg!=hubHighlighted)r.bg.color=BrowserCard;
  }
  hubHelp!.text=hubPage=="Settings"?"Scroll for all options. +/- adjusts values; click ON/OFF to toggle. Saved locally.":hubCount==0?"No active rooms. Refresh or join the current mountain.":"Scroll / drag scrollbar   |   Tab / D-pad: focus   |   Enter / A: select   |   Esc / B: close";
 }
 static void HubRowAction(int slot,bool down){
  int i=hubOffset+slot;if(i<0||i>=hubRows.Length)return;
  var a=down?hubRows[i].Decrease:hubRows[i].Activate;
  a?.Invoke();if(browserOpen)HubPaint();
 }
 static void HubScroll(int delta){
  int offset=PlaytestHubLayout.ClampOffset(hubOffset+delta,hubCount);
  if(offset==hubOffset)return;HubUnhighlight();hubFocus=-1;hubOffset=offset;HubPaint();
 }
 static bool HubScrollMouse(bool down,bool click){
  if(!down){hubScrollDrag=false;return false;}
  if(hubCount<=browserRows.Count||!BrowserMouse(out var m))return false;
  if(click&&m.x>=1180&&m.x<=1207&&m.y>=HubListY&&m.y<=HubListY+HubTrackH)hubScrollDrag=true;
  if(!hubScrollDrag)return false;
  float h=PlaytestHubLayout.ThumbHeight(hubCount,HubTrackH);
  int next=PlaytestHubLayout.DragOffset((m.y-HubListY-h*.5f)/Math.Max(1,HubTrackH-h),hubCount);
  HubScroll(next-hubOffset);return true;
 }
 static bool HubUsable(Image image){
  if(image==null||!image.gameObject.activeInHierarchy)return false;
  for(int i=0;i<browserRows.Count;i++){int n=hubOffset+i;if(browserRows[i].bg==image)return n<hubRows.Length&&hubRows[n].Activate!=null&&hubRows[n].Decrease==null;if(hubMinus[i]==image)return n<hubRows.Length&&hubRows[n].Decrease!=null;if(hubPlus[i]==image)return n<hubRows.Length&&hubRows[n].Decrease!=null&&hubRows[n].Activate!=null;}
  return true;
 }
 static void HubMoveFocus(int step){
  var buttons=browserButtons.Where(x=>HubUsable(x.bg)).ToArray();if(buttons.Length==0)return;
  int current=Array.FindIndex(buttons,x=>x.bg==hubHighlighted);
  HubUnhighlight();hubFocus=PlaytestHubLayout.MoveFocus(current,buttons.Length,step);
  hubHighlighted=buttons[hubFocus].bg;hubHighlightBase=hubHighlighted.color;hubHighlighted.color=BrowserAccent;
 }
 static void HubHover(){
  if(!BrowserMouse(out var m))return;
  foreach(var b in browserButtons){
   if(!b.bg.gameObject.activeInHierarchy||b.bg==hubHighlighted)continue;
   int nav=hubTabs.IndexOf(b.bg);
   var baseColor=nav>=0?(HubPages[nav]==hubPage?BrowserAccent:HubNav):hubButtonColors.TryGetValue(b.bg,out var c)?c:BrowserCard;
   b.bg.color=HubUsable(b.bg)&&b.bounds.Contains(m)?Color.Lerp(baseColor,BrowserInk,.12f):baseColor;
  }
 }
 static void HubInvoke(Action action){try{action();}catch(Exception e){browserHint="Action failed. See local diagnostics.";L.LogWarning("PT_HUB_ACTION "+e.GetType().Name);}}
 static void HubActivate(){var button=browserButtons.FirstOrDefault(x=>x.bg==hubHighlighted&&HubUsable(x.bg));if(button.action!=null)HubInvoke(button.action);}
 static void HubBack(){if(visualPage){HubSelect("Sessions");return;}CloseBrowser();}
 static void HubInput(){
  var pad=HubPadState();int pressed=pad&~hubPadPrevious;hubPadPrevious=pad;
  bool escape=HubKey(0x1B),tabKey=HubKey(0x09),downKey=HubKey(0x28),right=HubKey(0x27),up=HubKey(0x26),left=HubKey(0x25),enter=HubKey(0x0D),pageUp=HubKey(0x21),pageDown=HubKey(0x22);
  if(escape||(pressed&0x2000)!=0){HubBack();return;}
  if(tabKey||downKey||right||(pressed&10)!=0)HubMoveFocus(1);
  if(up||left||(pressed&5)!=0)HubMoveFocus(-1);
  if(enter||(pressed&0x1000)!=0)HubActivate();
  if(pageUp)HubChangePage(-1);if(pageDown)HubChangePage(1);
  if(hubWheel&&!visualPage)try{if(BrowserMouse(out var mouse)&&mouse.x>=242&&mouse.x<=1207&&mouse.y>=HubListY&&mouse.y<=HubListY+HubTrackH){float wheel=Input.mouseScrollDelta.y;if(float.IsFinite(wheel)&&Math.Abs(wheel)>.001f)HubScroll(wheel>0?-1:1);}}catch{hubWheel=false;}
 }
 static void HubReset(){HubUnhighlight();hubTabs.Clear();hubMinus.Clear();hubPlus.Clear();hubActionIcons.Clear();hubButtonColors.Clear();hubScrollDrag=false;hubRows=Array.Empty<PlaytestHubBridge.Row>();hubOffset=hubCount=0;hubFocus=-1;hubForeground=false;}
}
