using UnityEngine;
using Modio;
using Modio.Mods;
public sealed partial class MenuPlugin {
 const long PortGameId=14229;
 const long MaxDownloadBytes=128L*1024*1024,MaxSessionDownload=384L*1024*1024;
 static readonly HashSet<string> CosmeticTags=new(StringComparer.OrdinalIgnoreCase){"Clothes","Clothing","Skin","Skins","Gear","Models","Model","Accessories","Equipment","Cosmetics"};
 static readonly HashSet<string> ExcludedTags=new(StringComparer.OrdinalIgnoreCase){"Map","Maps","MoveSet","MoveSets","Pose","Poses","Script","Scripts","Plugin","Plugins","Code","Executable","Tweaks"};
 static readonly Queue<int> portDownloadQueue=new();
 static readonly HashSet<int> portDownloadSeen=new();
 static readonly Dictionary<int,string> portModStatus=new();
 static string PortModStatus(int id){
  if(RegistryHasMod(id))return "Installed";
  if(!visualOptions.mod_streaming)return "Streaming disabled";
  return portModStatus.TryGetValue(id,out var state)?state:"Not queued / limit reached";
 }
 static void SetPortModStatus(int id,string state){if(portDownloadSeen.Contains(id))portModStatus[id]=state;}
 static Il2CppSystem.Threading.Tasks.Task<Il2CppSystem.ValueTuple<Modio.Error,Mod>>? portCatalogTask;
 static Il2CppSystem.Threading.Tasks.Task<Modio.Error>? portInstallTask;
 static int portDownloadId; static Mod? portInstalling; static float portImportDeadline; static ModFileState? portLastFileState;
 static float portDownloadDeadline,nextDownloadTick;
 static long portRequestedBytes;
 static bool portCatalogAudit;
 static void StartCatalogAudit(int id){if(portCatalogTask!=null||portInstallTask!=null||portInstalling!=null)return;try{portDownloadId=id;portCatalogAudit=true;portCatalogTask=Mod.GetMod(new ModioId(id));portDownloadDeadline=Time.realtimeSinceStartup+20;}catch(Exception e){portCatalogAudit=false;L.LogWarning("PT_PORT_CATALOG_AUDIT_ERROR "+e.GetType().Name);}}
 static void QueueMissingPortMods(PortOutfit outfit){if(!visualOptions.mod_streaming)return;
  ReadPortRegistry();
  int missing=0;
  foreach(int id in outfit.mods){
   if(RegistryHasMod(id))continue;
   missing++;
   if(portDownloadSeen.Count<24&&portDownloadSeen.Add(id)){portDownloadQueue.Enqueue(id);SetPortModStatus(id,"Queued");}
  }
  L.LogInfo("PT_PORT_MOD_RESOLUTION requested="+outfit.mods.Length+" missing="+missing);
 }
 static bool PortModNeeded(int id)=>peerOutfits.Values.Any(raw=>ParseOutfit(raw)?.mods.Contains(id)==true);
 static void PortDownloadTick(){
  if(Time.realtimeSinceStartup<nextDownloadTick)return;nextDownloadTick=Time.realtimeSinceStartup+.25f;
  try{
   if(portInstallTask!=null){
    if(!portInstallTask.IsCompleted){
     if(Time.realtimeSinceStartup>=portDownloadDeadline){SetPortModStatus(portDownloadId,"Native request stalled; waiting");if(portDownloadDeadline!=float.PositiveInfinity)L.LogWarning("PT_PORT_TEMP_MOD_TIMEOUT id="+portDownloadId);portDownloadDeadline=float.PositiveInfinity;}
     return; // Native task is not cancellable here: never start a second install while pending.
    }
    if(portInstallTask.IsFaulted||portInstallTask.IsCanceled||!portInstallTask.Result.Equals(Modio.Error.None)){SetPortModStatus(portDownloadId,"Native request failed");L.LogWarning("PT_PORT_TEMP_MOD_REQUEST_FAILED id="+portDownloadId);portInstalling=null;}
    else{SetPortModStatus(portDownloadId,"Awaiting native import");portImportDeadline=Time.realtimeSinceStartup+120;L.LogInfo("PT_PORT_TEMP_MOD_REQUEST_ACCEPTED id="+portDownloadId+" awaiting native install");}
    portInstallTask=null;return;
   }
   if(portInstalling!=null){
    if(portImportDeadline>0){ReadPortRegistry();if(RegistryHasMod(portDownloadId)){SetPortModStatus(portDownloadId,"Installed");L.LogInfo("PT_PORT_NATIVE_IMPORT_READY id="+portDownloadId);portInstalling=null;portImportDeadline=0;portSkinRetry.Clear();portGearRetry.Clear();return;}var state=portInstalling.File?.State;if(state!=portLastFileState){portLastFileState=state;L.LogInfo("PT_PORT_NATIVE_INSTALL_STATE id="+portDownloadId+" state="+state);}if(Time.realtimeSinceStartup<portImportDeadline&&state!=ModFileState.FileOperationFailed)return;SetPortModStatus(portDownloadId,"Import unavailable / timed out");L.LogWarning("PT_PORT_NATIVE_IMPORT_UNAVAILABLE id="+portDownloadId); } portInstalling=null;portImportDeadline=0;return;
   }
   if(portCatalogTask!=null){
    if(!portCatalogTask.IsCompleted){if(Time.realtimeSinceStartup>=portDownloadDeadline){SetPortModStatus(portDownloadId,"Catalog timed out");L.LogWarning("PT_PORT_CATALOG_TIMEOUT id="+portDownloadId);portCatalogTask=null;portCatalogAudit=false;}return;}
    var task=portCatalogTask;portCatalogTask=null;
    if(task.IsFaulted||task.IsCanceled){SetPortModStatus(portDownloadId,"Catalog failed");portCatalogAudit=false;L.LogWarning("PT_PORT_CATALOG_FAILED id="+portDownloadId);return;}
    var result=task.Result;var mod=result.Item2;
    if(!result.Item1.Equals(Modio.Error.None)||mod==null||mod.LastModObject==null||mod.LastModObject.GameId!=PortGameId||(long)mod.Id!=portDownloadId){SetPortModStatus(portDownloadId,"Catalog rejected");portCatalogAudit=false;L.LogWarning("PT_PORT_CATALOG_REJECT id="+portDownloadId);return;}
    var tags=mod.Tags==null?Array.Empty<string>():mod.Tags.Where(t=>t!=null).Select(t=>t.ApiName??"").ToArray();
    L.LogInfo("PT_PORT_CATALOG id="+portDownloadId+" tags="+string.Join(",",tags.Select(t=>new string(t.Where(c=>!char.IsControl(c)).Take(64).ToArray()))));
    if(portCatalogAudit){portCatalogAudit=false;L.LogInfo("PT_PORT_CATALOG_AUDIT_PASS game="+mod.LastModObject.GameId+" bytes="+(mod.File?.ArchiveFileSize??0));return;}
    if(!visualOptions.mod_streaming||!PortModNeeded(portDownloadId)||RegistryHasMod(portDownloadId)){SetPortModStatus(portDownloadId,"Skipped (not needed or disabled)");return;}
    long size=mod.File?.ArchiveFileSize??0;
    long unpacked=mod.File?.FileSize??0;
    if(mod.IsMonetized||mod.File==null||mod.LastModObject.Visible!=1||mod.LastModObject.Status!=1||tags.Length==0||!tags.Any(t=>CosmeticTags.Contains(t))||tags.Any(t=>ExcludedTags.Contains(t))||!MultiplayerProtocol.MultiplayerQuality.CanReserveMod(size,unpacked,portRequestedBytes,PortModSizeLimit,PortModTotalLimit)){SetPortModStatus(portDownloadId,"Rejected by cosmetic policy or budget");L.LogWarning("PT_PORT_TEMP_MOD_POLICY_REJECT id="+portDownloadId);return;}
    portRequestedBytes+=Math.Max(size,unpacked);SetPortModStatus(portDownloadId,"Native download requested");
    var ids=new Il2CppSystem.Collections.Generic.List<ModioId>();ids.Add(mod.Id);
    // Native SDK temporary installation, not a permanent subscription. No peer-provided URL.
    portInstalling=mod;portImportDeadline=0;portLastFileState=null;portInstallTask=ModInstallationManagement.AddTemporaryMods(ids,1);
    portDownloadDeadline=Time.realtimeSinceStartup+45;L.LogInfo("PT_PORT_TEMP_MOD_REQUEST id="+portDownloadId+" bytes="+size);return;
   }
   if(visualOptions.mod_streaming&&portDownloadQueue.Count>0){
    portDownloadId=portDownloadQueue.Dequeue();ReadPortRegistry();
    if(RegistryHasMod(portDownloadId)||!PortModNeeded(portDownloadId)){SetPortModStatus(portDownloadId,"Skipped (not needed)");return;}
    portCatalogAudit=false;SetPortModStatus(portDownloadId,"Checking catalog");portCatalogTask=Mod.GetMod(new ModioId(portDownloadId));portDownloadDeadline=Time.realtimeSinceStartup+20;return;
   }
  }catch(Exception e){portCatalogTask=null;portInstallTask=null;portInstalling=null;portImportDeadline=0;portCatalogAudit=false;L.LogWarning("PT_PORT_MOD_PIPELINE_ERROR "+e.GetType().Name);}
 }
 static void ClearPortDownloads(){
  portDownloadQueue.Clear();portDownloadSeen.Clear();portModStatus.Clear();portCatalogTask=null;portCatalogAudit=false;
  // A native request may still be running after leave; retain its handle and charge
  // rather than allowing an overlapping request on the next join.
  if(portInstallTask==null&&portInstalling==null){portImportDeadline=0;portRequestedBytes=0;}
 }
}
