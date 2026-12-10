using System;using System.Runtime.InteropServices;using System.IO;using System.IO.Pipes;using System.Threading;using System.ComponentModel;using RepairApp;
class TestMonitorPeer {
 static int n;static void Check(bool b,string s){if(!b)throw new Exception(s);n++;Console.WriteLine("OK: "+s);}static bool Fails(Action a){try{a();return false;}catch{return true;}}
 static void Main(){
  MonitorPeer.Validate(11,11,4);Check(true,"status pertence ao mesmo PID do servico registrado e ativo");
  Check(Fails(delegate{MonitorPeer.Validate(12,11,4);}),"canal com nome correto mas outro processo e recusado");
  Check(Fails(delegate{MonitorPeer.Validate(0,11,4);}),"origem do canal nao identificada nao e confiavel");
  Check(Fails(delegate{MonitorPeer.Validate(11,0,4);}),"servico sem PID valido nao autentica canal");
  Check(Fails(delegate{MonitorPeer.Validate(11,11,1);}),"servico parado nao autoriza mensagem de processo residual");
  Check(Fails(delegate{MonitorPeer.Validate(11,11,2);}),"PID em estado inicial pendente nao e tratado como ativo");
  Check(Marshal.SizeOf(typeof(MonitorPeer.ServiceStatus))==36,"estrutura SERVICE_STATUS_PROCESS tem tamanho esperado em x86 e x64");
  Check(Fails(delegate{Com1HealthService.ReadStatus(Com1HealthService.PipeName,false);}),"nem o adaptador de testes desativa autenticacao do canal de producao");
  Check(Fails(delegate{Com1HealthService.ReadStatus(Com1HealthService.PipeName.ToLowerInvariant(),false);}),"variacao de caixa do nome Windows nao desativa autenticacao");
  string name="BK400_Peer_Test_"+Guid.NewGuid().ToString("N");using(var ready=new ManualResetEvent(false))using(var release=new ManualResetEvent(false)){
   Exception serverError=null;var thread=new Thread(delegate(){try{using(var server=new NamedPipeServerStream(name,PipeDirection.Out)){ready.Set();server.WaitForConnection();release.WaitOne(5000);}}catch(Exception failure){serverError=failure;ready.Set();}}){IsBackground=true};thread.Start();
   if(!ready.WaitOne(2000)||serverError!=null)throw new Exception("Servidor proprio nao iniciou",serverError);
   Exception rejected=null;try{Com1HealthService.ReadStatus(name);}catch(Exception failure){rejected=failure;}finally{release.Set();}
   bool ended=thread.Join(3000);Check(ended&&serverError==null&&(rejected is Win32Exception||rejected is InvalidDataException),"canal local real de processo alheio e recusado sem instalar ou iniciar servico");
  }
  Console.WriteLine("PASS: "+n+" cenarios de origem do monitor; SCM somente consulta, nenhum servico alterado ou COM aberta.");
 }
}
