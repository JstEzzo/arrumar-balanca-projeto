using System;using System.Collections.Generic;using System.Drawing;using System.Reflection;using System.Windows.Forms;
namespace RepairApp {
 // Rows follow the text height. A new text only moves the window when it does not fit in the space it already has;
 // otherwise every weight received would rebuild the whole screen and make it shake.
 internal sealed class ResponsiveLayout {
  readonly Form form;readonly TableLayoutPanel root;readonly Panel scroll;readonly int growRow;bool adjusting;int measuredWidth;
  readonly Dictionary<Label,int> reserved=new Dictionary<Label,int>();
  public ResponsiveLayout(Form owner,TableLayoutPanel content):this(owner,content,-1){}
  internal ResponsiveLayout(Form owner,TableLayoutPanel content,int flexibleRow){
   growRow=flexibleRow;
   form=owner;root=content;scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=owner.BackColor};owner.Controls.Remove(content);owner.Controls.Add(scroll);scroll.Controls.Add(content);content.Dock=DockStyle.None;content.Location=Point.Empty;
   Buffer(scroll);Configure(content);scroll.SizeChanged+=delegate{Reflow();};owner.Shown+=delegate{Reflow();};content.Layout+=delegate{Reflow();};Reflow();
  }
  // Paints off screen first, so a repaint never shows an empty background.
  static void Buffer(Control control){typeof(Control).GetProperty("DoubleBuffered",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(control,true,null);}
  void Configure(Control control){
   var table=control as TableLayoutPanel;if(table!=null&&(table.ColumnCount<=1)){table.ColumnCount=1;table.ColumnStyles.Clear();table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));}
   if(control is Panel||control is DataGridView)Buffer(control);
   var label=control as Label;if(label!=null){label.AutoSize=false;
    // A docked label shrinks and grows back on every text change; anchored to the four sides it stays still.
    if(label.Dock==DockStyle.Fill&&label.Parent is TableLayoutPanel)label.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
    label.TextChanged+=delegate{Changed(label);};label.FontChanged+=delegate{Changed(label);};}
   foreach(Control child in control.Controls)Configure(child);
  }
  void Changed(Label label){if(!adjusting&&(label.Parent is FlowLayoutPanel||Needed(label,label.Width)>label.Height))Reflow();}
  static int Needed(Label label,int width){return TextRenderer.MeasureText(string.IsNullOrEmpty(label.Text)?" ":label.Text,label.Font,new Size(Math.Max(40,width-label.Padding.Horizontal),32767),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl).Height+label.Padding.Vertical;}
  int Demand(Control control,int width){
   var flow=control as FlowLayoutPanel;if(flow!=null){foreach(Control child in flow.Controls){var link=child as Label;if(link!=null){link.AutoSize=false;var text=TextRenderer.MeasureText(link.Text,link.Font,new Size(32767,32767),TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);link.Size=new Size(text.Width+12,text.Height+8);}}return flow.GetPreferredSize(new Size(Math.Max(40,width),0)).Height;}
   var table=control as TableLayoutPanel;if(table!=null)return Fit(table);
   var label=control as Label;if(label!=null){int height,before;height=Needed(label,width);if(reserved.TryGetValue(label,out before))height=Math.Max(height,before);reserved[label]=height;return height;}
   var combo=control as ComboBox;if(combo!=null)return combo.PreferredHeight;
   if(control is Button)return Math.Max(50,control.Font.Height+22);
   if(control is PictureBox)return 64;
   if(control is DataGridView)return 180;
   return control.GetPreferredSize(new Size(Math.Max(40,width),0)).Height;
  }
  // Layout is suspended here; only rows whose height really changed are touched.
  int Fit(TableLayoutPanel table){
   int rows=Math.Max(1,table.RowCount);while(table.RowStyles.Count<rows)table.RowStyles.Add(new RowStyle(SizeType.Absolute,0));int[] widths=table.GetColumnWidths();int sum=table.Padding.Vertical;var heights=new int[rows];
   for(int row=0;row<rows;row++){
    int height=0;
    if(table==root&&row==8)height=(int)table.RowStyles[row].Height;
    else foreach(Control child in table.Controls)if(table.GetRow(child)==row){int col=table.GetColumn(child);int width=col>=0&&col<widths.Length?widths[col]:table.ClientSize.Width;height=Math.Max(height,Demand(child,Math.Max(40,width-child.Margin.Horizontal))+child.Margin.Vertical);}
    if(table==root&&row==6)height=Math.Max(height,230);
    heights[row]=height;sum+=height;
   }
   if(table==root&&growRow>=0&&growRow<rows){int extra=Math.Max(0,scroll.ClientSize.Height-sum-8);heights[growRow]+=extra;sum+=extra;}
   for(int row=0;row<rows;row++){var style=table.RowStyles[row];if(style.SizeType!=SizeType.Absolute)style.SizeType=SizeType.Absolute;if(style.Height!=heights[row])style.Height=heights[row];}
   return sum;
  }
  static void Suspend(Control control){if(control is Panel)control.SuspendLayout();foreach(Control child in control.Controls)Suspend(child);}
  static void Resume(Control control){if(control is Panel)control.ResumeLayout(true);foreach(Control child in control.Controls)Resume(child);}
  public void Reflow(){
   if(adjusting||form.IsDisposed)return;adjusting=true;
   try{
    // The scroll bar space is always reserved, so showing or hiding it does not change the width.
    int width=Math.Max(580,scroll.Width-SystemInformation.VerticalScrollBarWidth-2);if(width!=measuredWidth){reserved.Clear();measuredWidth=width;}
    if(root.Width!=width){root.Width=width;root.PerformLayout();}
    for(int pass=0;pass<3;pass++){
     int height;Suspend(root);try{height=Math.Max(scroll.ClientSize.Height,Fit(root)+8);if(root.Height!=height)root.Height=height;else if(pass>0)pass=3;}finally{Resume(root);}
    }
    scroll.PerformLayout();
   }finally{adjusting=false;}
  }
 }
}
