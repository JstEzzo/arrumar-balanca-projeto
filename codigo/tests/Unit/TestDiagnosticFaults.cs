using System;using System.ComponentModel;using System.IO;using RepairApp;
class TestDiagnosticFaults {
 static int pass,fail;
 static readonly Action<string> Broken=delegate{throw new IOException("fixture: destino informativo indisponivel");};
 static void Case(string name,Action body){try{body();pass++;Console.WriteLine("OK: "+name);}catch(Exception ex){fail++;Console.WriteLine("FAIL: "+name+" | "+ex.GetType().Name+" | "+ex.Message);}}
 static void Assert(bool ok,string text){if(!ok)throw new Exception(text);}
 static int Main(){
  Case("consulta antes do ciclo nao falha por log",delegate{RecoveryCycle.WaitForState(delegate{return 0;},0,delegate{},Broken);});
  Case("log apos desligamento nao impede confirmacao e religacao",delegate{int state=0,off=0,on=0;ReliableCycle.Execute(delegate{state=22;},delegate{return state;},delegate{state=0;},delegate{},delegate{off++;},delegate{on++;},Broken);Assert(state==0&&off==1&&on==1,"estado ou confirmacoes incorretos");});
  Case("falha informativa na notificacao nao interrompe habilitacao",delegate{int state=0,on=0;ReliableCycle.Execute(delegate{state=22;},delegate{return state;},delegate{state=0;},delegate{},delegate{Broken("desligada");},delegate{on++;},null);Assert(state==0&&on==1,"nao religou");});
  Case("cancelamento apos desligar preserva causa e religa",delegate{int state=0;bool cancelled=false;try{ReliableCycle.Execute(delegate{state=22;},delegate{return state;},delegate{state=0;},delegate{throw new OperationCanceledException("fixture cancelada");},delegate{},delegate{},Broken);}catch(OperationCanceledException){cancelled=true;}Assert(cancelled&&state==0,"cancelamento mascarado ou porta nao ligada");});
  Case("erro original de dispositivo nao recebe falsa falha de habilitacao",delegate{var original=new Win32Exception(13);try{ReliableCycle.Execute(delegate{throw original;},delegate{return 0;},delegate{throw new Exception("habilitacao redundante");},delegate{},delegate{},delegate{},Broken);throw new Exception("falha original perdida");}catch(RecoveryFailureException ex){Assert(object.ReferenceEquals(ex.InitialFailure,original)&&ex.EnableFailure==null,"log substituiu causa de limpeza");}});
  Case("log durante 995 nao impede unica repeticao",delegate{int calls=0;Assert(SerialIo.RetryCore(delegate{return new IoReply(++calls==2,995);},delegate{return new IoReply(true,0);},Broken,"restaurar")&&calls==2,"repeticao nao ocorreu");});
  Case("995 e suberro preservados mesmo com log quebrado",delegate{int calls=0;try{SerialIo.RetryCore(delegate{return new IoReply(false,++calls==1?995:1);},delegate{return new IoReply(true,0);},Broken,"restaurar");throw new Exception("falha esperada ausente");}catch(SerialIoFailure ex){Assert(ex.NativeErrorCode==995&&ex.RecoveryCode==1&&calls==2,"causa original alterada");}});
  Case("restauracao nao falha por callback informativo",delegate{var result=new ReceiveResult();var primary=new Win32Exception(995);result.CaptureFailure(primary);int calls=0,next=0;result.TryRestore("DCB",delegate{SerialIo.RetryCore(delegate{return new IoReply(++calls==2,995);},delegate{return new IoReply(true,0);},Broken,"restaurar");});result.TryRestore("timeouts",delegate{next++;});Assert(result.Restored&&next==1&&object.ReferenceEquals(primary,result.Failure),"restauracao ou origem perdidas");});
  Console.WriteLine((fail==0?"PASS: ":"RESULT: ")+pass+" verificacoes aprovadas; "+fail+" falhas; oito fixtures, nenhuma COM ou servico.");return fail==0?0:1;
 }
}
