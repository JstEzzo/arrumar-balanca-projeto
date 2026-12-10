using System;using System.Collections.Generic;using System.Linq;using RepairApp;
class TestAutoRecovery {
 static int n;static void Check(bool ok,string name){if(!ok)throw new Exception(name);n++;Console.WriteLine("OK: "+name);}
 sealed class World {
  internal Queue<PortOutcome> Results=new Queue<PortOutcome>();internal List<string> Calls=new List<string>();internal Queue<string[]> Mice=new Queue<string[]>();internal bool Locked,Confirm,Accept=true,Pending,PendingAfterCycle,Remote;internal string[] Terminals=new string[0];internal Exception MouseFailure;
  internal AutoRecovery Engine(){return new AutoRecovery{
   Execute=delegate(string p,bool read){if(Pending)throw new Exception("operacao com pendencia");Calls.Add((read?"ler ":"ciclo ")+p);if(!read&&PendingAfterCycle)Pending=true;return Results.Dequeue();},
   FindMouse=delegate(string p){return Mice.Count>0?Mice.Dequeue():new string[0];},
   DisableMouse=delegate(string p,string id){if(!Accept)return false;if(MouseFailure!=null)throw MouseFailure;Calls.Add("mouse "+id);return true;},
   RemoteOpen=delegate{return Remote;},TerminalsOpen=delegate{return Terminals;},DriverLocked=delegate(string p){return Locked;},AskLocked=delegate(string p){Calls.Add("perguntar");return Confirm;},AllowLocked=delegate(string p){Calls.Add("liberar");},Pending=delegate{return Pending;},Restore=delegate{Calls.Add("restaurar");Pending=false;},Wait=delegate(int s){Calls.Add("esperar");},Log=delegate(string s){}};}
  internal string Trace {get{return string.Join(",",Calls.ToArray());}}
 }
 static PortOutcome Good(){return new PortOutcome{Verified=true,Problem=0,ReadAttempted=true,Bytes=900,Frames=59,WeightConfirmed=true,LastDisplay="0.021 g"};}
 static PortOutcome Silent(){return new PortOutcome{Verified=true,Problem=0,ReadAttempted=true};}
 static PortOutcome Denied(){return new PortOutcome{Verified=true,Problem=0,ReadAttempted=true,AccessDenied=true,Error="acesso negado"};}
 static PortOutcome Stuck(int code){return new PortOutcome{Verified=true,Problem=code,Error="travada"};}
 static PortOutcome Cycled(PortOutcome o){o.OffConfirmed=o.OnConfirmed=o.CycleOk=true;return o;}
 static void Case(string name,World w,AutoVerdict verdict,string trace,bool repaired,params string[] texts){var r=w.Engine().Run("COM1");Check(r.Verdict==verdict&&w.Trace==trace&&r.Repaired==repaired&&texts.All(t=>r.Text.Contains(t)),name+" ["+r.Verdict+" | "+w.Trace+"]");}
 static World W(params PortOutcome[] o){var w=new World();foreach(var x in o)w.Results.Enqueue(x);return w;}
 static void Main(){
  Case("balanca boa: nada e alterado e o defeito aponta para o FC",W(Good()),AutoVerdict.Working,"ler COM1",false,"FUNCIONANDO NESTE COMPUTADOR","Fórmula Certa");
  foreach(int code in new[]{10,22,43})Case("porta em codigo "+code+" e religada sozinha",W(Stuck(code),Cycled(Good())),AutoVerdict.Working,"ler COM1,ciclo COM1",true,"PORTA RECUPERADA");
  Case("sem dados: um unico ciclo e resposta honesta",W(Silent(),Cycled(Silent())),AutoVerdict.NoData,"ler COM1,ciclo COM1",true,"NÃO ENVIOU DADOS","antes do Fórmula Certa");
  var raw=Silent();raw.Bytes=300;var raw2=Cycled(Silent());raw2.Bytes=310;Case("dados sem peso nao viram sucesso",W(raw,raw2),AutoVerdict.Unrecognized,"ler COM1,ciclo COM1",true,"FORMATO");
  var partial=Silent();partial.Frames=2;partial.Bytes=40;Case("fluxo parcial nao dispara ciclo",W(partial),AutoVerdict.Partial,"ler COM1",false);
  Case("porta ocupada nunca e desligada",W(Denied(),Denied()),AutoVerdict.PortBusy,"ler COM1,esperar,ler COM1,perguntar",false,"nenhuma alteração foi feita","responda Sim");
  var locked=W(Denied(),Denied(),Cycled(Good()));locked.Locked=true;Case("travada com registro do Windows (falha de 04/11) e religada sem perguntar",locked,AutoVerdict.Working,"ler COM1,esperar,ler COM1,liberar,ciclo COM1",true,"PORTA RECUPERADA");
  locked=W(Denied(),Denied(),Cycled(Good()));locked.Confirm=true;Case("sem registro, religa depois do Sim",locked,AutoVerdict.Working,"ler COM1,esperar,ler COM1,perguntar,liberar,ciclo COM1",true,"PORTA RECUPERADA");
  locked=W(Denied());locked.Locked=locked.Remote=true;Case("com conexao remota aberta nunca religa, nem com registro",locked,AutoVerdict.PortBusy,"ler COM1",false,"conexão remota está aberta");
  // rc12: a serial terminal left open is named, and the port is never treated as locked.
  locked=W(Denied());locked.Locked=true;locked.Terminals=new[]{"TERMINAL.exe"};Case("terminal serial aberto e citado e a porta nao e religada, nem com registro",locked,AutoVerdict.PortBusy,"ler COM1",false,"(TERMINAL.exe)","O programa TERMINAL.exe está aberto","Feche-o","nenhuma alteração foi feita");
  locked=W(Denied());locked.Confirm=true;locked.Terminals=new[]{"TERMINAL.exe","putty.exe"};Case("dois terminais abertos: nao pergunta nem religa",locked,AutoVerdict.PortBusy,"ler COM1",false,"Os programas TERMINAL.exe, putty.exe estão abertos","Feche-os");
  locked=W(Denied());locked.Locked=locked.Remote=true;locked.Terminals=new[]{"TERMINAL.exe"};Case("com conexao remota e terminal, a conexao remota continua sendo citada",locked,AutoVerdict.PortBusy,"ler COM1",false,"conexão remota está aberta");
  var withTerminal=W(Good());withTerminal.Terminals=new[]{"TERMINAL.exe"};Case("terminal aberto nao atrapalha quando o peso chega",withTerminal,AutoVerdict.Working,"ler COM1",false,"FUNCIONANDO NESTE COMPUTADOR");
  var owned=Denied();owned.Owner="TERMINAL.exe";locked=W(owned);locked.Locked=true;Case("programa identificado e citado e a porta nao e religada",locked,AutoVerdict.PortBusy,"ler COM1",false,"TERMINAL.exe");
  Case("programa que larga a porta em 5 s nao causa ciclo",W(Denied(),Good()),AutoVerdict.Working,"ler COM1,esperar,ler COM1",false);
  locked=W(Denied(),Denied(),Cycled(Denied()));locked.Locked=true;Case("um unico ciclo mesmo se continuar negada",locked,AutoVerdict.PortBusy,"ler COM1,esperar,ler COM1,liberar,ciclo COM1,esperar",true,"CONTINUA OCUPADA");
  Check(SerialLock.Matches(@"\Device\Serial7",new object[]{"",@"\Device\Serial7",new byte[40]})&&!SerialLock.Matches(@"\Device\Serial1",new object[]{"",@"\Device\Serial10"})&&!SerialLock.Matches("",new object[]{""})&&!SerialLock.Matches(null,new object[]{null}),"registro 45 vale so para o nome interno exato da porta");
  SerialLock.Confirmed(@"\Device\SerialInexistente",delegate(string text){if(text.Contains("não consultado"))throw new Exception(text);});Check(true,"consulta real ao registro do Windows e aceita");
  string handles="TERMINAL.exe       pid: 900    type: File          1A0: \\Device\\Serial0\r\nSystem             pid: 4      type: File          2A0: \\Device\\Serial1\r\n";
  Check(RdpPortUse.Parse(@"\Device\Serial0",handles).Owner=="TERMINAL.exe"&&RdpPortUse.Parse(@"\Device\Serial1",handles).Owner==""&&RdpPortUse.Parse(@"\Device\Serial2",handles).Owner=="","dono da porta lido da consulta");
  var remote=W(Denied());remote.Remote=true;Case("conexao remota aberta e citada",remote,AutoVerdict.PortBusy,"ler COM1",false,"conexão remota está aberta");
  var rdp=new PortOutcome{Verified=true,Problem=0,RdpOwned=true,Error="rdp"};Case("uso confirmado pelo RDP nao e interrompido",W(rdp),AutoVerdict.RemoteBusy,"ler COM1",false);
  var mouse=W(Denied(),Good());mouse.Mice.Enqueue(new[]{"M1"});Case("falso mouse desligado libera a porta sem ciclo",mouse,AutoVerdict.Working,"ler COM1,mouse M1,ler COM1",true,"PORTA RECUPERADA");
  var no=W(Denied());no.Mice.Enqueue(new[]{"M1"});no.Accept=false;Case("recusa do usuario nao altera nada",no,AutoVerdict.FalseMouse,"ler COM1",false,"desativação foi recusada");
  var fail=W(Denied());fail.Mice.Enqueue(new[]{"M1"});fail.MouseFailure=new Exception("recusado pelo Windows");Case("falha ao desligar o falso mouse e informada",fail,AutoVerdict.FalseMouse,"ler COM1",false,"recusado pelo Windows");
  var late=W(Stuck(43),Cycled(Denied()),Good());late.Mice.Enqueue(new string[0]);late.Mice.Enqueue(new[]{"M2"});Case("falso mouse que nasce ao religar tambem e tratado",late,AutoVerdict.Working,"ler COM1,ciclo COM1,esperar,mouse M2,ler COM1",true);
  var pend=W(Silent(),Cycled(Denied()),Good());pend.PendingAfterCycle=true;pend.Mice.Enqueue(new string[0]);pend.Mice.Enqueue(new[]{"M2"});Case("pendencia causada pelo falso mouse e restaurada antes de ler",pend,AutoVerdict.Working,"ler COM1,ciclo COM1,esperar,mouse M2,restaurar,ler COM1",true);
  var stay=W(Silent(),Cycled(Denied()));stay.PendingAfterCycle=true;Case("pendencia sem causa conhecida fica para o usuario",stay,AutoVerdict.Pending,"ler COM1,ciclo COM1,esperar",true,"RESTAURAR");
  var boot=Stuck(43);boot.NeedsRestart=true;Case("reinicio exigido: um so, sem insistir",W(boot),AutoVerdict.Restart,"ler COM1",false,"UMA VEZ");
  var off=Stuck(43);off.NeedsRestart=true;Case("reinicio exigido pelo ciclo",W(Stuck(43),off),AutoVerdict.Restart,"ler COM1,ciclo COM1",false);
  Case("ciclo que nao resolve informa o computador",W(Stuck(43),Stuck(43)),AutoVerdict.PortFailed,"ler COM1,ciclo COM1",false,"neste computador");
  Case("outro codigo de erro nao recebe ciclo",W(Stuck(28)),AutoVerdict.PortFailed,"ler COM1",false);
  var missing=new PortOutcome{Error="Encontradas: 0"};Case("porta nao identificada nao recebe ciclo",W(missing),AutoVerdict.PortFailed,"ler COM1",false);
  var stop=Silent();stop.Cancelled=true;Case("parar encerra sem ciclo",W(stop),AutoVerdict.Cancelled,"ler COM1",false);
  Case("peso na COM1 explica que nao precisou desligar",W(Good()),AutoVerdict.Working,"ler COM1",false,"Não foi necessário desligar");
  string[] three={"COM1","COM2","COM3"};World all;AutoResult s=null;
  Action<string,World,string,AutoVerdict,string,string> sweep=delegate(string name,World w,string known,AutoVerdict verdict,string trace,string text){s=w.Engine().RunAll(three,known);Check(s.Verdict==verdict&&w.Trace==trace&&s.Text.Contains(text),name+" ["+s.Verdict+" | "+w.Trace+"]");};
  sweep("peso na COM1: todas lidas e nenhuma desligada",W(Good(),Silent(),Silent()),"COM1",AutoVerdict.Working,"ler COM1,ler COM2,ler COM3","pela COM1");
  sweep("peso na COM1 e na COM2: a COM1 decide",W(Good(),Good(),Silent()),"COM2",AutoVerdict.Working,"ler COM1,ler COM2,ler COM3","pela COM1");
  sweep("rc10: peso em outra porta: todas lidas e nenhuma desligada",W(Silent(),Good(),Silent()),"COM1",AutoVerdict.Working,"ler COM1,ler COM2,ler COM3","A balança está na COM2");
  Check(!s.Repaired&&!s.CycleHeld&&s.Text.Contains("Nenhuma porta precisou ser desligada")&&s.Text.Contains("configurado na COM2")&&!s.Text.Contains("PORTA RECUPERADA"),"rc10: peso fora da COM1 so orienta a configuracao do FC");
  all=W(Silent(),Good(),Silent());all.Remote=true;sweep("rc10: peso em outra porta com conexao remota aberta: nada desligado",all,null,AutoVerdict.Working,"ler COM1,ler COM2,ler COM3","A balança está na COM2");Check(!s.CycleHeld,"nada a segurar quando nao ha ciclo");
  var partialElsewhere=Silent();partialElsewhere.Frames=2;partialElsewhere.Bytes=40;sweep("rc10: peso parcial em outra porta tambem nao e desligado",W(Silent(),partialElsewhere,Silent()),"COM1",AutoVerdict.Partial,"ler COM1,ler COM2,ler COM3","com interrupções");
  var ports5=new[]{"COM1","COM5"};var w5=W(Silent(),Good());s=w5.Engine().RunAll(ports5,null);Check(s.Verdict==AutoVerdict.Working&&w5.Trace=="ler COM1,ler COM5"&&s.Text.Contains("A balança está na COM5"),"rc10: balanca na COM5 tambem so e lida");
  sweep("sem peso: so a porta conhecida e religada",W(Silent(),Silent(),Stuck(43),Cycled(Good())),"COM3",AutoVerdict.Working,"ler COM1,ler COM2,ler COM3,ciclo COM3","PORTA RECUPERADA");
  sweep("sem peso e sem porta conhecida: nenhuma religada",W(Silent(),Stuck(43),Denied()),null,AutoVerdict.ChoosePort,"ler COM1,ler COM2,ler COM3","Não foi possível ler COM3");
  var halt=Silent();halt.Cancelled=true;sweep("parar no meio encerra sem ciclo",W(Good(),halt),"COM1",AutoVerdict.Cancelled,"ler COM1,ler COM2","INTERROMPIDA");
  all=W(Good());s=all.Engine().Run("COM3");Check(s.Verdict==AutoVerdict.Working&&all.Trace=="ler COM3"&&!s.Text.Contains("PORTA RECUPERADA")&&!s.Repaired,"rc10: outra porta escolhida na lista com peso nao e desligada");
  all=W(Silent(),Cycled(Good()));s=all.Engine().Run("COM3");Check(s.Verdict==AutoVerdict.Working&&all.Trace=="ler COM3,ciclo COM3"&&s.Repaired,"outra porta escolhida sem peso ainda recebe um ciclo");
  var wait=Good();wait.NeedsRestart=true;all=W(wait);s=all.Engine().Run("COM3");Check(all.Trace=="ler COM3","outra porta com reinicio pendente nao e desligada");
  var rest=W();rest.Mice.Enqueue(new[]{"M3"});int tries=0;rest.Engine().RestorePending("COM1",delegate{if(tries++==0)throw new SerialOpenException(5);});Check(tries==2&&rest.Trace=="esperar,mouse M3","restauracao barrada pelo falso mouse e repetida uma vez");
  rest=W();tries=0;bool kept=false;try{rest.Engine().RestorePending("COM1",delegate{tries++;throw new SerialOpenException(5);});}catch(SerialOpenException){kept=true;}Check(kept&&tries==1,"restauracao negada por outro motivo nao e repetida");
  var p1=new PortIdentity{Port="COM1",Id="A"};var p2=new PortIdentity{Port="COM2",Id="B"};var two=new[]{p1,p2};
  Check(AutoRecovery.KnownPort(new[]{p2},new HistoryEvent[0])=="COM2","porta unica e usada");
  Check(AutoRecovery.KnownPort(two,new HistoryEvent[0])==null,"sem historico nao adivinha");
  Check(AutoRecovery.KnownPort(two,new[]{new HistoryEvent{Port="COM2",Instance="B"},new HistoryEvent{Port="COM1",Instance="a",WeightConfirmed=true}})=="COM1","ultimo peso confirmado define a porta");
  Check(AutoRecovery.KnownPort(two,new[]{new HistoryEvent{Port="COM1",Instance="Z",WeightConfirmed=true}})==null,"dispositivo trocado nao e reaproveitado");
  Check(StartupPolicy.Elevated(new string[0])==" --elevated"&&StartupPolicy.Elevated(new[]{"--port=COM1","--action=auto","x\"y"})=="\"--port=COM1\" \"--action=auto\" --elevated","permissao pedida antes da janela repassa o pedido e fica marcada");
  const string cls="{4d36e96f-e325-11ce-bfc1-08002be10318}";
  Check(SerialMouse.Matches(@"SERENUM\BALLPOINT\5&1&0&0000","sermouse",cls)&&SerialMouse.Matches(@"Serenum\Mouse\5&1&0&0000","sermouse",cls.ToUpperInvariant()),"falso mouse serial reconhecido");
  Check(!SerialMouse.Matches(@"HID\VID_1\2","mouhid",cls)&&!SerialMouse.Matches(@"SERENUM\PNP0000\1","modem",cls)&&!SerialMouse.Matches(@"ACPI\PNP0501\0","Serial","{4d36e978-e325-11ce-bfc1-08002be10318}")&&!SerialMouse.Matches(null,null,null),"mouse USB, modem e a propria porta nunca sao alvo");
  Check(RemoteClients.IsClient("mstsc.exe")&&RemoteClients.IsClient("MSRDC")&&RemoteClients.IsClient("msrdcw.exe")&&RemoteClients.IsClient("RDCMan.exe"),"rc10: clientes de conexao remota antigos e novos reconhecidos");
  Check(!RemoteClients.IsClient("notepad.exe")&&!RemoteClients.IsClient("mstsc2.exe")&&!RemoteClients.IsClient("")&&!RemoteClients.IsClient(null),"rc10: outros programas nao contam como conexao remota");
  Check(RemoteClients.Running()!=null,"rc10: consulta real dos processos nao falha");
  string newer="msrdc.exe          pid: 777    type: File          1A0: "+@"\Device\Serial0"+"\r\n";var viaNew=RdpPortUse.Parse(@"\Device\Serial0",newer);
  Check(viaNew.ConfirmedRdp&&viaNew.Pid==777&&viaNew.Explanation.Contains("conexão remota"),"rc10: porta presa pelo app novo (msrdc) e reconhecida como conexao remota");
  Console.WriteLine("PASS: "+n+" verificacoes do modo automatico; nenhuma porta aberta.");
 }
}