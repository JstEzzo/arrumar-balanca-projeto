using System;using System.Collections.Generic;using System.Drawing;using System.IO;using System.Linq;using System.Reflection;using System.Windows.Forms;using RepairApp;
// Demo window fed with invented results. Checks what the person reads at the end; no port is opened.
class TestResultScreen {
 const BindingFlags Any=BindingFlags.NonPublic|BindingFlags.Instance;static int n;
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);n++;Console.WriteLine("OK: "+name);}
 static T Field<T>(object form,string name){return (T)typeof(MainWindow).GetField(name,Any).GetValue(form);}
 static PortOutcome Weight(string port){return new PortOutcome{Port=port,Cycle="Não solicitado",Verified=true,Problem=0,ReadAttempted=true,Bytes=720,Frames=40,WeightConfirmed=true,LastDisplay="0,005 g"};}
 static PortOutcome Silent(string port){return new PortOutcome{Port=port,Cycle="Não solicitado",Verified=true,Problem=0,ReadAttempted=true};}
 static PortOutcome Cycled(PortOutcome o){o.CycleRequested=o.OffConfirmed=o.OnConfirmed=o.CycleOk=true;o.Cycle="22 → 0 confirmado";return o;}
 static void Show(string name,string known,string[] ports,PortOutcome[] answers,bool remote,Action<Label[],Label,Label,DataGridView,AutoResult> verify){
  var queue=new Queue<PortOutcome>(answers);var list=new List<PortOutcome>();
  var auto=new AutoRecovery{Execute=delegate(string p,bool read){var o=queue.Dequeue();if(o.Port!=p||o.CycleRequested==read)throw new Exception("pedido inesperado: "+p);list.Add(o);return o;},FindMouse=delegate{return new string[0];},DisableMouse=delegate{return false;},RemoteOpen=delegate{return remote;},DriverLocked=delegate{return false;},AskLocked=delegate{return false;},AllowLocked=delegate{},Pending=delegate{return false;},Restore=delegate{},Wait=delegate{},Log=delegate{}};
  var verdict=auto.RunAll(ports,known);
  using(var form=new MainWindow(true,null)){
   form.Show();Application.DoEvents();typeof(MainWindow).GetMethod("ShowFinal",Any).Invoke(form,new object[]{list,verdict,verdict.Text,true});Application.DoEvents();
   verify(Field<Label[]>(form,"steps"),Field<Label>(form,"weight"),Field<Label>(form,"state"),Field<DataGridView>(form,"results"),verdict);
   Check(!form.Controls[0].Controls[0].Controls.Cast<Control>().Any(c=>c.Text.Contains("visor")),name+": tela nao manda conferir o visor");
   using(var b=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(b,new Rectangle(0,0,form.Width,form.Height));b.Save(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),"resultado_"+name+".png"));}
  }
 }
 [STAThread]static void Main(){
  Application.EnableVisualStyles();string[] three={"COM1","COM2","COM3"};
  Show("peso_na_COM1","COM1",three,new[]{Weight("COM1"),Silent("COM2"),Silent("COM3")},false,delegate(Label[] steps,Label weight,Label state,DataGridView table,AutoResult r){
   Check(steps[1].Text.EndsWith("Não necessário")&&steps[2].Text.EndsWith("Não necessário")&&steps[3].Text.EndsWith("40 pesos"),"peso na COM1: etapas dizem que nao precisou");Check(weight.Text=="0,005 g"&&state.Text.Contains("Não foi necessário desligar")&&table.Rows.Count==3,"peso, explicacao e as tres portas na tela");});
  Show("peso_em_outra_porta","COM1",three,new[]{Silent("COM1"),Silent("COM2"),Weight("COM3")},false,delegate(Label[] steps,Label weight,Label state,DataGridView table,AutoResult r){
   Check(steps[1].Text.EndsWith("Não necessário")&&steps[2].Text.EndsWith("Não necessário")&&weight.Text=="0,005 g"&&state.Text.Contains("A balança está na COM3"),"rc10: peso em outra porta: nada desligado e a porta e informada");Check(table.Rows.Count==3&&(string)table.Rows[2].Cells[1].Value=="Não necessário"&&(string)table.Rows[0].Cells[1].Value=="Sem alteração","uma linha por porta, sem ciclo em nenhuma");});
  Show("conexao_remota_aberta",null,three,new[]{Silent("COM1"),Weight("COM2"),Silent("COM3")},true,delegate(Label[] steps,Label weight,Label state,DataGridView table,AutoResult r){
   Check(steps[1].Text.EndsWith("Não necessário")&&state.Text.Contains("A balança está na COM2"),"rc10: conexao remota aberta e peso fora da COM1: nada a desligar");Check((string)table.Rows[1].Cells[1].Value=="Não necessário","tabela concorda com a explicacao");});
  Show("sem_peso",null,three,new[]{Silent("COM1"),Silent("COM2"),Silent("COM3")},false,delegate(Label[] steps,Label weight,Label state,DataGridView table,AutoResult r){
   Check(weight.Text=="SEM PESO"&&steps[3].Text.EndsWith("Sem peso")&&!r.Success,"sem peso em nenhuma porta");});
  Console.WriteLine("PASS: "+n+" verificacoes da tela de resultado; nenhuma COM aberta.");
 }
}
