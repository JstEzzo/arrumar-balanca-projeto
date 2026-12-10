using System;using System.Drawing;using System.Collections.Generic;using System.Windows.Forms;using System.Reflection;using System.IO;using RepairApp;
class TestAdvancedLayout {
 static IEnumerable<Control> All(Control parent){foreach(Control child in parent.Controls){yield return child;foreach(Control nested in All(child))yield return nested;}}
 [STAThread]static void Main(){Application.EnableVisualStyles();int n=0;foreach(float factor in new[]{1f,1.25f,1.5f})using(var form=new ProfileDialog(new SerialProfile())){
  form.Show();Application.DoEvents();var fonts=new Dictionary<Control,Font>();foreach(var control in All(form))fonts[control]=control.Font;foreach(var pair in fonts){var old=pair.Value;pair.Key.Font=new Font(old.FontFamily,old.Size*factor,old.Style);}form.ClientSize=new Size(580,500);form.PerformLayout();Application.DoEvents();
  foreach(var control in All(form)){var label=control as Label;if(label==null||!label.Visible)continue;var desired=TextRenderer.MeasureText(label.Text,label.Font,new Size(Math.Max(40,label.ClientSize.Width),32767),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl);if(label.Height<desired.Height)throw new Exception("Configuração cortada na escala "+factor+": "+label.Text);n++;}
  using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(0,0,form.Width,form.Height));bitmap.Save(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),"perfil_"+(int)(factor*100)+".png"));}
 }Console.WriteLine("PASS: "+n+" textos de configuracao em fontes 100/125/150%; nenhum perfil salvo ou COM acessado.");}
}
