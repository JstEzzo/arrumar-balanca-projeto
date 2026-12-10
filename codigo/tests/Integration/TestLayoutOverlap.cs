using System;using System.Linq;using System.Drawing;using System.Windows.Forms;using System.Collections.Generic;using RepairApp;
class TestLayoutOverlap {
 static IEnumerable<Control> All(Control root){foreach(Control c in root.Controls){yield return c;foreach(var x in All(c))yield return x;}}
 [STAThread]static void Main(){Application.EnableVisualStyles();int scenarios=0;
  foreach(var size in new[]{new Size(640,480),new Size(800,600),new Size(1000,780)})foreach(float scale in new[]{1f,1.25f,1.5f})using(var form=new MainWindow(true,null)){
   form.Show();Application.DoEvents();var controls=All(form).ToArray();var fonts=controls.ToDictionary(c=>c,c=>c.Font);foreach(var c in controls)c.Font=new Font(fonts[c].FontFamily,fonts[c].Size*scale,fonts[c].Style);form.Size=size;form.PerformLayout();Application.DoEvents();
   foreach(var parent in All(form).Where(c=>c is TableLayoutPanel||c is FlowLayoutPanel)){
    var siblings=parent.Controls.Cast<Control>().Where(c=>c.Visible&&c.Width>0&&c.Height>0).ToArray();
    for(int i=0;i<siblings.Length;i++)for(int j=i+1;j<siblings.Length;j++){
     var intersection=Rectangle.Intersect(siblings[i].Bounds,siblings[j].Bounds);
     if(intersection.Width>0&&intersection.Height>0)throw new Exception("Sobreposicao "+size+" / "+scale+": "+siblings[i].Text+" x "+siblings[j].Text+" / "+intersection);
    }
   }
   scenarios++;Console.WriteLine("OK: sem sobreposicao de controles irmaos "+size.Width+"x"+size.Height+" / fonte "+scale);
  }
  Console.WriteLine("PASS: "+scenarios+" cenarios de sobreposicao; fontes simuladas, nenhuma COM aberta.");
 }
}
