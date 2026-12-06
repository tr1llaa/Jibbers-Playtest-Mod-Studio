using UnityEngine;
using UnityEngine.UI;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using System.Runtime.InteropServices;
using Object=UnityEngine.Object;
internal sealed partial class SkyController {
 const float W=1320,H=756;
 static readonly Color Ink=new(.95f,.96f,1,1),Muted=new(.62f,.67f,.77f,1),Accent=new(.48f,.32f,.85f,1),Cyan=new(.72f,.64f,1,1),Panel=new(.065f,.082f,.13f,.99f),Card=new(.12f,.15f,.21f,.99f),Line=new(.21f,.25f,.34f,1);
 static readonly string[] Descriptions={"Keep the mountain's original atmosphere.","Violet clouds and a luminous stellar field.","Cool blue clouds drifting through deep space.","A sweeping river of stars.","Rich red and magenta cosmic clouds.","A dark, understated star field.","Green and violet ribbons of light.","A real all-sky star map from NASA.","Bright blue alpine skies and soft clouds.","Golden sunrise glow along the horizon.","Pink twilight with violet upper skies.","Soft grey clouds and a muted winter horizon.","Moonlight and a deep blue night sky.","A green and teal cosmic panorama.","Warm amber nebula against dark space.","Violet clouds and a luminous cosmic horizon."};
 Canvas? studioCanvas; Image? shade; Font? studioFont; Sprite? rounded; Texture2D? roundedTex;
 readonly Dictionary<string,Texture2D> artwork=new(); readonly List<Hit> hits=new();
 readonly List<Tile> tiles=new();
 Text? heroTitle,heroDescription,heroBadge,rotationValue,brightnessValue,libraryLabel,pageLabel,notice;
 Text? emptyLibrary; Hit? presetsTab,customsTab,previousPage,nextPage,cosmicTab,dayTab,favoritesTab; int layoutW=-1,layoutH=-1;
 RawImage? hero; Image? rotationFill,brightnessFill,rotationKnob,brightnessKnob;
 int collection;int[] gallery=Array.Empty<int>();
 bool mouseDown,cursorCaptured,previousVisible; CursorLockMode previousLock;
 int page,drag; float scale=1,originX,originY; Vector2 mouse=new(-100,-100);
 float rotationTarget,brightnessTarget=1,saveAt; bool tuningDirty;
 sealed class Hit {public Rect bounds;public Image? background;public Color baseColor;public Action action=null!;public bool performanceOnly,filterOnly,shared;}
 sealed class Tile {public Image edge=null!,inner=null!;public RawImage art=null!;public Text name=null!,tag=null!,number=null!,star=null!;public Image starBox=null!;public Rect starBounds;public int index=-1;public Rect bounds;}
 [StructLayout(LayoutKind.Sequential)] struct Point{public int X,Y;}
 [StructLayout(LayoutKind.Sequential)] struct WindowRect{public int L,T,R,B;}
 [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
 [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr hwnd,ref Point p);
 [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd,out WindowRect r);
 static Color Mix(Color a,Color b,float t)=>Color.Lerp(a,b,t);
 static void Set(Text? t,string value){if(t!=null&&t.text!=value)t.text=value;}
 Texture2D? Art(string key){
   if(artwork.TryGetValue(key,out var t))return t;
   try{using var stream=typeof(SkyPlugin).Assembly.GetManifestResourceStream("JibbersSkyUI."+key+".png");if(stream==null)return null;using var m=new MemoryStream();stream.CopyTo(m);t=new Texture2D(2,2,TextureFormat.RGBA32,false);if(!ImageConversion.LoadImage(t,new Il2CppStructArray<byte>(m.ToArray()),true)){Object.Destroy(t);return null;}t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Bilinear;artwork[key]=t;return t;}catch(Exception ex){SkyPlugin.L.LogWarning("SKY_UI_ART "+key+" "+ex.Message);return null;}
 }
 Sprite? Round(){
   if(rounded!=null)return rounded;
   roundedTex=Art("rounded");if(roundedTex==null)return null;
   rounded=Sprite.Create(roundedTex,new Rect(0,0,roundedTex.width,roundedTex.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(10,10,10,10));
   return rounded;
 }
 Image Box(Transform parent,string name,float x,float y,float w,float h,Color col,bool round=true){
   var go=new GameObject(name);go.transform.SetParent(parent,false);var im=go.AddComponent<Image>();im.raycastTarget=false;im.color=col;
   if(round&&w>=24&&h>=24){im.sprite=Round();if(im.sprite!=null)im.type=Image.Type.Sliced;}Rect(im.rectTransform,x,y,w,h);return im;
 }
 Text Txt(Transform parent,string value,float x,float y,float w,float h,int size,Color col,bool bold=false,TextAnchor align=TextAnchor.MiddleLeft){
   var go=new GameObject("Text");go.transform.SetParent(parent,false);var t=go.AddComponent<Text>();t.font=studioFont;t.text=value;t.fontSize=size;t.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;t.color=col;t.alignment=align;t.raycastTarget=false;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;Rect(t.rectTransform,x,y,w,h);return t;
 }
 RawImage Picture(Transform parent,float x,float y,float w,float h){
   var go=new GameObject("Panorama preview");go.transform.SetParent(parent,false);var r=go.AddComponent<RawImage>();r.raycastTarget=false;Rect(r.rectTransform,x,y,w,h);return r;
 }
 Hit Button(string label,float x,float y,float w,float h,Color col,Action action,Color? textColor=null){
   var b=Box(panel!.transform,"Button",x,y,w,h,col);Txt(b.transform,label,0,0,w,h,17,textColor??Ink,true,TextAnchor.MiddleCenter);var hit=new Hit{bounds=new Rect(x,y,w,h),background=b,baseColor=col,action=action};hits.Add(hit);return hit;
 }
 void Slider(string label,float y,ref Text? value,ref Image? fill,ref Image? knob){
   var p=panel!.transform;Txt(p,label,930,y,240,27,17,Ink,true);value=Txt(p,"",1166,y,114,27,17,Cyan,true,TextAnchor.MiddleRight);
   Box(p,label+" track",934,y+40,342,8,Line,false);fill=Box(p,label+" fill",934,y+40,1,8,Accent,false);
   knob=Box(p,label+" handle",924,y+31,22,26,Ink,false);
 }
 void Ui(){
   if(canvas!=null)return;
   canvas=new GameObject("Jibbers / Sky Studio");Object.DontDestroyOnLoad(canvas);studioCanvas=canvas.AddComponent<Canvas>();studioCanvas.renderMode=RenderMode.ScreenSpaceOverlay;studioCanvas.sortingOrder=30000;studioFont=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
   shade=Box(canvas.transform,"Backdrop",0,0,1920,1080,new Color(.013f,.018f,.034f,.38f),false);
   var shell=Box(canvas.transform,"Studio border",0,0,W,H,Line);panel=shell.gameObject;
   Box(panel.transform,"Surface",2,2,W-4,H-4,Panel);
   var p=panel.transform;
   Box(p,"Brand mark",26,25,46,46,Card);var brand=Picture(p,32,31,34,34);brand.texture=Art("mountain");brand.color=Cyan;
   Txt(p,"JIBBERS  /  MOD STUDIO",86,22,620,20,13,Cyan,true);
   Txt(p,"Visual Studio",86,42,680,44,34,Ink,true);
   Txt(p,"Curate the atmosphere. Tune your performance.",27,93,850,30,19,Muted);
   Button("F8  /  CLOSE",1160,27,134,44,Card,Close).shared=true;
   Box(p,"Header rule",26,135,1268,2,Line,false);
   presetsTab=Button("ALL",26,154,102,44,Card,()=>SetCollection(0));
   cosmicTab=Button("SPACE",138,154,130,44,Card,()=>SetCollection(1));
   dayTab=Button("NATURE",278,154,136,44,Card,()=>SetCollection(2));
   favoritesTab=Button("FAVOURITES",424,154,166,44,Card,()=>SetCollection(3));
   customsTab=Button("CUSTOM",600,154,132,44,Card,()=>{RefreshCustom();SetCollection(4);});
   libraryLabel=Txt(p,"",744,154,132,44,16,Muted,false,TextAnchor.MiddleRight);
   for(int j=0;j<8;j++){
     int n=j;float x=26+(j%4)*216,y=216+(j/4)*193;
     var edge=Box(p,"Card edge",x,y,204,179,Line);var inner=Box(edge.transform,"Card surface",2,2,200,175,Card);
     var art=Picture(inner.transform,7,7,186,104);var number=Txt(inner.transform,"",12,9,40,22,13,Ink,true);
     var name=Txt(inner.transform,"",10,116,180,30,17,Ink,true);
     var tag=Txt(inner.transform,"",10,145,180,20,12,Muted,true);
     var starBox=Box(inner.transform,"Favourite",154,12,32,32,new Color(.07f,.09f,.15f,.94f));var star=Txt(starBox.transform,"+",0,0,32,32,22,Ink,true,TextAnchor.MiddleCenter);
     tiles.Add(new Tile{edge=edge,inner=inner,art=art,name=name,tag=tag,number=number,star=star,starBox=starBox,starBounds=new Rect(x+156,y+14,32,32),bounds=new Rect(x,y,204,179)});
     hits.Add(new Hit{bounds=new Rect(x+156,y+14,32,32),background=starBox,baseColor=new Color(.07f,.09f,.15f,.94f),action=()=>ToggleFavorite(tiles[n].index)});
     hits.Add(new Hit{bounds=new Rect(x,y,204,179),action=()=>{var idx=tiles[n].index;if(idx>=0){cursor=idx;Select(idx);RefreshTiles();}}});
   }
   emptyLibrary=Txt(p,"NO CUSTOM PANORAMAS\n\nDrop a 2:1 PNG into the folder below, then refresh.\n256-4096 pixels wide / up to 12 MB.",42,238,810,280,25,Muted,false,TextAnchor.MiddleCenter);emptyLibrary.gameObject.SetActive(false);
   previousPage=Button("PREV",26,609,95,39,Card,()=>ChangePage(-1));pageLabel=Txt(p,"",132,609,180,39,15,Muted,true);nextPage=Button("NEXT",316,609,95,39,Card,()=>ChangePage(1));
   Button("OPEN PNG FOLDER",514,609,210,39,Card,()=>{try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Folder){UseShellExecute=true});}catch(Exception e){status="Could not open folder: "+e.Message;}});
   Button("REFRESH",734,609,142,39,Card,()=>{RefreshCustom();RefreshTiles();status="Custom panorama library refreshed.";});
   Box(p,"Preview divider",900,154,2,494,Line,false);
   Txt(p,"CURRENT SKY",924,154,240,25,14,Cyan,true);heroBadge=Txt(p,"",1150,154,144,25,14,Cyan,true,TextAnchor.MiddleRight);
   var heroFrame=Box(p,"Hero frame",924,187,370,186,Line);hero=Picture(heroFrame.transform,2,2,366,182);heroTitle=Txt(p,"",924,380,370,42,27,Ink,true);heroDescription=Txt(p,"",924,420,370,46,16,Muted);
   Slider("Rotation",477,ref rotationValue,ref rotationFill,ref rotationKnob);
   Slider("Brightness",548,ref brightnessValue,ref brightnessFill,ref brightnessKnob);
   Button("RESTORE MAP SKY",924,613,228,40,Accent,()=>{cursor=0;Select(0);RefreshTiles();});
   Button("RESET TUNING",1160,613,134,40,Card,()=>{pref.Rotation=0;pref.Brightness=1;rotationTarget=0;brightnessTarget=1;Save();status="Rotation and brightness reset.";});
   Box(p,"Footer",26,673,1268,58,new Color(.09f,.115f,.17f,1));notice=Txt(p,"",42,680,920,42,16,Muted);
   Txt(p,"LOCAL VISUALS  /  NO GAMEPLAY CHANGES",928,680,350,42,12,Cyan,true,TextAnchor.MiddleRight);
   PerformanceUi();FilterUi();layoutW=layoutH=-1;Layout();canvas.SetActive(false);SkyPlugin.L.LogInfo("PLAYTEST_SKY_STUDIO_UI_READY");
 }
 void Layout(){
   if(studioCanvas==null||panel==null||shade==null)return;
   if(layoutW==Screen.width&&layoutH==Screen.height)return;layoutW=Screen.width;layoutH=Screen.height;
   float next=Math.Max(.1f,Math.Min(Screen.width/(W+72),Screen.height/(H+72)));scale=next;
   originX=(Screen.width/scale-W)*.5f;originY=(Screen.height/scale-H)*.5f;
   studioCanvas.scaleFactor=scale;Rect(panel.GetComponent<RectTransform>(),originX,originY,W,H);Rect(shade.rectTransform,0,0,Screen.width/scale,Screen.height/scale);
 }
 int ActiveIndex(){if(pref.Choice<Names.Length)return pref.Choice;int i=Array.IndexOf(custom,pref.Custom);return i<0?-1:Names.Length+i;}
 string FavoriteKey(int i)=>JibbersGraphics.SkyCatalog.Key(i,Names.Length,custom);
 bool IsFavorite(int i)=>pref.Favorites.Contains(FavoriteKey(i),StringComparer.OrdinalIgnoreCase);
 void ToggleFavorite(int i){
   var key=FavoriteKey(i);if(key.Length==0)return;
   if(IsFavorite(i)){pref.Favorites.RemoveAll(x=>string.Equals(x,key,StringComparison.OrdinalIgnoreCase));status="Removed from favourites.";}
   else if(pref.Favorites.Count<64){pref.Favorites.Add(key);status="Added to favourites.";}else{status="Favourites library is full.";return;}
   Save();RefreshTiles();
 }
 void SetCollection(int value){collection=value;page=0;RefreshTiles();if(gallery.Length>0)cursor=gallery[0];}
 void BuildGallery(){gallery=JibbersGraphics.SkyCatalog.Gallery(collection,Names.Length,custom,pref.Favorites);}
 int PageCount()=>Math.Max(1,(gallery.Length+7)/8);
 void ChangePage(int direction){page=Math.Clamp(page+direction,0,PageCount()-1);RefreshTiles();if(gallery.Length>0)cursor=gallery[page*8];}
 void RefreshTiles(){
   if(tiles.Count!=8)return;BuildGallery();page=Math.Clamp(page,0,PageCount()-1);
   int active=ActiveIndex();
   for(int j=0;j<tiles.Count;j++){
     var t=tiles[j];int pos=page*8+j;bool valid=pos<gallery.Length;int i=valid?gallery[pos]:-1;
     t.index=i;t.edge.gameObject.SetActive(valid);
     if(!valid)continue;
     string n=i<Names.Length?Names[i]:Path.GetFileNameWithoutExtension(custom[i-Names.Length]);Set(t.name,n);Set(t.number,(pos+1).ToString("00"));
     Set(t.tag,i==active&&!failed?"ACTIVE  /  LIVE":i==0?"NATIVE ATMOSPHERE":i>=Names.Length?"CUSTOM PANORAMA":i==7?"NASA  /  STAR MAP":"4K  /  PANORAMA");
     Set(t.star,IsFavorite(i)?"*":"+");t.star.color=IsFavorite(i)?new Color(1,.79f,.30f,1):Ink;
     t.art.texture=i<Names.Length?Art("thumb"+i):i==active&&tex!=null?tex:Art("custom");t.art.color=Color.white;
   }
   if(emptyLibrary!=null){emptyLibrary.gameObject.SetActive(gallery.Length==0);Set(emptyLibrary,collection==3?"NO FAVOURITES YET\n\nClick the + on any sky to save it here.":"NO CUSTOM PANORAMAS\n\nDrop a 2:1 PNG into the folder below, then refresh.\n256-4096 pixels wide / up to 12 MB.");}
   if(presetsTab!=null)presetsTab.baseColor=collection==0?Accent:Card;if(cosmicTab!=null)cosmicTab.baseColor=collection==1?Accent:Card;if(dayTab!=null)dayTab.baseColor=collection==2?Accent:Card;if(favoritesTab!=null)favoritesTab.baseColor=collection==3?Accent:Card;if(customsTab!=null)customsTab.baseColor=collection==4?Accent:Card;
   previousPage?.background?.gameObject.SetActive(PageCount()>1);nextPage?.background?.gameObject.SetActive(PageCount()>1);
   Set(libraryLabel,$"{gallery.Length} SKIES");
   Set(pageLabel,$"PAGE {page+1} OF {PageCount()}");
 }
 System.Type? overlayBridge;
 System.Type? OverlayBridge()=>overlayBridge??=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a=>a.GetName().Name=="JibbersPlaytestDemoPort")?.GetType("PlaytestOverlayBridge",false);
 bool AcquireOverlay(){
  var bridge=OverlayBridge();if(bridge==null)return true;
  return bridge.GetMethod("TryAcquire",new[]{typeof(string),typeof(Action)})?.Invoke(null,new object[]{"F8",(Action)Close}) is true;
 }
 void ReleaseOverlay(){try{OverlayBridge()?.GetMethod("Release",new[]{typeof(string)})?.Invoke(null,new object[]{"F8"});}catch(Exception e){SkyPlugin.L.LogWarning("PT_OVERLAY_RELEASE "+e.GetType().Name);}}
 void CaptureCursor(){if(cursorCaptured)return;previousVisible=Cursor.visible;previousLock=Cursor.lockState;cursorCaptured=true;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
 void ReleaseCursor(){if(!cursorCaptured)return;cursorCaptured=false;Cursor.lockState=previousLock;Cursor.visible=previousVisible;}
 void Close(){ReleaseOverlay();open=false;drag=0;if(tuningDirty){Save();tuningDirty=false;}if(canvas!=null)canvas.SetActive(false);ReleaseCursor();}
 void Open(){if(!AcquireOverlay())return;try{
   Ui();RefreshCustom();foreach(int k in Keys)if(k!=0x77)held[k]=(GetAsyncKeyState(k)&0x8000)!=0;cursor=Math.Clamp(ActiveIndex(),0,Names.Length+custom.Length-1);collection=cursor>=Names.Length?4:0;BuildGallery();page=Math.Max(0,Array.IndexOf(gallery,cursor))/8;
   rotationTarget=pref.Rotation;brightnessTarget=pref.Brightness;drag=0;mouseDown=(GetAsyncKeyState(1)&0x8000)!=0;CaptureCursor();open=true;canvas!.SetActive(true);Layout();RefreshTiles();Paint();}catch{Close();throw;}
 }
 bool ReadMouse(out Vector2 pos){
   pos=new Vector2(-100,-100);var hwnd=GetForegroundWindow();if(hwnd==IntPtr.Zero||!GetCursorPos(out var point)||!ScreenToClient(hwnd,ref point)||!GetClientRect(hwnd,out var r)||r.R<=r.L||r.B<=r.T)return false;
   pos=new Vector2(point.X*Screen.width/(float)(r.R-r.L)/scale-originX,point.Y*Screen.height/(float)(r.B-r.T)/scale-originY);return true;
 }
 void Tune(bool rotation,float value){
   if(rotation){rotationTarget=Math.Clamp(value,0,359.99f);pref.Rotation=rotationTarget;}else{brightnessTarget=Math.Clamp(value,.25f,1.5f);pref.Brightness=brightnessTarget;}
   tuningDirty=true;saveAt=Time.realtimeSinceStartup+.25f;
 }
 void Paint(){
   if(!open||panel==null)return;
   if(filterPage){PaintFilters();foreach(var h in hits)if((h.shared||h.filterOnly)&&h.background!=null&&h.background.gameObject.activeInHierarchy)h.background.color=h.bounds.Contains(mouse)?Mix(h.baseColor,Ink,.13f):h.baseColor;return;}
   if(performancePage){PaintPerformance();foreach(var h in hits)if((h.shared||h.performanceOnly)&&h.background!=null&&h.background.gameObject.activeInHierarchy)h.background.color=h.bounds.Contains(mouse)?Mix(h.baseColor,Ink,.13f):h.baseColor;return;}
   int active=ActiveIndex();foreach(var t in tiles){if(t.index<0)continue;bool selected=t.index==active&&!failed,hover=t.bounds.Contains(mouse);t.edge.color=selected?Accent:t.index==cursor?Mix(Line,Cyan,.55f):hover?Mix(Line,Accent,.55f):Line;t.inner.color=hover?Mix(Card,Accent,.13f):Card;t.tag.color=selected?Cyan:Muted;if(selected&&t.index>=Names.Length&&tex!=null&&t.art.texture!=tex)t.art.texture=tex;}
   foreach(var h in hits)if(!h.performanceOnly&&!h.filterOnly&&h.background!=null&&h.background.gameObject.activeInHierarchy)h.background.color=h.bounds.Contains(mouse)?Mix(h.baseColor,Ink,.13f):h.baseColor;
   if(hero!=null){hero.texture=pref.Choice<Names.Length?Art("thumb"+pref.Choice):tex!=null?tex:Art("custom");hero.color=Color.white;}
   Set(heroTitle,pref.Choice<Names.Length?Names[pref.Choice]:Path.GetFileNameWithoutExtension(pref.Custom));
   Set(heroDescription,pref.Choice<Names.Length?Descriptions[pref.Choice]:"Your local 2:1 panorama. Native lighting remains unchanged.");
   Set(heroBadge,failed?"UNAVAILABLE":pref.Choice==0?"ORIGINAL":appliedChoice==pref.Choice?"LIVE":"SELECTED");
   Set(rotationValue,$"{pref.Rotation:0} deg");Set(brightnessValue,$"{pref.Brightness:0.00}x");
   float rot=Math.Clamp(pref.Rotation/360,0,1),bright=Math.Clamp((pref.Brightness-.25f)/1.25f,0,1);
   if(rotationFill!=null)Rect(rotationFill.rectTransform,934,517,Math.Max(1,342*rot),8);
   if(rotationKnob!=null)Rect(rotationKnob.rectTransform,924+342*rot,508,22,26);
   if(brightnessFill!=null)Rect(brightnessFill.rectTransform,934,588,Math.Max(1,342*bright),8);
   if(brightnessKnob!=null)Rect(brightnessKnob.rectTransform,924+342*bright,579,22,26);
   Set(notice,status+"   |   Click a sky to apply. + saves a favourite.");
 }
 internal void Update(){
   try{
     if(!initialized)Initialize();
     if(!Focus()){if(open)Close();wasForeground=false;return;}
     if(!wasForeground){foreach(int k in Keys)held[k]=(GetAsyncKeyState(k)&0x8000)!=0;wasForeground=true;}
     bool toggle=Press(0x77);bool esc=Press(0x1B);
     if(toggle){if(open)Close();else Open();return;}
     if(!open)return;if(esc){Close();return;}
     Layout();Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
     ReadMouse(out mouse);if(!performancePage&&!filterPage&&mouse.x>=26&&mouse.x<878&&mouse.y>=205&&mouse.y<609)try{float wheel=Input.mouseScrollDelta.y;if(float.IsFinite(wheel)&&Math.Abs(wheel)>.001f)ChangePage(wheel>0?-1:1);}catch{}
     bool down=(GetAsyncKeyState(1)&0x8000)!=0;bool click=down&&!mouseDown;mouseDown=down;
     if(click){
       if(filterPage&&new Rect(924,500,370,44).Contains(mouse))drag=3;
       else if(!filterPage&&!performancePage&&new Rect(924,500,370,42).Contains(mouse))drag=1;
       else if(!filterPage&&!performancePage&&new Rect(924,571,370,42).Contains(mouse))drag=2;
       else foreach(var h in hits)if((h.shared||(h.performanceOnly==performancePage&&h.filterOnly==filterPage))&&h.bounds.Contains(mouse)&&(h.background==null||h.background.gameObject.activeInHierarchy)){h.action();break;}
     }
     if(drag!=0&&down){float t=Math.Clamp((mouse.x-934)/342,0,1);if(drag==3){filterStrength=t;FilterTick();}else Tune(drag==1,drag==1?t*359.99f:.25f+t*1.25f);}
     else if(drag!=0){drag=0;if(tuningDirty){Save();tuningDirty=false;}}
     if(!open)return;
     if(performancePage||filterPage){Paint();return;}
     if(Press(0x26))MoveGalleryCursor(-1);
     if(Press(0x28))MoveGalleryCursor(1);
     if(Press(0x0D)&&Array.IndexOf(gallery,cursor)>=0){Select(cursor);RefreshTiles();}
     if(Press(0x24)){cursor=0;Select(0);SetCollection(0);}
     if(Press(0x25))Tune(true,Mathf.Repeat(pref.Rotation-15,360));
     if(Press(0x27))Tune(true,Mathf.Repeat(pref.Rotation+15,360));
     if(Press(0x21))Tune(false,pref.Brightness+.1f);
     if(Press(0x22))Tune(false,pref.Brightness-.1f);
     if(Press(0x52)){RefreshCustom();RefreshTiles();if(Array.IndexOf(gallery,cursor)<0&&gallery.Length>0)cursor=gallery[page*8];}
     if(tuningDirty&&drag==0&&Time.realtimeSinceStartup>=saveAt){Save();tuningDirty=false;}
     Paint();
   }catch(Exception e){Close();SkyPlugin.L.LogWarning("PLAYTEST_SKY_STUDIO_UI_ERROR "+e);}
 }
 void MoveGalleryCursor(int delta){if(gallery.Length==0)return;int pos=Math.Clamp(Array.IndexOf(gallery,cursor)+delta,0,gallery.Length-1);cursor=gallery[pos];page=pos/8;RefreshTiles();}
 void DisposeStudio(){
   Close();if(canvas!=null)Object.Destroy(canvas);canvas=panel=null;studioCanvas=null;shade=null;studioFont=null;
   hits.Clear();tiles.Clear();presetsTab=customsTab=previousPage=nextPage=cosmicTab=dayTab=favoritesTab=null;gallery=Array.Empty<int>();emptyLibrary=null;layoutW=layoutH=-1;if(rounded!=null)Object.Destroy(rounded);rounded=null;roundedTex=null;
   foreach(var t in artwork.Values)if(t!=null)Object.Destroy(t);artwork.Clear();hero=null;heroTitle=heroDescription=heroBadge=rotationValue=brightnessValue=libraryLabel=pageLabel=notice=null;
 }
}
