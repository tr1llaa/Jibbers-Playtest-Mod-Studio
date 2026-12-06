using System.Net.Sockets;
using System.Net.Security;
using System.Security.Authentication;
using System.Text.Json;
public sealed partial class MenuPlugin {
 sealed record PortAuth(string Token,string Name,DateTime Expires);
 static readonly SemaphoreSlim portAuthGate=new(1,1);
 static PortSettings? portAuthOwner;
 static PortAuth? portAuth;
 static bool PortValidEndpoint(PortSettings s,bool testOnly=false){
  if(s.host==null||s.pin_sha256==null||s.invite==null||s.pin_sha256.Length!=64||!s.pin_sha256.All(Uri.IsHexDigit)||s.port<1||s.port>65535||s.seconds<10||s.seconds>3600)return false;
  if(testOnly&&(s.host!="127.0.0.1"||s.port!=21762||s.seconds>300))return false;
  if(!testOnly&&!((s.host=="127.0.0.1"&&s.port==21762)||(s.host=="45.151.153.75"&&s.port==47650&&s.pin_sha256.Equals("917346D193FF2F5C755389DFC5ABCAA2148A8FAE07E744FDA6ED91A5A15D116A",StringComparison.OrdinalIgnoreCase))))return false;
  if(s.host=="45.151.153.75"&&s.port==47650)return s.name!=null&&System.Text.RegularExpressions.Regex.IsMatch(s.name,@"\A[A-Za-z0-9 _-]{1,24}\z");
  return s.invite.Length==43&&s.invite.All(c=>((c>='a'&&c<='z')||(c>='A'&&c<='Z')||(c>='0'&&c<='9'))||c=='-'||c=='_');
 }
 static async Task<PortAuth> EnsurePortAuth(PortSettings settings,CancellationToken ct){
  await portAuthGate.WaitAsync(ct);
  try{
   if(ReferenceEquals(portAuthOwner,settings)&&portAuth!=null&&DateTime.UtcNow<portAuth.Expires.AddSeconds(-10))return portAuth;
   if(!PortValidEndpoint(settings))throw new IOException("Invalid beta endpoint");
   if(settings.host=="45.151.153.75"&&settings.port==47650)return new PortAuth("",settings.name,DateTime.UtcNow.AddHours(1));
   using var tcp=new TcpClient();await tcp.ConnectAsync(settings.host,settings.port,ct);
   using var ssl=new SslStream(tcp.GetStream(),false,(_,cert,_,errors)=>MpVerify(cert,errors,settings.host,settings.pin_sha256.ToUpperInvariant()));
   await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions{TargetHost=settings.host,EnabledSslProtocols=SslProtocols.Tls12|SslProtocols.Tls13},ct);
   await MpSend(ssl,new{type="community-enroll",version=1,invite=settings.invite},ct);
   using var reply=await new MpReader(ssl).Read(ct);
   var r=reply.RootElement;if(r.GetProperty("type").GetString()!="community-session")throw new IOException("Enrollment rejected");
   var token=r.GetProperty("token").GetString();var name=r.GetProperty("name").GetString();int ttl=r.GetProperty("expires_in").GetInt32();
   if(token==null||token.Length!=43||!token.All(c=>((c>='a'&&c<='z')||(c>='A'&&c<='Z')||(c>='0'&&c<='9'))||c=='-'||c=='_')||name==null||name.Length<1||name.Length>24||name.Any(c=>!((c>='a'&&c<='z')||(c>='A'&&c<='Z')||(c>='0'&&c<='9'))&&c!=' '&&c!='_'&&c!='-')||ttl<1||ttl>3600)throw new IOException("Invalid community session");
   portAuthOwner=settings;return portAuth=new PortAuth(token,name,DateTime.UtcNow.AddSeconds(ttl));
  }finally{portAuthGate.Release();}
 }
 static async Task<MpRoom[]> FetchPortRooms(PortSettings settings,CancellationToken ct){
  using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(12));
  var auth=await EnsurePortAuth(settings,timeout.Token);
  using var tcp=new TcpClient();await tcp.ConnectAsync(settings.host,settings.port,timeout.Token);
  using var ssl=new SslStream(tcp.GetStream(),false,(_,cert,_,errors)=>MpVerify(cert,errors,settings.host,settings.pin_sha256.ToUpperInvariant()));
  await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions{TargetHost=settings.host,EnabledSslProtocols=SslProtocols.Tls12|SslProtocols.Tls13},timeout.Token);
  await MpSend(ssl,new{type="sessions",version=1,token=auth.Token},timeout.Token);
  using var reply=await new MpReader(ssl).Read(timeout.Token);
  if(reply.RootElement.GetProperty("type").GetString()!="sessions")throw new IOException("Invalid session list");
  var rooms=System.Text.Json.JsonSerializer.Deserialize<MpRoom[]>(reply.RootElement.GetProperty("rooms").GetRawText())??Array.Empty<MpRoom>();
  return rooms.Where(r=>r!=null&&r.map!=null&&r.map_id!=null&&r.map_name!=null&&MpHashValid(r.map)&&MpRoomValid(r)&&r.capacity==8&&r.players>=1&&r.players<=8&&r.map_name.Length<=100&&!r.map_name.Any(char.IsControl)).Take(16).ToArray();
 }
}
