using System;using System.Threading;using RepairApp;
class TestDeadline {
 static int checks;static void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;Console.WriteLine("OK: "+name);}
 static void Main(){
  int value=0;OperationDeadline.Run(delegate{value=1;},1000);Check(value==1&&!OperationDeadline.Active,"chamada normal conclui e libera trava");
  var failure=new InvalidOperationException("origem");Exception caught=null;try{OperationDeadline.Run(delegate{throw failure;},1000);}catch(Exception ex){caught=ex;}Check(object.ReferenceEquals(failure,caught),"excecao original preservada");
  var release=new ManualResetEvent(false);caught=null;
  try{OperationDeadline.Run(delegate{release.WaitOne();},30);}catch(Exception ex){caught=ex;}
  Check(caught is OutcomeUnknownException,"prazo excedido produz resultado indeterminado");Check(OperationDeadline.Active,"chamada pendente continua rastreada");
  bool blocked=false;try{OperationDeadline.EnsureIdle();}catch(InvalidOperationException){blocked=true;}Check(blocked,"nova operacao bloqueada enquanto chamada esta ativa");
  int enables=0;bool stateQueried=false;caught=null;
  try{ReliableCycle.Execute(delegate{throw new OutcomeUnknownException();},delegate{stateQueried=true;return 22;},delegate{enables++;},delegate(int s){},delegate{},delegate{},delegate(string s){});}catch(Exception ex){caught=ex;}
  Check(caught is OutcomeUnknownException&&enables==0&&!stateQueried,"timeout nao disputa driver com tentativa de religacao");
  release.Set();for(int i=0;i<100&&OperationDeadline.Active;i++)Thread.Sleep(10);Check(!OperationDeadline.Active,"conclusao tardia libera trava sem inventar cancelamento");OperationDeadline.EnsureIdle();release.Dispose();
  Console.WriteLine("PASS: "+checks+" verificacoes de prazo; apenas acoes simuladas, nenhum dispositivo acessado.");
 }
}
