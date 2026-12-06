using System.Text.Json;
using MultiplayerProtocol;

int count=0;
void Check(bool condition,string name){
    if(!condition)throw new Exception("FAIL "+name);
    count++;Console.WriteLine("PASS "+name);
}
float[] p={1,2,3},q={0,0,0,1};
Check(MultiplayerQuality.ValidPose(p,q,0,0),"valid pose");
Check(MultiplayerQuality.ValidPose(p,q,null,null),"legacy pose");
Check(!MultiplayerQuality.ValidPose(new[]{float.NaN,0,0},q,1,1),"NaN");
Check(!MultiplayerQuality.ValidPose(new[]{0f,0,100001},q,1,1),"position limit");
Check(!MultiplayerQuality.ValidPose(p,new[]{0f,0,0,0},1,1),"zero quaternion");
Check(!MultiplayerQuality.ValidPose(p,q,-1,1),"negative sequence");
Check(!MultiplayerQuality.ValidPose(p,q,1,9007199254740992),"tick overflow");
Check(!MultiplayerQuality.ValidPose(null,q,1,1),"null position");
Check(!MultiplayerQuality.IsNewer(8,10),"late pose rejected");
Check(!MultiplayerQuality.IsNewer(10,10),"duplicate pose rejected");
Check(MultiplayerQuality.IsNewer(11,10),"new pose accepted");
Check(MultiplayerQuality.IsNewer(null,10),"legacy pose accepted");
Check(MultiplayerQuality.CanRetry("tcp")&&MultiplayerQuality.CanRetry("sync"),"retry transport");
Check(!MultiplayerQuality.CanRetry("tls")&&!MultiplayerQuality.CanRetry("join")&&!MultiplayerQuality.CanRetry("enroll"),"no retry auth/join");
Check(Enumerable.Range(0,4).Select(MultiplayerQuality.RetryDelayMs).SequenceEqual(new[]{1000,2000,4000,4000}),"bounded backoff");
Row[] Read(string json){using var d=JsonDocument.Parse(json);return MultiplayerQuality.ReadPeers<Row>(d.RootElement,r=>r.id,r=>r.name!=null&&r.name.Length>0);}
Check(Read("""{"players":[null,{"id":"abc123abc123","name":"one"},{"id":"abc123abc123","name":"duplicate"},{"id":"aaa123aaa123","name":7},{"id":"bad","name":"bad"},{"id":"bbb123bbb123","name":"two"}]}""").Select(r=>r.name).SequenceEqual(new[]{"one","two"}),"isolated malformed and duplicate rows");
Check(Read("""{"players":[]}""").Length==0,"empty room");
for(int n=1;n<=7;n++){
    string json=JsonSerializer.Serialize(new{players=Enumerable.Range(1,n).Select(i=>new Row{id=i.ToString("x12"),name="Player "+i})});
    Check(Read(json).Length==n,"room peers "+n);
}
bool rejected=false;
try{Read(JsonSerializer.Serialize(new{players=new object[8]}));}catch(InvalidDataException){rejected=true;}
Check(rejected,"oversized membership rejected");
var decoder=new ManifestDecoder();
var full="""{"type":"snapshot","players":[{"id":"abc123abc123","name":"one","pose":{"position":[1,2,3]},"manifest":{"look":"test"}}]}""";
var delta="""{"type":"snapshot","players":[{"id":"abc123abc123","name":"one","pose":{"position":[2,3,4]}}]}""";
Check(decoder.Decode(full).Contains("test")&&decoder.Decode(delta).Contains("test"),"ordered manifest reuse");
decoder.Reset();rejected=false;try{decoder.Decode(delta);}catch(InvalidDataException){rejected=true;}
Check(rejected,"reconnect requires fresh manifest");
Check(MultiplayerQuality.CanReserveMod(10,20,80,50,100),"exact budget");
Check(!MultiplayerQuality.CanReserveMod(10,21,80,50,100),"unpacked budget");
Check(!MultiplayerQuality.CanReserveMod(51,1,0,50,100),"archive cap");
Check(!MultiplayerQuality.CanReserveMod(1,0,0,50,100),"unknown unpacked size");
Check(!MultiplayerQuality.CanReserveMod(long.MaxValue,1,long.MaxValue,long.MaxValue,long.MaxValue),"no overflow");
Console.WriteLine("TOTAL "+count+" passed");
public sealed class Row{public string? id{get;set;}public string? name{get;set;}}
