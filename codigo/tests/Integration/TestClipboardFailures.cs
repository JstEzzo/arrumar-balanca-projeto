using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Runtime.InteropServices;using System.Diagnostics;using System.Threading;using System.Windows.Forms;using RepairApp;
class TestClipboardFailures {
 static int pass,fail;static void Check(bool ok,string name){if(ok){pass++;Console.WriteLine("OK: "+name);}else{fail++;Console.WriteLine("FAIL: "+name);}}
 static Button Button(Form f,string caption){return f.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>().Single(b=>b.Text==caption);}
 [STAThread]static int Main(){Application.EnableVisualStyles();string root=Path.Combine(Path.GetTempPath(),"BK400_CopyFault_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);try{
  var errors=new Exception[]{new ExternalException("fixture externa sem contexto",unchecked((int)0x800401D0)),new UnauthorizedAccessException("fixture sem contexto"),new InvalidOperationException("fixture inesperada sem contexto"),new ExternalException("fixture sem contexto",unchecked((int)0x80070005))};string[] expected={"ocupada","permissão","inesperada","permissão"};
  for(int i=0;i<errors.Length;i++){int calls=0;string copied=null,path=Path.Combine(root,"diagnostico_"+i+".txt");var notices=new List<string>();Exception fault=errors[i];using(var form=new DiagnosticsDialog(delegate{return "Diagnostico valido, FC nao verificado.";},delegate(string value){calls++;if(calls==1)throw fault;copied=value;},delegate{return path;},notices.Add)){
   form.Show();var clock=Stopwatch.StartNew();while(!Button(form,"Copiar").Enabled){Application.DoEvents();Thread.Sleep(5);if(clock.ElapsedMilliseconds>3000)throw new Exception("coleta nao concluiu");}
   Button(form,"Copiar").PerformClick();Check(notices.Count==1&&notices[0].Contains(expected[i]),"aviso identifica causa da falha "+i);Check(notices.Count==1&&notices[0].Contains("diagnóstico")&&notices[0].Contains("exportado"),"aviso explica preservacao e alternativa "+i);
   Check(Button(form,"Copiar").Enabled&&Button(form,"Exportar diagnóstico").Enabled,"interface permanece utilizavel apos falha "+i);
   Button(form,"Copiar").PerformClick();Check(calls==2&&copied!=null&&copied.StartsWith("Diagnostico valido")&&notices.Count==1,"segunda tentativa funciona sem repetir aviso antigo "+i);
   Button(form,"Exportar diagnóstico").PerformClick();Check(File.Exists(path)&&File.ReadAllText(path)==copied,"exportacao continua funcionando apos falha "+i);form.Close();
  }}
 }finally{Directory.Delete(root,true);}Console.WriteLine((fail==0?"PASS: ":"RESULT: ")+pass+" verificacoes aprovadas; "+fail+" falhas; Clipboard real nao acessado.");return fail==0?0:1;}
}
