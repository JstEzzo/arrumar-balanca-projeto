using System;using System.IO;using System.Linq;using System.Diagnostics;using System.Threading;using System.Windows.Forms;using RepairApp;
class TestDiagnosticsActions {
 static int n;static void Check(bool ok,string s){if(!ok)throw new Exception(s);n++;Console.WriteLine("OK: "+s);}static Button Button(Form f,string caption){return f.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>().Single(b=>b.Text==caption);}
 static void Ready(Form f){var clock=Stopwatch.StartNew();while(!Button(f,"Copiar").Enabled){Application.DoEvents();Thread.Sleep(5);if(clock.ElapsedMilliseconds>3000)throw new Exception("coleta simulada nao concluiu");}}
 [STAThread]static void Main(){Application.EnableVisualStyles();string root=Path.Combine(Path.GetTempPath(),"BK400_Export_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);try{
  string text="Diagnóstico concluído — COM2; FC não verificado.",copied=null,path=Path.Combine(root,"diagnostico.txt");
  using(var form=new DiagnosticsDialog(delegate{return text;},delegate(string value){copied=value;},delegate{return path;})){
   form.Show();Ready(form);Button(form,"Copiar").PerformClick();Check(copied==text,"botao Copiar envia resultado completo ao adaptador sem alterar conteudo");
   Button(form,"Exportar diagnóstico").PerformClick();Check(File.ReadAllText(path)==text,"botao Exportar grava texto UTF8 completo no arquivo escolhido");form.Close();
  }
  int before=Directory.GetFiles(root).Length;using(var form=new DiagnosticsDialog(delegate{return text;},delegate{},delegate{return null;})){form.Show();Ready(form);Button(form,"Exportar diagnóstico").PerformClick();Check(Directory.GetFiles(root).Length==before,"cancelar escolha do arquivo nao gera exportacao");form.Close();}
  bool failed=false;try{DiagnosticsDialog.Export(Path.Combine(root,"pasta_inexistente","x.txt"),text);}catch(DirectoryNotFoundException){failed=true;}Check(failed,"falha de gravacao nao e ocultada pelo exportador");
  Console.WriteLine("PASS: "+n+" acoes reais da interface com adaptadores simulados; arquivos proprios, Clipboard e COM nao acessados.");
 }finally{Directory.Delete(root,true);}}
}
