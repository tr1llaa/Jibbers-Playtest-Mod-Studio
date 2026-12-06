// CLR-only main-thread lease state. No Unity objects, detours or native callbacks.
internal sealed class PlaytestChatOwnership {
 Func<IDisposable?>? overlayProvider,inputProvider;
 IDisposable? overlay,input;
 internal bool Configured=>overlayProvider!=null&&inputProvider!=null;
 internal bool IsOpen=>overlay!=null&&input!=null;
 internal void Configure(Func<IDisposable?>? acquireOverlay,Func<IDisposable?>? acquireInput){
  Close();overlayProvider=acquireOverlay;inputProvider=acquireInput;
 }
 internal bool TryOpen(){
  if(IsOpen)return true;
  if(!Configured)return false;
  try{
   overlay=overlayProvider!();
   if(overlay==null)return false;
   input=inputProvider!();
   if(input!=null)return true;
  }catch{ }
  Close();return false;
 }
 // Provider must restore only the input state it acquired, including held-key drain.
 // Even a failing input release must not strand overlay ownership.
 internal void Close(){
  var i=input;var o=overlay;input=null;overlay=null;
  try{i?.Dispose();}finally{o?.Dispose();}
 }
}
