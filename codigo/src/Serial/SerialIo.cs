using System;using System.Runtime.InteropServices;using Microsoft.Win32.SafeHandles;
namespace RepairApp {
 internal sealed class SerialIoFailure:System.ComponentModel.Win32Exception {
  internal readonly string Action,RecoveryStage;internal readonly int RecoveryCode;
  internal SerialIoFailure(string action,int original,string stage,int recovery):base(original,action+" | Win32 original="+original+(stage==null?"":"; "+stage+"="+recovery)){Action=action;RecoveryStage=stage;RecoveryCode=recovery;}
 }
 internal struct IoReply {internal bool Success;internal int Error;internal IoReply(bool ok,int code){Success=ok;Error=code;}}
 internal static class SerialIo {
  internal static bool RetryCore(Func<IoReply> call,Func<IoReply> clear,Action<string> log,string name){
   log=DiagnosticLog.From(log).Write;
   var first=call();if(first.Success)return true;
   if(first.Error!=995)throw new SerialIoFailure(name,first.Error,null,0);
   var recognized=clear();if(!recognized.Success)throw new SerialIoFailure(name,first.Error,"ClearCommError",recognized.Error);
   if(log!=null)log(name+": erro original 995 preservado; indicadores consultados. Uma única nova tentativa.");
   var last=call();if(!last.Success)throw new SerialIoFailure(name,first.Error,"Nova tentativa",last.Error);return true;
  }
  internal static bool Retry(SafeFileHandle h,Func<bool> call,Action<string> log,string name){
   log=DiagnosticLog.From(log).Write;
   return RetryCore(delegate{bool ok=call();int code=Marshal.GetLastWin32Error();return new IoReply(ok,code);},delegate{uint flags;Native.ComStatus status;bool ok=Native.ClearCommError(h,out flags,out status);int code=Marshal.GetLastWin32Error();if(ok&&log!=null)log(name+": indicadores reconhecidos=0x"+flags.ToString("X")+"; "+status.InQueue+" bytes mantidos na fila.");return new IoReply(ok,code);},log,name);
  }
  public static bool GetState(SafeFileHandle h,ref Native.Dcb d,Action<string> log){var v=d;bool ok=Retry(h,delegate{return Native.GetCommState(h,ref v);},log,"Consultar DCB");d=v;return ok;}
  public static bool SetState(SafeFileHandle h,ref Native.Dcb d,Action<string> log){var v=d;bool ok=Retry(h,delegate{return Native.SetCommState(h,ref v);},log,"Aplicar DCB");d=v;return ok;}
  public static bool GetTimes(SafeFileHandle h,out Native.Timeouts d,Action<string> log){var v=new Native.Timeouts();bool ok=Retry(h,delegate{return Native.GetCommTimeouts(h,out v);},log,"Consultar timeouts");d=v;return ok;}
  public static bool SetTimes(SafeFileHandle h,ref Native.Timeouts d,Action<string> log){var v=d;bool ok=Retry(h,delegate{return Native.SetCommTimeouts(h,ref v);},log,"Aplicar timeouts");d=v;return ok;}
 }
}
