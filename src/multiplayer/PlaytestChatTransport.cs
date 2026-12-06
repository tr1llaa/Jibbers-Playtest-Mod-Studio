using System.Net;
using System.Net.Sockets;
using System.Net.Security;
using System.Security.Authentication;
using System.Text;
using System.Text.Json;
using System.Globalization;
using UnityEngine;

// Separate request/response channel. Never writes to the movement stream or official chat.
public sealed partial class MenuPlugin {
 sealed record ChatLine(long Id,string Kind,string Name,string Text);
 sealed record ChatReply(string Type,long Ack,ChatLine[] Lines,bool Gap);
 static ClothSession? chatSession;
 static Task<ChatReply>? chatTask;
 static bool chatSending,chatAvailable;
 static long chatAfter,chatSeq;
 static string? chatPending;
 static float chatNext;
 static readonly List<ChatLine> chatLines=new();
 static string chatStatus="Community chat unavailable";
 internal static bool ChatConnected {
  get {lock(mpLock)return mpConnectedHash!=null&&mpClothSession!=null&&!mpClothSession.ct.IsCancellationRequested;}
 }
 internal static bool ChatReady=>chatAvailable&&ChatConnected;
 internal static string ChatStatus=>chatStatus;
 internal static long ChatHistoryVersion=>chatAfter;
 internal static string[] ChatHistory()=>chatLines.Select(l=>l.Kind switch{
  "joined"=>l.Name+" joined the session",
  "left"=>l.Name+" left the session",
  _=>l.Name+": "+l.Text
 }).ToArray();
 internal static bool ChatQueue(string text){
  text=text.Trim();
  if(!ChatReady||chatPending!=null)return false;
  if(text.Length==0||text.Length>240||text.EnumerateRunes().Any(r=>Rune.GetUnicodeCategory(r) is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.Surrogate or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator)){
   chatStatus="Enter 1–240 printable characters";return false;
  }
  chatPending=text;chatStatus="Sending…";chatNext=0;return true;
 }
 static async Task<ChatReply> ChatRequest(ClothSession session,long after,long seq,string? text){
  using var timeout=CancellationTokenSource.CreateLinkedTokenSource(session.ct);timeout.CancelAfter(5000);
  var ct=timeout.Token;
  using var tcp=new TcpClient();await tcp.ConnectAsync(session.endpoint.Host,session.endpoint.Port,ct);
  using var ssl=new SslStream(tcp.GetStream(),false,(_,cert,_,errors)=>MpVerify(cert,errors,session.endpoint.Pin));
  await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions{TargetHost=session.endpoint.Host,EnabledSslProtocols=SslProtocols.Tls12|SslProtocols.Tls13},ct);
  if(text==null)await MpSend(ssl,new{type="chat-poll",version=1,token=session.token,id=session.id,asset_key=session.key,after},ct);
  else await MpSend(ssl,new{type="chat-send",version=1,token=session.token,id=session.id,asset_key=session.key,message_id=seq,text},ct);
  using var reply=await new MpReader(ssl).Read(ct);
  var r=reply.RootElement;string type=r.GetProperty("type").GetString()??"";
  if(type=="chat-ack")return new(type,r.GetProperty("message_id").GetInt64(),Array.Empty<ChatLine>(),false);
  if(type=="chat-wait"||type=="error")return new(type,0,Array.Empty<ChatLine>(),false);
  if(type!="chat-events"||text!=null)throw new IOException("Invalid chat response");
  var arr=r.GetProperty("events");if(arr.GetArrayLength()>8)throw new IOException("Invalid chat page");
  var rows=new List<ChatLine>();long last=after;
  foreach(var e in arr.EnumerateArray()){
   long id=e.GetProperty("id").GetInt64();string kind=e.GetProperty("kind").GetString()??"",name=e.GetProperty("name").GetString()??"",body=e.GetProperty("text").GetString()??"";
   if(id<=last||id>9007199254740991L||kind is not ("joined" or "left" or "message")||name.Length is <1 or >24||name.Any(c=>!((c>='A'&&c<='Z'||c>='a'&&c<='z'||c>='0'&&c<='9')||c==' '||c=='_'||c=='-'))||body.Length>1440)throw new IOException("Invalid chat event");
   // Only the fallback plain-text renderer decodes entities; never pass this to rich text.
   rows.Add(new(id,kind,name,WebUtility.HtmlDecode(body)));last=id;
  }
  return new(type,0,rows.ToArray(),r.GetProperty("gap").GetBoolean());
 }
 internal static void ChatReset(){
  if(chatTask!=null)_=chatTask.ContinueWith(t=>{_=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
  chatTask=null;chatSession=null;chatLines.Clear();chatPending=null;chatAfter=0;chatSeq=1;chatNext=0;chatAvailable=false;chatStatus="Community chat unavailable";
 }
 internal static void ChatTick(){
  ClothSession? session;lock(mpLock)session=mpConnectedHash==null?null:mpClothSession;
  if(session?.ct.IsCancellationRequested==true)session=null;
  if(!ReferenceEquals(session,chatSession)){ChatReset();chatSession=session;}
  if(session==null)return;
  float now=Time.realtimeSinceStartup;
  if(chatTask?.IsCompleted==true){
   var t=chatTask;chatTask=null;
   if(!t.IsCompletedSuccessfully){_=t.Exception;chatStatus="Chat connection interrupted; retrying";chatNext=now+2;}
   else{
    var result=t.Result;
    if(result.Type=="chat-events"&&!chatSending){
     chatAvailable=true;
     if(result.Gap)chatStatus="Older chat history expired";
     else chatStatus="Community room chat";
     foreach(var row in result.Lines){if(row.Id<=chatAfter)continue;chatLines.Add(row);chatAfter=row.Id;}
     if(chatLines.Count>64)chatLines.RemoveRange(0,chatLines.Count-64);
     chatNext=now+(result.Lines.Length==8?.4f:1.25f);
    }else if(result.Type=="chat-ack"&&chatSending&&result.Ack==chatSeq){
     chatPending=null;chatSeq++;chatStatus="Message sent";chatNext=now;
    }else if(result.Type=="chat-wait"){chatStatus="Chat rate limited; retrying";chatNext=now+2;}
    else if(result.Type=="error"){
     if(chatSending){chatPending=null;chatStatus="Message rejected";chatNext=now+1;}
     else{chatAvailable=false;chatStatus="Relay does not offer chat";chatNext=now+10;}
    }else{chatStatus="Unexpected chat response";chatNext=now+2;}
   }
  }
  if(chatTask!=null||now<chatNext)return;
  var pending=chatAvailable?chatPending:null;chatSending=pending!=null;
  long after=chatAfter,seq=chatSeq;
  chatTask=Task.Run(()=>ChatRequest(session,after,seq,pending));
 }
}
