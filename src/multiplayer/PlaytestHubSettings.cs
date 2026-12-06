// Unified settings rows use the existing validated persistence and bounds.
public sealed partial class MenuPlugin {
 static IReadOnlyList<PlaytestHubBridge.Row> HubSettings(){
  PlaytestHubBridge.Row Toggle(string name,bool enabled,Action a)=>new(name,enabled?"ON":"OFF",()=>{a();SaveVisualOptions();});
  PlaytestHubBridge.Row Number(string name,string value,Action down,Action up)=>new(name,value,()=>{up();SaveVisualOptions();}){Decrease=()=>{down();SaveVisualOptions();}};
  return new[]{
   Toggle("Distance detail",visualOptions.distance_detail,()=>visualOptions.distance_detail=!visualOptions.distance_detail),
   Number("Full detail distance",visualOptions.full_detail_distance+" m",()=>visualOptions.full_detail_distance=Math.Max(5,visualOptions.full_detail_distance-5),()=>{visualOptions.full_detail_distance=Math.Min(100,visualOptions.full_detail_distance+5);visualOptions.low_detail_distance=Math.Max(visualOptions.low_detail_distance,visualOptions.full_detail_distance);}),
   Number("Full detail riders",visualOptions.full_detail_players.ToString(),()=>visualOptions.full_detail_players=Math.Max(1,visualOptions.full_detail_players-1),()=>visualOptions.full_detail_players=Math.Min(7,visualOptions.full_detail_players+1)),
   Number("Low detail distance",visualOptions.low_detail_distance+" m",()=>visualOptions.low_detail_distance=Math.Max(visualOptions.full_detail_distance,visualOptions.low_detail_distance-5),()=>visualOptions.low_detail_distance=Math.Min(250,visualOptions.low_detail_distance+5)),
   Number("Shadow distance",visualOptions.shadow_distance+" m",()=>visualOptions.shadow_distance=Math.Max(0,visualOptions.shadow_distance-5),()=>visualOptions.shadow_distance=Math.Min(200,visualOptions.shadow_distance+5)),
   Toggle("Mod streaming",visualOptions.mod_streaming,()=>{visualOptions.mod_streaming=!visualOptions.mod_streaming;if(visualOptions.mod_streaming)foreach(var raw in peerOutfits.Values){var o=ParseOutfit(raw);if(o!=null)QueueMissingPortMods(o);}}),
   Number("Per-mod size limit",visualOptions.mod_size_mb+" MB",()=>visualOptions.mod_size_mb=Math.Max(8,visualOptions.mod_size_mb-8),()=>visualOptions.mod_size_mb=Math.Min(128,visualOptions.mod_size_mb+8)),
   Number("Total download limit",visualOptions.mod_total_mb+" MB",()=>visualOptions.mod_total_mb=Math.Max(64,visualOptions.mod_total_mb-64),()=>visualOptions.mod_total_mb=Math.Min(1024,visualOptions.mod_total_mb+64)),
   Toggle("Nameplates",visualOptions.nameplates,()=>visualOptions.nameplates=!visualOptions.nameplates),
   Toggle("Auto rejoin",visualOptions.auto_reconnect,()=>visualOptions.auto_reconnect=!visualOptions.auto_reconnect)
  };
 }
}
