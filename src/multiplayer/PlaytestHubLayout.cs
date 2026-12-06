// Pure layout and navigation calculations, shared with the isolated smoke harness.
internal static class PlaytestHubLayout {
 public const int Width=800,Height=600,Margin=50,PageSize=5;
 public static float Scale(int width,int height)=>Math.Max(.1f,Math.Min(width/(float)(Width+Margin),height/(float)(Height+Margin)));
 public static int ClampOffset(int offset,int count)=>Math.Clamp(Math.Max(0,offset)/PageSize*PageSize,0,Math.Max(0,(count-1)/PageSize*PageSize));
 public static int MovePage(int offset,int count,int delta)=>ClampOffset(offset+Math.Sign(delta)*PageSize,count);
 public static int MoveFocus(int current,int count,int delta){
  if(count<=0)return -1;
  int step=delta<0?-1:1;
  return current<0||current>=count?(step>0?0:count-1):(current+step+count)%count;
 }
}
