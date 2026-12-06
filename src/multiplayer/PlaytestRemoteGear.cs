using UnityEngine;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using System.Text.Json;
using Object=UnityEngine.Object;
public sealed partial class MenuPlugin {
 sealed class PortGearSource{
  public GameObject root=null!;public uh visual=null!;
  public float readyAt;public bool ready;
  public readonly Dictionary<uint,(Mesh mesh,Il2CppReferenceArray<Material> mats)> templates=new();
  public readonly HashSet<int> boundRenderers=new();
 }
 static readonly Dictionary<int,PortGearSource> portGearSources=new();
 static readonly Dictionary<int,float> portGearRetry=new();
 static bool PortOwnedAsset(string? rel,PortOutfit outfit){
  if(rel==null)return false;
  return SafeLocalConfig(rel)!=null&&portFileOwners.TryGetValue(rel,out var ids)&&ids.Any(id=>outfit.mods.Contains(id));
 }
 static bool PortGearMatchesConfig(PortOutfitItem i,PortOutfit outfit){
  var config=GearConfigPath(i);
  if(!PortOwnedAsset(config,outfit))return false;
  if(i.skin.StartsWith("Mod/")&&!PortOwnedAsset(SkinConfigPath(i),outfit))return false;
  try{
   string p=SafeLocalConfig(config)!;if(new FileInfo(p).Length>65536)return false;
   using var d=JsonDocument.Parse(File.ReadAllText(p));
   return d.RootElement.GetProperty("id").GetString()==AssetGuid(i.gear,"Mod/");
  }catch{return false;}
 }
 static void HidePortGear(GameObject root){
  foreach(var r in root.GetComponentsInChildren<Renderer>(true))if(r!=null)r.forceRenderingOff=true;
  foreach(var c in root.GetComponentsInChildren<Collider>(true))if(c!=null)c.enabled=false;
 }
 static void PortGearTick(GameObject go,Peer peer){
  if(go==null||peer.pose?.native_outfit==null)return;
  int id=go.GetInstanceID();
  try{
   if(portGearSources.TryGetValue(id,out var source)){
    if(source.root==null){ReleasePortGear(id);return;}
    if(!source.ready){
     HidePortGear(source.root);
     if(Time.realtimeSinceStartup<source.readyAt)return;
     var gear=source.visual.beor;
     if(gear?.tlj!=null)foreach(var entry in gear.tlj){
      var item=entry.Item2;if(item==null||!item.transform.IsChildOf(source.root.transform))continue;
      foreach(var f in item.GetComponentsInChildren<MeshFilter>(true)){
       if(f==null||f.sharedMesh==null||f.sharedMesh.vertexCount<1||f.sharedMesh.vertexCount>200000)continue;
       var r=f.GetComponent<MeshRenderer>();if(r==null||r.sharedMaterials.Length==0||r.sharedMaterials.Length>16)continue;
       source.templates.TryAdd(MpMeshIdentity(f.sharedMesh),(f.sharedMesh,r.sharedMaterials));
      }
     }
     source.ready=true;source.root.SetActive(false);
     if(source.templates.Count==0){ReleasePortGear(id);portGearRetry[id]=Time.realtimeSinceStartup+30;return;}
     if(mpMissingEquipment.ContainsKey(id))mpMissingEquipment[id]=0;
     L.LogInfo("PT_PORT_GEAR_TEMPLATES_READY meshes="+source.templates.Count);
    }
    if(mpOwnedMaterials.TryGetValue(id,out var owned))foreach(var r in go.GetComponentsInChildren<MeshRenderer>(true)){
     if(r==null||source.boundRenderers.Contains(r.GetInstanceID()))continue;
     var f=r.GetComponent<MeshFilter>();if(f==null||f.sharedMesh==null||!source.templates.TryGetValue(MpMeshIdentity(f.sharedMesh),out var template))continue;
     r.sharedMaterials=MpCloneMaterials(template.mats,owned);source.boundRenderers.Add(r.GetInstanceID());
     L.LogInfo("PT_PORT_REMOTE_GEAR_MATERIAL_APPLIED mesh="+f.sharedMesh.name);
    }
    return;
   }
   if(portGearRetry.TryGetValue(id,out var at)&&Time.realtimeSinceStartup<at)return;
   portGearRetry[id]=Time.realtimeSinceStartup+5;
   var outfit=ParseOutfit(peer.pose.native_outfit);if(outfit==null)return;
   var items=outfit.items.Where(i=>i.gear.StartsWith("Mod/")).ToArray();if(items.Length==0)return;
   ReadPortRegistry();if(items.Any(i=>!PortGearMatchesConfig(i,outfit)))return;
   if(portGearSources.Count>=7)return;
   var ghost=Object.FindObjectOfType<GhostSpawner>();if(ghost==null||ghost.clothPrefab==null||ghost.snowboardPrefab==null)return;
   var root=new GameObject("Community native gear template");
   source=new PortGearSource{root=root,readyAt=Time.realtimeSinceStartup+4};portGearSources[id]=source;
   var native=uh.Spawn(ghost.snowboardPrefab,ghost.clothPrefab,root.transform,"Community native gear template",false);
   source.visual=native;
   if(native==null||native.xuj==null||!native.xuj.IsChildOf(root.transform)||native.beor==null||!native.beor.transform.IsChildOf(root.transform))throw new InvalidOperationException("Native gear template not isolated");
   HidePortGear(root);
   var gearOutfit=new gv{tmw=new Il2CppSystem.Collections.Generic.List<gw>()};
   foreach(var i in items)gearOutfit.tmw.Add(new gw{tmx=i.gear,tmy=i.setup,tmz=i.skin,tna=i.hue,tnb=i.bag});
   native.beor.Apply(gearOutfit,false);HidePortGear(root);
   L.LogInfo("PT_PORT_GEAR_TEMPLATE_STARTED models="+items.Length);
  }catch(Exception e){ReleasePortGear(id);portGearRetry[id]=Time.realtimeSinceStartup+30;L.LogWarning("PT_PORT_GEAR_TEMPLATE_ERROR "+e.GetType().Name+" "+e.Message);}
 }
 static bool PortGearTemplate(GameObject go,uint key,out Mesh mesh,out Il2CppReferenceArray<Material> mats){
  if(portGearSources.TryGetValue(go.GetInstanceID(),out var s)&&s.ready&&s.templates.TryGetValue(key,out var t)&&t.mesh!=null){mesh=t.mesh;mats=t.mats;return true;}
  mesh=null!;mats=null!;return false;
 }
 static void ReleasePortGear(int id){
  portGearRetry.Remove(id);if(!portGearSources.Remove(id,out var source))return;
  try{if(source.visual!=null&&uh.xtf!=null&&uh.xtf.Contains(source.visual))uh.xtf.Remove(source.visual);}catch{}
  if(source.root!=null){source.root.SetActive(false);Object.Destroy(source.root);}
  L.LogInfo("PT_PORT_GEAR_TEMPLATE_REMOVED");
 }
}
