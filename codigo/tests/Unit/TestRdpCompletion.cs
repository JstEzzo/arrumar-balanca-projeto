using System;using RepairApp;
class TestRdpCompletion {
 static int Main(){int pass=0,fail=0;string line=@"mstsc.exe pid: 1392 type: File 1730: \Device\Serial0";
  Action<bool,string> check=delegate(bool ok,string name){if(ok){pass++;Console.WriteLine("OK: "+name);}else{fail++;Console.WriteLine("FAIL: "+name);}};
  check(RdpPortUse.InterpretCompleted(@"\Device\Serial0",line,0,false,true).ConfirmedRdp,"consulta completa e bem sucedida conserva evidencia do identificador");
  check(!RdpPortUse.InterpretCompleted(@"\Device\Serial0",line,1,false,true).ConfirmedRdp,"saida parcial com retorno de falha nao confirma dono");
  check(!RdpPortUse.InterpretCompleted(@"\Device\Serial0",line,0,true,true).ConfirmedRdp,"saida truncada nao confirma dono mesmo contendo linha compativel");
  var output=new HandleOutput();output.Append(new string('X',50000));check(output.Text.Length<=HandleOutput.Limit&&output.Truncated,"primeira linha enorme respeita limite da coleta");
  var absent=RdpPortUse.InterpretCompleted(@"\Device\Serial0","No matching handles found.",0,false,true);check(!absent.ConfirmedRdp&&absent.Explanation.Contains("não comprova porta livre"),"ausencia de identificador nao comprova porta livre");
  Console.WriteLine((fail==0?"PASS: ":"RESULT: ")+pass+" verificacoes aprovadas; "+fail+" falhas; nenhuma ferramenta, processo externo ou COM acessado.");return fail==0?0:1;
 }
}
