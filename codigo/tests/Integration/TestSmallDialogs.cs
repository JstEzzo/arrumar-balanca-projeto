using System;using System.Linq;using System.Drawing;using System.Windows.Forms;using System.Collections.Generic;using RepairApp;
class TestSmallDialogs {
 static IEnumerable<Control> All(Control root){foreach(Control c in root.Controls){yield return c;foreach(var child in All(c))yield return child;}}
 [STAThread]static void Main(){Application.EnableVisualStyles();int count=0;
  foreach(var area in new[]{new Rectangle(30,40,640,440),new Rectangle(30,40,800,560)})foreach(float scale in new[]{1f,1.5f})foreach(int kind in new[]{0,1,2}){
   using(Form form=kind==0?(Form)new ProfileDialog(new SerialProfile()):kind==1?(Form)new DiagnosticsDialog(delegate{return "Diagnostico simulado";}):new HistoryDialog(delegate{return new List<HistoryEvent>();})){
    form.Show();Application.DoEvents();var originals=All(form).ToDictionary(c=>c,c=>c.Font);foreach(var c in originals.Keys)c.Font=new Font(originals[c].FontFamily,originals[c].Size*scale,originals[c].Style);
    WindowViewport.Fit(form,area);form.PerformLayout();Application.DoEvents();
    if(!area.Contains(form.Bounds))throw new Exception("Janela excede area: "+form.Text+" / "+form.Bounds);
    foreach(var parent in All(form).Where(c=>c is TableLayoutPanel||c is FlowLayoutPanel)){
     var controls=parent.Controls.Cast<Control>().Where(c=>c.Visible&&c.Width>0&&c.Height>0).ToArray();
     for(int i=0;i<controls.Length;i++)for(int j=i+1;j<controls.Length;j++){var overlap=Rectangle.Intersect(controls[i].Bounds,controls[j].Bounds);if(overlap.Width>0&&overlap.Height>0)throw new Exception("Sobreposicao: "+form.Text+" / "+controls[i].Text+" / "+controls[j].Text);}
    }
    foreach(var button in All(form).OfType<Button>().Where(b=>b.Visible)){
     for(Control p=button.Parent;p!=null;p=p.Parent){var scroll=p as ScrollableControl;if(scroll!=null&&scroll.AutoScroll)scroll.ScrollControlIntoView(button);}
     Application.DoEvents();var point=button.PointToScreen(new Point(button.Width/2,button.Height/2));if(!form.RectangleToScreen(form.ClientRectangle).Contains(point)){foreach(var c in All(form))Console.WriteLine(c.GetType().Name+" / "+c.Text+" / "+c.Bounds+" / tela="+c.PointToScreen(Point.Empty));throw new Exception("Botao inacessivel: "+form.Text+" / "+button.Text+" / centro="+point);}
    }
    count++;Console.WriteLine("OK: janela "+kind+" / "+area.Size+" / fonte "+scale);
   }
  }
  Console.WriteLine("PASS: "+count+" cenarios; sem COM, sem historico real e sem aplicar perfil.");
 }
}
