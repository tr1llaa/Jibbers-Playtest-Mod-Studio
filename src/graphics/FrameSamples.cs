namespace JibbersGraphics;

// Bounded, allocation-free recording; sorting only on snapshot.
internal sealed class FrameSamples {
    readonly double[] samples;
    int next, count;
    double total;
    internal FrameSamples(int capacity=600) {
        if(capacity<1) throw new ArgumentOutOfRangeException(nameof(capacity));
        samples=new double[capacity];
    }
    internal void Reset(){next=count=0;total=0;}
    internal void Add(double ms){
        if(!double.IsFinite(ms)||ms<=0)return;
        if(count==samples.Length)total-=samples[next];else count++;
        samples[next]=ms;total+=ms;next=(next+1)%samples.Length;
    }
    internal (int Count,double MeanMs,double P95Ms,double Fps) Snapshot(){
        if(count==0)return (0,0,0,0);
        var sorted=new double[count];
        Array.Copy(samples,sorted,count);Array.Sort(sorted);
        return (count,total/count,sorted[(int)Math.Ceiling(count*.95)-1],1000*count/total);
    }
}
