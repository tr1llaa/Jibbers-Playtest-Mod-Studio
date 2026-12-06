using System.Formats.Asn1;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using MultiplayerProtocol;

int passes=0;
void Check(bool value,string name){if(!value)throw new Exception("FAIL "+name);Console.WriteLine("PASS "+name);passes++;}
var now=DateTime.UtcNow;
const string host="45.151.153.75";
const string livePin="917346D193FF2F5C755389DFC5ABCAA2148A8FAE07E744FDA6ED91A5A15D116A";
using var key=RSA.Create(2048);
X509Certificate2 Make(string? ip, bool expired=false, bool malformed=false){
 var req=new CertificateRequest("CN=unrelated.invalid",key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
 if(malformed)req.CertificateExtensions.Add(new X509Extension("2.5.29.17",new byte[]{0x30,0x03,0x87,0x01,0x01},false));
 else if(ip!=null){var san=new SubjectAlternativeNameBuilder();san.AddIpAddress(IPAddress.Parse(ip));req.CertificateExtensions.Add(san.Build());}
 return req.CreateSelfSigned(now.AddDays(-2),expired?now.AddDays(-1):now.AddDays(2));
}
string Pin(X509Certificate2 c)=>Convert.ToHexString(SHA256.HashData(c.RawData));
const SslPolicyErrors mismatch=SslPolicyErrors.RemoteCertificateNameMismatch|SslPolicyErrors.RemoteCertificateChainErrors;
bool V(X509Certificate? c,SslPolicyErrors e,string h,string p)=>RelayCertificate.Verify(c,e,h,p,now,out _);
using var good=Make(host);
Check(V(good,mismatch,host,Pin(good)),"Wine name mismatch with exact IP SAN and pin");
Check(V(good,SslPolicyErrors.None,host,Pin(good)),"ordinary Windows validation");
Check(!V(good,mismatch,host,new string('0',64)),"wrong pin rejected");
Check(!V(good,mismatch,"127.0.0.1",Pin(good)),"wrong IP rejected even with correct pin");
Check(!V(good,SslPolicyErrors.RemoteCertificateNotAvailable,host,Pin(good)),"unavailable certificate rejected");
Check(!V(null,mismatch,host,Pin(good)),"null certificate rejected");
Check(!V(good,mismatch,"example.com",Pin(good)),"non-IP endpoint rejected");
Check(!V(good,mismatch,host,"not a pin"),"malformed pin rejected");
using var absent=Make(null);
Check(!V(absent,mismatch,host,Pin(absent)),"missing SAN rejected");
using var malformed=Make(null,malformed:true);
Check(!V(malformed,mismatch,host,Pin(malformed)),"malformed IP SAN rejected");
using var expired=Make(host,expired:true);
Check(!V(expired,mismatch,host,Pin(expired)),"expired certificate rejected");
Check(!RelayCertificate.Verify(good,mismatch,host,Pin(good),now.AddDays(-3),out _),"not-yet-valid certificate rejected");
if(args.Contains("--live")){
 using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(20));
 using var tcp=new TcpClient();await tcp.ConnectAsync(host,47650,cts.Token);
 using var stream=new SslStream(tcp.GetStream(),false,(_,cert,_,errors)=>{
  var valid=RelayCertificate.Verify(cert,errors,host,livePin,DateTime.UtcNow,out var reason);
  Console.WriteLine("Live TLS policy="+errors+" reason="+reason);
  // Explicitly exercise the observed Wine mismatch using the genuine server leaf.
  Check(RelayCertificate.Verify(cert,errors|SslPolicyErrors.RemoteCertificateNameMismatch,host,livePin,DateTime.UtcNow,out _),"real server certificate with simulated Proton name mismatch");
  return valid;
 });
 await stream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions{TargetHost=host,EnabledSslProtocols=SslProtocols.Tls12|SslProtocols.Tls13},cts.Token);
 await stream.WriteAsync(Encoding.UTF8.GetBytes("{\"type\":\"sessions\",\"version\":1,\"token\":\"\"}\n"),cts.Token);
 using var reader=new StreamReader(stream);
 var line=await reader.ReadLineAsync().WaitAsync(cts.Token);
 using var reply=JsonDocument.Parse(line!);
 Check(reply.RootElement.GetProperty("type").GetString()=="sessions","live pinned TLS session list");
}
Console.WriteLine("TOTAL PASS "+passes);
