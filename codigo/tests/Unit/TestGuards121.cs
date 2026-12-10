using System;
using System.Globalization;
using RepairApp;
class TestGuards121 {
 static int checks;
 static void Check(bool ok,string title){if(!ok)throw new Exception(title);checks++;Console.WriteLine("OK: "+title);}
 static PortActionState S(int count=1,int mappings=1,int problem=0,bool started=true,bool pending=false,bool alias=true,bool rdp=false,bool unconfirmed=false){return PortActionState.Evaluate(count,mappings,problem,started,pending,alias,rdp,unconfirmed);}
 static void Main(){
  bool preserved=false;var original=new InvalidOperationException("restauracao original falhou");Exception observed=null;
  try{RestorationGuard.Attempt(delegate{throw original;},delegate{preserved=true;});}catch(Exception e){observed=e;}
  Check(preserved&&object.ReferenceEquals(original,observed),"falha de restauracao preserva snapshot e excecao original");
  int failed=0;RestorationGuard.Attempt(delegate{},delegate{failed++;});Check(failed==0,"restauracao concluida nao cria pendencia falsa");
  Check(ClosePolicy.RequiresWarning(true,false),"fechar com configuracao nao confirmada exige aviso");
  Check(ClosePolicy.RequiresWarning(false,true),"snapshot pendente exige aviso mesmo sem flag");
  Check(!ClosePolicy.RequiresWarning(false,false),"fechar estado normal nao exige aviso extra");
  var healthy=S();Check(healthy.CanRead&&healthy.CanRecover&&!healthy.CanEnable,"porta unica ativa libera leitura e ciclo");
  Check(!S(count:0).CanRead&&!S(count:0).CanRecover,"COM1 ausente nao oferece operacoes");
  Check(!S(count:2).CanRead&&!S(count:2).CanEnable,"COM1 duplicada nao oferece operacoes");
  Check(!S(mappings:0).CanRead&&!S(mappings:0).CanRecover,"sem mapa ativo nao oferece leitura ou ciclo");
  Check(!S(mappings:2).CanRead&&!S(mappings:2).CanEnable,"mapa duplicado nao oferece operacoes");
  Check(!S(alias:false).CanRead&&!S(alias:false).CanRecover,"alias divergente nao libera operacoes fisicas");
  Check(!S(started:false).CanRead&&!S(started:false).CanRecover,"PnP zero sem iniciado nao libera operacoes");
  Check(!S(problem:10).CanRead&&!S(problem:10).CanRecover,"erro PnP nao libera operacoes normais");
  var disabled=S(mappings:0,problem:22,started:false,alias:false);
  Check(disabled.Disabled&&disabled.CanEnable&&!disabled.CanRead&&!disabled.CanRecover,"porta desabilitada permite somente habilitacao");
  var reboot=S(pending:true);Check(reboot.CanRead&&!reboot.CanRecover,"pendencia impede ciclo mas preserva leitura valida");
  Check(!S(problem:22,pending:true).CanEnable,"pendencia impede nova habilitacao");
  Check(!S(rdp:true).CanRead&&!S(rdp:true).CanRecover,"uso confirmado no RDP bloqueia operacoes locais");
  Check(!S(unconfirmed:true).CanRead&&!S(unconfirmed:true).CanRecover,"restauracao pendente bloqueia nova leitura ou ciclo");
  Check(S(mappings:0,problem:22,started:false,alias:false,unconfirmed:true).CanEnable,"restauracao pendente nao impede reabilitar porta desligada");
  var tiny=new WeightFrame{Value=0.0000004m,Unit="g"};
  Check(decimal.Parse(tiny.Display.Split(' ')[0],CultureInfo.GetCultureInfo("pt-BR"))==tiny.Value,"valor pequeno nao e exibido como zero");
  var smallest=new WeightFrame{Value=0.0000000000000000000000000001m,Unit="g"};
  Check(decimal.Parse(smallest.Display.Split(' ')[0],CultureInfo.GetCultureInfo("pt-BR"))==smallest.Value,"28 casas decimais preservadas na exibicao");
  Check(new WeightFrame{Value=0.021m,Unit="g"}.Display=="0,021 g","formato habitual da BK400 preservado");
  Check(new WeightFrame{Value=0m,Unit="g"}.Display=="0,000 g","zero mantem tres casas minimas");
  Check(!RdpPortUse.Parse(@"\Device\Serial0","mstsc.exe pid: 0 type: File 1730: \\Device\\Serial0").ConfirmedRdp,"PID zero nao confirma processo RDP");
  Console.WriteLine("TOTAL: "+checks+" verificacoes novas; nenhuma porta aberta.");
 }
}
