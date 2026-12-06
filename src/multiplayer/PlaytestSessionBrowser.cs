using UnityEngine;
using UnityEngine.UI;
using System.Runtime.InteropServices;
using Object=UnityEngine.Object;
public sealed partial class MenuPlugin {
 static float BrowserW=>browserLegacyMode?800:PlaytestHubLayout.Width; static float BrowserH=>browserLegacyMode?600:PlaytestHubLayout.Height;
 static GameObject? browserRoot,browserPanel;
 static Canvas? browserCanvas;
 static Text? browserTitle,browserStatus,browserMessage,browserCurrent;
 static readonly List<(Rect bounds,Image bg,Action action)> browserButtons=new(); static readonly Dictionary<Image,Color> hubButtonColors=new();
 static readonly List<(Text title,Text detail,Image bg)> browserRows=new();
 static bool browserOpen,browserCursor,browserPrevVisible,browserMouseDown,browserTickLogged;
 static CursorLockMode browserPrevLock;
 static Task<MpRoom[]>? browserFetch;
 static CancellationTokenSource? browserFetchCancel;
 static PortSettings? browserSettings;
 static string browserHint="";
 static float browserScale,browserX,browserY,browserNextPaint;
 static readonly Color BrowserInk=new(.95f,.96f,1,1),BrowserMuted=new(.62f,.67f,.77f,1),BrowserCard=new(.12f,.15f,.21f,.99f),BrowserAccent=new(.48f,.32f,.85f,1);
 static string BrowserPath=>Path.Combine(BepInEx.Paths.ConfigPath,"JibbersDemoPort.browser.json");
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr w,out uint p);
 [DllImport("user32.dll")]static extern bool GetCursorPos(out BrowserPoint p);
 [DllImport("user32.dll")]static extern bool ScreenToClient(IntPtr w,ref BrowserPoint p);
 [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr w,out BrowserRect r);
 [StructLayout(LayoutKind.Sequential)]struct BrowserPoint{public int x,y;}
 [StructLayout(LayoutKind.Sequential)]struct BrowserRect{public int l,t,r,b;}
 static bool BrowserFocus(){GetWindowThreadProcessId(GetForegroundWindow(),out uint p);return p==(uint)Environment.ProcessId;}
 static bool BrowserMouse(out Vector2 p){
  p=default;var w=GetForegroundWindow();
  if(w==IntPtr.Zero||!GetCursorPos(out var pt)||!ScreenToClient(w,ref pt)||!GetClientRect(w,out var rect)||rect.r<=0||rect.b<=0)return false;
  p=new Vector2(pt.x*Screen.width/(float)rect.r/browserScale-browserX,pt.y*Screen.height/(float)rect.b/browserScale-browserY);return true;
 }
 static Image BrowserBox(Transform parent,string name,float x,float y,float w,float h,Color col){
  var g=new GameObject(name);g.transform.SetParent(parent,false);var im=g.AddComponent<Image>();im.color=col;im.raycastTarget=false;Position(im.rectTransform,x,y,w,h);HubRound(im,w,h,name);return im;
 }
 static Image BrowserButton(Transform parent,string value,float x,float y,float w,float h,Action a,Color? col=null){
  var im=BrowserBox(parent,value,x,y,w,h,col??BrowserCard);
  var text=Label(im.transform,"Label",value,0,0,w,h,16,BrowserInk,TextAnchor.MiddleCenter);text.fontStyle=FontStyle.Bold;HubPlain(text);
  browserButtons.Add((new Rect(x,y,w,h),im,a));hubButtonColors[im]=col??BrowserCard;return im;
 }
 static bool browserLegacyMode;
 static void BrowserUi(){
  if(browserRoot!=null)return;
  browserLegacyMode=File.Exists(Path.Combine(BepInEx.Paths.ConfigPath,"JibbersPlaytestHub.legacy"));if(browserLegacyMode){LegacyBrowserUi();return;}
  font??=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
  browserRoot=new GameObject("Jibbers Playtest Mod Studio");browserCanvas=browserRoot.AddComponent<Canvas>();browserCanvas.renderMode=RenderMode.ScreenSpaceOverlay;browserCanvas.sortingOrder=29000;
  browserPanel=BrowserBox(browserRoot.transform,"Hub panel",0,0,BrowserW,BrowserH,HubShell).gameObject;
  var p=browserPanel.transform;
  BrowserBox(p,"Sidebar",0,0,220,BrowserH,HubSidebar);BrowserBox(p,"Sidebar rule",219,0,1,BrowserH,HubBorder);
  BrowserBox(p,"Accent",0,0,BrowserW,4,BrowserAccent);
  HubIcon(p,"mountain",15,18,37,HubSoft);HubTitle(p,"Brand","JIBBERS",59,14,155,36,24);
  Label(p,"Brand detail","MOD STUDIO",60,48,155,20,12,BrowserMuted,TextAnchor.MiddleLeft);
  string[] icons={"home","users","sun","sliders","settings","check"};
  for(int i=0;i<HubPages.Length;i++)hubTabs.Add(HubNavButton(p,HubPages[i],icons[i],i));
  Label(p,"Runtime","COMMUNITY PLAYTEST",18,650,188,24,13,HubSoft,TextAnchor.MiddleLeft);
  Label(p,"Build","BETA / 0.3.0",18,677,190,24,12,BrowserMuted,TextAnchor.MiddleLeft);
  Label(p,"Hint","F7  /  Return to riding",18,710,190,24,13,BrowserMuted,TextAnchor.MiddleLeft);
  browserTitle=HubTitle(p,"Title","Sessions",242,14,790,44,30);
  BrowserButton(p,"CLOSE / F7",1065,20,132,42,CloseBrowser);
  browserCurrent=Label(p,"Current mountain","",244,61,555,32,18,BrowserMuted,TextAnchor.MiddleLeft);
  browserStatus=Label(p,"Connection","",790,61,407,32,16,HubSoft,TextAnchor.MiddleRight);
  HubPlain(browserCurrent);HubPlain(browserStatus);
  BrowserBox(p,"Header rule",242,103,956,1,HubBorder);
  hubListTitle=HubTitle(p,"List title","",242,111,505,42,19);
  hubRefresh=BrowserButton(p,"REFRESH",790,113,118,38,RefreshBrowser);
  hubJoin=BrowserButton(p,"JOIN THIS MAP",920,113,277,38,()=>BrowserJoin(null),BrowserAccent);
  hubLeave=BrowserButton(p,"LEAVE SESSION",920,113,277,38,()=>{MpLeave();browserHint="Left session.";});
  for(int i=0;i<PlaytestHubLayout.PageSize;i++){
   int n=i;float y=HubListY+i*HubRowStep;var im=BrowserBox(p,"Hub row "+i,242,y,936,HubRowH,BrowserCard);
   var title=Label(im.transform,"Title","",14,0,450,HubRowH,18,BrowserInk,TextAnchor.MiddleLeft);
   var detail=Label(im.transform,"Detail","",465,0,450,HubRowH,16,BrowserMuted,TextAnchor.MiddleRight);HubPlain(title);HubPlain(detail);
   browserRows.Add((title,detail,im));hubActionIcons.Add(HubIcon(im.transform,"arrow",902,12,22,HubSoft));
   var down=BrowserButton(p,"-",1088,y+5,38,HubRowH-10,()=>HubRowAction(n,true),HubNav);
   var up=BrowserButton(p,"+",1132,y+5,38,HubRowH-10,()=>HubRowAction(n,false),BrowserAccent);
   hubMinus.Add(down);hubPlus.Add(up);
   browserButtons.Add((new Rect(242,y,936,HubRowH),im,()=>HubRowAction(n,false)));
  }
  hubScrollTrack=BrowserBox(p,"Scrollbar track",1186,HubListY,12,HubTrackH,HubBorder);
  hubScrollThumb=BrowserBox(p,"Scrollbar thumb",1186,HubListY,12,32,BrowserAccent);
  hubPrev=BrowserButton(p,"PREVIOUS",242,630,130,38,()=>HubChangePage(-1));
  hubNext=BrowserButton(p,"NEXT",1067,630,130,38,()=>HubChangePage(1));
  hubPageNumber=Label(p,"Page","",382,630,675,38,16,BrowserMuted,TextAnchor.MiddleCenter);
  BrowserBox(p,"Footer",242,682,955,61,HubPanel);
  browserMessage=Label(p,"Message","",254,686,930,27,16,BrowserInk,TextAnchor.MiddleLeft);HubPlain(browserMessage);
  hubHelp=Label(p,"Controls","",254,713,930,24,14,BrowserMuted,TextAnchor.MiddleLeft);HubPlain(hubHelp);
  L.LogInfo("PT_HUB_DEMO_THEME_READY");
 }
 static void LegacyBrowserUi(){
  if(browserRoot!=null)return;
  font??=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
  browserRoot=new GameObject("Jibbers Community Sessions");browserCanvas=browserRoot.AddComponent<Canvas>();browserCanvas.renderMode=RenderMode.ScreenSpaceOverlay;browserCanvas.sortingOrder=29000;
  browserPanel=BrowserBox(browserRoot.transform,"Community panel",0,0,BrowserW,BrowserH,new Color(.025f,.044f,.071f,.98f)).gameObject;
  var p=browserPanel.transform;BrowserBox(p,"Accent",0,0,BrowserW,4,new Color(.23f,.82f,.83f,1));
  Label(p,"Eyebrow","JIBBERS  /  COMMUNITY PLAYTEST",24,16,620,24,14,new Color(.32f,.87f,.85f,1),TextAnchor.MiddleLeft);
  browserTitle=Label(p,"Title","Multiplayer sessions",24,42,590,44,32,BrowserInk,TextAnchor.MiddleLeft);
  BrowserButton(p,"CLOSE  /  F7",644,24,132,44,CloseBrowser);
  browserCurrent=Label(p,"Current mountain","",24,92,510,30,18,BrowserInk,TextAnchor.MiddleLeft);
  browserStatus=Label(p,"Connection","",24,122,750,26,16,BrowserMuted,TextAnchor.MiddleLeft);
  BrowserButton(p,"REFRESH",24,163,140,44,RefreshBrowser);
  BrowserButton(p,"JOIN THIS MAP",176,163,224,44,()=>BrowserJoin(null),BrowserAccent);
  BrowserButton(p,"LEAVE SESSION",412,163,182,44,()=>{MpLeave();browserHint="Left session.";});
  BrowserButton(p,"SETTINGS",608,163,168,44,()=>ToggleVisualPage(true));Label(p,"List header","ACTIVE ROOMS",24,222,450,28,16,BrowserMuted,TextAnchor.MiddleLeft);
  for(int i=0;i<5;i++){
   int n=i;float y=254+i*54;var im=BrowserBox(p,"Room "+i,24,y,752,48,BrowserCard);
   var title=Label(im.transform,"Map","",14,0,512,48,19,BrowserInk,TextAnchor.MiddleLeft);
   var detail=Label(im.transform,"Population","",534,0,202,48,17,BrowserMuted,TextAnchor.MiddleRight);
   browserRows.Add((title,detail,im));browserButtons.Add((new Rect(24,y,752,48),im,()=>{if(n<mpRooms.Length)BrowserJoin(mpRooms[n]);}));
  }
  browserMessage=Label(p,"Message","",24,534,752,42,15,BrowserMuted,TextAnchor.MiddleLeft);BuildVisualSettings(p);
 }
 static void PaintLegacyBrowser(){
  if(visualPage){PaintVisualSettings();return;}string status;lock(mpLock)status=mpStatus;
  browserCurrent!.text="CURRENT MAP   "+(portMapName??"Loading...");browserStatus!.text="STATUS   "+status;
  browserMessage!.text=browserHint;
  for(int i=0;i<browserRows.Count;i++){var r=browserRows[i];r.bg.gameObject.SetActive(i<mpRooms.Length);if(i>=mpRooms.Length)continue;var room=mpRooms[i];r.title.text=room.map_name;r.detail.text=room.players+"/"+room.capacity+(room.map==portMapHash?"   JOIN":"   LOAD MAP");}
 }

 static PortSettings? BrowserConfig(){
  if(browserSettings!=null)return browserSettings;
  if(!File.Exists(BrowserPath)){browserHint="Beta endpoint is not configured.";return null;}
  try{
   if(new FileInfo(BrowserPath).Length>4096)throw new IOException("Oversized endpoint config");
   var s=System.Text.Json.JsonSerializer.Deserialize<PortSettings>(File.ReadAllText(BrowserPath));
   if(s==null||!PortValidEndpoint(s))throw new IOException("Invalid private endpoint");
   s.pin_sha256=s.pin_sha256.ToUpperInvariant();return browserSettings=s;
  }catch{browserHint="Invalid private beta configuration.";return null;}
 }
 static void RefreshBrowser(){
  if(browserFetch!=null&&!browserFetch.IsCompleted)return;
  var s=BrowserConfig();if(s==null)return;
  browserHint="Fetching active rooms...";browserFetchCancel?.Dispose();browserFetchCancel=new CancellationTokenSource();var ct=browserFetchCancel.Token;
  browserFetch=Task.Run(()=>FetchPortRooms(s,ct));
 }
 static void BrowserJoin(MpRoom? room){
  if(room!=null&&room.players>=room.capacity){browserHint="This room is full.";return;}
  if(room!=null&&room.map!=portMapHash){browserHint="Load "+room.map_name+" in the game menu first.";return;}
  if(mpTask!=null&&!mpTask.IsCompleted){browserHint="Already connected or connecting.";return;}
  var s=BrowserConfig();if(s==null)return;
  if(StartPortSession(s,room?.map)){browserHint="Joining current mountain...";CloseBrowser();}
  else browserHint="Wait until your rider is fully loaded.";
 }
 static void OpenBrowser(){
  if(!PlaytestOverlayBridge.TryAcquire("F7",CloseBrowser))return;try{BrowserUi();if(browserLegacyMode)ToggleVisualPage(false);else HubSelect("Sessions");browserRoot!.SetActive(true);browserOpen=true;
  browserPrevVisible=Cursor.visible;browserPrevLock=Cursor.lockState;browserCursor=true;
  Cursor.lockState=CursorLockMode.None;Cursor.visible=true;browserMouseDown=(GetAsyncKeyState(1)&0x8000)!=0;
  HubPrime();browserNextPaint=0;RefreshBrowser();L.LogInfo("PT_PORT_BROWSER_OPEN");}catch{CloseBrowser();throw;}
 }
 static void CloseBrowser(){
  PlaytestOverlayBridge.Release("F7");hubScrollDrag=false;HubUnhighlight();browserOpen=false;if(browserRoot!=null)browserRoot.SetActive(false);
  if(browserCursor){browserCursor=false;Cursor.lockState=browserPrevLock;Cursor.visible=browserPrevVisible;}
 }
 static void ClearBrowser(){
  CloseBrowser();browserFetchCancel?.Cancel();browserFetchCancel?.Dispose();browserFetchCancel=null;browserFetch=null;
  if(browserRoot!=null)Object.Destroy(browserRoot);browserRoot=null;browserPanel=null;browserCanvas=null;browserButtons.Clear();browserRows.Clear();ResetVisualPage();HubReset();mpRooms=Array.Empty<MpRoom>();
 }
 static void PortBrowserTick(){
  try{
   if(browserFetch?.IsCompleted==true){
    var t=browserFetch;browserFetch=null;
    if(t.IsCompletedSuccessfully){mpRooms=t.Result;browserHint=mpRooms.Length==0?"No active rooms. Join this map to start one.":"Select an active room on the current map.";L.LogInfo("PT_PORT_BROWSER_ROOMS count="+mpRooms.Length);}
    else{mpRooms=Array.Empty<MpRoom>();browserHint="Unable to fetch sessions. Check the beta endpoint and internet connection.";if(t.IsFaulted)L.LogWarning("PT_PORT_BROWSER_FETCH_FAILED type="+t.Exception?.GetBaseException().GetType().Name);}
   }
   if(!browserTickLogged){browserTickLogged=true;L.LogInfo("PT_PORT_BROWSER_TICK");}
   if(!BrowserFocus()){if(browserOpen)CloseBrowser();hubForeground=false;return;}
   if(!hubForeground){HubPrime();hubForeground=true;}
   var marker=Path.Combine(BepInEx.Paths.ConfigPath,"JibbersPortBrowserTest.once");
   if(File.Exists(marker)){File.Delete(marker);if(!browserOpen)OpenBrowser();}
   if(HubKey(0x76)){if(browserOpen)CloseBrowser();else OpenBrowser();}
   if(!browserOpen)return;
   Cursor.visible=true;Cursor.lockState=CursorLockMode.None;
   browserScale=browserLegacyMode?Math.Max(.1f,Math.Min(Screen.width/850f,Screen.height/650f)):PlaytestHubLayout.Scale(Screen.width,Screen.height);
   browserX=(Screen.width/browserScale-BrowserW)*.5f;browserY=(Screen.height/browserScale-BrowserH)*.5f;
   browserCanvas!.scaleFactor=browserScale;Position(browserPanel!.GetComponent<RectTransform>(),browserX,browserY,BrowserW,BrowserH);
   if(Time.realtimeSinceStartup>=browserNextPaint){browserNextPaint=Time.realtimeSinceStartup+.25f;if(browserLegacyMode)PaintLegacyBrowser();else HubPaint();}
   if(browserLegacyMode){if(HubKey(0x1B)){CloseBrowser();return;}}else HubInput();if(!browserOpen)return;
   bool down=(GetAsyncKeyState(1)&0x8000)!=0,click=down&&!browserMouseDown;browserMouseDown=down;
   if(!browserLegacyMode&&HubScrollMouse(down,click))return;if(!browserLegacyMode)HubHover();if(BrowserMouse(out var mouse)&&click)foreach(var b in browserButtons)if((browserLegacyMode?b.bg.gameObject.activeInHierarchy:HubUsable(b.bg))&&b.bounds.Contains(mouse)){HubUnhighlight();HubInvoke(b.action);break;}
  }catch(Exception e){L.LogWarning("PT_PORT_BROWSER_ERROR "+e.GetType().Name);ClearBrowser();}
 }
}
