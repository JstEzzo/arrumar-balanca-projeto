using System;using System.Collections.Generic;
namespace RepairApp {
 internal sealed class HistoryStatistics {
  internal int Finished,CyclesRequested,CyclesConfirmed,ReadsConfirmed,Alerts,Cancelled,RestartPending,LegacyUnknown,WithoutFinal;
  internal static HistoryStatistics From(IEnumerable<HistoryEvent> entries){
   var s=new HistoryStatistics();var starts=new HashSet<string>();var ends=new HashSet<string>();
   foreach(var e in entries){string id=(e.Operation??"")+"|"+(e.Port??"");if(e.Stage=="Before")starts.Add(id);if(e.Stage!="Final")continue;ends.Add(id);s.Finished++;if(e.Schema<2){s.LegacyUnknown++;continue;}if(e.CycleRequested)s.CyclesRequested++;if(e.CycleConfirmed)s.CyclesConfirmed++;if(e.WeightConfirmed)s.ReadsConfirmed++;if(e.Cancelled)s.Cancelled++;if(e.RestartPending)s.RestartPending++;if(e.DiagnosticFailures>0||e.HasError||!e.Restored||e.RestartPending||e.ReadAttempted&&!e.WeightConfirmed&&!e.Cancelled)s.Alerts++;}
   starts.ExceptWith(ends);s.WithoutFinal=starts.Count;return s;
  }
  internal string Summary {get{return Finished+" finalizadas · ciclos confirmados: "+CyclesConfirmed+"/"+CyclesRequested+" · leituras locais: "+ReadsConfirmed+" · alertas: "+Alerts+" · canceladas: "+Cancelled+" · reinício: "+RestartPending+" · antigas sem classificação: "+LegacyUnknown+" · sem evento final no filtro: "+WithoutFinal;}}
 }
}
