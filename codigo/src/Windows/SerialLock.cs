using System;using System.Diagnostics.Eventing.Reader;using System.Globalization;using System.Linq;using System.Runtime.InteropServices;
namespace RepairApp {
 // After a hardware failure the Windows serial driver records event 45 and refuses every later open with
 // "access denied", although the device still shows code 0. Nobody is using the port; only a cycle frees it.
 internal static class SerialLock {
  [DllImport("kernel32.dll")]static extern ulong GetTickCount64();
  internal static bool Matches(string target,object[] values){return !string.IsNullOrEmpty(target)&&values!=null&&values.Any(v=>string.Equals(v as string,target,StringComparison.OrdinalIgnoreCase));}
  internal static string Query(DateTime sinceUtc){return "*[System[Provider[@Name='Serial'] and (EventID=45) and TimeCreated[@SystemTime>='"+sinceUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ",CultureInfo.InvariantCulture)+"']]]";}
  // Internal names change on every cycle and restart, so only events since the last start, for the current name, count.
  internal static bool Confirmed(string target,Action<string> log){
   try{
    var query=new EventLogQuery("System",PathType.LogName,Query(DateTime.UtcNow.AddMilliseconds(-(double)GetTickCount64()))){ReverseDirection=true};
    using(var reader=new EventLogReader(query))for(int i=0;i<200;i++)using(var e=reader.ReadEvent()){
     if(e==null)break;
     if(Matches(target,e.Properties.Select(p=>p.Value).ToArray())){log("O Windows registrou falha em "+target+" às "+(e.TimeCreated.HasValue?e.TimeCreated.Value.ToString("dd/MM HH:mm:ss"):"horário desconhecido")+" (Serial 45). A porta está travada.");return true;}
    }
    log("Nenhum registro de travamento (Serial 45) de "+target+" desde que o Windows iniciou.");
   }catch(Exception ex){if(ErrorDetails.IsFatal(ex))throw;log("Registro do Windows não consultado: "+ex.Message);}
   return false;
  }
 }
}
