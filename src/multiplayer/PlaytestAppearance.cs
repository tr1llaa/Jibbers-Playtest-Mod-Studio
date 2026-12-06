using UnityEngine;
using System.Security.Cryptography;
using System.Text;
using Object=UnityEngine.Object;

public sealed partial class MenuPlugin {
 static string? portClothLook;
 static readonly Dictionary<string,Texture> nativeTextures=new();
 static float nextTextureScan;
 static string TextureKey(Texture tex){
  if(tex==null||string.IsNullOrWhiteSpace(tex.name)||tex.width<1||tex.height<1||tex.width>8192||tex.height>8192)return "";
  return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(tex.name+"|"+tex.width+"|"+tex.height))).ToLowerInvariant();
 }
 static void CaptureNativeClothLook(){
  var manager=LocalCloth();if(manager==null||manager.sxo==null||manager.sxr==null)return;
  var layers=new SortedDictionary<int,string>();
  int count=Math.Min(manager.sxo.Count,manager.sxr.Count);
  for(int i=0;i<count;i++){
   var piece=manager.sxo[i];var mat=manager.sxr[i];
   if(piece==null||piece.tcv==null||mat==null)continue;
   int layer=piece.tcv.tds;if(layer!=0&&layer!=1)continue;
   var tex=mat.HasProperty("_BaseMap")?mat.GetTexture("_BaseMap"):mat.HasProperty("_MainTex")?mat.GetTexture("_MainTex"):null;
   if(tex==null)continue;
   string key=TextureKey(tex);if(key.Length!=64)continue;
   layers[layer]=key;nativeTextures[key]=tex;
  }
  string? manifest=layers.Count==0?null:string.Join(";",layers.Select(k=>k.Key+":"+k.Value));
  lock(mpLock)portClothLook=manifest;
 }
 static void ResolveNativeTextures(IEnumerable<string> requested){
  var keys=requested.Where(k=>!nativeTextures.TryGetValue(k,out var t)||t==null).ToHashSet();
  if(keys.Count==0||Time.realtimeSinceStartup<nextTextureScan)return;
  nextTextureScan=Time.realtimeSinceStartup+5;int count=0;
  foreach(var tex in Resources.FindObjectsOfTypeAll<Texture2D>()){
   if(++count>12000)break;if(tex==null)continue;
   var digest=TextureKey(tex);
   if(keys.Remove(digest)){nativeTextures[digest]=tex;if(keys.Count==0)break;}
  }
 }
 static void ApplyNativeClothLook(GameObject go,string? manifest){
  if(string.IsNullOrEmpty(manifest)||manifest.Length>133||!mpOwnedMaterials.TryGetValue(go.GetInstanceID(),out var materials))return;
  ResolveNativeTextures(manifest.Split(';').Where(r=>r.Length==66).Select(r=>r.Substring(2)));
  foreach(var row in manifest.Split(';')){
   var fields=row.Split(':');if(fields.Length!=2||fields[0]!="0"&&fields[0]!="1"||fields[1].Length!=64||!fields[1].All(Uri.IsHexDigit))continue;
   string name="MP independent cloth "+(fields[0]=="1"?"top":"pants");
   foreach(var mat in materials.Where(m=>m!=null&&m.name==name&&m.HasProperty("_BaseMap"))){
    nativeTextures.TryGetValue(fields[1],out var texture);if(texture==null||mat.GetTexture("_BaseMap")==texture||mat.GetTexture("_BaseMap")?.name=="PT remote native skin")continue;
    mat.SetTexture("_BaseMap",texture);
    L.LogInfo("PT_DEMO_PORT_NATIVE_TEXTURE_APPLIED layer="+fields[0]);
   }
  }
 }
}
