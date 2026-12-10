using System;using System.IO;using System.Threading;using System.ComponentModel;using RepairApp;
class TestDiagnosticPolicy {
 static int n;static void Check(bool ok,string text){if(!ok)throw new Exception(text);n++;Console.WriteLine("OK: "+text);}
 static void Main(){
  var failure=new IOException("fixture informativa");var sink=DiagnosticLog.From(delegate{throw failure;});sink.Write("inicio");Check(sink.FailureCount==1&&object.ReferenceEquals(sink.FirstFailure,failure),"falha informativa fica registrada com causa original");
  Check(object.ReferenceEquals(DiagnosticLog.From(sink.Write),sink),"camadas compartilham coletor da operacao sem perder avisos");
  for(int i=0;i<10000;i++)sink.Write("teste");Check(sink.FailureCount==10001&&object.ReferenceEquals(sink.LastFailure,failure),"milhares de falhas nao criam lista ilimitada de excecoes");
  var huge=DiagnosticLog.From(delegate{throw new Exception(new string('X',4000));});huge.Write("x");Check(huge.Summary.Length<650,"resumo de falha possui limite de texto");
  var isolated=DiagnosticLog.From(null);isolated.Write("x");Check(isolated.FailureCount==0,"nova operacao nao herda falhas antigas");
  var concurrent=DiagnosticLog.From(delegate{throw new IOException();});var threads=new Thread[4];for(int i=0;i<threads.Length;i++){threads[i]=new Thread(delegate(){for(int j=0;j<250;j++)concurrent.Write("fixture");});threads[i].Start();}foreach(var thread in threads)thread.Join();Check(concurrent.FailureCount==1000,"contagem concorrente preserva todas as ocorrencias");
  bool fatal=false;try{isolated.Notify(delegate{throw new OutOfMemoryException("fixture, sem alocar memoria");});}catch(OutOfMemoryException){fatal=true;}Check(fatal&&isolated.FailureCount==0,"falha grave de runtime nao e ocultada como aviso");
  int state=0;var driver=new Win32Exception(13);bool original=false;try{ReliableCycle.Execute(delegate{state=22;},delegate{return state;},delegate{throw driver;},delegate{},delegate{},delegate{},sink.Write);}catch(RecoveryFailureException ex){original=object.ReferenceEquals(ex.EnableFailure,driver);}Check(original&&state==22,"falha real ao habilitar continua critica e nao indica sucesso");
  state=0;bool cancelled=false;try{ReliableCycle.Execute(delegate{throw new OperationCanceledException();},delegate{return state;},delegate{state=99;},delegate{},delegate{},delegate{},sink.Write);}catch(OperationCanceledException){cancelled=true;}Check(cancelled&&state==0,"cancelamento anterior nao solicita alteracao redundante");
  var row=new PortOutcome{Port="COM1",WeightConfirmed=true,DiagnosticFailures=2};var rows=new[]{row};Check(OutcomeText.Label(row).Contains("registro informativo"),"resultado por porta mostra aviso de log");Check(OutcomeText.Warning(rows,OutcomeText.Summary(rows,false)),"resumo final sinaliza degradacao sem apagar recepcao confirmada");
  var e=PersistentHistory.Create("fixture","COM1","FAKE","Final","");e.Restored=true;e.WeightConfirmed=true;e.DiagnosticFailures=2;var decoded=JsonCodec.Deserialize<HistoryEvent>(JsonCodec.Serialize(e));Check(decoded.DiagnosticFailures==2&&HistoryStatistics.From(new[]{decoded}).Alerts==1,"historico preserva falha informativa separada de erro do dispositivo");
  string root=Path.Combine(Path.GetTempPath(),"BK400_LogPolicy_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);string path=Path.Combine(root,"pending.json");try{
   var journal=new RecoveryJournal(root,false);var record=journal.Begin("COM1",@"ACPI\PNP0501\0",null);File.SetAttributes(path,FileAttributes.ReadOnly);bool blocked=false;int mutations=0;try{journal.Transition(record,"DeviceChanging");mutations++;}catch(IOException){blocked=true;}catch(UnauthorizedAccessException){blocked=true;}Check(blocked&&mutations==0,"persistencia do diario permanece obrigatoria antes de qualquer mutacao simulada");
  }finally{if(File.Exists(path))File.SetAttributes(path,FileAttributes.Normal);Directory.Delete(root,true);}
  Console.WriteLine("PASS: "+n+" verificacoes de politica de diagnostico; sem COM, servico ou Clipboard.");
 }
}
