using System.Formats.Asn1;
using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace MultiplayerProtocol;

// A deliberately pinned, self-signed relay. Validate the IP SAN ourselves rather
// than delegating endpoint identity to platform-specific name matching (Wine).
internal static class RelayCertificate {
 internal static bool Verify(X509Certificate? certificate,SslPolicyErrors errors,string host,string pin,DateTime utc,out string reason) {
  reason="invalid certificate";
  if(certificate==null||(errors&SslPolicyErrors.RemoteCertificateNotAvailable)!=0){reason="missing certificate";return false;}
  if((errors&~(SslPolicyErrors.RemoteCertificateNameMismatch|SslPolicyErrors.RemoteCertificateChainErrors))!=0){reason="unknown TLS policy error";return false;}
  if(!IPAddress.TryParse(host,out var address)){reason="invalid relay IP";return false;}
  try {
   var expected=Convert.FromHexString(pin);
   using var cert=new X509Certificate2(certificate);
   if(expected.Length!=32||!CryptographicOperations.FixedTimeEquals(SHA256.HashData(cert.RawData),expected)){reason="certificate pin mismatch";return false;}
   if(utc<cert.NotBefore.ToUniversalTime()||utc>cert.NotAfter.ToUniversalTime()){reason="certificate outside validity period";return false;}
   var sans=cert.Extensions.Cast<X509Extension>().Where(x=>x.Oid?.Value=="2.5.29.17").ToArray();
   if(sans.Length!=1){reason="missing or duplicate SAN extension";return false;}
   var reader=new AsnReader(sans[0].RawData,AsnEncodingRules.DER);
   var names=reader.ReadSequence();reader.ThrowIfNotEmpty();
   var ipTag=new Asn1Tag(TagClass.ContextSpecific,7);
   bool match=false;
   while(names.HasData){
    var tag=names.PeekTag();
    if(tag.TagClass!=TagClass.ContextSpecific||tag.TagValue>8){reason="invalid SAN tag";return false;}
    if(tag.HasSameClassAndValue(ipTag)){
     var raw=names.ReadOctetString(ipTag);
     if(raw.Length!=4&&raw.Length!=16){reason="invalid IP SAN length";return false;}
     if(raw.AsSpan().SequenceEqual(address.GetAddressBytes()))match=true;
    }else names.ReadEncodedValue();
   }
   if(!match){reason="relay IP absent from SAN";return false;}
   reason=errors.HasFlag(SslPolicyErrors.RemoteCertificateNameMismatch)?"platform name mismatch; exact IP SAN and pin verified":"exact IP SAN and pin verified";
   return true;
  }catch(Exception ex) when(ex is CryptographicException or AsnContentException or ArgumentException or FormatException){
   reason="invalid certificate encoding";return false;
  }
 }
}
