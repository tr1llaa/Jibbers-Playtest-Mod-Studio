using System.Text.Json;
using System.Globalization;
using UnityEngine;
using Object=UnityEngine.Object;
public sealed partial class MenuPlugin {
 static string PortAssetRoot=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Jibbers");
 static readonly Dictionary<string,HashSet<int>> portFileOwners=new(StringComparer.OrdinalIgnoreCase);
 static readonly Dictionary<string,Texture2D> portOwnedTextures=new(StringComparer.OrdinalIgnoreCase);
 static float nextRegistryRead;
 static bool ReadPortRegistry(bool force=false){
  if(!force&&Time.realtimeSinceStartup<nextRegistryRead)return true;
  nextRegistryRead=Time.realtimeSinceStartup+5;
  try{
   var file=Path.Combine(PortAssetRoot,"installed-mods.json");
   if(!File.Exists(file)||new FileInfo(file).Length>16*1024*1024)return false;
   using var doc=JsonDocument.Parse(File.ReadAllText(file));
   var fresh=new Dictionary<string,HashSet<int>>(StringComparer.OrdinalIgnoreCase);
   foreach(var f in doc.RootElement.GetProperty("files").EnumerateObject()){
    int sep=f.Name.IndexOf('|');if(sep<1||!int.TryParse(f.Name[..sep],NumberStyles.None,CultureInfo.InvariantCulture,out int id)||id<=0)continue;
    var path=f.Name[(sep+1)..].Replace('\\','/');
    if(!path.EndsWith("/config.json",StringComparison.OrdinalIgnoreCase)||!(path.StartsWith("Clothes/")||path.StartsWith("Models/")||path.StartsWith("Skins/")))continue;
    if(!fresh.TryGetValue(path,out var owners))fresh[path]=owners=new();
    owners.Add(id);
   }
   portFileOwners.Clear();foreach(var f in fresh)portFileOwners.Add(f.Key,f.Value);return true;
  }catch(Exception e){L.LogWarning("PT_PORT_REGISTRY_ERROR "+e.GetType().Name);return false;}
 }
 static string? AssetGuid(string s,string prefix)=>s.StartsWith(prefix,StringComparison.Ordinal)&&Guid.TryParseExact(s[prefix.Length..],"D",out var id)?id.ToString("D"):null;
 static string? GearConfigPath(PortOutfitItem item){
  var cloth=AssetGuid(item.gear,"Cloth/");if(cloth!=null)return "Clothes/"+cloth+"/config.json";
  var model=AssetGuid(item.gear,"Mod/");return model==null?null:"Models/"+model+"/config.json";
 }
 static string? SkinConfigPath(PortOutfitItem item){
  var skin=AssetGuid(item.skin,"Mod/");if(skin==null)return null;
  var cloth=AssetGuid(item.gear,"Cloth/");if(cloth!=null)return "Skins/Clothes/"+cloth+"/"+skin+"/config.json";
  var model=AssetGuid(item.gear,"Mod/");if(model!=null)return "Skins/Models/"+model+"/"+skin+"/config.json";
  if(!ValidOutfitId(item.gear)||item.gear.Contains('/')||item.gear is "." or "..")return null;
  return "Skins/Default/"+(item.gear=="BoardBoots"?"Boots":item.gear)+"/"+skin+"/config.json";
 }
 static int[] ResolveEquippedModIds(IEnumerable<PortOutfitItem> items){
  ReadPortRegistry(true);
  var result=new SortedSet<int>();int resolved=0,missing=0;
  foreach(var item in items)foreach(var p in new[]{GearConfigPath(item),SkinConfigPath(item)}){
   if(p==null)continue;
   if(portFileOwners.TryGetValue(p,out var ids)&&ids.Count==1){result.Add(ids.First());resolved++;}
   else{missing++;L.LogWarning("PT_PORT_DEPENDENCY_UNRESOLVED "+p);}
  }
  L.LogInfo("PT_PORT_DEPENDENCIES resolved="+resolved+" unresolved="+missing+" mods="+result.Count);
  return result.Take(48).ToArray();
 }
 static bool RegistryHasMod(int id)=>portFileOwners.Any(kv=>kv.Value.Contains(id)&&SafeLocalConfig(kv.Key)!=null);
 static string? SafeLocalConfig(string? path){
  if(path==null||!portFileOwners.ContainsKey(path))return null;
  var full=Path.GetFullPath(Path.Combine(PortAssetRoot,path));
  var root=Path.GetFullPath(PortAssetRoot);
  if(!full.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||!File.Exists(full))return null;
  try{
   for(string? cursor=full;cursor!=null&&!string.Equals(cursor,root,StringComparison.OrdinalIgnoreCase);cursor=Path.GetDirectoryName(cursor))
    if((File.GetAttributes(cursor)&FileAttributes.ReparsePoint)!=0)return null;
  }catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}
  return full;
 }
 static Texture2D? ReadRemoteSkin(string config){
  try{
   var dir=Path.GetDirectoryName(config)!;
   var path=Path.Combine(dir,"base.png");if(!File.Exists(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return null;
   if(portOwnedTextures.TryGetValue(path,out var tex)&&tex!=null)return tex;
   if(portOwnedTextures.Count>=16||new FileInfo(path).Length>24*1024*1024)return null;
   using(var fs=File.OpenRead(path)){
    var hdr=new byte[24];if(fs.Read(hdr,0,hdr.Length)!=hdr.Length||!hdr.Take(8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}))return null;
    int w=System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(hdr.AsSpan(16,4)),h=System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(hdr.AsSpan(20,4));
    if(w<1||h<1||w>4096||h>4096||(long)w*h>16777216)return null;
   }
   tex=new Texture2D(2,2,TextureFormat.RGBA32,true);
   if(!ImageConversion.LoadImage(tex,new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<byte>(File.ReadAllBytes(path)),true)){Object.Destroy(tex);return null;}
   tex.name="PT remote native skin";tex.filterMode=FilterMode.Trilinear;portOwnedTextures[path]=tex;return tex;
  }catch(Exception e){L.LogWarning("PT_PORT_SKIN_READ_ERROR "+e.GetType().Name);return null;}
 }
 static readonly Dictionary<int,float> portSkinRetry=new();
 static void ApplyPortOutfit(GameObject go,string? raw){
  if(raw==null||!mpOwnedMaterials.TryGetValue(go.GetInstanceID(),out var mats))return;
  int id=go.GetInstanceID();if(portSkinRetry.TryGetValue(id,out var next)&&Time.realtimeSinceStartup<next)return;
  portSkinRetry[id]=Time.realtimeSinceStartup+5;
  var outfit=ParseOutfit(raw);if(outfit==null)return;
  ReadPortRegistry();
  foreach(var item in outfit.items){
   if(!item.gear.StartsWith("Cloth/"))continue;
   if(!PortOwnedAsset(GearConfigPath(item),outfit)||!PortOwnedAsset(SkinConfigPath(item),outfit))continue;var gear=SafeLocalConfig(GearConfigPath(item));var skin=SafeLocalConfig(SkinConfigPath(item));if(gear==null||skin==null)continue;
   try{
    if(new FileInfo(gear).Length>65536)continue;
    using var d=JsonDocument.Parse(File.ReadAllText(gear));string? slot=d.RootElement.GetProperty("slot").GetString();
    if(slot!="top"&&slot!="pants")continue;
    foreach(var mat in mats.Where(m=>m!=null&&m.name=="MP independent cloth "+slot&&m.HasProperty("_BaseMap"))){
     var tex=ReadRemoteSkin(skin);if(tex==null||mat.GetTexture("_BaseMap")==tex)continue;
     mat.SetTexture("_BaseMap",tex);L.LogInfo("PT_PORT_REMOTE_NATIVE_SKIN_APPLIED "+slot+" skin="+item.skin);
    }
   }catch(Exception e){L.LogWarning("PT_PORT_REMOTE_NATIVE_SKIN_ERROR "+e.GetType().Name);}
  }
 }
 static void ClearPortOutfitAssets(){
  foreach(var tex in portOwnedTextures.Values)if(tex!=null)Object.Destroy(tex);
  portOwnedTextures.Clear();portSkinRetry.Clear();peerOutfits.Clear();
 }
}
