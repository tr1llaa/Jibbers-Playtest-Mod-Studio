using UnityEngine;

// Staging-only adapter: no extra plugin dependency, no game/network operations.
// External providers retain priority in HubData; fallback is read-only when unavailable.
public sealed partial class MenuPlugin {
 static Type? integrationGraphics;
 static string[] integrationPeerIds=Array.Empty<string>();
 static PlaytestHubBridge.Row[] integrationPlayerRows=Array.Empty<PlaytestHubBridge.Row>();
 static float integrationPlayerNext;
 static Type? IntegrationGraphicsApi(){
  var api=integrationGraphics;
  if(api==null){
   api=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a=>a.GetName().Name=="JibbersPlaytestSkybox")?.GetType("JibbersGraphics.GraphicsApi",false);
   if(api==null||api.GetField("Version")?.GetRawConstantValue() is not int version||version!=1)return null;
   integrationGraphics=api;
  }
  return api.GetProperty("IsAvailable")?.GetValue(null) is true?api:null;
 }
 static object? IntegrationSnapshot(Type api)=>api.GetMethod("Snapshot",Type.EmptyTypes)?.Invoke(null,null);
 static string IntegrationValue(object? snapshot,string field,string fallback="Waiting for sample"){
  var value=snapshot?.GetType().GetProperty(field)?.GetValue(snapshot);
  return value is double d&&double.IsFinite(d)?d.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture):value?.ToString()??fallback;
 }
 static void IntegrationAction(Type api,string method,params object[] args){
  if(IntegrationGraphicsApi()!=api){browserHint="Graphics provider unavailable";return;}
  var result=api.GetMethod(method)?.Invoke(null,args);
  browserHint=result is true?"Request accepted; check graphics status":"Graphics request unavailable; try F8";
 }
 static IReadOnlyList<PlaytestHubBridge.Row>? IntegrationRows(string page,Peer[] peers){
  if(page=="Players"){
   var ids=peers.Select(p=>p.id).ToArray();
   float now=Time.realtimeSinceStartup;
   if(!ids.SequenceEqual(integrationPeerIds)||now>=integrationPlayerNext){
    integrationPlayerRows=peers.Select(p=>new PlaytestHubBridge.Row(p.name,QualityPlayerStatus(p))).ToArray();
    integrationPeerIds=ids;integrationPlayerNext=now+2;
   }
   var rows=integrationPlayerRows.ToList();
   rows.Add(new("Auto rejoin",visualOptions.auto_reconnect?"ON — toggle":"OFF — toggle",()=>{
    visualOptions.auto_reconnect=!visualOptions.auto_reconnect;SaveVisualOptions();
   }));
   return rows;
  }
  if(page=="Chat"){
   return new[]{new PlaytestHubBridge.Row("Community chat",!PlaytestChatPlugin.OverlayAvailable?"Disabled / unavailable":ChatConnected?ChatStatus:"Join a community session first"),
    new PlaytestHubBridge.Row("Fallback chat",PlaytestChatPlugin.OverlayAvailable&&ChatConnected?"Close F7, then press F10":"Available only with opt-in and live session"),
    new PlaytestHubBridge.Row("Native chat","Independent; native interception is not enabled")};
  }
  if(page is not ("Graphics" or "Performance"))return null;
  var api=IntegrationGraphicsApi();
  if(api==null)return null; // Original hub explains F8 / unavailable.
  var snapshot=IntegrationSnapshot(api);
  var studio=new PlaytestHubBridge.Row("Open Sky Studio","Sky presets, filters, custom panoramas",()=>{
   if(IntegrationGraphicsApi()!=api){browserHint="Graphics provider unavailable";return;}
   HubCloseForOverlay();IntegrationAction(api,"OpenStudio");
  });
  if(page=="Graphics")return new[]{studio,
   new PlaytestHubBridge.Row("Sky",IntegrationValue(snapshot,"SkyState")),
   new PlaytestHubBridge.Row("Filter",IntegrationValue(snapshot,"FilterState"))};
  var result=new List<PlaytestHubBridge.Row>{
   new("Current preset",IntegrationValue(snapshot,"Preset")+" / "+IntegrationValue(snapshot,"Status")),
   new("Frame sampling", "FPS "+IntegrationValue(snapshot,"Fps","—")+" / p95 ms "+IntegrationValue(snapshot,"P95Ms","—")),
   new("Restore pending",IntegrationValue(snapshot,"RestorePending")),
  };
  var presetType=api.Assembly.GetType("JibbersGraphics.GraphicsPreset",false);
  if(presetType?.IsEnum==true&&api.GetMethod("SetPreset",new[]{presetType})!=null){
   foreach(string preset in new[]{"Native","Balanced","Potato"}){
    var value=Enum.Parse(presetType,preset);
    result.Add(new("Use "+preset,"Local render settings; verify status after applying",()=>IntegrationAction(api,"SetPreset",value)));
   }
  }
  result.Add(new("Reset benchmark","Clear rolling frame samples",()=>IntegrationAction(api,"ResetBenchmark")));
  result.Add(studio);
  return result;
 }
}
