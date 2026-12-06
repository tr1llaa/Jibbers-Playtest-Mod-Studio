using BepInEx.Logging;
using HarmonyLib;
using System.Reflection;

// Metadata-confirmed candidate signatures from Steam app 4397910 build 26701377.
// Observation only: do not route, suppress, invoke, or mutate native chat yet.
internal sealed class PlaytestChatProbe {
 readonly Harmony harmony=new("local.jibbers.playtest.textchat.probe");
 readonly ManualLogSource log;
 static ManualLogSource? sink;
 static int hits;
 public PlaytestChatProbe(ManualLogSource log){this.log=log;}
 public void Start(){
  sink=log;hits=0;
  var chat=AccessTools.TypeByName("bao");
  var browser=typeof(ServerBrowserMenu);
  foreach(var name in new[]{"ldi","lef","leh","lee","nvr"})Attach(chat,name,new[]{typeof(string)});
  Attach(chat,"lel",new[]{typeof(ChatLineEvent)});
  Attach(chat,"Focus",Type.EmptyTypes);Attach(chat,"Close",Type.EmptyTypes);
  Attach(browser,"noo",new[]{typeof(ChatLineEvent)});
  log.LogInfo("PLAYTEST_CHAT_PROBE_OBSERVE_ONLY");
 }
 void Attach(Type? type,string name,Type[] args){
  if(type==null)return;
  var method=AccessTools.DeclaredMethod(type,name,args);
  if(method==null||method.ReturnType!=typeof(void)||method.IsStatic){log.LogWarning("CHAT_PROBE_SIGNATURE_MISMATCH "+type.Name+"."+name);return;}
  try{
   harmony.Patch(method,prefix:new HarmonyMethod(typeof(PlaytestChatProbe),nameof(Observe)));
   log.LogInfo("CHAT_PROBE_ATTACHED "+type.Name+"."+name);
  }catch(Exception ex){log.LogWarning("CHAT_PROBE_UNAVAILABLE "+type.Name+"."+name+" "+ex.GetType().Name);}
 }
 static void Observe(MethodBase __originalMethod){
  // No args, text, names, session ids or credentials; bounded trace only.
  int n=Interlocked.Increment(ref hits);
  if(n<=100)try{sink?.LogInfo("CHAT_PROBE_HIT "+n+" "+__originalMethod.DeclaringType?.Name+"."+__originalMethod.Name);}catch{}
 }
 public void Stop(){harmony.UnpatchSelf();sink=null;}
}
