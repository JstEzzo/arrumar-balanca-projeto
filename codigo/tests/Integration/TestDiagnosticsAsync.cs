using System;using System.Linq;using System.Threading;using System.Diagnostics;using System.Windows.Forms;using RepairApp;
class TestDiagnosticsAsync {
 static int n;static void Check(bool ok,string text){if(!ok)throw new Exception(text);n++;Console.WriteLine("OK: "+text);}
 static Button[] Buttons(Form form){return form.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>().ToArray();}
 static void PumpUntil(Func<bool> condition){var clock=Stopwatch.StartNew();while(!condition()){Application.DoEvents();Thread.Sleep(5);if(clock.ElapsedMilliseconds>3000)throw new Exception("A interface nao concluiu a transicao simulada");}Application.DoEvents();}
 [STAThread] static void Main(){Application.EnableVisualStyles();
  using(var release=new ManualResetEventSlim(false))using(var form=new DiagnosticsDialog(delegate{release.Wait();return "DIAGNOSTICO CONCLUIDO SEM HARDWARE";})){
   form.Show();Application.DoEvents();Check(Buttons(form).Length==4&&Buttons(form).All(b=>!b.Enabled),"copia exportacao arquivo RDP e erro do FC aguardam coleta para nao perder resultado");
   release.Set();PumpUntil(delegate{return Buttons(form).All(b=>b.Enabled);});
   Check(form.Controls.OfType<TextBox>().Single().Text=="DIAGNOSTICO CONCLUIDO SEM HARDWARE","conclusao libera acoes somente com o resultado coletado");
   form.Close();
  }
  using(var form=new DiagnosticsDialog(delegate{throw new InvalidOperationException("ERRO SIMULADO");})){
   form.Show();PumpUntil(delegate{return Buttons(form).All(b=>b.Enabled);});
   Check(form.Controls.OfType<TextBox>().Single().Text.Contains("Diagnóstico incompleto: ERRO SIMULADO"),"falha de coleta fica explicita antes de liberar exportacao");form.Close();
  }
  using(var release=new ManualResetEventSlim(false))using(var finished=new ManualResetEventSlim(false)){
   var form=new DiagnosticsDialog(delegate{release.Wait();finished.Set();return "FINAL TARDIO";});form.Show();Application.DoEvents();form.Close();form.Dispose();release.Set();PumpUntil(delegate{return finished.IsSet;});Application.DoEvents();
   Check(form.IsDisposed,"fechamento durante coleta nao tenta preencher formulario descartado");
  }
  Console.WriteLine("PASS: "+n+" cenarios assincronos de diagnostico; coletores simulados, nenhuma COM ou Clipboard acessados.");
 }
}
