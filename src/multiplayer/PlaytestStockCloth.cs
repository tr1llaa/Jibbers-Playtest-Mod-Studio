using UnityEngine;
using Object=UnityEngine.Object;
public sealed partial class MenuPlugin {
 sealed class PortStockSource{
  public GameObject root=null!;
  public uh visual=null!;
  public float readyAt;
  public bool ready;
  public Dictionary<int,Texture> textures=new();
 }
 static readonly Dictionary<string,PortStockSource> portStockSources=new();
 static readonly HashSet<string> portStockFailed=new();
 static void ReleaseStockSource(string id){
  if(!portStockSources.Remove(id,out var s))return;
  try{if(s.visual!=null&&uh.xtf!=null&&uh.xtf.Contains(s.visual))uh.xtf.Remove(s.visual);}catch{}
  if(s.root!=null){s.root.SetActive(false);Object.Destroy(s.root);}
 }
 static void ExportStockFixture(){
  string trigger=Path.Combine(BepInEx.Paths.ConfigPath,"JibbersPortStockFixture.once");
  if(!File.Exists(trigger))return;
  File.Delete(trigger);
  try{
   for(int n=0;n<8;n++){
    var o=GhostSpawner.glx();if(o?.tmw==null)continue;
    var items=new List<PortOutfitItem>();
    foreach(var i in o.tmw){if(i!=null)items.Add(new PortOutfitItem{gear=i.tmx??"",setup=i.tmy??"",skin=i.tmz??"",hue=i.tna,bag=i.tnb});}
    if(items.Any(i=>i.gear.Contains('/')||i.skin.Contains('/')||i.setup.Contains('/')))continue;
    var raw=System.Text.Json.JsonSerializer.Serialize(new PortOutfit{items=items.ToArray()});
    if(ParseOutfit(raw)==null)continue;
    File.WriteAllText(Path.Combine(BepInEx.Paths.ConfigPath,"JibbersPortStockFixture.json"),raw);
    L.LogInfo("PT_STOCK_FIXTURE_CAPTURED items="+items.Count);return;
   }
   L.LogWarning("PT_STOCK_FIXTURE_UNAVAILABLE");
  }catch(Exception e){L.LogWarning("PT_STOCK_FIXTURE_ERROR "+e.GetType().Name);}
 }
 static void ClearStockSources(){
  foreach(var id in portStockSources.Keys.ToArray())ReleaseStockSource(id);
  portStockFailed.Clear();nativeTextures.Clear();
 }
 static void PruneStockSources(Peer[] peers){
  foreach(var id in portStockSources.Keys.ToArray())if(!peers.Any(p=>p.id==id))ReleaseStockSource(id);
  portStockFailed.RemoveWhere(id=>!peers.Any(p=>p.id==id));
 }
 static bool StockTexturesMatch(Material[] cloth,string? manifest){
  if(string.IsNullOrEmpty(manifest))return false;
  return cloth.All(m=>{int layer=m.name.EndsWith("top",StringComparison.Ordinal)?1:0;var expected=manifest.Split(';').FirstOrDefault(r=>r.StartsWith(layer+":",StringComparison.Ordinal));var tex=m.GetTexture("_BaseMap");return expected!=null&&tex!=null&&expected.Substring(2)==TextureKey(tex);});
 }
 static void PortCopyClothTextures(GameObject old,GameObject next){
  if(!mpOwnedMaterials.TryGetValue(old.GetInstanceID(),out var a)||!mpOwnedMaterials.TryGetValue(next.GetInstanceID(),out var b))return;
  foreach(var mat in b.Where(m=>m!=null&&m.name.StartsWith("MP independent cloth ",StringComparison.Ordinal)&&m.HasProperty("_BaseMap"))){
   var src=a.FirstOrDefault(m=>m!=null&&m.name==mat.name&&m.HasProperty("_BaseMap"));
   var tex=src==null?null:src.GetTexture("_BaseMap");if(tex!=null)mat.SetTexture("_BaseMap",tex);
  }
 }
 static void PortStockCloth(GameObject go,Peer peer){
  var p=peer.pose;if(p==null)return;
  // First resolve the actual advertised native textures, including stock assets.
  ApplyNativeClothLook(go,p.native_cloth);
  if(!mpOwnedMaterials.TryGetValue(go.GetInstanceID(),out var owned))return;
  var outfit=ParseOutfit(p.native_outfit);
  if(outfit==null)return;
  var cloth=owned.Where(m=>m!=null&&m.name.StartsWith("MP independent cloth ",StringComparison.Ordinal)&&m.HasProperty("_BaseMap")).ToArray();
  if(cloth.Length==0)return;
  // Isolated native prefab fallback for stock-only outfits. Never apply to the local rider.
  if(outfit.mods.Length!=0||outfit.items.Any(i=>i.gear.Contains('/')||i.skin.Contains('/')||i.setup.Contains('/')))return;
  try{
   if(!portStockSources.TryGetValue(peer.id,out var s)){
    if(portStockFailed.Contains(peer.id)||portStockSources.Count>=7||StockTexturesMatch(cloth,p.native_cloth))return;
    var ghost=Object.FindObjectOfType<GhostSpawner>();if(ghost==null||ghost.prefab==null||ghost.snowboardPrefab==null||ghost.clothPrefab==null)return;
    var root=new GameObject("Community stock outfit source");
    s=new PortStockSource{root=root,readyAt=Time.realtimeSinceStartup+4};portStockSources[peer.id]=s;
    bool ski=outfit.items.Any(i=>i.gear.Equals("Skis",StringComparison.OrdinalIgnoreCase));
    var v=uh.Spawn(ski?ghost.prefab:ghost.snowboardPrefab,ghost.clothPrefab,root.transform,"Community stock outfit",ski);s.visual=v;
    if(v==null||v.xuj==null||!v.xuj.IsChildOf(root.transform))throw new InvalidOperationException("Native stock source not isolated");
    HidePortGear(root);
    var native=new gv{tmw=new Il2CppSystem.Collections.Generic.List<gw>()};
    foreach(var i in outfit.items)native.tmw.Add(new gw{tmx=i.gear,tmy=i.setup,tmz=i.skin,tna=i.hue,tnb=i.bag});
    v.irs(native);HidePortGear(root);L.LogInfo("PT_STOCK_SOURCE_STARTED items="+outfit.items.Length);return;
   }
   if(!s.ready){
    if(s.root==null){ReleaseStockSource(peer.id);return;}
    HidePortGear(s.root);
    if(Time.realtimeSinceStartup<s.readyAt)return;
    foreach(var manager in new[]{s.visual.xuz,s.visual.xva}){
     if(manager==null||!manager.transform.IsChildOf(s.root.transform)||manager.sxo==null||manager.sxr==null)continue;
     for(int j=0;j<Math.Min(manager.sxo.Count,manager.sxr.Count);j++){
      var piece=manager.sxo[j];var m=manager.sxr[j];if(piece==null||piece.tcv==null||m==null)continue;
      int layer=piece.tcv.tds;if(layer!=0&&layer!=1)continue;
      var tex=m.HasProperty("_BaseMap")?m.GetTexture("_BaseMap"):m.HasProperty("_MainTex")?m.GetTexture("_MainTex"):null;
      if(tex!=null)s.textures[layer]=tex;
     }
    }
    if(s.textures.Count==0&&Time.realtimeSinceStartup<s.readyAt+8)return;
    s.ready=true;s.root.SetActive(false);L.LogInfo("PT_STOCK_SOURCE_READY layers="+s.textures.Count);
    if(s.textures.Count==0){ReleaseStockSource(peer.id);portStockFailed.Add(peer.id);return;}
   }
   foreach(var m in cloth){
    int layer=m.name.EndsWith("top",StringComparison.Ordinal)?1:0;
    if(!s.textures.TryGetValue(layer,out var tex)||tex==null||m.GetTexture("_BaseMap")==tex)continue;
    // If a specific texture fingerprint was sent, refuse an unrelated stock material.
    var expected=p.native_cloth?.Split(';').FirstOrDefault(r=>r.StartsWith(layer+":",StringComparison.Ordinal));
    if(expected!=null&&expected.Substring(2)!=TextureKey(tex))continue;
    m.SetTexture("_BaseMap",tex);L.LogInfo("PT_STOCK_CLOTH_APPLIED layer="+layer);
   }
  }catch(Exception e){ReleaseStockSource(peer.id);portStockFailed.Add(peer.id);L.LogWarning("PT_STOCK_SOURCE_ERROR "+e.GetType().Name+" "+e.Message);}
 }
}
