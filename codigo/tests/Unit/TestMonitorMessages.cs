using System;using System.Text;using RepairApp;
class TestMonitorMessages {
 static int n;static void Check(bool ok,string name){if(!ok)throw new Exception(name);n++;Console.WriteLine("OK: "+name);}static bool Fails(Action a){try{a();return false;}catch{return true;}}
 static void Main(){
  var valid=Encoding.UTF8.GetBytes("Monitor multiporta\r\nCOM2\tconsulta — não é peso");
  Check(Com1HealthService.DecodeStatus(valid,valid.Length).Contains("não é peso"),"mensagem UTF8 valida preserva texto e separadores");
  Check(Fails(delegate{Com1HealthService.DecodeStatus(new byte[0],0);}),"servico que fecha sem resposta nao parece disponivel");
  Check(Fails(delegate{Com1HealthService.DecodeStatus(new byte[]{0xc3,0x28},2);}),"UTF8 malformado gera erro explicito em vez de substituir caracteres");
  var controls=Encoding.UTF8.GetBytes("OK\0COM1");Check(Fails(delegate{Com1HealthService.DecodeStatus(controls,controls.Length);}),"controles embutidos nao entram no diagnostico");
  Check(Fails(delegate{Com1HealthService.DecodeStatus(valid,valid.Length+1);}),"contagem alem do buffer e rejeitada");
  Check(Fails(delegate{Com1HealthService.DecodeStatus(new byte[65536],65536);}),"resposta no limite reservado continua bloqueada");
  Console.WriteLine("PASS: "+n+" mensagens invalidas/validas de monitor; dados locais, nenhum servico instalado.");
 }
}
