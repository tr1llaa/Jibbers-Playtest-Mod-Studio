using UnityEngine;
using System.Text.Json;
using System.Text;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
public sealed partial class MenuPlugin {
 sealed class PortOutfitItem{
  public string gear{get;set;}="";
  public string setup{get;set;}="";
  public string skin{get;set;}="";
  public float hue{get;set;}
  public float bag{get;set;}
 }
 sealed class PortOutfit{
  public int v{get;set;}=1;
  public PortOutfitItem[] items{get;set;}=Array.Empty<PortOutfitItem>();
  public int[] mods{get;set;}=Array.Empty<int>();
 }
 static string? portJoinOutfit;
 static readonly Regex OutfitId=new(@"\A(?:[A-Za-z0-9 _.-]{1,48}|(?:Mod|Cloth)/[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})\z",RegexOptions.CultureInvariant);
 static bool ValidOutfitId(string? s,bool empty=false)=>s!=null&&(empty&&s.Length==0||OutfitId.IsMatch(s));
 static bool ValidOutfitItem(PortOutfitItem? i)=>i!=null&&ValidOutfitId(i.gear)&&ValidOutfitId(i.setup,true)&&ValidOutfitId(i.skin,true)&&float.IsFinite(i.hue)&&float.IsFinite(i.bag)&&i.hue>=0&&i.hue<=1&&i.bag>=0&&i.bag<=1;
 static PortOutfit? ParseOutfit(string? manifest){
  if(string.IsNullOrEmpty(manifest)||Encoding.UTF8.GetByteCount(manifest)>3072)return null;
  try{
   var o=System.Text.Json.JsonSerializer.Deserialize<PortOutfit>(manifest);
   if(o==null||o.v!=1||o.items==null||o.items.Length<1||o.items.Length>24||o.items.Any(x=>!ValidOutfitItem(x))||o.items.Select(x=>x.gear).Distinct(StringComparer.Ordinal).Count()!=o.items.Length||o.mods==null||o.mods.Length>48||o.mods.Any(i=>i<=0)||o.mods.Distinct().Count()!=o.mods.Length)return null;
   return o;
  }catch(JsonException){return null;}
 }
 static string? CaptureJoinOutfit(){
  var outfit=LocalCloth()?.sxz;
  if(outfit==null||outfit.tmw==null)return null;
  var items=new List<PortOutfitItem>();
  foreach(var gear in outfit.tmw){
   if(gear==null)continue;
   var item=new PortOutfitItem{gear=gear.tmx??"",setup=gear.tmy??"",skin=gear.tmz??"",hue=gear.tna,bag=gear.tnb};
   if(!ValidOutfitItem(item)||items.Count>=24)return null;
   items.Add(item);
  }
  var mods=ResolveEquippedModIds(items);
  var result=System.Text.Json.JsonSerializer.Serialize(new PortOutfit{items=items.OrderBy(x=>x.gear,StringComparer.Ordinal).ToArray(),mods=mods});
  if(ParseOutfit(result)==null)return null;
  L.LogInfo("PT_PORT_JOIN_OUTFIT items="+items.Count+" bytes="+Encoding.UTF8.GetByteCount(result));
  return result;
 }
 static readonly Dictionary<string,string> peerOutfits=new();
 static void ObservePeerOutfit(Peer peer){
  string? raw=peer.pose?.native_outfit;
  if(raw==null||peerOutfits.ContainsKey(peer.id))return;
  var o=ParseOutfit(raw);if(o==null){peerOutfits[peer.id]="";return;}
  peerOutfits[peer.id]=raw;QueueMissingPortMods(o);
  int mods=o.items.SelectMany(x=>new[]{x.gear,x.skin}).Where(s=>s.StartsWith("Mod/")||s.StartsWith("Cloth/")).Distinct().Count();
  L.LogInfo("PT_PORT_REMOTE_OUTFIT items="+o.items.Length+" asset_ids="+mods+" numeric_mod_ids="+o.mods.Length);
 }
}
