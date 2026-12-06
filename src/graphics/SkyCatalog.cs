namespace JibbersGraphics;
internal static class SkyCatalog {
 internal static int MigrateChoice(int schema,int choice,string? custom,int count){
   if(schema<2&&choice==8&&!string.IsNullOrWhiteSpace(custom))return count;
   return Math.Clamp(choice,0,count);
 }
 internal static string Key(int index,int count,string[] custom)=>index<0||index>=count+custom.Length?"":index<count?"preset:"+index:"custom:"+custom[index-count];
 internal static int[] Gallery(int collection,int count,string[] custom,IEnumerable<string> favorites){
   var all=Enumerable.Range(0,count+custom.Length);
   var saved=new HashSet<string>(favorites,StringComparer.OrdinalIgnoreCase);
   return (collection switch{
     1=>all.Where(i=>i<count&&(i>=1&&i<=7||i>=13&&i<=15)),
     2=>all.Where(i=>i<count&&(i==0||i>=8&&i<=12)),
     3=>all.Where(i=>saved.Contains(Key(i,count,custom))),
     4=>all.Where(i=>i>=count),
     _=>all.Where(i=>i<count)
   }).ToArray();
 }
}
