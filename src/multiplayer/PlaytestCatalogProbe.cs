using UnityEngine;
using Modio.Mods;
public sealed partial class MenuPlugin {
 static Il2CppSystem.Threading.Tasks.Task<Il2CppSystem.ValueTuple<Modio.Error,ModioPage<Mod>>>? portSearch;
 static float portSearchDeadline;
 static string SearchTrigger=>Path.Combine(BepInEx.Paths.ConfigPath,"JibbersPortCatalogSearch.once");
 static void PortSearchTick(){
  try{
   if(portSearch!=null){
    if(!portSearch.IsCompleted){if(Time.realtimeSinceStartup>portSearchDeadline){portSearch=null;L.LogWarning("PT_PORT_SEARCH_TIMEOUT");}return;}
    var t=portSearch;portSearch=null;
    if(t.IsFaulted||t.IsCanceled||!t.Result.Item1.Equals(Modio.Error.None)||t.Result.Item2==null){L.LogWarning("PT_PORT_SEARCH_FAILED");return;}
    ReadPortRegistry(true);int n=0;
    foreach(var m in t.Result.Item2.Data){
     if(m==null||m.LastModObject==null||m.LastModObject.GameId!=PortGameId||RegistryHasMod((int)(long)m.Id)||m.File==null||m.IsMonetized)continue;
     if(++n>12)break;
     L.LogInfo("PT_PORT_SEARCH_CANDIDATE id="+(long)m.Id+" name="+new string((m.Name??"").Where(c=>!char.IsControl(c)).Take(80).ToArray())+" bytes="+m.File.ArchiveFileSize+" tags="+string.Join(",",m.Tags.Select(x=>x.ApiName)));
    }
    L.LogInfo("PT_PORT_SEARCH_DONE candidates="+Math.Min(n,12));return;
   }
   if(!File.Exists(SearchTrigger))return;
   File.Delete(SearchTrigger);
   var f=new ModSearchFilter(0,30);f.AddTag("Skin");f.AddSearchPhrase("Hoodie");
   portSearch=Mod.GetMods(f);portSearchDeadline=Time.realtimeSinceStartup+20;
  }catch(Exception e){portSearch=null;L.LogWarning("PT_PORT_SEARCH_ERROR "+e.GetType().Name+" "+e.Message);}
 }
}
