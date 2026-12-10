using System;using System.Drawing;using System.Windows.Forms;
namespace RepairApp {
 internal sealed class ProfileDialog:Form {
  readonly NumericUpDown baud,bits,parity,stop,seconds;internal SerialProfile Result;
  internal ProfileDialog(SerialProfile original){
   Text="Configuração avançada — recepção passiva";StartPosition=FormStartPosition.CenterParent;AutoScaleMode=AutoScaleMode.Dpi;Font=new Font("Segoe UI",10);ClientSize=new Size(620,520);MinimumSize=new Size(560,500);
   var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true};Controls.Add(scroll);var table=new TableLayoutPanel{Dock=DockStyle.Top,ColumnCount=2,RowCount=8,Padding=new Padding(18),AutoScroll=false};table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,55));table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,45));scroll.Controls.Add(table);
   table.RowStyles.Add(new RowStyle(SizeType.Absolute,58));var preset=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,Margin=new Padding(0,8,0,8)};preset.Items.AddRange(new object[]{"BK400 observado — 4800/8N1","BK400 no manual FC — 4800/7N1","Manual"});preset.SelectedIndex=2;table.Controls.Add(preset,0,0);table.SetColumnSpan(preset,2);
   baud=Field(table,1,"Velocidade (bps)",110,921600,original.Baud);bits=Field(table,2,"Bits de dados",5,8,original.DataBits);parity=Field(table,3,"Paridade: 0=N; 1=ímpar; 2=par; 3=marca; 4=espaço",0,4,original.Parity);stop=Field(table,4,"Parada: 0=1; 1=1,5; 2=2",0,2,original.StopBits);seconds=Field(table,5,"Receber por (segundos)",10,300,original.Seconds);
   preset.SelectedIndexChanged+=delegate{if(preset.SelectedIndex<2){baud.Value=4800;bits.Value=preset.SelectedIndex==0?8:7;parity.Value=stop.Value=0;}};
   var info=new Label{Text="O fornecedor do FC indica 7N1 para BK400; os testes históricos receberam em 8N1. Confirme o equipamento antes de escolher. DTR/RTS preservados; fluxo: nenhum. Não altera tara/calibração nem envia dados.",Dock=DockStyle.Fill,AutoSize=true,MaximumSize=new Size(560,0)};table.RowStyles.Add(new RowStyle(SizeType.AutoSize));table.Controls.Add(info,0,6);table.SetColumnSpan(info,2);
   var save=new Button{Text="Aplicar perfil",AutoSize=true,Dock=DockStyle.Fill};table.RowStyles.Add(new RowStyle(SizeType.Absolute,46));table.Controls.Add(save,1,7);save.Click+=delegate{try{var p=original.Copy();p.Name="Manual";p.Baud=(int)baud.Value;p.DataBits=(int)bits.Value;p.Parity=(int)parity.Value;p.StopBits=(int)stop.Value;p.Seconds=(int)seconds.Value;p.Validate();p.Save(SerialProfile.ConfigPath);Result=p;DialogResult=DialogResult.OK;}catch(Exception ex){MessageBox.Show(this,ex.Message,"Perfil não aplicado",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};
   info.AutoSize=false;info.MaximumSize=Size.Empty;save.AutoSize=false;
   bool fitting=false;Action fit=delegate{
    if(fitting||IsDisposed)return;fitting=true;
    try{
     for(int pass=0;pass<3;pass++){
      table.PerformLayout();int total=table.Padding.Vertical;
      table.RowStyles[0].Height=Math.Max(58,preset.PreferredHeight+preset.Margin.Vertical);
      table.RowStyles[7].Height=Math.Max(46,TextRenderer.MeasureText(save.Text,save.Font,new Size(32767,32767),TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Height+24+save.Margin.Vertical);
      for(int row=1;row<=5;row++){
       var label=(Label)table.GetControlFromPosition(0,row);
       int required=TextRenderer.MeasureText(label.Text,label.Font,new Size(Math.Max(40,label.ClientSize.Width),32767),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl).Height+label.Padding.Vertical+label.Margin.Vertical+8;
       var field=table.GetControlFromPosition(1,row);int fieldHeight=field.GetPreferredSize(new Size(Math.Max(40,field.Width),0)).Height+field.Margin.Vertical;
       table.RowStyles[row].Height=Math.Max(46,Math.Max(required,fieldHeight));
      }
      table.RowStyles[6].SizeType=SizeType.Absolute;
      table.RowStyles[6].Height=TextRenderer.MeasureText(info.Text,info.Font,new Size(Math.Max(40,info.ClientSize.Width),32767),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl).Height+info.Padding.Vertical+info.Margin.Vertical+4;
      foreach(RowStyle row in table.RowStyles)total+=(int)Math.Ceiling(row.Height);
      table.Height=total;scroll.AutoScrollMinSize=new Size(0,total);table.PerformLayout();
     }
    }finally{fitting=false;}
   };
   Shown+=delegate{fit();};ClientSizeChanged+=delegate{fit();};scroll.ClientSizeChanged+=delegate{fit();};table.ClientSizeChanged+=delegate{fit();};foreach(Control control in table.Controls)control.FontChanged+=delegate{fit();};
   WindowViewport.Attach(this);
  }
  static NumericUpDown Field(TableLayoutPanel table,int row,string text,int min,int max,int value){table.RowStyles.Add(new RowStyle(SizeType.Absolute,46));table.Controls.Add(new Label{Text=text,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,row);var n=new NumericUpDown{Minimum=min,Maximum=max,Value=value,Dock=DockStyle.Fill,Margin=new Padding(4,7,4,7)};table.Controls.Add(n,1,row);return n;}
 }
}
