// Main-thread-only ownership. Close previous overlay before taking cursor ownership.
public static class PlaytestOverlayBridge {
 static string? owner;
 static Action? close;
 public static string? Owner=>owner;
 public static bool TryAcquire(string id,Action onClose){
  if(string.IsNullOrWhiteSpace(id)||onClose==null)return false;
  if(owner==id)return true;
  var previous=owner;var previousClose=close;
  owner=null;close=null;
  try{previousClose?.Invoke();}
  catch{owner=previous;close=previousClose;return false;}
  if(owner!=null)return false;
  owner=id;close=onClose;return true;
 }
 public static void Release(string id){if(owner==id){owner=null;close=null;}}
}
