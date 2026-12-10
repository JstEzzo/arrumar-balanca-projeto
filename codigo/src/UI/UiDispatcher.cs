using System;using System.Collections.Generic;using System.Windows.Forms;
namespace RepairApp {
 // Optional progress is bounded; one completion slot cannot be evicted by progress updates.
 internal sealed class UiDispatcher:IDisposable {
  internal const int Limit=256;readonly Control owner;readonly object gate=new object();readonly Queue<Action> progress=new Queue<Action>();DiagnosticLog errors=DiagnosticLog.From(null);Action completion;bool scheduled,disposed;int dropped;
  internal UiDispatcher(Control control){owner=control;owner.Disposed+=delegate{Dispose();};}
  internal int PendingCount {get{lock(gate)return progress.Count+(completion==null?0:1);}}
  internal int Dropped {get{lock(gate)return dropped;}}
  internal int Failures {get{return errors.FailureCount;}}
  internal void ResetStatistics(){lock(gate){if(scheduled||progress.Count>0||completion!=null)throw new InvalidOperationException("Há atualizações da interface pendentes.");dropped=0;errors=DiagnosticLog.From(null);}}
  internal string Warning {get{return Dropped>0||Failures>0?" AVISO: atualizações intermediárias da interface incompletas; confira o resultado final e o diagnóstico.":"";}}
  internal void Post(Action update,bool final){if(update==null)throw new ArgumentNullException("update");bool start=false;lock(gate){if(disposed)return;if(final){if(completion!=null)throw new InvalidOperationException("Conclusão de interface duplicada.");completion=update;}else{if(progress.Count==Limit){progress.Dequeue();if(dropped<int.MaxValue)dropped++;}progress.Enqueue(update);}if(!scheduled){scheduled=true;start=true;}}if(start)Schedule();}
  void Schedule(){try{owner.BeginInvoke((MethodInvoker)Drain);}catch(Exception ex){if(ErrorDetails.IsFatal(ex))throw;errors.Notify(delegate{throw ex;});lock(gate){scheduled=false;progress.Clear();completion=null;}}}
  void Drain(){for(int i=0;i<32;i++){Action next;lock(gate){if(disposed)return;next=progress.Count>0?progress.Dequeue():null;}if(next==null)break;errors.Notify(next);}
   Action final=null;bool again;lock(gate){if(disposed)return;again=progress.Count>0;if(!again){final=completion;completion=null;scheduled=false;}}
   if(final!=null)errors.Notify(final);if(again)Schedule();
  }
  public void Dispose(){lock(gate){disposed=true;progress.Clear();completion=null;scheduled=false;}}
 }
}
