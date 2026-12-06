// Pure layout and navigation calculations, shared with the isolated smoke harness.
internal static class PlaytestHubLayout {
 public const int Width=1220,Height=760,Margin=40,PageSize=9;
 public static float Scale(int width,int height)=>Math.Max(.1f,Math.Min(width/(float)(Width+Margin),height/(float)(Height+Margin)));
 public static int ClampOffset(int offset,int count)=>Math.Clamp(offset,0,Math.Max(0,count-PageSize));
 public static int MovePage(int offset,int count,int delta)=>ClampOffset(offset+Math.Sign(delta)*PageSize,count);
 public static int MoveFocus(int current,int count,int delta){
  if(count<=0)return -1;
  int step=delta<0?-1:1;
  return current<0||current>=count?(step>0?0:count-1):(current+step+count)%count;
 }
 public static float ThumbHeight(int count,float track)=>count<=PageSize?track:Math.Max(28,track*PageSize/count);
 public static float ThumbTop(int offset,int count,float track)=>count<=PageSize?0:(track-ThumbHeight(count,track))*ClampOffset(offset,count)/(count-PageSize);
 public static int DragOffset(float fraction,int count)=>ClampOffset((int)Math.Round(Math.Clamp(fraction,0,1)*Math.Max(0,count-PageSize)),count);
}
