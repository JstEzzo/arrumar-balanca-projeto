using System;using System.Threading;using System.Runtime.InteropServices;using System.Diagnostics;using System.Text;using System.IO;
namespace RepairApp {
 internal sealed class PortOutcome {
  public string Port,Cycle,Reception,Error="",LastDisplay="";public int Bytes,Frames,Unrecognized,Problem=-1;
  public bool CycleRequested,CycleOk,NeedsRestart,NeedsEnable,WeightConfirmed,AccessDenied,RdpOwned,Cancelled,ReadAttempted,Verified,OffConfirmed,OnConfirmed,Restored=true;
  public int DiagnosticFailures;public string DiagnosticWarning="",EvidenceDescription="",Owner="";
  public string FcNotes=""; // what the Fórmula Certa would find on this port: inherited flow control, message format, negative weight
 }
 internal sealed class RecoveryEngine {
  public SerialSessionSnapshot Pending;public string PendingPort,PendingId;
  RecoveryJournal journal;RecoveryRecord record;
  // Valid for one cycle of one port: an open refused with "access denied" does not stop that cycle.
  internal string LockedPort;
  // Warnings about what the Fórmula Certa would find; only when this port delivered weight.
  internal static string FcNotes(string port,ReceiveResult result){
   if(result.Parser.Frames==0)return "";var notes=new System.Collections.Generic.List<string>();
   string range=FcGuide.PortWarning(port);if(range!=null)notes.Add(range);
   if(result.FcMismatch>0)notes.Add("FORMATO: "+result.FcMismatch+" de "+result.Parser.Frames+" pesos não têm o formato que o Fórmula Certa lê ("+result.FcProblem+"). Confira o modo IMPRIME da balança e se PRT GLP está desligado.");
   if(result.FcNegative.Length>0)notes.Add(result.FcNegative);
   if(result.FcInherited.Length>0)notes.Add(result.FcInherited);
   return string.Join(" ",notes.ToArray());
  }
  public bool RequiresAdminInspection;internal DiagnosticLog Diagnostics;
  public bool HasPending {get{return Pending!=null||record!=null;}}
  public string PendingOperationId {get{return record==null?null:record.Operation;}}
  internal void AdoptRecord(RecoveryRecord next,SerialSessionSnapshot saved){record=next;Pending=next==null?null:saved;PendingPort=next==null?null:next.Port;PendingId=next==null?null:next.Instance;}
  internal void RefreshRecord(RecoveryRecord next,SerialSessionSnapshot saved,bool fileExists){if(next==null&&HasPending&&!fileExists)throw new InvalidOperationException("O diário desapareceu; a cópia em memória foi preservada. Nenhuma restauração automática será feita sem revisão do suporte.");AdoptRecord(next,saved);}
  public void LoadDurable(){
   journal=RecoveryJournal.Production();if(!TrustedStorage.Administrator){RequiresAdminInspection=journal.ExistsWithoutReading();return;}RequiresAdminInspection=false;var next=journal.Load();RefreshRecord(next,next==null?null:journal.Snapshot(next),journal.ExistsWithoutReading());
  }
  void Prepare(string port,string id,SerialSessionSnapshot saved,Device context){if(journal==null)journal=RecoveryJournal.Production();record=journal.Begin(port,id,saved,context);PendingPort=port;PendingId=id;}
  void Phase(string phase){journal.Transition(record,phase);}
  void Complete(){if(record!=null){journal.VerifyForCompletion(record);Phase("Completed");record=null;}Pending=null;PendingPort=PendingId=null;}
  void Keep(SerialSessionSnapshot snapshot,string port,string id){Pending=snapshot;PendingPort=port;PendingId=id;}
  internal static bool IsOutcomeUnknown(Exception ex){var cycle=ex as RecoveryFailureException;return ex is OutcomeUnknownException||cycle!=null&&(cycle.InitialFailure is OutcomeUnknownException||cycle.EnableFailure is OutcomeUnknownException);}
  // An active port can still be disabled by the pending restart, and only the journal allows
  // re-enabling it afterwards. An interrupted reception never disables the device, so it is exempt.
  internal static void RequireRestartFirst(string phase,PortHealth state){
   if(phase=="SessionChanging"||state.Problem==22||!state.RestartPending&&!state.PersistedDisabled)return;
   throw new RebootPendingException("O Windows ainda precisa reiniciar para concluir a mudança em "+SelectedPort.Name+". A pendência foi mantida e nada foi alterado agora. Salve o trabalho, reinicie o computador e só depois use RESTAURAR CONFIGURAÇÃO.");
  }
  // After a cancelled or failed cycle, the journal is released only when the port is
  // verifiably active. A disable still persisted in Windows would take effect at the
  // next boot, so that record must survive to allow the assisted re-enable.
  internal Exception FinishInterrupted(SerialSessionSnapshot snapshot,string port,string id,bool restartRequired,Action restore,Func<PortHealth> health,Action complete){
   try{restore();var state=health();if(restartRequired||state.RestartPending||state.PersistedDisabled||state.Problem!=0||!state.Started){Keep(snapshot,port,id);return null;}complete();return null;}
   catch(Exception ex){Keep(snapshot,port,id);return ex;}
  }
  // Cycle records only; a reception record carries session parameters and must be restored.
  // The port had already failed before the cycle. When it is not left disabled there is nothing to
  // undo, and keeping the record would only block the next attempt.
  void FinishFailedPort(string id,bool restartRequired,Action<string> log){
   try{var state=HardwareInventory.Health(id);if(restartRequired||state.RestartPending||state.PersistedDisabled||state.Problem==22)return;if(state.Problem==0)Complete();else Discard();log("Diário concluído: a porta não ficou desabilitada por este programa (código atual "+state.Problem+").");}
   catch(Exception ex){log("Diário mantido para conferência: "+ex.Message);}
  }
  void Discard(){Phase("Completed");record=null;Pending=null;PendingPort=PendingId=null;}
  public void Restore(Action<string> log){
   Diagnostics=DiagnosticLog.From(log);log=Diagnostics.Write;
   if(!TrustedStorage.Administrator)throw new UnauthorizedAccessException("Elevação administrativa necessária para ler o diário protegido e restaurar.");
   log("Restauração solicitada: "+PendingPort+" | "+PendingId+". Somente esta identidade será considerada.");
   OperationDeadline.EnsureIdle();
   if(!HasPending)return;SelectedPort.Set(PendingPort);var device=Device.Find(true);if(!string.Equals(device.Id,PendingId,StringComparison.OrdinalIgnoreCase))throw new Exception("A identidade da porta mudou; configuração não aplicada.");
   var health=HardwareInventory.Health(PendingId);RequireRestartFirst(record==null?null:record.Phase,health);
   if(record!=null&&record.Dcb==null&&RecoveryCycle.FailedStart(health.Problem)){Discard();throw new InvalidOperationException(SelectedPort.Name+" continua travada no Windows (código "+health.Problem+"), mas não ficou desabilitada por este programa. Não há nada para restaurar. Clique em INICIAR para tentar religar a porta.");}
   if(health.Problem==22){Native.CheckRebootPending(PendingId);DeviceController.Change(PendingId,true,log);RecoveryCycle.WaitForState(delegate{return HardwareInventory.TransitionState(PendingId);},0,delegate(int s){Thread.Sleep(s*1000);},log);}
   DeviceController.WaitMapped(PendingId,log);if(Pending!=null){var attempt=Pending.NewAttempt();attempt.Restore(log);}Complete();
  }
  public PortOutcome Execute(string port,bool readOnly,CancellationToken token,Action<int,string> step,Action<string> log,Action<WeightFrame> frame,Action<int,int> tick){
   var reporting=DiagnosticLog.From(log);Diagnostics=reporting;log=reporting.Write;var originalStep=step;step=delegate(int index,string text){reporting.Notify(delegate{originalStep(index,text);});};var originalFrame=frame;frame=delegate(WeightFrame value){reporting.Notify(delegate{originalFrame(value);});};var originalTick=tick;tick=delegate(int seconds,int bytes){reporting.Notify(delegate{originalTick(seconds,bytes);});};
   OperationDeadline.EnsureIdle();
   if(HasPending)throw new InvalidOperationException("Restaure a configuração pendente antes de operar outra porta.");
   bool locked=!readOnly&&string.Equals(LockedPort,port,StringComparison.OrdinalIgnoreCase);LockedPort=null;
   SelectedPort.Set(port);var outcome=new PortOutcome{Port=port,CycleRequested=!readOnly,Cycle=readOnly?"Não solicitado":"Não confirmado",Reception="Não testada"};SerialSessionSnapshot snapshot=null;Device device=null;bool attempted=false,cleanup=false;
   string operation=Guid.NewGuid().ToString("D");var clock=Stopwatch.StartNew();int errorCode=0;string errorOrigin="";
   Action<HistoryEvent> history=delegate(HistoryEvent e){try{PersistentHistory.Production().Append(e);}catch(Exception ex){log("HISTÓRICO NÃO GRAVADO: "+ex.Message);}};Action<string> auditAction=delegate(string action){history(PersistentHistory.Create(operation,port,device==null?"Não identificado":device.Id,"Action",action));};
   try {
    token.ThrowIfCancellationRequested();if(!TrustedStorage.Administrator)throw new UnauthorizedAccessException("Elevação administrativa necessária antes de operar a porta.");step(0,"Verificando "+port);device=Device.Find(true);var health=HardwareInventory.Health(device.Id);outcome.Verified=true;outcome.Problem=health.Problem;log(port+" | "+device.Id+" | "+health.Describe());
    history(PersistentHistory.Create(operation,port,device.Id,"Before",health.Describe()));
    if(!readOnly&&!device.OtherStatesComplete)throw new Exception("Consulta das outras portas incompleta; ciclo bloqueado para não declarar preservação sem evidência.");
    if(readOnly&&RecoveryCycle.FailedStart(health.Problem))throw new Exception("Porta travada no Windows (código "+health.Problem+"). Selecione Recuperar e testar para religar a porta.");
    if(health.Problem!=0&&health.Problem!=22&&!RecoveryCycle.FailedStart(health.Problem))throw new Exception("Estado PnP "+health.Problem+" não permite recuperação automática; consulte o diagnóstico do driver.");
    if(readOnly&&health.Problem==22)throw new Exception("Porta desabilitada. Selecione Recuperar e testar para solicitar habilitação.");
    var owner=RdpPortUse.Check(health.Problem!=0?null:HardwareInventory.Com1Target());log(owner.Explanation);outcome.Owner=owner.Owner;if(owner.ConfirmedRdp){outcome.RdpOwned=true;throw new Exception("Em uso no RDP. Nenhuma conexão encerrada.");}
    if(locked&&(owner.MstscPresent||owner.Owner.Length>0))throw new Exception("A porta pode estar em uso por "+(owner.Owner.Length>0?owner.Owner:"uma conexão remota")+". Ela não foi desligada.");
    if(!readOnly){
     Native.CheckRebootPending(device.Id);token.ThrowIfCancellationRequested();
     if(health.Problem==22){Prepare(port,device.Id,null,device);Phase("DeviceChanging");step(1,port+" já desabilitada (22)");outcome.OffConfirmed=true;step(2,"Ligando "+port);auditAction("Solicitação de habilitação");DeviceController.Change(device.Id,true,log);RecoveryCycle.WaitForState(delegate{return HardwareInventory.TransitionState(device.Id);},0,delegate(int s){Thread.Sleep(s*1000);},log);outcome.OnConfirmed=true;outcome.Cycle="Somente habilitação";step(2,port+" ligada (0)");}
     else {
      // A failed port cannot be opened, so there are no session parameters to preserve.
      bool failedStart=RecoveryCycle.FailedStart(health.Problem);if(failedStart)log(port+" travada (código "+health.Problem+"): não há sessão aberta para guardar.");else try{snapshot=SerialSessionSnapshot.Capture(device.Id);log("Parâmetros anteriores: "+snapshot.Description);}catch(SerialOpenException ex){if(!locked||!SerialFeedback.AccessDenied(ex))throw;log(port+" não aceita abertura: os parâmetros da sessão não podem ser guardados e voltam ao padrão do Windows.");}token.ThrowIfCancellationRequested();Prepare(port,device.Id,snapshot,device);Phase("DeviceChanging");attempted=true;
      ReliableCycle.Execute(delegate{token.ThrowIfCancellationRequested();step(1,"Desligando "+port);auditAction("Solicitação de desabilitação");DeviceController.Change(device.Id,false,log);},delegate{return HardwareInventory.TransitionState(device.Id);},delegate{cleanup=true;step(2,"Ligando "+port);auditAction("Solicitação de habilitação");DeviceController.Change(device.Id,true,log);},delegate(int s){if(cleanup)Thread.Sleep(s*1000);else if(token.WaitHandle.WaitOne(s*1000))token.ThrowIfCancellationRequested();},delegate{outcome.OffConfirmed=true;auditAction("Desabilitação confirmada: 22");step(1,port+" desligada (22)");},delegate{outcome.OnConfirmed=true;auditAction("Habilitação confirmada: 0");step(2,port+" ligada (0)");},log);
      outcome.CycleOk=true;outcome.Cycle=(failedStart?health.Problem+" → ":"")+"22 → 0 confirmado";
     }
     DeviceController.WaitMapped(device.Id,log);device.VerifyAfter();
    }
    if(snapshot!=null&&attempted)RestorationGuard.Attempt(delegate{snapshot.Restore(log);auditAction("DCB e timeouts restaurados e conferidos");},delegate{Keep(snapshot,port,device.Id);});
    if(record!=null)Complete();
    token.ThrowIfCancellationRequested();step(3,"Recebendo peso — "+port+" · "+SerialProfile.Current.Seconds+" s");outcome.ReadAttempted=true;var evidence=new WeightEvidence();
    var result=SerialReceiver.Read(token,delegate(WeightFrame received){evidence.Record(received);frame(received);},tick,log,delegate(Native.Dcb d,Native.Timeouts t){Prepare(port,device.Id,SerialSessionSnapshot.FromRecorded(device.Id,d,t),device);Phase("SessionChanging");auditAction("Configuração temporária da recepção solicitada");});
    outcome.Bytes=result.Parser.Bytes;outcome.Frames=result.Parser.Frames;outcome.Unrecognized=result.Parser.Unrecognized;outcome.Restored=result.Restored;outcome.Cancelled=result.Cancelled;outcome.LastDisplay=evidence.LastDisplay;
    var assessment=evidence.Assess(result.Quality,result.Elapsed,result.Restored,result.Cancelled,result.Error);outcome.WeightConfirmed=assessment.CompatibleFlow;outcome.EvidenceDescription=assessment.Description+Environment.NewLine+ConnectionEvidence.Local(outcome.Verified,result.HasOriginal,assessment.CompatibleFlow).Describe();
    outcome.Reception=result.Cancelled?"Cancelado":outcome.WeightConfirmed?result.Parser.Frames+" pesos; fluxo confirmado":result.Parser.Frames>0?result.Parser.Frames+" pesos; fluxo parcial":result.Parser.Bytes==0?"Sem dados":result.Parser.Bytes+" bytes; sem peso reconhecido";
    if(evidence.MixedUnits)outcome.Reception+="; unidades divergentes";
    outcome.FcNotes=FcNotes(port,result);if(outcome.FcNotes.Length>0)outcome.EvidenceDescription+=Environment.NewLine+outcome.FcNotes;
    if(!result.Restored&&result.HasOriginal)Keep(SerialSessionSnapshot.FromRecorded(device.Id,result.OriginalDcb,result.OriginalTimeouts),port,device.Id);
    if(result.Restored&&record!=null)Complete();
    if(!string.IsNullOrEmpty(result.Error))throw new SerialSessionException(result.Error,result.Failure);
   }catch(OperationCanceledException){outcome.Cancelled=true;outcome.Reception="Cancelado";if(outcome.OffConfirmed&&outcome.OnConfirmed)outcome.Cycle="Cancelado; religação confirmada";log("Parada solicitada em "+port+"; conferindo religação e restauração.");}
   catch(Exception ex){var error=ErrorDetails.From(ex);errorOrigin=error.Origin+"/"+error.Kind;errorCode=error.Code;if(IsOutcomeUnknown(ex)&&record!=null)Phase("OutcomeUnknown");outcome.Error=ex.Message;outcome.AccessDenied=SerialFeedback.AccessDenied(ex);outcome.NeedsRestart=ex is RebootPendingException||(ex is RecoveryFailureException&&((RecoveryFailureException)ex).RequiresRestart);log("ATENÇÃO "+port+": "+ex.Message);}
   finally {
    if(snapshot!=null&&attempted&&!snapshot.RestoreAttempted){if(OperationDeadline.Active||record!=null&&record.Phase=="OutcomeUnknown")Keep(snapshot,port,device.Id);else{var failure=FinishInterrupted(snapshot,port,device.Id,outcome.NeedsRestart,delegate{snapshot.Restore(log);},delegate{return HardwareInventory.Health(device.Id);},Complete);if(failure!=null){outcome.Restored=false;outcome.Error+=" Restauração: "+failure.Message;}else log(HasPending?"Parâmetros restaurados, mas o Windows ainda tem alteração pendente nesta porta. O diário foi mantido para conferência após o reinício.":"Ciclo interrompido: porta ativa, parâmetros conferidos e diário concluído.");}}
    if(snapshot==null&&attempted&&record!=null&&record.Dcb==null&&!OperationDeadline.Active&&record.Phase!="OutcomeUnknown")FinishFailedPort(device.Id,outcome.NeedsRestart,log);
    if(HasPending)outcome.Restored=false;
    if(OperationDeadline.Active)log("Estado final não consultado enquanto a chamada anterior ao Windows permanece ativa.");else if(device!=null)try{var health=HardwareInventory.Health(device.Id);outcome.NeedsRestart|=health.RestartPending||attempted&&health.Problem==0&&health.PersistedDisabled;outcome.NeedsEnable=attempted&&health.Problem==22;}catch(Exception ex){outcome.Error+=" Estado final não confirmado: "+ex.Message;}
    if(!outcome.Restored||outcome.Error.Length>0||outcome.Cancelled)outcome.WeightConfirmed=false;
    log("RESULTADO "+port+": ciclo="+outcome.Cycle+"; recepção="+outcome.Reception+"; restaurado="+outcome.Restored+"; "+OutcomeText.Label(outcome));
    outcome.DiagnosticFailures=reporting.FailureCount;outcome.DiagnosticWarning=reporting.Summary;
    var finalEvent=PersistentHistory.Create(operation,port,device==null?"Não identificado":device.Id,"Final",OutcomeText.Label(outcome));finalEvent.CycleRequested=!readOnly;finalEvent.CycleConfirmed=outcome.CycleOk;finalEvent.ReadAttempted=outcome.ReadAttempted;finalEvent.WeightConfirmed=outcome.WeightConfirmed;finalEvent.Cancelled=outcome.Cancelled;finalEvent.HasError=outcome.Error.Length>0;finalEvent.DiagnosticFailures=outcome.DiagnosticFailures;finalEvent.LocalResult=outcome.Reception;finalEvent.Restored=outcome.Restored;finalEvent.RestartPending=outcome.NeedsRestart;finalEvent.Bytes=outcome.Bytes;finalEvent.Frames=outcome.Frames;finalEvent.Seconds=clock.Elapsed.TotalSeconds;finalEvent.ErrorOrigin=errorOrigin;finalEvent.ErrorCode=errorCode;if(!token.IsCancellationRequested||outcome.ReadAttempted||attempted)history(finalEvent);outcome.DiagnosticFailures=reporting.FailureCount;outcome.DiagnosticWarning=reporting.Summary;
   }
   return outcome;
  }
 }
 internal static class DeviceController {
  public static void WaitMapped(string id,Action<string> log){
   log=DiagnosticLog.From(log).Write;
   for(int i=0;i<10;i++){
    if(!string.Equals(Device.Reg(Device.EnumPath(id)+@"\Device Parameters","PortName"),SelectedPort.Name,StringComparison.OrdinalIgnoreCase))throw new Exception("A numeração da porta mudou; mapeamento não confirmado.");
    int count=0;foreach(var entry in Device.Mapping())if(string.Equals(entry.Value,SelectedPort.Name,StringComparison.OrdinalIgnoreCase))count++;
    if(count>1)throw new Exception("Mapeamento duplicado; nenhuma configuração será aplicada.");
    if(count==1)return;
    log("Aguardando mapeamento de "+SelectedPort.Name+" ("+i+"/10 s).");Thread.Sleep(1000);
   }
   throw new Exception("O Windows não publicou o mapeamento da porta em 10 segundos.");
  }
  public static void Change(string id,bool enable,Action<string> log){
   log=DiagnosticLog.From(log).Write;
   var text=new BoundedText();try{OperationDeadline.Run(delegate{ChangeCore(id,enable,text.Add);},30000);}finally{if(text.Value.Length>0)log(text.Value);}
  }
  static void ChangeCore(string id,bool enable,Action<string> log){
   if(!string.Equals(Device.Reg(Device.EnumPath(id)+@"\Device Parameters","PortName"),SelectedPort.Name,StringComparison.OrdinalIgnoreCase))throw new Exception("Identidade da porta mudou.");
   var os=Environment.OSVersion.Version;if(WindowsSupport.NeedsSetupApi(os.Major,os.Minor,os.Build)){LegacyDeviceControl.Change(id,enable,log);return;}
   PnpUtil(id,enable,log);
  }
  // The caller is responsible for validating the exact instance.
  internal static void PnpUtil(string id,bool enable,Action<string> log){
   string dir=Environment.Is64BitOperatingSystem&&!Environment.Is64BitProcess?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Sysnative"):Environment.GetFolderPath(Environment.SpecialFolder.System);
   var info=new ProcessStartInfo(Path.Combine(dir,"pnputil.exe"),(enable?"/enable-device":"/disable-device")+" \""+id+"\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
   NativeToolText.Configure(info);
   using(var p=new Process{StartInfo=info}){
    var text=new BoundedText();DataReceivedEventHandler receive=delegate(object sender,DataReceivedEventArgs args){if(args.Data!=null)text.Add(args.Data);};p.OutputDataReceived+=receive;p.ErrorDataReceived+=receive;
    p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();int waited=0;while(!p.WaitForExit(1000)){waited++;if(waited%10==0)log("Aguardando o Windows concluir "+SelectedPort.Name+" há "+waited+" s. Não feche a janela.");}p.WaitForExit();string output=text.Value;log(output);PnpResult.Validate(p.ExitCode,output);
   }
  }
 }
 internal sealed class BoundedText {
  readonly object sync=new object();readonly StringBuilder head=new StringBuilder(),tail=new StringBuilder();int removed;
  public void Add(string line){lock(sync){line=(line??"")+Environment.NewLine;if(head.Length<6000){int count=Math.Min(6000-head.Length,line.Length);head.Append(line.Substring(0,count));line=line.Substring(count);}tail.Append(line);if(tail.Length>6000){removed+=tail.Length-6000;tail.Remove(0,tail.Length-6000);}}}
  public string Value{get{lock(sync)return head.ToString()+(removed>0?"\n[saída intermediária abreviada]\n":"")+tail.ToString();}}
 }
}
