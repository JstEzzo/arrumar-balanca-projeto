using System;using System.Collections.Generic;using System.Linq;
namespace RepairApp {
 internal sealed class WeightEvidence {
  public int Frames;public bool MixedUnits;public string Unit="",LastDisplay="";
  public void Record(WeightFrame frame){if(frame==null)return;Frames++;string unit=(frame.Unit??"").ToLowerInvariant();if(Unit.Length==0)Unit=unit;else if(Unit!=unit)MixedUnits=true;LastDisplay=frame.Display;}
  internal LocalWeightAssessment Assess(ReceptionQuality quality,double elapsed,bool restored,bool cancelled,string error){return new LocalWeightAssessment(Frames,MixedUnits,Unit,quality,elapsed,restored,cancelled,error);}
  public bool Confirmed(ReceptionQuality quality,double elapsed,bool restored,bool cancelled,string error){return Assess(quality,elapsed,restored,cancelled,error).CompatibleFlow;}
 }
 internal static class PortScope {
  public static int Index(string requested,IList<string> ports){if(string.IsNullOrEmpty(requested)||requested.Equals("ALL",StringComparison.OrdinalIgnoreCase))return 0;for(int i=0;i<ports.Count;i++)if(string.Equals(requested,ports[i],StringComparison.OrdinalIgnoreCase))return i+1;return -1;}
 }
 internal static class OutcomeText {
  public static string Label(PortOutcome value){return BaseLabel(value)+(value.DiagnosticFailures>0?"; aviso: registro informativo incompleto":"");}
  static string BaseLabel(PortOutcome value){if(!value.Restored)return "Restauração pendente";if(value.Cancelled)return "Cancelado";if(value.AccessDenied)return "Acesso negado; ocupação/permissão não confirmada";if(value.RdpOwned)return "Em uso no RDP";if(value.Error.Length>0)return "Falha — "+value.Error;if(value.WeightConfirmed)return "Fluxo local compatível com peso; identidade física não comprovada";if(value.Frames>0)return "Peso parcial; fluxo não confirmado";return value.Bytes==0?"Sem dados; confira conexão e transmissão":"Dados sem quadro de peso reconhecido";}
  // Short texts for the table; the complete one stays in the tooltip, the log and the history.
  public static string ScreenCycle(PortOutcome v){return v.CycleOk?"Concluído":v.CycleRequested?v.Cycle:v.WeightConfirmed?"Não necessário":"Sem alteração";}
  public static string ScreenReception(PortOutcome v){return v.Frames>0?v.Frames+" pesos":v.AccessDenied||v.RdpOwned?"Leitura indisponível":!v.ReadAttempted||v.Error.Length>0?"Não testada":v.Bytes==0?"Sem dados":v.Bytes+" bytes, sem peso";}
  public static string Screen(PortOutcome v){
   if(!v.Restored)return "Falta restaurar a configuração";if(v.Cancelled)return "Parado";if(v.RdpOwned)return "Em uso pela conexão remota";
   if(v.AccessDenied)return v.Owner.Length>0?"Em uso por "+v.Owner:"Acesso negado";if(v.Error.Length>0)return v.Error;
   return v.WeightConfirmed?"A balança está nesta porta":v.Frames>0?"Peso recebido com interrupções":v.Bytes==0?"Nenhum peso nesta porta":"Outro equipamento ou velocidade diferente";
  }
  // Restart comes first: restoring before it cannot finish and the port may come back disabled.
  public static string Interrupted(PortOutcome value,string port){
   if(value.NeedsRestart)return "INTERROMPIDO — Windows indicou reinício pendente em "+port+". Nenhum reboot executado."+(value.Restored?"":" Salve o trabalho, reinicie o computador e só depois use RESTAURAR CONFIGURAÇÃO.");
   if(!value.Restored)return "INTERROMPIDO — restauração pendente em "+port+". Use RESTAURAR CONFIGURAÇÃO.";
   if(value.NeedsEnable)return "INTERROMPIDO — "+port+" ainda desabilitada. Use RESTAURAR CONFIGURAÇÃO se disponível.";
   return null;
  }
  public static string Summary(IList<PortOutcome> list,bool cancelled){string notice=list.Any(x=>x.DiagnosticFailures>0)?" AVISO: registro informativo incompleto; consulte o diagnóstico.":"";if(cancelled)return "PARADO — confira os resultados por porta."+notice;string found=string.Join(", ",list.Where(x=>x.WeightConfirmed).Select(x=>x.Port).ToArray());int errors=list.Count(x=>x.Error.Length>0||!x.Restored);return "FINALIZADO — "+list.Count+" porta(s) verificadas; "+errors+" com falha. "+(found.Length>0?"Fluxo local compatível com peso em "+found+".":"Nenhum fluxo de peso confirmado.")+notice+string.Concat(list.Where(x=>x.WeightConfirmed&&!string.IsNullOrEmpty(x.FcNotes)).Select(x=>" AVISO PARA O FÓRMULA CERTA ("+x.Port+"): "+x.FcNotes).ToArray());}
  public static bool Warning(IList<PortOutcome> list,string final){if(list.Any(x=>x.DiagnosticFailures>0)||final.Contains("AVISO:"))return true;if(final.StartsWith("FINALIZADO — parâmetros anteriores restaurados",StringComparison.Ordinal))return false;return !final.StartsWith("FINALIZADO",StringComparison.Ordinal)||list.Any(x=>x.Error.Length>0||!x.Restored)||!list.Any(x=>x.WeightConfirmed);}
 }
}
