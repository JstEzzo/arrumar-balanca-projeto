using System;using System.Linq;using System.Drawing;using System.Windows.Forms;using System.Runtime.InteropServices;using System.Collections.Generic;using RepairApp;
class TestNativeDpiViewport {
 [DllImport("user32.dll",SetLastError=true)]static extern IntPtr SetThreadDpiAwarenessContext(IntPtr value);
 [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr window);
 static IEnumerable<Control> All(Control root){foreach(Control c in root.Controls){yield return c;foreach(var child in All(c))yield return child;}}
 [STAThread]static void Main(){int scenarios=0;Application.EnableVisualStyles();IntPtr old=SetThreadDpiAwarenessContext(new IntPtr(-2));if(old==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());var dpiValues=new HashSet<uint>();try{
  foreach(var screen in Screen.AllScreens)foreach(var viewport in new[]{screen.WorkingArea,new Rectangle(screen.WorkingArea.X,screen.WorkingArea.Y,Math.Min(640,screen.WorkingArea.Width),Math.Min(480,screen.WorkingArea.Height))})for(int kind=0;kind<4;kind++)using(Form form=kind==0?(Form)new MainWindow(true,null):kind==1?(Form)new ProfileDialog(new SerialProfile()):kind==2?(Form)new DiagnosticsDialog(delegate{return "Fixture local de DPI, sem consultas.";}):new HistoryDialog(delegate{return new List<HistoryEvent>();})){
   form.Opacity=0;form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(screen.WorkingArea.X+10,screen.WorkingArea.Y+10);form.Show();Application.DoEvents();WindowViewport.Fit(form,viewport);form.PerformLayout();Application.DoEvents();uint dpi=GetDpiForWindow(form.Handle);if(dpi==0)throw new Exception("DPI nao obtido");dpiValues.Add(dpi);
   if(!viewport.Contains(form.Bounds))throw new Exception("Janela fora da area nativa: "+form.Text);
   foreach(var parent in All(form).Where(c=>c is TableLayoutPanel||c is FlowLayoutPanel)){var children=parent.Controls.Cast<Control>().Where(c=>c.Visible&&c.Width>0&&c.Height>0).ToArray();for(int i=0;i<children.Length;i++)for(int j=i+1;j<children.Length;j++){var intersection=Rectangle.Intersect(children[i].Bounds,children[j].Bounds);if(intersection.Width>0&&intersection.Height>0)throw new Exception("Sobreposicao nativa: "+children[i].Text+" / "+children[j].Text);}}
   foreach(var button in All(form).OfType<Button>().Where(b=>b.Visible)){for(Control p=button.Parent;p!=null;p=p.Parent){var scroll=p as ScrollableControl;if(scroll!=null&&scroll.AutoScroll)scroll.ScrollControlIntoView(button);}Application.DoEvents();if(!form.RectangleToScreen(form.ClientRectangle).Contains(button.PointToScreen(new Point(button.Width/2,button.Height/2))))throw new Exception("Botao inacessivel em DPI nativo: "+button.Text);}
   scenarios++;Console.WriteLine("OK: formulario="+kind+"; monitor="+screen.DeviceName+"; dpi_nativo="+dpi+"; area="+viewport);form.Close();
  }
 }finally{if(SetThreadDpiAwarenessContext(old)==IntPtr.Zero)throw new Exception("Nao foi possivel restaurar contexto da thread de teste.");}
 Console.WriteLine("PASS: "+scenarios+" janelas em DPI nativo observado ["+string.Join(",",dpiValues.Select(v=>v.ToString()).ToArray())+"]; contexto apenas da thread propria restaurado. Nao simula outros DPI nem altera escala global, COM ou Clipboard.");
 }
}
