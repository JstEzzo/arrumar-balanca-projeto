using System;using System.Collections.Generic;using System.Drawing;using System.Reflection;using System.Windows.Forms;using System.IO;using System.Threading;using RepairApp;
class TestSimple126 {
 static int count;static void Check(bool value,string message){if(!value)throw new Exception(message);count++;Console.WriteLine("OK: "+message);}
 static WeightFrame Frame(string unit){return new WeightFrame{Value=-4.491m,Unit=unit,Indicator="S",Raw="S -4.491"+unit};}
 static WeightEvidence Evidence(int n){var result=new WeightEvidence();for(int i=0;i<n;i++)result.Record(Frame("g"));return result;}
 static ReceptionQuality Quality(){var q=new ReceptionQuality();q.Record(.5);q.Record(3);q.Record(8);return q;}
 [STAThread] static void Main(){
  Check(!Evidence(1).Confirmed(Quality(),10,true,false,""),"um quadro nao identifica balanca");
  Check(!Evidence(2).Confirmed(Quality(),10,true,false,""),"dois quadros nao satisfazem confirmacao");
  Check(Evidence(3).Confirmed(Quality(),10,true,false,""),"tres quadros e continuidade confirmam recepcao");
  Check(!Evidence(3).Confirmed(Quality(),10,false,false,""),"restauracao pendente nao declara peso confirmado");
  Check(!Evidence(3).Confirmed(Quality(),10,true,true,""),"cancelamento nao declara teste confirmado");
  Check(!Evidence(3).Confirmed(Quality(),10,true,false,"995"),"falha invalida confirmacao");
  var mixed=Evidence(3);mixed.Record(Frame("kg"));Check(!mixed.Confirmed(Quality(),10,true,false,""),"unidade divergente nao confirma perfil");
  var stale=new ReceptionQuality();stale.Record(.2);stale.Record(.4);stale.Record(.6);Check(!Evidence(3).Confirmed(stale,10,true,false,""),"peso antigo nao comprova fluxo atual");
  Check(!Evidence(3).Confirmed(Quality(),4,true,false,""),"amostra curta nao certifica continuidade");
  Check(Evidence(3).LastDisplay.StartsWith("-4,491"),"peso negativo mantido como valor valido");
  var ports=new List<string>{"COM1","COM3","COM26"};Check(PortScope.Index("ALL",ports)==0,"escopo todas explicito");Check(PortScope.Index("com3",ports)==2,"porta individual preservada sem diferenca de caixa");Check(PortScope.Index("COM2",ports)==-1,"porta ausente nao muda para todas");Check(PortScope.Index("COM1",new List<string>())==-1,"inventario vazio nao muda escopo");
  var no=new PortOutcome{Port="COM1",Bytes=0};Check(OutcomeText.Label(no).StartsWith("Sem dados"),"silencio nao afirma balanca desligada");
  var raw=new PortOutcome{Port="COM3",Bytes=1};Check(OutcomeText.Label(raw).StartsWith("Dados sem quadro"),"ruido nao e peso");
  var denied=new PortOutcome{Port="COM4",AccessDenied=true};Check(OutcomeText.Label(denied).Contains("não confirmada"),"acesso negado nao inventa dono");
  var partial=new PortOutcome{Port="COM1",Frames=1};var good=new PortOutcome{Port="COM2",Frames=40,WeightConfirmed=true};var list=new List<PortOutcome>{partial,good};string summary=OutcomeText.Summary(list,false);Check(summary.Contains("em COM2")&&!summary.Contains("em COM1"),"resumo lista apenas porta confirmada");Check(!OutcomeText.Warning(list,summary),"resumo confirmado sem falhas usa resultado normal");
  Check(OutcomeText.Warning(new List<PortOutcome>{no},"FINALIZADO"),"nenhum peso exige orientacao visivel");
  Check(!OutcomeText.Warning(new List<PortOutcome>(),"FINALIZADO — parâmetros anteriores restaurados e conferidos."),"restauracao concluida nao exibe alerta falso");
  Check(OutcomeText.Summary(list,true).StartsWith("PARADO"),"cancelamento nao aparece como sucesso");
  var bounded=new BoundedText();bounded.Add("inicio"+new string('x',18000)+"falha ao habilitar");Check(bounded.Value.StartsWith("inicio")&&bounded.Value.Contains("falha ao habilitar")&&bounded.Value.Length<12500,"saida grande mantem inicio e fim com limite");
  var cancel=new CancellationToken(true);int steps=0;var runner=new RecoveryEngine();var stopped=runner.Execute("COM3",true,cancel,delegate{steps++;},delegate{},delegate{},delegate{});Check(stopped.Cancelled&&steps==0&&!stopped.ReadAttempted,"cancelamento previo nao abre porta nem inicia ciclo");
  runner.Pending=SerialSessionSnapshot.FromRecorded("fake",new Native.Dcb{Length=28},new Native.Timeouts());bool blocked=false;try{runner.Execute("COM1",true,CancellationToken.None,delegate{},delegate{},delegate{},delegate{});}catch(InvalidOperationException){blocked=true;}Check(blocked&&SelectedPort.Name=="COM3","snapshot pendente bloqueia troca de porta antes de acessar hardware");
  Check(Assembly.GetExecutingAssembly().GetType("RepairApp.MainForm")==null,"interface antiga removida do binario novo");
  Application.EnableVisualStyles();using(var form=new MainWindow(true,null)){
   var type=typeof(MainWindow);var start=(Button)type.GetField("start",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form);var stop=(Button)type.GetField("stop",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form);var combo=(ComboBox)type.GetField("ports",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form);var state=(Label)type.GetField("state",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form);
   Check(start.Text=="INICIAR"&&!stop.Enabled,"dois botoes principais preservados");
   form.Show();Application.DoEvents();start.PerformClick();Check(state.Text.StartsWith("FINALIZADO"),"demo termina explicitamente sem hardware");
   var busy=type.GetField("busy",BindingFlags.NonPublic|BindingFlags.Instance);state.Text="OCUPADO";busy.SetValue(form,true);try{type.GetMethod("Begin",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(form,null);type.GetMethod("Begin",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(form,null);Check(state.Text=="OCUPADO","dois acionamentos com interface ocupada nao iniciam outra operacao");}finally{busy.SetValue(form,false);}
   combo.SelectedIndex=-1;type.GetMethod("Begin",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(form,null);Check(state.Text.StartsWith("PORTA AUSENTE"),"interface recusa iniciar com escopo ausente");combo.SelectedIndex=0;
   state.Text="PRONTO PARA COMEÇAR\nPause o uso da balança e clique em Iniciar.";form.Size=new Size(1040,790);Application.DoEvents();using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(0,0,form.Width,form.Height));bitmap.Save(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),"interface_demo.png"));}
  }
  SelectedPort.Set("COM1");Console.WriteLine("TOTAL: "+count+" verificacoes novas; nenhuma COM aberta.");
 }
}
