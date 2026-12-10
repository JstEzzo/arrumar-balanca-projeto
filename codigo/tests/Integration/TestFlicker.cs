using System;using System.Collections.Generic;using System.Diagnostics;using System.Drawing;using System.IO;using System.Reflection;using System.Threading;using System.Windows.Forms;using RepairApp;
// Demo window only. Counts how often controls move or change size while the window is idle and while weights arrive.
class TestFlicker {
 static int moves;static readonly Dictionary<string,int> who=new Dictionary<string,int>();
 static void Watch(Control c){string name=c.GetType().Name+" '"+(c.Text.Length>24?c.Text.Substring(0,24):c.Text).Replace("\n"," ").Replace("\r","")+"'";EventHandler hit=delegate{moves++;int n;who.TryGetValue(name,out n);who[name]=n+1;};c.SizeChanged+=hit;c.LocationChanged+=hit;foreach(Control x in c.Controls)Watch(x);}
 static void Pump(int ms){var w=Stopwatch.StartNew();while(w.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(5);}}
 static T Field<T>(object form,string name){return (T)typeof(MainWindow).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form);}
 static void Save(Form form,string name){using(var b=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(b,new Rectangle(0,0,form.Width,form.Height));b.Save(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),name+".png"));}}
 [STAThread]static int Main(){
  Application.EnableVisualStyles();int failures=0;
  foreach(Size size in new[]{Size.Empty,new Size(1040,790),new Size(800,600),new Size(640,480)})using(var form=new MainWindow(true,null)){
   form.Show();Pump(300);if(!size.IsEmpty)form.Size=size;Pump(300);string label=size.IsEmpty?"tamanho inicial "+form.Width+"x"+form.Height:size.Width+"x"+size.Height;
   var weight=Field<Label>(form,"weight");var state=Field<Label>(form,"state");var info=Field<Label>(form,"sampleInfo");var steps=Field<Label[]>(form,"steps");
   Watch(form);moves=0;who.Clear();Pump(1500);int idle=moves;
   steps[3].Text="4   RECEBER PESO\nRecebendo…";state.Text="Lendo a COM1… 0 de 10 segundos";weight.Text="0,005 g";info.Text="Recebendo agora pela COM1";Pump(100);
   moves=0;who.Clear();var clock=Stopwatch.StartNew();
   for(int i=0;i<40;i++){weight.Text=(i%2==0?"0,00"+(i%10):"-12,34"+(i%10))+" g";if(i%4==0){state.Text="Lendo a COM1… "+i/4+" de 10 segundos";info.Text=i%8==0?"Recebendo agora pela COM1":"Último peso às 20:23:"+(10+i/4)+" pela COM1";}Pump(20);}
   Console.WriteLine(label+": parada="+idle+" movimentos; recebendo 40 pesos="+moves+" movimentos em "+clock.ElapsedMilliseconds+" ms");
   foreach(var p in who)if(p.Value>3)Console.WriteLine("   "+p.Value+"x "+p.Key);
   var panel=(Panel)form.Controls[0];if(panel.HorizontalScroll.Visible)Console.WriteLine("   barra horizontal sobrando: painel "+panel.Width+", conteudo "+panel.Controls[0].Width+", area "+panel.ClientSize.Width);
   if(idle>0||moves>0||panel.HorizontalScroll.Visible)failures++;
   Save(form,"tela_"+(size.IsEmpty?"inicial":size.Width+"x"+size.Height));
  }
  Console.WriteLine((failures==0?"PASS":"FALHOU")+": "+failures+" tamanhos com a tela se mexendo; somente demonstracao, nenhuma COM aberta.");return failures==0?0:1;
 }
}
