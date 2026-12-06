// Exercises actual ownership code without Unity or a native input provider.
var owner=new PlaytestChatOwnership();
int assertions=0;
void Check(bool value,string name){if(!value)throw new Exception("FAIL "+name);assertions++;Console.WriteLine("PASS "+name);}
var calls=new List<string>();
IDisposable Lease(string name,bool fail=false)=>new TestLease(()=>{calls.Add(name);if(fail)throw new InvalidOperationException();});
Check(!owner.TryOpen()&&!owner.IsOpen,"missing coordinator fails closed");
owner.Configure(()=>{calls.Add("overlay acquired");return Lease("overlay released");},null);
Check(!owner.TryOpen()&&calls.Count==0,"missing input gate does not acquire overlay");
owner.Configure(()=>null,()=>{throw new Exception("must not run");});
Check(!owner.TryOpen(),"busy overlay fails closed");
owner.Configure(()=>{calls.Add("overlay acquired");return Lease("overlay released");},()=>null);
Check(!owner.TryOpen()&&calls.SequenceEqual(new[]{"overlay acquired","overlay released"}),"input denial rolls back overlay");
calls.Clear();
owner.Configure(()=>Lease("overlay released"),()=>throw new InvalidOperationException());
Check(!owner.TryOpen()&&calls.SequenceEqual(new[]{"overlay released"}),"input exception rolls back overlay");
calls.Clear();
owner.Configure(()=>{calls.Add("overlay acquired");return Lease("overlay released");},()=>{calls.Add("input acquired");return Lease("input released");});
Check(owner.TryOpen()&&owner.IsOpen,"both leases acquired");
Check(owner.TryOpen()&&calls.Count==2,"repeat open idempotent");
owner.Close();
Check(!owner.IsOpen&&calls.SequenceEqual(new[]{"overlay acquired","input acquired","input released","overlay released"}),"close releases input then overlay");
owner.Close();
Check(calls.Count==4,"repeat close idempotent");
calls.Clear();
owner.Configure(()=>Lease("overlay released"),()=>Lease("input released",true));
Check(owner.TryOpen(),"throwing cleanup acquired");
try{owner.Close();throw new Exception("expected exception");}catch(InvalidOperationException){}
Check(!owner.IsOpen&&calls.SequenceEqual(new[]{"input released","overlay released"}),"input cleanup failure does not strand overlay");
calls.Clear();
owner.Configure(()=>Lease("overlay released"),()=>Lease("input released"));
Check(owner.TryOpen(),"reconfigure test acquired");
owner.Configure(null,null);
Check(!owner.Configured&&!owner.IsOpen&&calls.SequenceEqual(new[]{"input released","overlay released"}),"unregister releases both leases");
Console.WriteLine($"{assertions} ownership assertions passed");
sealed class TestLease(Action dispose):IDisposable { public void Dispose()=>dispose(); }
