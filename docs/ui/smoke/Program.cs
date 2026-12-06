using System;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
static class Program {
 static int checks;
 static void Check(bool value,string label){if(!value)throw new Exception(label);checks++;Console.WriteLine("PASS "+label);}
 static void Main(string[] args){
  foreach(var (w,h) in new[]{(1280,720),(1920,1080),(3440,1440),(2560,1080),(800,600)}){
   float scale=PlaytestHubLayout.Scale(w,h),pw=scale*PlaytestHubLayout.Width,ph=scale*PlaytestHubLayout.Height;
   Check(pw<w&&ph<h,"panel fits "+w+"x"+h);
   Check((w-pw)/2>=0&&(h-ph)/2>=0,"panel centered "+w+"x"+h);
   Check(scale*18>=(w>=1280?16:11),"row label scale "+w+"x"+h);
  }
  foreach(int count in new[]{0,1,5,9,10,11,16,18,19,100}){
   int last=Math.Max(0,count-PlaytestHubLayout.PageSize);
   Check(PlaytestHubLayout.ClampOffset(999,count)==last,"last offset "+count);
   Check(PlaytestHubLayout.MovePage(last,count,1)==last,"no overflow "+count);
   Check(PlaytestHubLayout.MovePage(0,count,-1)==0,"no underflow "+count);
   Check(PlaytestHubLayout.DragOffset(-1,count)==0&&PlaytestHubLayout.DragOffset(2,count)==last,"drag endpoints "+count);
   float track=454,thumb=PlaytestHubLayout.ThumbHeight(count,track);
   Check(thumb>=28&&thumb<=track,"thumb size "+count);
   Check(PlaytestHubLayout.ThumbTop(0,count,track)==0&&Math.Abs(PlaytestHubLayout.ThumbTop(last,count,track)+thumb-track)<.01,"thumb endpoints "+count);
  }
  Check(PlaytestHubLayout.MovePage(0,30,1)==9,"second page");
  Check(PlaytestHubLayout.MovePage(18,30,1)==21,"last page shows full viewport");
  Check(PlaytestHubLayout.ClampOffset(15,2)==0,"clamp after rows shrink");
  Check(PlaytestHubLayout.DragOffset(.5f,19)==5,"drag middle");
  Check(PlaytestHubLayout.MoveFocus(-1,4,1)==0,"first focus");
  Check(PlaytestHubLayout.MoveFocus(-1,4,-1)==3,"reverse initial focus");
  Check(PlaytestHubLayout.MoveFocus(3,4,1)==0,"forward wrap");
  Check(PlaytestHubLayout.MoveFocus(0,4,-1)==3,"backward wrap");
  Check(PlaytestHubLayout.MoveFocus(0,0,1)==-1,"empty focus");
  int hubClosed=0,skyClosed=0,chatClosed=0;
  Check(PlaytestOverlayBridge.TryAcquire("F7",()=>{hubClosed++;PlaytestOverlayBridge.Release("F7");}),"acquire F7");
  Check(PlaytestOverlayBridge.Owner=="F7","F7 owns cursor");
  Check(PlaytestOverlayBridge.TryAcquire("F8",()=>{skyClosed++;PlaytestOverlayBridge.Release("F8");}),"acquire F8");
  Check(hubClosed==1&&PlaytestOverlayBridge.Owner=="F8","F7 closed before F8 ownership");
  PlaytestOverlayBridge.Release("F7");
  Check(PlaytestOverlayBridge.Owner=="F8","stale release ignored");
  Check(PlaytestOverlayBridge.TryAcquire("F7",()=>{hubClosed++;PlaytestOverlayBridge.Release("F7");}),"acquire F7 again");
  Check(skyClosed==1&&PlaytestOverlayBridge.Owner=="F7","F8 closed before F7 ownership");
  Check(PlaytestOverlayBridge.TryAcquire("F10",()=>{chatClosed++;PlaytestOverlayBridge.Release("F10");}),"future chat acquire");
  Check(hubClosed==2&&PlaytestOverlayBridge.Owner=="F10","future chat takes ownership");
  Check(PlaytestOverlayBridge.TryAcquire("F8",()=>{}),"F8 takes from chat");
  Check(chatClosed==1&&PlaytestOverlayBridge.Owner=="F8","future chat callback closed");
  PlaytestOverlayBridge.Release("F8");
  Check(PlaytestOverlayBridge.Owner==null,"release clears ownership");
  Check(PlaytestOverlayBridge.TryAcquire("bad",()=>throw new InvalidOperationException()),"acquire test owner");
  Check(!PlaytestOverlayBridge.TryAcquire("F7",()=>{})&&PlaytestOverlayBridge.Owner=="bad","failed close prevents overlapping owner");
  PlaytestOverlayBridge.Release("bad");
  Check(!PlaytestOverlayBridge.TryAcquire("",()=>{})&&PlaytestOverlayBridge.Owner==null,"invalid id rejected");
  if(args.Length>0){
   using var reader=new PEReader(File.OpenRead(args[0]));var md=reader.GetMetadataReader();
   var names=md.ManifestResources.Select(h=>md.GetString(md.GetManifestResource(h).Name)).ToHashSet();
   foreach(var name in new[]{"rounded","mountain","home","users","layers","sun","sliders","settings","check","arrow"})Check(names.Contains("JibbersUI."+name+".png"),"embedded demo asset "+name);
  }
  Console.WriteLine("PASS "+checks+" checks");
 }
}
