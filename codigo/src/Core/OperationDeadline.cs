using System;using System.Threading;
namespace RepairApp {
 internal sealed class OutcomeUnknownException:TimeoutException {
  internal OutcomeUnknownException():base("O Windows não concluiu a solicitação no prazo. O resultado é INDETERMINADO, não cancelado. Aguarde a chamada terminar; não repita o ciclo nem opere outra porta."){}
 }
 internal static class OperationDeadline {
  static int active;internal static bool Active {get{return Interlocked.CompareExchange(ref active,0,0)!=0;}}
  const string Lease=@"Global\ArrumarBalanca_DeviceCall_127";
  internal static void EnsureIdle(){
   if(Active)throw new InvalidOperationException("Uma solicitação anterior ainda está em execução no Windows.");
   using(var lease=new Mutex(false,Lease)){bool held=false;try{try{held=lease.WaitOne(0);}catch(AbandonedMutexException){held=true;}if(!held)throw new InvalidOperationException("Outra instância ainda aguarda uma chamada ao Windows.");}finally{if(held)lease.ReleaseMutex();}}
  }
  internal static void Run(Action action,int milliseconds){
   if(milliseconds<1)throw new ArgumentOutOfRangeException("milliseconds");
   if(Interlocked.CompareExchange(ref active,1,0)!=0)throw new InvalidOperationException("Operação concorrente bloqueada.");
   Exception failure=null;var done=new ManualResetEventSlim(false);bool detached=false;object sync=new object();
   var worker=new Thread(delegate(){
    try{using(var lease=new Mutex(false,Lease)){bool held=false;try{try{held=lease.WaitOne(0);}catch(AbandonedMutexException){held=true;}if(!held)throw new InvalidOperationException("Chamada concorrente bloqueada entre instâncias.");action();}finally{if(held)lease.ReleaseMutex();}}}catch(Exception ex){failure=ex;}
    finally{Interlocked.Exchange(ref active,0);lock(sync){if(detached)done.Dispose();else done.Set();}}
   });worker.IsBackground=true;
   try{worker.Start();}catch{Interlocked.Exchange(ref active,0);done.Dispose();throw;}
   if(!done.Wait(milliseconds)){
    lock(sync){if(!done.IsSet){detached=true;throw new OutcomeUnknownException();}}
   }
   done.Dispose();if(failure!=null)throw failure;
  }
 }
}
