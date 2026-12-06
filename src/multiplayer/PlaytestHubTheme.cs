using UnityEngine;
using UnityEngine.UI;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Object=UnityEngine.Object;

// Demo HybridStyle / Plugin palette and original bundled artwork.
public sealed partial class MenuPlugin {
 static readonly Color HubShell=new(.065f,.082f,.13f,.99f),HubSidebar=new(.045f,.055f,.09f,1),HubBorder=new(.21f,.25f,.34f,1),HubSoft=new(.72f,.64f,1,1),HubNav=new(.065f,.085f,.125f,1),HubPanel=new(.09f,.115f,.17f,1);
 static readonly Dictionary<string,Sprite> hubSprites=new();
 static Sprite? HubSprite(string key){
  if(hubSprites.TryGetValue(key,out var sprite))return sprite;
  try{using var stream=typeof(MenuPlugin).Assembly.GetManifestResourceStream("JibbersUI."+key+".png");if(stream==null)return null;
   using var m=new MemoryStream();stream.CopyTo(m);var tex=new Texture2D(2,2,TextureFormat.RGBA32,false);
   if(!ImageConversion.LoadImage(tex,new Il2CppStructArray<byte>(m.ToArray()),true)){Object.Destroy(tex);return null;}
   var border=key=="rounded"?new Vector4(10,10,10,10):Vector4.zero;
   sprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,border);
   hubSprites[key]=sprite;return sprite;
  }catch(Exception e){L.LogWarning("PT_HUB_ART "+key+" "+e.GetType().Name);return null;}
 }
 static void HubRound(Image im,float w,float h,string name){
  if(browserLegacyMode||w<22||h<22||name is "Hub panel" or "Sidebar" or "Backdrop")return;
  var s=HubSprite("rounded");if(s!=null){im.sprite=s;im.type=Image.Type.Sliced;}
 }
 static Image HubIcon(Transform p,string key,float x,float y,float sz,Color color){
  var im=BrowserBox(p,"Icon "+key,x,y,sz,sz,color);im.sprite=HubSprite(key);im.type=Image.Type.Simple;im.preserveAspect=true;if(im.sprite==null)im.gameObject.SetActive(false);return im;
 }
 static Text HubTitle(Transform p,string name,string value,float x,float y,float w,float h,int size,Color? col=null){
  var t=Label(p,name,value,x,y,w,h,size,col??BrowserInk,TextAnchor.MiddleLeft);t.fontStyle=FontStyle.Bold;HubPlain(t);return t;
 }
 static Image HubNavButton(Transform p,string name,string icon,int i){
  float y=94+i*53;var b=BrowserBox(p,"Navigation "+name,12,y,196,45,HubNav);
  HubIcon(b.transform,icon,13,11,23,BrowserInk);HubTitle(b.transform,"Name",name,45,0,148,45,17);
  browserButtons.Add((new Rect(12,y,196,45),b,()=>HubSelect(name)));return b;
 }
}
