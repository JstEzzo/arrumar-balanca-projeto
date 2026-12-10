using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using RepairApp;
class Tests {
 static int checks;
 static void Check(bool condition,string name){if(!condition)throw new Exception("FALHOU: "+name);checks++;Console.WriteLine("OK: "+name);}
 static byte[] B(string s){return Encoding.ASCII.GetBytes(s);}
 static void Feed(WeightParser p,string s){var b=B(s);p.Feed(b,b.Length,null);}
 static void Main(string[] args) {
  Check(!WindowsSupport.Supported(5,1,2600),"Windows XP fora do suporte desta edicao");
  Check(!WindowsSupport.Supported(6,0,6002),"Windows Vista fora do suporte desta edicao");
  Check(!WindowsSupport.Supported(6,1,7600),"Windows 7 sem SP1 nao e anunciado como suportado");
  Check(WindowsSupport.Supported(6,1,7601)&&WindowsSupport.NeedsSetupApi(6,1,7601),"Windows 7 SP1 seleciona API nativa de dispositivos");
  Check(WindowsSupport.Supported(6,2,9200)&&WindowsSupport.NeedsSetupApi(6,2,9200),"Windows 8 seleciona API nativa");
  Check(WindowsSupport.Supported(6,3,9600)&&WindowsSupport.NeedsSetupApi(6,3,9600),"Windows 8.1 seleciona API nativa");
  Check(WindowsSupport.Supported(10,0,10240)&&WindowsSupport.NeedsSetupApi(10,0,10240),"Windows 10 anterior a 2004 mantem funcao de recuperacao nativa");
  Check(WindowsSupport.NeedsSetupApi(10,0,18363)&&!WindowsSupport.NeedsSetupApi(10,0,19041),"limite de disponibilidade do PnPUtil 2004 respeitado");
  Check(WindowsSupport.Supported(10,0,26200)&&!WindowsSupport.NeedsSetupApi(10,0,26200),"Windows 11 preserva backend existente");
  var legacy=typeof(WeightParser).Assembly.GetType("RepairApp.LegacyDeviceControl");
  var changeType=typeof(WeightParser).Assembly.GetType("RepairApp.LegacyDeviceControl+ChangeParams");
  var installType=typeof(WeightParser).Assembly.GetType("RepairApp.LegacyDeviceControl+InstallParams");
  Check(System.Runtime.InteropServices.Marshal.SizeOf(changeType)==20,"SP_PROPCHANGE_PARAMS tem layout de 20 bytes");
  Check(System.Runtime.InteropServices.Marshal.SizeOf(installType)==(IntPtr.Size==8?584:556),"SP_DEVINSTALL_PARAMS_W respeita alinhamento x86 e x64");
  var actualCom1=new PortHealth(25174282u,0,1);
  Check(actualCom1.Started&&actualCom1.RestartPending&&actualCom1.PersistedDisabled&&actualCom1.PendingDisableWhileActive,"fixture real COM1: ativa com desabilitacao persistida e reinicio pendente");
  var actualCom2=new PortHealth(25174026u,0,0);
  Check(actualCom2.Started&&!actualCom2.RestartPending&&!actualCom2.PersistedDisabled,"fixture real COM2 a COM6: iniciadas sem pendencia");
  Check(actualCom1.Describe().Contains("persistida")&&!actualCom2.Describe().Contains("próxima inicialização"),"diagnostico diferencia estado atual e configuracao persistida");
  Check(!new PortHealth(0,22,1).PendingDisableWhileActive,"porta efetivamente desabilitada nao vira porta ativa pendente");
  Check(!new PortHealth(2,0,0).Started,"driver carregado sem DN_STARTED nao e dispositivo iniciado");
  Check(Compatibility.AliasMatches("\\Device\\Serial5\0\\Device\\Serial4\0","\\Device\\Serial5"),"QueryDosDevice usa primeiro destino atual, ignora mapeamento antigo");
  Check(!Compatibility.AliasMatches("\\Device\\RdpDrPort\\COM1\0","\\Device\\Serial5"),"alias redirecionado nao e confundido com COM1 fisica");
  Check(!Compatibility.AliasMatches("",null),"alias ausente nao e validado");
  Check(Compatibility.BlockCycleForOpenError(5),"erro 5 impede reinicio enquanto a porta pode estar ocupada");
  Check(Compatibility.BlockCycleForOpenError(2),"erro de porta ausente exige investigacao antes do ciclo");
  bool code50Pending=false;
  try{PnpResult.Validate(50,"O dispositivo está aguardando a reinicialização do sistema para concluir uma operação anterior. Não há suporte para este comando neste sistema operacional.");}catch(RebootPendingException){code50Pending=true;}
  Check(code50Pending,"retorno real 50 com mensagem de pendencia nao e classificado apenas como Windows incompativel");
  bool code50Unsupported=false;
  try{PnpResult.Validate(50,"The request is not supported.");}catch(NotSupportedException){code50Unsupported=true;}
  Check(code50Unsupported,"erro 50 isolado nao vira diagnostico de reinicio obrigatorio");
  var serialType=typeof(WeightParser).Assembly.GetType("RepairApp.SerialReceiver");
  var dcbType=typeof(WeightParser).Assembly.GetType("RepairApp.Native+Dcb");
  Check(System.Runtime.InteropServices.Marshal.SizeOf(dcbType)==28,"layout DCB nativo permanece com 28 bytes");
  var infoType=typeof(WeightParser).Assembly.GetType("RepairApp.HardwareInventory+DevInfo");
  Check(System.Runtime.InteropServices.Marshal.SizeOf(infoType)==(IntPtr.Size==8?32:28),"layout SetupAPI respeita arquitetura do processo");
  var sameDcb=serialType.GetMethod("SameSettings",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
  object originalDcb=Activator.CreateInstance(dcbType),restoredDcb=Activator.CreateInstance(dcbType);
  dcbType.GetField("Baud").SetValue(originalDcb,4800u);
  dcbType.GetField("Baud").SetValue(restoredDcb,4800u);
  Check((bool)sameDcb.Invoke(null,new object[]{originalDcb,restoredDcb}),"restauracao aceita valores originais iguais");
  dcbType.GetField("ByteSize").SetValue(restoredDcb,(byte)7);
  Check(!(bool)sameDcb.Invoke(null,new object[]{originalDcb,restoredDcb}),"restauracao detecta bits de dados divergentes");
  dcbType.GetField("ByteSize").SetValue(restoredDcb,(byte)0);
  dcbType.GetField("Flags").SetValue(restoredDcb,0x1010u);
  Check(!(bool)sameDcb.Invoke(null,new object[]{originalDcb,restoredDcb}),"restauracao detecta alteracao em DTR e RTS");
  var timeType=typeof(WeightParser).Assembly.GetType("RepairApp.Native+Timeouts");
  var sameTimes=serialType.GetMethod("SameTimeouts",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
  object originalTimes=Activator.CreateInstance(timeType),restoredTimes=Activator.CreateInstance(timeType);
  timeType.GetField("ReadConstant").SetValue(restoredTimes,200u);
  Check(!(bool)sameTimes.Invoke(null,new object[]{originalTimes,restoredTimes}),"restauracao detecta timeout de teste deixado ativo");
  var openFailureMethod=typeof(WeightParser).Assembly.GetType("RepairApp.SerialReceiver").GetMethod("OpenFailure",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
  var accessFailure=(System.ComponentModel.Win32Exception)openFailureMethod.Invoke(null,new object[]{5});
  Check(accessFailure.NativeErrorCode==5&&accessFailure.Message.Contains("erro 5"),"erro real de abertura preservado na mensagem");
  var missingFailure=(System.ComponentModel.Win32Exception)openFailureMethod.Invoke(null,new object[]{2});
  Check(missingFailure.NativeErrorCode==2&&missingFailure.Message.Contains("erro 2"),"porta ausente nao e apresentada como ocupacao de outro programa");
  Check(RecoveryCycle.CanReadWithoutDeviceReset(0,1),"porta ativa e unica pode tentar leitura sem operacao PnP");
  Check(!RecoveryCycle.CanReadWithoutDeviceReset(22,0),"porta desabilitada nao e tratada como apta para leitura");
  Check(!RecoveryCycle.CanReadWithoutDeviceReset(0,2),"mapeamento duplicado nao e usado para leitura");
  bool pending=false;
  try { PnpResult.Validate(0,"Falha ao desabilitar o dispositivo. O dispositivo está aguardando a reinicialização do sistema para concluir uma operação anterior."); } catch(RebootPendingException) { pending=true; }
  Check(pending,"pendencia de reboot detectada mesmo com codigo de saida zero");
  pending=false;
  try { PnpResult.Validate(0,"Falha ao habilitar. O dispositivo estß aguardando a reinicializaþÒo do sistema para concluir uma operaþÒo anterior."); } catch(RebootPendingException) { pending=true; }
  Check(pending,"pendencia detectada tambem no texto antigo com caracteres corrompidos");
  pending=false;
  try { PnpResult.Validate(0,"The device is pending a system reboot to complete a previous operation."); } catch(RebootPendingException) { pending=true; }
  Check(pending,"pendencia de reboot reconhecida em ingles");
  pending=false;
  try { PnpResult.Validate(3010,""); } catch(RebootPendingException) { pending=true; }
  Check(pending,"codigo 3010 preserva exigencia de reinicio");
  bool operationRejected=false;
  try { PnpResult.Validate(0,"Falha ao desabilitar o dispositivo: acesso negado."); } catch(Exception) { operationRejected=true; }
  Check(operationRejected,"falha textual com codigo zero nao vira sucesso");
  PnpResult.Validate(0,"Dispositivo desabilitado com êxito.");
  Check(true,"resposta normal de sucesso continua aceita");
  int unwantedEnable=0;pending=false;
  try { RecoveryCycle.Execute(delegate{throw new RebootPendingException("pendente");},delegate{return 0;},delegate{unwantedEnable++;},delegate(int s){},delegate{},delegate{}); } catch(RecoveryFailureException ex) { pending=ex.RequiresRestart; }
  Check(pending&&unwantedEnable==0,"nao repete habilitacao apos o Windows exigir reboot");
  int delayedQuery=0,delayedWait=0;
  RecoveryCycle.WaitForState(delegate{return ++delayedQuery<4?0:22;},22,delegate(int s){delayedWait+=s;},null);
  Check(delayedQuery==4&&delayedWait==3,"aguarda codigo 22 atrasado sem repetir desabilitacao");
  delayedQuery=0;
  RecoveryCycle.WaitForState(delegate{return ++delayedQuery<3?22:0;},0,delegate(int s){},null);
  Check(delayedQuery==3,"aguarda habilitacao atrasada antes de confirmar ligada");
  delayedQuery=0;
  RecoveryCycle.WaitForState(delegate{if(++delayedQuery<3)throw new Exception("transicao");return 22;},22,delegate(int s){},null);
  Check(delayedQuery==3,"consulta transitoria indisponivel e repetida dentro do limite");
  delayedQuery=0;bool stateTimedOut=false;string stateFailure="";
  try{RecoveryCycle.WaitForState(delegate{delayedQuery++;return 0;},22,delegate(int s){},null);}catch(Exception ex){stateTimedOut=true;stateFailure=ex.Message;}
  Check(stateTimedOut&&delayedQuery==11&&stateFailure.Contains("esperado: 22")&&stateFailure.Contains("estado: 0"),"limite de espera mantem falha real com estado observado");
  int delayedOff=0,delayedOn=0,transition=0;
  RecoveryCycle.Execute(delegate{delayedOff++;},delegate{if(delayedOn>0)return 0;return ++transition<4?0:22;},delegate{delayedOn++;},delegate(int s){},delegate{},delegate{});
  Check(delayedOff==1&&delayedOn==1,"ciclo com atraso solicita desligar e ligar uma unica vez");
  var flagsMethod=typeof(WeightParser).Assembly.GetType("RepairApp.SerialReceiver").GetMethod("ReceiveFlags",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
  uint inputFlags=0xFFFFFFFF;
  uint receiveFlags=(uint)flagsMethod.Invoke(null,new object[]{inputFlags});
  Check((receiveFlags&16384u)==0,"abortar apos erro desativado durante recepcao");
  Check((receiveFlags&0x3030u)==(inputFlags&0x3030u),"controle DTR e RTS preservado na configuracao temporaria");
  Check((receiveFlags&1u)!=0&&(receiveFlags&(4u|8u|256u|512u))==0,"recepcao binaria sem controle de fluxo por software");
  Check(RecoveryCycle.AcceptInitialMapping(0,22),"COM1 desabilitada pode ser recuperada sem mapeamento ativo");
  Check(RecoveryCycle.AcceptInitialMapping(1,0),"COM1 ativa com mapeamento unico continua aceita");
  Check(RecoveryCycle.AcceptInitialMapping(0,10)&&RecoveryCycle.AcceptInitialMapping(0,43)&&!RecoveryCycle.AcceptInitialMapping(0,28),"porta travada (10/43) pode ser religada; outros codigos continuam bloqueados");
            Check(!RecoveryCycle.AcceptInitialMapping(0,0),"mapeamento ausente em porta ativa continua bloqueado");
  Check(!RecoveryCycle.AcceptInitialMapping(2,22)&&!RecoveryCycle.AcceptInitialMapping(2,0),"mapeamento duplicado continua bloqueado");
  int enableCount=0;bool ready=false;
  RecoveryCycle.EnableDisabled(delegate{enableCount++;},delegate{return 0;},delegate(int seconds){},delegate{ready=true;});
  Check(enableCount==1&&ready,"porta ja desabilitada e habilitada uma unica vez");
  ready=false;bool enableFailed=false;
  try{RecoveryCycle.EnableDisabled(delegate{},delegate{return 22;},delegate(int seconds){},delegate{ready=true;});}catch{enableFailed=true;}
  Check(enableFailed&&!ready,"habilitacao sem estado iniciado nao indica sucesso");
  string message="S         0.021g\n\r";
  for(int split=0;split<=message.Length;split++) {
   var p=new WeightParser();Feed(p,message.Substring(0,split));Feed(p,message.Substring(split));
   if(p.Frames!=1||p.Last.Value!=0.021m)throw new Exception("Mensagem partida: "+split);
  }
  Check(true,"peso reconstruido em todas as posicoes de corte");
  var joined=new WeightParser();Feed(joined,message+"S         0.019g\r\n"+"S         0.027g\n\r");
  Check(joined.Frames==3&&joined.Last.Value==0.027m,"varios pesos no mesmo bloco");
  var units=new WeightParser();Feed(units,"S - 1,250mg\r\n+2.300kg\n");
  Check(units.Frames==2&&units.Last.Value==2.300m&&units.Last.Unit=="kg","sinal, virgula e unidade preservados");
  var invalid=new WeightParser();Feed(invalid,"ERRO\n0.030\nS NaNg\n");Check(invalid.Frames==0&&invalid.Unrecognized==3,"nao inventa peso em mensagens invalidas");
  var partial=new WeightParser();Feed(partial,"S 0.031g");Check(partial.Frames==0,"nao mostra mensagem incompleta como peso");Feed(partial,"\r");Check(partial.Frames==1,"peso aparece apos delimitador");
  var overflow=new WeightParser();Feed(overflow,new string('A',800)+"\n"+message);Check(overflow.Oversize==1&&overflow.Frames==1,"limite de memoria e recuperacao apos lixo");
  if(args.Length>0){var fromLog=new WeightParser();foreach(var line in File.ReadAllLines(args[0]))if(line.StartsWith("RX: "))Feed(fromLog,line.Substring(4).Replace("<LF>","\n").Replace("<CR>","\r"));Check(fromLog.Frames>=80&&fromLog.Last!=null,"mensagens do teste real do usuario: "+fromLog.Frames+" pesos completos");}
  int state=0,off=0,on=0,confirmedOff=0,confirmedOn=0;
  RecoveryCycle.Execute(delegate{off++;state=22;},delegate{return state;},delegate{on++;state=0;},delegate(int seconds){},delegate{confirmedOff++;},delegate{confirmedOn++;});
  Check(off==1&&on==1&&confirmedOff==1&&confirmedOn==1&&state==0,"um ciclo exato com confirmacao dos estados");
  on=0;bool failed=false;try{RecoveryCycle.Execute(delegate{throw new Exception("disable failed");},delegate{return 0;},delegate{on++;},delegate(int s){},delegate{},delegate{});}catch{failed=true;}
  Check(failed&&on==0,"falha ao desligar com porta ativa nao solicita habilitacao redundante");
  on=0;failed=false;try{RecoveryCycle.Execute(delegate{},delegate{return 0;},delegate{on++;},delegate(int s){},delegate{},delegate{});}catch{failed=true;}
  Check(failed&&on==0,"ausencia de codigo 22 com porta ativa nao causa habilitacao redundante");
  state=0;confirmedOn=0;failed=false;try{RecoveryCycle.Execute(delegate{state=22;},delegate{return state;},delegate{throw new Exception("enable failed");},delegate(int s){},delegate{},delegate{confirmedOn++;});}catch{failed=true;}
  Check(failed&&confirmedOn==0,"falha ao religar nunca e marcada como sucesso");
  on=0;failed=false;try{RecoveryCycle.Execute(delegate{throw new OperationCanceledException();},delegate{return 0;},delegate{on++;},delegate(int s){},delegate{},delegate{});}catch(OperationCanceledException){failed=true;}
  Check(failed&&on==0,"cancelamento antes de desligar nao muda porta ativa");
  Console.WriteLine("TOTAL: "+checks+" verificacoes aprovadas. Nenhum hardware acessado.");
 }
}
