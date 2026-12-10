using System;using System.ComponentModel;using System.Collections.Generic;
namespace RepairApp {
 internal sealed class SerialSessionException:Exception {internal SerialSessionException(string message,Exception inner):base(message,inner){}}
 internal sealed class ConfigurationManagerException:Exception {internal readonly uint Code;internal ConfigurationManagerException(uint code,string action):base(action+" | CONFIGRET=0x"+code.ToString("X")){Code=code;}}
 internal sealed class ErrorDetails {
  internal static bool IsFatal(Exception error){return error is OutOfMemoryException||error is AccessViolationException||error is AppDomainUnloadedException||error is System.Threading.ThreadAbortException;}
  internal string Origin="Application";internal int Code;internal string Kind;
  internal static ErrorDetails From(Exception ex){
   var result=new ErrorDetails{Kind=ex.GetType().Name};var queue=new Queue<Exception>();var seen=new HashSet<Exception>();queue.Enqueue(ex);
   while(queue.Count>0&&seen.Count<32){var e=queue.Dequeue();if(!seen.Add(e))continue;
    if(result.Origin=="Application"&&e is TimeoutException)result.Origin="Deadline";
    if(result.Origin=="Application"&&e is OperationCanceledException)result.Origin="Cancellation";
    var win=e as Win32Exception;if(win!=null){result.Code=win.NativeErrorCode;result.Origin="Win32/"+e.GetType().Name;return result;}
    var cm=e as ConfigurationManagerException;if(cm!=null){result.Code=unchecked((int)cm.Code);result.Origin="ConfigurationManager/CONFIGRET";return result;}
    var aggregate=e as AggregateException;if(aggregate!=null)foreach(var inner in aggregate.InnerExceptions)queue.Enqueue(inner);else if(e.InnerException!=null)queue.Enqueue(e.InnerException);
   }
   if(ex is TimeoutException)result.Origin="Deadline";if(ex is OperationCanceledException)result.Origin="Cancellation";return result;
  }
 }
}
