using BepInEx.Logging;
using System.Reflection;

// Read-only CLR metadata observation, deferred to loaded Main.
// Do not install native Harmony patches or invoke candidates until G coordinates
// and verifies their actual submit, append and gameplay-input behavior.
internal static class PlaytestChatProbe {
 internal static void Scan(ManualLogSource? log){
  var game=typeof(EnvironmentManager).Assembly;
  foreach(var name in new[]{"bao","ServerBrowserMenu","ChatLineEvent","qm+Message"}){
   var type=game.GetType(name,false);
   if(type==null){log?.LogWarning("CHAT_PROBE_TYPE_MISSING "+name);continue;}
   var methods=type.GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly);
   foreach(var method in methods.Where(m=>m.Name is "Focus" or "Close" or "lel" or "noo" or "ldi" or "lef" or "leh" or "lee" or "nvr")){
    var args=string.Join(",",method.GetParameters().Select(p=>p.ParameterType.Name));
    log?.LogInfo("CHAT_PROBE_METADATA "+name+"."+method.Name+"("+args+")");
   }
   foreach(var prop in type.GetProperties().Where(p=>p.Name is "zrl" or "zqj" or "kind" or "name" or "text" or "wrj" or "wrk" or "wrl"))
    log?.LogInfo("CHAT_PROBE_PROPERTY "+name+"."+prop.Name+" "+prop.PropertyType.Name);
  }
  log?.LogInfo("CHAT_PROBE_METADATA_ONLY; no native hook installed");
 }
}
