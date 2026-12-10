using System;using System.ComponentModel;using RepairApp;
class TestSerialIoFailures {
 static int n;static void Check(bool value,string name){if(!value)throw new Exception(name);n++;Console.WriteLine("OK: "+name);}static SerialIoFailure Failure(Func<bool> call){try{call();throw new Exception("Falha esperada nao ocorreu");}catch(SerialIoFailure ex){return ex;}}
 static void Main(){int calls=0,clears=0;
  Check(SerialIo.RetryCore(delegate{calls++;return new IoReply(true,99);},delegate{clears++;return new IoReply(true,0);},null,"GET")&&calls==1&&clears==0,"sucesso nao consulta erros nem repete chamada");
  var ex=Failure(delegate{return SerialIo.RetryCore(delegate{return new IoReply(false,5);},delegate{clears++;return new IoReply(true,0);},null,"OPEN");});Check(ex.NativeErrorCode==5&&clears==0,"erro diferente de 995 preservado sem tentativa automatica");
  calls=clears=0;Check(SerialIo.RetryCore(delegate{calls++;return new IoReply(calls==2,995);},delegate{clears++;return new IoReply(true,0);},null,"GET")&&calls==2&&clears==1,"995 reconhecido permite exatamente uma tentativa");
  ex=Failure(delegate{return SerialIo.RetryCore(delegate{return new IoReply(false,995);},delegate{return new IoReply(false,1);},null,"SET");});Check(ex.NativeErrorCode==995&&ex.RecoveryCode==1&&ex.RecoveryStage=="ClearCommError","falha secundaria 1 nao substitui erro original 995");
  ex=Failure(delegate{return SerialIo.RetryCore(delegate{return new IoReply(false,995);},delegate{return new IoReply(true,0);},null,"SET");});Check(ex.NativeErrorCode==995&&ex.RecoveryStage=="Nova tentativa","nova falha 995 encerra tentativa sem loop");
  var result=new ReceiveResult();var first=new Win32Exception(995);result.CaptureFailure(first);int restored=0;
  result.TryRestore("timeout",delegate{throw new Win32Exception(1);});result.TryRestore("DCB",delegate{restored++;});
  Check(!result.Restored&&restored==1&&object.ReferenceEquals(first,result.Failure)&&result.RestorationFailures.Count==1,"restauracao continua apos falha e preserva causa principal");
  Check(ErrorDetails.From(new SerialSessionException(result.Error,result.Failure)).Code==995,"codigo principal chega ao diagnostico sem ser sobrescrito");
  var onlyRestore=new ReceiveResult();onlyRestore.TryRestore("DCB",delegate{throw new Win32Exception(6);});Check(onlyRestore.Failure is Win32Exception&&ErrorDetails.From(onlyRestore.Failure).Code==6&&!onlyRestore.Restored,"falha isolada de restauracao tambem possui origem e codigo");
  Check(ErrorDetails.From(new SerialSessionException("wrapper",new TimeoutException("prazo"))).Origin=="Deadline","prazo dentro de encapsulamento preserva origem sem inventar codigo nativo");
  Check(ErrorDetails.From(new SerialSessionException("wrapper",new OperationCanceledException())).Origin=="Cancellation","cancelamento encapsulado nao vira falha generica de aplicativo");
  Native.CheckConfiguration(0,"simulado");Check(true,"CONFIGRET zero permite continuar sem erro inventado");
  bool config=false;try{Native.CheckConfiguration(13,"estado simulado");}catch(ConfigurationManagerException failure){var detail=ErrorDetails.From(failure);config=detail.Origin=="ConfigurationManager/CONFIGRET"&&detail.Code==13;}Check(config,"consulta de estado preserva CONFIGRET sem tratar como Win32");
  Console.WriteLine("PASS: "+n+" falhas simuladas de E/S e restauracao; nenhum driver ou COM acessado.");
 }
}
