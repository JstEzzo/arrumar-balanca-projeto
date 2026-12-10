using System;using System.IO;using RepairApp;
// Simulated device state with a real journal file in a temporary folder.
class TestInterruptedCycle {
 static int n;static void Check(bool ok,string name){if(!ok)throw new Exception("FALHOU: "+name);n++;Console.WriteLine("OK: "+name);}
 const string Id=@"ACPI\PNP0501\0";
 static readonly PortHealth Active=new PortHealth(8u,0,0);
 sealed class Run {internal RecoveryEngine Engine=new RecoveryEngine();internal RecoveryJournal Journal;internal RecoveryRecord Record;internal bool Completed;internal Exception Failure;}
 static Run Finish(string root,bool restart,Action restore,Func<PortHealth> health,Exception completion){
  var run=new Run{Journal=new RecoveryJournal(Path.Combine(root,Guid.NewGuid().ToString("N")),false)};
  var snapshot=SerialSessionSnapshot.FromRecorded(Id,new Native.Dcb{Length=28,Baud=1200,ByteSize=7},new Native.Timeouts());
  run.Record=run.Journal.Begin("COM1",Id,snapshot);run.Journal.Transition(run.Record,"DeviceChanging");run.Engine.AdoptRecord(run.Record,null);
  run.Failure=run.Engine.FinishInterrupted(snapshot,"COM1",Id,restart,restore,health,delegate{if(completion!=null)throw completion;run.Journal.Transition(run.Record,"Completed");run.Engine.AdoptRecord(null,null);run.Completed=true;});
  return run;
 }
 static void Main(){
  string root=Path.Combine(Path.GetTempPath(),"BK400_Interrupted_"+Guid.NewGuid().ToString("N"));
  try{
   bool restored=false;var run=Finish(root,false,delegate{restored=true;},delegate{Check(restored,"estado consultado somente depois da restauracao");return Active;},null);
   Check(run.Failure==null&&run.Completed&&!run.Engine.HasPending,"parada com porta religada e restaurada nao deixa pendencia falsa");
   Check(run.Journal.Load()==null,"diario em disco libera a operacao seguinte");

   var broken=new InvalidOperationException("restauracao falhou");run=Finish(root,false,delegate{throw broken;},delegate{return Active;},null);
   Check(object.ReferenceEquals(run.Failure,broken)&&!run.Completed&&run.Engine.HasPending&&run.Engine.Pending!=null&&run.Journal.Load()!=null,"falha de restauracao mantem diario, snapshot e erro original");

   run=Finish(root,true,delegate{},delegate{return Active;},null);Check(!run.Completed&&run.Engine.HasPending&&run.Journal.Load()!=null,"reinicio exigido pelo Windows mantem o diario");
   run=Finish(root,false,delegate{},delegate{return new PortHealth(0x108u,0,0);},null);Check(!run.Completed&&run.Engine.HasPending,"marca de reinicio no dispositivo mantem o diario");
   run=Finish(root,false,delegate{},delegate{return new PortHealth(8u,0,1);},null);Check(!run.Completed&&run.Engine.HasPending,"desabilitacao persistida para o proximo boot mantem o diario");
   run=Finish(root,false,delegate{},delegate{return new PortHealth(0u,22,1);},null);Check(!run.Completed&&run.Engine.HasPending,"porta desabilitada nunca conclui o diario");
   run=Finish(root,false,delegate{},delegate{return new PortHealth(0u,0,0);},null);Check(!run.Completed&&run.Engine.HasPending,"porta nao iniciada nunca conclui o diario");
   run=Finish(root,false,delegate{},delegate{throw new IOException("consulta");},null);Check(run.Failure is IOException&&!run.Completed&&run.Engine.HasPending,"estado nao consultado nunca conclui o diario");
   run=Finish(root,false,delegate{},delegate{return Active;},new InvalidOperationException("outra porta mudou"));Check(run.Failure!=null&&run.Engine.HasPending&&run.Journal.Load()!=null,"conferencia final recusada mantem a pendencia");

   Check(RecoveryEngine.IsOutcomeUnknown(new OutcomeUnknownException())&&RecoveryEngine.IsOutcomeUnknown(new RecoveryFailureException(null,new OutcomeUnknownException())),"prazo excedido ao religar tambem e resultado indeterminado");
   Check(!RecoveryEngine.IsOutcomeUnknown(new RecoveryFailureException(new Exception("recusado"),null)),"recusa comum nao vira resultado indeterminado");
   Func<string,PortHealth,bool> blocked=delegate(string phase,PortHealth h){try{RecoveryEngine.RequireRestartFirst(phase,h);return false;}catch(RebootPendingException){return true;}};
   Check(blocked("DeviceChanging",new PortHealth(0x108u,0,1))&&blocked("OutcomeUnknown",new PortHealth(8u,0,1))&&blocked(null,new PortHealth(0x108u,0,0)),"restaurar antes do reinicio exigido e recusado");
   Check(!blocked("DeviceChanging",Active)&&!blocked("DeviceChanging",new PortHealth(0u,22,1)),"porta saudavel ou desabilitada apos o reinicio pode ser restaurada");
   Check(!blocked("SessionChanging",new PortHealth(0x108u,0,0)),"recepcao interrompida nao depende de reinicio");
   string text=OutcomeText.Interrupted(new PortOutcome{Restored=false,NeedsRestart=true},"COM1");Check(text.IndexOf("reinicie",StringComparison.Ordinal)>0&&text.IndexOf("reinicie",StringComparison.Ordinal)<text.IndexOf("RESTAURAR",StringComparison.Ordinal),"tela orienta reiniciar antes de restaurar");
   Check(OutcomeText.Interrupted(new PortOutcome{Restored=false},"COM1").EndsWith("Use RESTAURAR CONFIGURAÇÃO.",StringComparison.Ordinal)&&OutcomeText.Interrupted(new PortOutcome(),"COM1")==null,"demais orientacoes preservadas");
   Console.WriteLine("PASS: "+n+" verificacoes de ciclo interrompido; estado simulado, nenhuma COM acessada.");
  }finally{if(Directory.Exists(root))Directory.Delete(root,true);}
 }
}
