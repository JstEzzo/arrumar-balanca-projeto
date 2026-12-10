using System;using System.Collections.Generic;using System.Linq;
namespace RepairApp {
 internal enum AutoVerdict {Working,Partial,RemoteBusy,PortBusy,FalseMouse,Restart,Pending,NoData,Unrecognized,PortFailed,ChoosePort,Cancelled}
 internal sealed class AutoResult {
  internal AutoVerdict Verdict;internal string Port="",Text="";internal bool Repaired;
  internal bool CycleHeld {get{return false;}} // kept for the screen; since rc10 a port that delivers weight is never cycled, so no cycle is ever held
  internal bool Success {get{return Verdict==AutoVerdict.Working||Verdict==AutoVerdict.Partial;}}
 }
 // Read first. Change something only when the reading fails, on one port, at most one cycle.
 internal sealed class AutoRecovery {
  internal Func<string,bool,PortOutcome> Execute;          // port, read only
  internal Func<string,IList<string>> FindMouse;           // port -> active false mice
  internal Func<string,string,bool> DisableMouse;          // port, instance -> false when the person declines
  internal Func<bool> RemoteOpen;
  internal Func<string[]> TerminalsOpen=delegate{return new string[0];};   // serial terminal programs that can hold the port (rc12)
  internal Func<string,bool> DriverLocked;                 // Windows recorded that this port failed and refuses opens
  internal Func<string,bool> AskLocked;                    // the person confirms that no program is using the port
  internal Action<string> AllowLocked;                     // accepts one cycle of this port without opening it first
  internal Func<bool> Pending;internal Action Restore;internal Action<int> Wait;internal Action<string> Log;
  internal string Usual="COM1";                            // the port the Fórmula Certa usually reads; weight elsewhere is only reported
  bool repaired,declined,keptLocked,elsewhere;string mouseError="";

