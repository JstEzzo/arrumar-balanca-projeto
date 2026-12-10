using System;
namespace RepairApp {
 // Optional notifications only. Never use this guard for journal persistence or device actions.
 internal sealed class DiagnosticLog {
  readonly Action<string> target;readonly object gate=new object();int failures;Exception first,last;
  DiagnosticLog(Action<string> output){target=output;}
  internal static DiagnosticLog From(Action<string> output){var existing=output==null?null:output.Target as DiagnosticLog;return existing!=null&&output.Method.Name=="Write"?existing:new DiagnosticLog(output);}
  internal int FailureCount {get{lock(gate)return failures;}}
  internal Exception FirstFailure {get{lock(gate)return first;}}
  internal Exception LastFailure {get{lock(gate)return last;}}
  internal string Summary {get{lock(gate){if(failures==0)return "";string message=first.GetType().Name+": "+first.Message;if(message.Length>512)message=message.Substring(0,512)+"…";return "Falha no registro informativo: "+failures+" ocorrência(s); "+message;}}}
  internal void Notify(Action notification){if(notification==null)return;try{notification();}catch(Exception ex){if(ErrorDetails.IsFatal(ex))throw;lock(gate){if(failures<int.MaxValue)failures++;if(first==null)first=ex;last=ex;}}}
  internal void Write(string text){if(target!=null)Notify(delegate{target(text);});}
 }
}
