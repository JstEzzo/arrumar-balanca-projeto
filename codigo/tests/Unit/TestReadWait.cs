using System;using System.Threading;using RepairApp;
class TestReadWait {
 static int n;static void Check(bool b,string s){if(!b)throw new Exception(s);n++;Console.WriteLine("OK: "+s);}
 static void Main(){
  int calls=0;using(var control=new ReadWaitControl(CancellationToken.None,50,delegate{Interlocked.Increment(ref calls);})){control.Begin();Thread.Sleep(850);Check(control.TimeoutRequested,"espera excessiva solicita cancelamento");Check(calls>=1&&calls<=3,"pedidos de cancelamento limitados");control.End();int before=calls;Thread.Sleep(250);Check(calls==before,"restauracao nao e alvo de cancelamento de leitura");}
  using(var source=new CancellationTokenSource())using(var control=new ReadWaitControl(source.Token,5000,delegate{})){control.Begin();source.Cancel();Thread.Sleep(300);control.End();Check(control.CancellationRequested&&!control.TimeoutRequested,"cancelamento do usuario separado de prazo");}
  using(var control=new ReadWaitControl(CancellationToken.None,20,delegate{throw new InvalidOperationException("driver simulado");})){control.Begin();Thread.Sleep(300);control.End();Check(control.RequestError.Contains("driver simulado"),"falha de solicitacao preservada para diagnostico");}
  var cancelled=new ReceiveResult();cancelled.CaptureFailure(new OperationCanceledException());Check(cancelled.Cancelled&&cancelled.Error=="","parada antes de ReadFile nao vira falha generica");var failed=new ReceiveResult();failed.CaptureFailure(new System.ComponentModel.Win32Exception(995));Check(!failed.Cancelled&&failed.Failure is System.ComponentModel.Win32Exception,"995 sem cancelamento continua sendo falha de E/S");
  Console.WriteLine("PASS: "+n+" verificacoes de leitura simulada; nenhum handle serial aberto.");
 }
}
