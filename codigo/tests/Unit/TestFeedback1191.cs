using System;
using System.ComponentModel;
using System.Reflection;
using RepairApp;
class TestFeedback1191 {
 static int count;
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);count++;Console.WriteLine("OK: "+name);}
 static void Main(){
  Check(SerialFeedback.AccessDenied(new SerialOpenException(5)),"erro 5 de abertura seleciona aviso de acesso negado");
  Check(!SerialFeedback.AccessDenied(new Win32Exception(5)),"erro 5 de outra etapa nao e confundido com abertura");
  Check(!SerialFeedback.AccessDenied(new SerialOpenException(2)),"porta ausente nao vira acesso negado");
  Check(!SerialFeedback.AccessDenied(new SerialOpenException(995)),"erro 995 nao vira acesso negado");
  var denied=SerialFeedback.Blocked();var none=SerialFeedback.NoWeight(0);var raw=SerialFeedback.NoWeight(100);
  Check(denied.Weight=="SEM ACESSO"&&denied.Caption.Contains("NÃO CONFIRMADO"),"abertura recusada nao afirma estado da balanca");
  Check(none.Weight=="SEM DADOS"&&none.Hint.Contains("pode estar desligada"),"zero bytes oferece verificacao de energia sem certeza falsa");
  Check(raw.Caption.Contains("DADOS RECEBIDOS")&&!raw.Hint.Contains("desligada"),"dados sem quadro nao sao apresentados como balanca sem energia");
  Check(denied.Status!=none.Status&&none.Status!=raw.Status,"tres falhas distintas recebem resultados distintos");
  bool invalid=false;try{SerialFeedback.NoWeight(-1);}catch(ArgumentOutOfRangeException){invalid=true;}Check(invalid,"contagem invalida nao produz diagnostico falso");
  var factory=typeof(WeightParser).Assembly.GetType("RepairApp.SerialReceiver").GetMethod("OpenFailure",BindingFlags.NonPublic|BindingFlags.Static);
  var actual=(Exception)factory.Invoke(null,new object[]{5});
  Check(actual is Win32Exception&&((Win32Exception)actual).NativeErrorCode==5&&SerialFeedback.AccessDenied(actual),"erro nativo do receptor conserva codigo e chega ao diagnostico correto");
  Console.WriteLine("TOTAL: "+count+" verificacoes; nenhuma porta aberta.");
 }
}