  // The scale's port: the only one present, or the last one that delivered weight here and is still the same device.
  internal static string KnownPort(IList<PortIdentity> present,IEnumerable<HistoryEvent> newestFirst){
   if(present.Count==1)return present[0].Port;
   var last=newestFirst.FirstOrDefault(e=>e.WeightConfirmed);
   if(last==null)return null;
   return present.Any(p=>string.Equals(p.Port,last.Port,StringComparison.OrdinalIgnoreCase)&&string.Equals(p.Id,last.Instance,StringComparison.OrdinalIgnoreCase))?last.Port.ToUpperInvariant():null;
  }
  // Reads every port before deciding. At most one is changed: the one with weight or, without weight, the known one.
  internal AutoResult RunAll(IList<string> ports,string known){
   var read=new List<KeyValuePair<string,PortOutcome>>();
   foreach(string port in ports){var o=Execute(port,true);if(o.Cancelled||Pending())return Finish(port,o);read.Add(new KeyValuePair<string,PortOutcome>(port,o));}
   var found=read.Where(x=>HasWeight(x.Value)).OrderBy(x=>x.Value.WeightConfirmed?0:1).ThenBy(x=>Same(x.Key,Usual)?0:Same(x.Key,known)?1:2).ToList();
   if(found.Count>0)return Decide(found[0].Key,found[0].Value);
   foreach(var x in read)if(Same(x.Key,known)){Log("Nenhuma porta entregou peso. A última que funcionou neste computador foi "+x.Key+": só ela pode ser religada.");return Decide(x.Key,x.Value);}
   string inUse=string.Join(", ",read.Where(x=>x.Value.AccessDenied||x.Value.RdpOwned).Select(x=>x.Key).ToArray());
   return new AutoResult{Verdict=AutoVerdict.ChoosePort,Text="BALANÇA NÃO ENCONTRADA — "+ports.Count+" portas foram testadas e nenhuma entregou peso. "+(inUse.Length>0?"Não foi possível ler "+inUse+": porta em uso ou com acesso negado. ":"")+"Como não é possível saber em qual delas a balança está ligada, nenhuma porta foi desligada. Selecione a porta da balança na lista e clique em INICIAR para recuperar somente essa porta."};
  }
  internal AutoResult Run(string port){return Decide(port,Execute(port,true));}
  static bool Same(string a,string b){return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
  static bool HasWeight(PortOutcome o){return o.WeightConfirmed||o.Frames>0&&o.Error.Length==0;}
  AutoResult Decide(string port,PortOutcome o){
   // A port that delivers weight works: cycling it would only interrupt the scale (rc10; before, ports other than COM1 were cycled).
   if(HasWeight(o)&&!Same(port,Usual)&&!o.Cancelled&&!o.NeedsRestart&&!Pending()){
    elsewhere=true;
    Log("O peso chegou pela "+port+", e não pela "+Usual+". A porta funciona; nada foi desligado.");
    return Finish(port,o);
   }
   if(Final(o))return Finish(port,o);
   if(ClearMice(port)){o=Execute(port,true);if(Final(o))return Finish(port,o);}
   if(declined||mouseError.Length>0)return Finish(port,o);
   if(o.AccessDenied){
    // A program that only passes by the port releases it; a locked port never does.
    if(!MayBeLocked(o))return Finish(port,o);
    Wait(5);o=Execute(port,true);if(Final(o))return Finish(port,o);
    if(o.AccessDenied){
     if(!MayBeLocked(o))return Finish(port,o);
     if(!DriverLocked(port)&&!AskLocked(port)){keptLocked=true;return Finish(port,o);}
     if(RemoteOpen())return Finish(port,o);
     Log(port+" recusa abertura e nenhum programa foi encontrado usando.");AllowLocked(port);
    }
   }
   if(!o.AccessDenied&&!CanCycle(o))return Finish(port,o);
   Log("A leitura não trouxe peso. Tentando religar somente "+port+", uma única vez.");
   return Cycle(port);
  }
  AutoResult Cycle(string port){
   var o=Execute(port,false);if(o.OnConfirmed)repaired=true;
   if(o.WeightConfirmed||o.Cancelled||o.NeedsRestart)return Finish(port,o);
   // Re-enabling the port makes Windows look for a mouse again, and it can take a few seconds.
   if(o.AccessDenied||Pending())Wait(5);
   if(ClearMice(port)){if(Pending())Restore();if(!Pending())o=Execute(port,true);}
   return Finish(port,o);
  }
  // Re-enabling the port during a restoration can also give birth to the false mouse, which then blocks it.
  internal void RestorePending(string port,Action restore){
   try{restore();}catch(Exception ex){if(!SerialFeedback.AccessDenied(ex))throw;Wait(5);if(!ClearMice(port))throw;restore();}
  }
  bool Final(PortOutcome o){return o.WeightConfirmed||o.Cancelled||o.NeedsRestart||o.RdpOwned||Pending()||o.Frames>0&&o.Error.Length==0;}
  string[] Terminals(){var t=TerminalsOpen==null?null:TerminalsOpen();return t??new string[0];}
  // A serial terminal left open is a program using the port, not a locked port (rc12).
  bool MayBeLocked(PortOutcome o){return o.Verified&&o.Problem==0&&o.Owner.Length==0&&!RemoteOpen()&&Terminals().Length==0;}
  static bool CanCycle(PortOutcome o){return o.Verified&&!o.AccessDenied&&(o.ReadAttempted||o.Problem==22||RecoveryCycle.FailedStart(o.Problem));}
  bool ClearMice(string port){
   bool cleared=false;
   try{foreach(string id in FindMouse(port)){Log("O Windows criou um falso mouse na porta da balança: "+id);if(!DisableMouse(port,id)){declined=true;return false;}cleared=repaired=true;}}
   catch(OutcomeUnknownException){throw;}
   catch(Exception ex){mouseError=ex.Message;Log("Falso mouse: "+ex.Message);return false;}
   return cleared;
  }
  AutoResult Finish(string port,PortOutcome o){
   return Verdict(port,o);
  }
  static string Notes(PortOutcome o){return string.IsNullOrEmpty(o.FcNotes)?"":" AVISO PARA O FÓRMULA CERTA: "+o.FcNotes;}
  AutoResult Verdict(string port,PortOutcome o){
   var r=new AutoResult{Port=port,Repaired=repaired};string done=repaired&&!elsewhere?"PORTA RECUPERADA — ":"";
   string cycle=elsewhere?" A balança está na "+port+", e não na "+Usual+". Nenhuma porta precisou ser desligada. Verifique se o Fórmula Certa está configurado na "+port+" (Configuração da balança > Porta)."
    :repaired?"":" Não foi necessário desligar e ligar a porta.";
   if(o.Cancelled){r.Verdict=AutoVerdict.Cancelled;r.Text="OPERAÇÃO INTERROMPIDA pelo usuário.";if(Pending())r.Text+=" Há uma restauração pendente em "+port+": clique em RESTAURAR CONFIGURAÇÃO.";return r;}
   if(o.NeedsRestart&&!o.WeightConfirmed){r.Verdict=AutoVerdict.Restart;r.Text="REINICIE O COMPUTADOR UMA VEZ — o Windows só conclui a mudança em "+port+" depois de reiniciar. Salve o trabalho, reinicie e abra este programa novamente."+(Pending()?" Se aparecer RESTAURAR CONFIGURAÇÃO, clique nele.":"");return r;}
   if(Pending()){r.Verdict=AutoVerdict.Pending;r.Text="FALTA RESTAURAR — "+port+" ainda não voltou à configuração anterior. Clique em RESTAURAR CONFIGURAÇÃO.";return r;}
   if(o.WeightConfirmed){r.Verdict=AutoVerdict.Working;r.Text=done+"BALANÇA FUNCIONANDO NESTE COMPUTADOR — foram recebidos "+o.Frames+" pesos pela "+port+" (último: "+o.LastDisplay+")."+cycle+(elsewhere?"":" "+FcGuide.ServerHint)+(repaired&&!elsewhere?" Se a conexão remota já estava aberta, feche-a e abra-a novamente.":"")+Notes(o);return r;}
   if(o.Frames>0&&o.Error.Length==0){r.Verdict=AutoVerdict.Partial;r.Text=done+"A BALANÇA ESTÁ SE COMUNICANDO, mas com interrupções — foram recebidos apenas "+o.Frames+" pesos pela "+port+"."+cycle+" Verifique se a balança está no modo de envio contínuo e repita o teste antes de investigar o Fórmula Certa."+Notes(o);return r;}
   if(o.RdpOwned){r.Verdict=AutoVerdict.RemoteBusy;r.Text="A CONEXÃO REMOTA ESTÁ USANDO A "+port+" — nenhuma alteração foi feita, para não interromper o Fórmula Certa. Para testar a balança neste computador, feche a conexão remota e clique em INICIAR.";return r;}
   if(declined||mouseError.Length>0){r.Verdict=AutoVerdict.FalseMouse;r.Text="O WINDOWS IDENTIFICOU A BALANÇA COMO UM MOUSE — esse mouse falso pode bloquear a "+port+". "+(declined?"A desativação foi recusada e nenhuma outra alteração foi feita. Para corrigir, clique em INICIAR e confirme.":"Não foi possível desativá-lo: "+mouseError);return r;}
   if(o.AccessDenied){
    r.Verdict=AutoVerdict.PortBusy;bool remote=RemoteOpen();
    if(repaired)r.Text="A "+port+" CONTINUA OCUPADA, mesmo após a recuperação — outro programa voltou a usá-la. "+(remote?"Feche a conexão remota":"Feche os programas que usam a balança")+" e clique em INICIAR. Se o problema persistir, reinicie o computador.";
    else if(keptLocked)r.Text="A "+port+" ESTÁ COM ACESSO NEGADO — o religamento foi recusado e nenhuma alteração foi feita. Feche os programas que usam a balança, clique em INICIAR e responda Sim.";
    else {var terminals=remote||o.Owner.Length>0?new string[0]:Terminals();
     r.Text="OUTRO PROGRAMA ESTÁ USANDO A "+port+(o.Owner.Length>0?" ("+o.Owner+")":terminals.Length>0?" ("+string.Join(", ",terminals)+")":"")+" — não foi possível testar a balança e nenhuma alteração foi feita. "+(remote?"A conexão remota está aberta e pode ser a responsável, por causa do Fórmula Certa. Feche-a e clique em INICIAR."
      :terminals.Length>0?SerialTerminals.Describe(terminals)+" e pode estar usando a porta da balança. "+(terminals.Length>1?"Feche-os":"Feche-o")+", ou clique em Disconnect, e clique em INICIAR."
      :"Feche os programas que usam a balança e clique em INICIAR.");}
    return r;
   }
   if(o.ReadAttempted&&o.Error.Length==0&&o.Bytes==0){r.Verdict=AutoVerdict.NoData;r.Text="A "+port+" ABRE NORMALMENTE, MAS A BALANÇA NÃO ENVIOU DADOS"+(repaired?", mesmo depois de religar a porta":"")+". O problema está antes do Fórmula Certa: verifique se a balança está ligada, no modo de envio contínuo e conectada nesta porta.";return r;}
   if(o.ReadAttempted&&o.Error.Length==0){r.Verdict=AutoVerdict.Unrecognized;r.Text="A BALANÇA ENVIA DADOS PELA "+port+", MAS NÃO EM FORMATO DE PESO CONHECIDO ("+o.Bytes+" bytes). Geralmente indica velocidade ou modelo diferente: verifique Configurações. O problema está antes do Fórmula Certa.";return r;}
   r.Verdict=AutoVerdict.PortFailed;r.Text="NÃO FOI POSSÍVEL RECUPERAR A "+port+" — "+o.Error+" O problema está neste computador, não no Fórmula Certa.";return r;
  }
 }
}