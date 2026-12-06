using System;
static class Program {
 static int checks;
 static void Check(bool value,string label){if(!value)throw new Exception(label);checks++;Console.WriteLine("PASS "+label);}
 static void Main(){
  foreach(var (w,h) in new[]{(1280,720),(1920,1080),(3440,1440),(2560,1080),(800,600)}){
   float scale=PlaytestHubLayout.Scale(w,h),pw=scale*PlaytestHubLayout.Width,ph=scale*PlaytestHubLayout.Height;
   Check(pw<w&&ph<h,"panel fits "+w+"x"+h);
   Check((w-pw)/2>=0&&(h-ph)/2>=0,"panel centered "+w+"x"+h);
   Check(scale*14>=12,"minimum 14-point label >= 12px "+w+"x"+h);
  }
  foreach(int count in new[]{0,1,5,6,10,11,16,100}){
   int last=Math.Max(0,(count-1)/5*5);
   Check(PlaytestHubLayout.ClampOffset(999,count)==last,"last offset "+count);
   Check(PlaytestHubLayout.MovePage(last,count,1)==last,"no overflow "+count);
   Check(PlaytestHubLayout.MovePage(0,count,-1)==0,"no underflow "+count);
  }
  Check(PlaytestHubLayout.MovePage(0,16,1)==5,"second page");
  Check(PlaytestHubLayout.MovePage(10,16,1)==15,"partial final page");
  Check(PlaytestHubLayout.ClampOffset(15,2)==0,"clamp after rows shrink");
  Check(PlaytestHubLayout.MoveFocus(-1,4,1)==0,"first focus");
  Check(PlaytestHubLayout.MoveFocus(-1,4,-1)==3,"reverse initial focus");
  Check(PlaytestHubLayout.MoveFocus(3,4,1)==0,"forward wrap");
  Check(PlaytestHubLayout.MoveFocus(0,4,-1)==3,"backward wrap");
  Check(PlaytestHubLayout.MoveFocus(0,0,1)==-1,"empty focus");
  Console.WriteLine("PASS "+checks+" checks");
 }
}
