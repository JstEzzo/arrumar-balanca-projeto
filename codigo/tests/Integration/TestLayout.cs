using System;using System.Drawing;using System.Windows.Forms;using System.Reflection;using System.Collections.Generic;using System.IO;using RepairApp;
class TestLayout {
 static List<Control> All(Control root){var list=new List<Control>();foreach(Control c in root.Controls){list.Add(c);list.AddRange(All(c));}return list;}
 [STAThread] static void Main(){Application.EnableVisualStyles();int count=0;foreach(Size window in new[]{new Size(640,480),new Size(800,600),new Size(1000,780)})foreach(float factor in new[]{1f,1.25f,1.5f})using(var form=new MainWindow(true,null)){
  form.Show();Application.DoEvents();var controls=All(form);var fonts=new Dictionary<Control,Font>();foreach(var c in controls)fonts[c]=c.Font;
  foreach(var c in controls){var font=fonts[c];c.Font=new Font(font.FontFamily,font.Size*factor,font.Style);}
  form.Size=window;var state=(Label)typeof(MainWindow).GetField("state",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form);state.Text="FINALIZADO — quatro portas verificadas. Fluxo de peso confirmado na COM2. Confira o resultado de cada porta e retome o leitor habitual após encerrar o teste.";
  form.PerformLayout();Application.DoEvents();
  foreach(var c in All(form)){var l=c as Label;if(l==null||!l.Visible||string.IsNullOrEmpty(l.Text))continue;var size=TextRenderer.MeasureText(l.Text,l.Font,new Size(Math.Max(40,l.ClientSize.Width-l.Padding.Horizontal),32767),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl);if(l.ClientSize.Height<size.Height+l.Padding.Vertical)throw new Exception("Texto cortado: escala="+factor+" / "+l.Text+" / altura="+l.Height+" precisa="+size.Height);if(l.Right>l.Parent.ClientSize.Width)throw new Exception("Corte lateral: "+l.Text);count++;}
  using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(0,0,form.Width,form.Height));bitmap.Save(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),"janela_"+window.Width+"x"+window.Height+"_escala_"+(factor*100).ToString("0")+".png"));}
 }Console.WriteLine("TOTAL: "+count+" textos conferidos em fontes 100%, 125% e 150%, em 640x480/800x600/1000x780; nenhuma COM aberta.");}
}
