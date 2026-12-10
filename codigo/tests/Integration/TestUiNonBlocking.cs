using System;using System.Diagnostics;using System.Reflection;using System.Threading;using System.Windows.Forms;using RepairApp;
class TestUiNonBlocking {
 [STAThread]static int Main(){Application.EnableVisualStyles();int pass=0,fail=0;using(var form=new MainWindow(true,null)){
  form.Opacity=0;form.ShowInTaskbar=false;form.Show();Application.DoEvents();var ui=typeof(MainWindow).GetMethod("UI",BindingFlags.Instance|BindingFlags.NonPublic,null,new[]{typeof(Action)},null);bool delivered=false;Exception error=null;using(var started=new ManualResetEvent(false)){
   var thread=new Thread(delegate(){started.Set();try{ui.Invoke(form,new object[]{(Action)delegate{delivered=true;}});}catch(Exception ex){error=ex;}});thread.IsBackground=true;thread.Start();if(!started.WaitOne(3000))throw new Exception("fixture nao iniciou");
   bool returned=thread.Join(500);if(returned){pass++;Console.WriteLine("OK: trabalhador retorna enquanto thread da interface esta ocupada");}else{fail++;Console.WriteLine("FAIL: trabalhador fica bloqueado esperando a thread da interface");}
   var clock=Stopwatch.StartNew();while(thread.IsAlive||!delivered){Application.DoEvents();Thread.Sleep(5);if(clock.ElapsedMilliseconds>3000)throw new Exception("fixture nao concluiu apos liberar interface");}thread.Join();if(error==null&&delivered){pass++;Console.WriteLine("OK: atualizacao e entregue quando a interface volta a processar eventos");}else{fail++;Console.WriteLine("FAIL: atualizacao perdida ou com erro");}
  }bool immediate=false;ui.Invoke(form,new object[]{(Action)delegate{immediate=true;}});if(immediate){pass++;Console.WriteLine("OK: chamada na propria thread da interface continua imediata");}else{fail++;Console.WriteLine("FAIL: chamada local deixou de ser imediata");}form.Close();
 }Console.WriteLine((fail==0?"PASS: ":"RESULT: ")+pass+" verificacoes aprovadas; "+fail+" falhas; janela propria, sem COM.");return fail==0?0:1;}
}
