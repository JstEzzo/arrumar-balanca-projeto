using System;using RepairApp;
class TestMultiportMonitor {
 static int n;static void Check(bool b,string s){if(!b)throw new Exception(s);n++;Console.WriteLine("OK: "+s);}
 static void Main(){
  var ports=new[]{new PortIdentity{Port="COM26",Id="USB\\26"},new PortIdentity{Port="LPT1",Id="LPT"},new PortIdentity{Port="COM2",Id="USB\\2"}};
  string text=Com1HealthService.DescribePorts(ports,delegate(string id){return new PortHealth(8,0,0);});Check(text.Contains("Portas COM presentes: 2"),"monitor enumera COMs e exclui LPT");Check(text.IndexOf("COM2 |")<text.IndexOf("COM26 |"),"ordem numerica das portas");
  text=Com1HealthService.DescribePorts(ports,delegate(string id){throw new InvalidOperationException("driver simulado");});Check(text.Contains("Consulta incompleta")&&text.Contains("COM26"),"erro individual nao oculta demais portas");
  text=Com1HealthService.DescribePorts(new PortIdentity[0],delegate(string id){throw new Exception("nao deve chamar");});Check(text.Contains("presentes: 0"),"ausencia e informada sem consultar driver");
  var changes=new MonitorChanges();Check(changes.Observe("PnP=0",DateTime.UtcNow),"primeira consulta registrada");Check(!changes.Observe("PnP=0",DateTime.UtcNow),"estado repetido nao gera notificacao repetida");Check(changes.Observe("PnP=22",DateTime.UtcNow)&&changes.Summary.Contains("não testada"),"mudanca PnP nao afirma comunicacao recuperada");
  Console.WriteLine("PASS: "+n+" verificacoes multiporta; servico nao instalado nem iniciado.");
 }
}
