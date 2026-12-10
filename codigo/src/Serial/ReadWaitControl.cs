using System;using System.Threading;using System.Diagnostics;using System.Runtime.InteropServices;using Microsoft.Win32.SafeHandles;
namespace RepairApp {
 // Cancellation requests are never treated as completion. The caller keeps its handle
 // and buffers until ReadFile actually returns; restoration happens only afterwards.
 internal sealed class ReadWaitControl:IDisposable {
  [DllImport("kernel32.dll")]static extern uint GetCurrentThreadId();
  [DllImport("kernel32.dll",SetLastError=true)]static extern SafeFileHandle OpenThread(uint access,bool inherit,uint id);
  [DllImport("kernel32.dll",SetLastError=true)]static extern bool CancelSynchronousIo(SafeFileHandle thread);
  readonly object sync=new object();readonly CancellationToken token;readonly Action request;readonly Timer timer;readonly Stopwatch clock=new Stopwatch();readonly int deadline;bool reading,disposed;int requests;
  internal bool TimeoutRequested {get;private set;}internal bool CancellationRequested {get;private set;}internal string RequestError {get;private set;}
  internal ReadWaitControl(CancellationToken cancel,int timeout,Action cancellation){token=cancel;deadline=timeout;request=cancellation;timer=new Timer(Poll,null,200,200);}
  internal static ReadWaitControl NativeControl(CancellationToken cancel,out SafeFileHandle thread){thread=OpenThread(1,false,GetCurrentThreadId());if(thread.IsInvalid){int error=Marshal.GetLastWin32Error();thread.Dispose();throw new System.ComponentModel.Win32Exception(error,"Preparar cancelamento cooperativo da leitura");}var handle=thread;return new ReadWaitControl(cancel,2000,delegate{if(!CancelSynchronousIo(handle)){int error=Marshal.GetLastWin32Error();if(error!=1168)throw new System.ComponentModel.Win32Exception(error);}});}
  internal void Begin(){lock(sync){token.ThrowIfCancellationRequested();TimeoutRequested=CancellationRequested=false;requests=0;reading=true;clock.Restart();}}
  internal void End(){lock(sync){reading=false;clock.Stop();}}
  void Poll(object ignored){lock(sync){if(disposed||!reading||requests>=3)return;if(token.IsCancellationRequested||clock.ElapsedMilliseconds>=deadline){CancellationRequested=token.IsCancellationRequested;TimeoutRequested=!CancellationRequested;requests++;try{request();}catch(Exception ex){RequestError=ex.GetType().Name+": "+ex.Message;}}}}
  public void Dispose(){lock(sync){disposed=true;reading=false;}using(var done=new ManualResetEvent(false)){if(timer.Dispose(done))done.WaitOne();}}
 }
}
