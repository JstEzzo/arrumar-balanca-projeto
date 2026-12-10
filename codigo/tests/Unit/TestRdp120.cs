using System;
using RepairApp;
class TestRdp120 {
 static int checks;
 static void Check(bool ok,string title){if(!ok)throw new Exception(title);checks++;Console.WriteLine("OK: "+title);}
 static void Main(){
  string real="mstsc.exe          pid: 1392   type: File          1730: \\Device\\Serial0";
  var result=RdpPortUse.Parse(@"\Device\Serial0",real);
  Check(result.ConfirmedRdp&&result.Pid==1392,"evidencia real de um computador identifica dono da COM1");
  Check(!RdpPortUse.Parse(@"\Device\Serial1",real).ConfirmedRdp,"handle de outra porta nao confirma COM1");
  Check(!RdpPortUse.Parse(@"\Device\Serial01",real).ConfirmedRdp,"comparacao exata nao confunde Serial0 com Serial01");
  Check(!RdpPortUse.Parse(@"\Device\Serial0","No matching handles found.").ConfirmedRdp,"ausencia de resultado nao confirma RDP");
  Check(!RdpPortUse.Parse(@"\Device\Serial0",real.Replace("mstsc.exe","outro.exe")).ConfirmedRdp,"outro processo nao e rotulado como RDP");
  Check(!RdpPortUse.Parse(@"\Device\Serial0",real.Replace("mstsc.exe","fake_mstsc.exe")).ConfirmedRdp,"nome com prefixo nao se passa por mstsc");
  Check(!RdpPortUse.Parse(@"\Device\Serial0",real.Replace("File","Key")).ConfirmedRdp,"chave de registro nao e tratada como handle serial");
  Check(!RdpPortUse.Parse(null,real).ConfirmedRdp,"destino ausente nao recebe confirmacao");
  Check(!RdpPortUse.Parse(@"\Device\Serial0",null).ConfirmedRdp,"saida ausente nao recebe confirmacao");
  Check(RdpPortUse.Parse(@"\device\serial0",real.ToUpperInvariant()).ConfirmedRdp,"variacao de caixa e aceita");
  Console.WriteLine("TOTAL: "+checks+" verificacoes; nenhuma porta ou ferramenta externa acessada.");
 }
}
