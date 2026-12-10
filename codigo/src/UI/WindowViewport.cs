using System;using System.Drawing;using System.Windows.Forms;
namespace RepairApp {
 internal static class WindowViewport {
  internal static void Attach(Form form){form.Shown+=delegate{var owner=form.Owner??form;Fit(form,Screen.FromControl(owner).WorkingArea);};}
  internal static void Fit(Form form,Rectangle available){
   if(available.Width<160||available.Height<120)throw new ArgumentOutOfRangeException("Área de tela insuficiente.");
   form.MinimumSize=new Size(Math.Min(form.MinimumSize.Width,available.Width),Math.Min(form.MinimumSize.Height,available.Height));
   form.Size=new Size(Math.Min(form.Width,available.Width),Math.Min(form.Height,available.Height));
   form.Location=new Point(available.Left+Math.Max(0,(available.Width-form.Width)/2),available.Top+Math.Max(0,(available.Height-form.Height)/2));
  }
 }
}
