using UnityEngine;
using Object=UnityEngine.Object;
public sealed partial class MenuPlugin {
 static GameObject? portGearProbeRoot;
 static uh? portGearProbeVisual;
 static float portGearProbeAt;
 static string GearProbeTrigger=>Path.Combine(BepInEx.Paths.ConfigPath,"JibbersPortGearProbe.once");
 static void PortGearProbeTick(){
  try{
   if(portGearProbeRoot!=null){
    foreach(var r in portGearProbeRoot.GetComponentsInChildren<Renderer>(true))if(r!=null)r.forceRenderingOff=true;
    if(Time.realtimeSinceStartup<portGearProbeAt)return;
    var gear=portGearProbeVisual?.beor;
    int count=gear?.tlj?.Count??0;
    L.LogInfo("PT_PORT_GEAR_PROBE_RESULT instances="+count);
    if(gear?.tlj!=null)foreach(var entry in gear.tlj){
     var go=entry.Item2;
     if(go==null||!go.transform.IsChildOf(portGearProbeRoot.transform))continue;
     var names=go.GetComponentsInChildren<MeshFilter>(true).Where(x=>x!=null&&x.sharedMesh!=null).Select(x=>x.sharedMesh.name+":"+x.sharedMesh.vertexCount);
     L.LogInfo("PT_PORT_GEAR_PROBE_ITEM "+entry.Item1+" meshes="+string.Join(",",names));
    }
    ClearPortGearProbe();return;
   }
   if(!File.Exists(GearProbeTrigger))return;
   var g=Object.FindObjectOfType<GhostSpawner>();var local=LocalCloth()?.sxz;
   if(g==null||local?.tmw==null||g.prefab==null||g.clothPrefab==null)return;
   File.Delete(GearProbeTrigger);
   var outfit=new gv{tmw=new Il2CppSystem.Collections.Generic.List<gw>()};
   foreach(var item in local.tmw){
    if(item==null||item.tmx==null||item.tmx.StartsWith("Cloth/"))continue;
    outfit.tmw.Add(new gw{tmx=item.tmx,tmy=item.tmy,tmz=item.tmz,tna=item.tna,tnb=item.tnb});
   }
   var root=new GameObject("Community isolated gear probe");portGearProbeRoot=root;
   var controller=MpFindRider()?.GetComponentInParent<RagdollController>();
   bool ski=controller!=null&&controller.GetComponentsInChildren<SegmentSki>(false).Length==2;
   var v=uh.Spawn(ski?g.prefab:g.snowboardPrefab,g.clothPrefab,root.transform,"Community isolated gear probe",ski);
   portGearProbeVisual=v;
   if(v==null||v.xuj==null||!v.xuj.IsChildOf(root.transform)||v.beor==null||!v.beor.transform.IsChildOf(root.transform))throw new InvalidOperationException("Native gear source not isolated");
   foreach(var c in root.GetComponentsInChildren<Collider>(true))if(c!=null)c.enabled=false;
   foreach(var r in root.GetComponentsInChildren<Renderer>(true))if(r!=null)r.forceRenderingOff=true;
   v.beor.Apply(outfit,false);
   foreach(var r in root.GetComponentsInChildren<Renderer>(true))if(r!=null)r.forceRenderingOff=true;
   portGearProbeAt=Time.realtimeSinceStartup+4;
   L.LogInfo("PT_PORT_GEAR_PROBE_STARTED requested="+outfit.tmw.Count);
  }catch(Exception e){L.LogWarning("PT_PORT_GEAR_PROBE_ERROR "+e.GetType().Name+" "+e.Message);ClearPortGearProbe();}
 }
 static void ClearPortGearProbe(){
  try{if(portGearProbeVisual!=null&&uh.xtf!=null&&uh.xtf.Contains(portGearProbeVisual))uh.xtf.Remove(portGearProbeVisual);}catch{}
  if(portGearProbeRoot!=null){portGearProbeRoot.SetActive(false);Object.Destroy(portGearProbeRoot);}
  portGearProbeVisual=null;portGearProbeRoot=null;
 }
}
