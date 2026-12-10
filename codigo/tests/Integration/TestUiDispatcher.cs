using System;using System.Threading;using System.Diagnostics;using System.IO;using System.Windows.Forms;using RepairApp;
class TestUiDispatcher {
 static int n;static void Check(bool ok,string text){if(!ok)throw new Exception(text);n++;Console.WriteLine("OK: "+text);}
 static void Pump(Func<bool> done){var clock=Stopwatch.StartNew();while(!done()){Application.DoEvents();Thread.Sleep(5);if(clock.ElapsedMilliseconds>3000)throw new Exception("fila nao concluiu");}Application.DoEvents();}
 [STAThread]static void Main(){Application.EnableVisualStyles();using(var owner=new Form{Opacity=0,ShowInTaskbar=false}){owner.Show();Application.DoEvents();using(var dispatcher=new UiDispatcher(owner)){
  int delivered=0,completed=0,callbackThread=0;int uiThread=Thread.CurrentThread.ManagedThreadId;
  var worker=new Thread(delegate(){for(int i=0;i<512;i++)dispatcher.Post(delegate{delivered++;},false);dispatcher.Post(delegate{completed++;callbackThread=Thread.CurrentThread.ManagedThreadId;},true);for(int i=0;i<512;i++)dispatcher.Post(delegate{delivered++;},false);});worker.IsBackground=true;worker.Start();Check(worker.Join(1000),"publicacao de1024 atualizacoes nao espera interface ocupada");
  Check(dispatcher.PendingCount<=UiDispatcher.Limit+1&&dispatcher.Dropped==1024-UiDispatcher.Limit,"fila de progresso limitada com conclusao reservada");
  bool resetBlocked=false;try{dispatcher.ResetStatistics();}catch(InvalidOperationException){resetBlocked=true;}Check(resetBlocked,"estatisticas nao sao zeradas com atualizacoes pendentes");
  bool duplicate=false;try{dispatcher.Post(delegate{},true);}catch(InvalidOperationException){duplicate=true;}Check(duplicate,"segunda conclusao pendente nao sobrescreve a primeira");
  Pump(delegate{return completed==1;});Check(delivered==UiDispatcher.Limit&&completed==1,"conclusao nao e descartada por inundacao de progresso");Check(callbackThread==uiThread,"atualizacoes sao entregues na thread proprietaria");
  Check(dispatcher.Warning.Contains("AVISO"),"descarte de atualizacoes gera aviso em vez de sucesso silencioso");dispatcher.ResetStatistics();Check(dispatcher.Dropped==0&&dispatcher.Failures==0,"nova operacao inicia sem avisos antigos");
  bool after=false;completed=0;dispatcher.Post(delegate{throw new IOException("fixture UI");},false);dispatcher.Post(delegate{after=true;},false);dispatcher.Post(delegate{completed++;},true);Pump(delegate{return completed==1;});Check(after&&dispatcher.Failures==1,"falha de atualizacao opcional nao impede a seguinte nem a conclusao");
  dispatcher.Post(delegate{throw new Exception("nao deve executar");},false);dispatcher.Dispose();Check(dispatcher.PendingCount==0,"descarte da janela libera fila e referencias");dispatcher.Post(delegate{throw new Exception("nao deve agendar");},false);Application.DoEvents();Check(dispatcher.PendingCount==0,"janela descartada nao recebe novo trabalho");
 }owner.Close();}Console.WriteLine("PASS: "+n+" verificacoes da fila de interface; sem COM, Clipboard ou processo externo.");}
}
