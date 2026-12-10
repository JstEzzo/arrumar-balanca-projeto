using System;using System.Drawing;using System.IO;using System.Threading.Tasks;using System.Windows.Forms;
namespace RepairApp {
 internal sealed class DiagnosticsDialog:Form {
  internal DiagnosticsDialog():this(ConnectionDiagnostics.Local,null,null){}
  internal DiagnosticsDialog(Func<string> collect):this(collect,null,null){}
  internal DiagnosticsDialog(Func<string> collect,Action<string> copyTarget,Func<string> chooseSavePath):this(collect,copyTarget,chooseSavePath,null){}
  internal DiagnosticsDialog(Func<string> collect,Action<string> copyTarget,Func<string> chooseSavePath,Action<string> showCopyError){
   Text="Diagnóstico da conexão — somente consulta";Size=new Size(960,650);MinimumSize=new Size(700,420);Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.Dpi;StartPosition=FormStartPosition.CenterParent;
   var text=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,Dock=DockStyle.Fill,WordWrap=false,Font=new Font("Consolas",10),Text="Consultando metadados locais; nenhuma porta será aberta…"};var buttons=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true};Controls.Add(text);Controls.Add(buttons);
   var copy=new Button{Text="Copiar",AutoSize=true,Enabled=false};var save=new Button{Text="Exportar diagnóstico",AutoSize=true,Enabled=false};var rdp=new Button{Text="Analisar arquivo .rdp",AutoSize=true,Enabled=false};var fcError=new Button{Text="Explicar erro do FC",AutoSize=true,Enabled=false};buttons.Controls.AddRange(new Control[]{copy,save,rdp,fcError});
   fcError.Click+=delegate{int? code=AskErrorNumber(this);if(code.HasValue)text.AppendText(Environment.NewLine+"=== ERRO DO FÓRMULA CERTA ==="+Environment.NewLine+FcGuide.ExplainError(code.Value)+Environment.NewLine);};
   copy.Click+=delegate{try{if(copyTarget==null)Clipboard.SetText(text.Text);else copyTarget(text.Text);}catch(Exception ex){text.AppendText(Environment.NewLine+"Falha ao copiar: "+ex.GetType().Name+"; HRESULT=0x"+ex.HResult.ToString("X8"));string message=ClipboardMessages.Failure(ex);if(showCopyError==null)MessageBox.Show(this,message,"Cópia não concluída",MessageBoxButtons.OK,MessageBoxIcon.Warning);else showCopyError(message);}};
   save.Click+=delegate{if(chooseSavePath!=null){string path=chooseSavePath();if(!string.IsNullOrEmpty(path))Export(path,text.Text);return;}using(var dialog=new SaveFileDialog{Filter="Texto|*.txt",FileName="Diagnostico_Arrumar_Balanca.txt"})if(dialog.ShowDialog(this)==DialogResult.OK)try{Export(dialog.FileName,text.Text);MessageBox.Show(this,"Salvo em: "+dialog.FileName);}catch(Exception ex){MessageBox.Show(this,ex.Message);}};
   rdp.Click+=delegate{using(var dialog=new OpenFileDialog{Filter="Conexão RDP|*.rdp"})if(dialog.ShowDialog(this)==DialogResult.OK)try{if(new FileInfo(dialog.FileName).Length>262144)throw new InvalidDataException("Arquivo maior que o limite.");text.AppendText(Environment.NewLine+"=== ARQUIVO RDP SELECIONADO ==="+Environment.NewLine+ConnectionDiagnostics.DescribeRdp(File.ReadAllText(dialog.FileName)));}catch(Exception ex){MessageBox.Show(this,ex.Message);}};
   Shown+=async delegate{try{string result=await Task.Factory.StartNew<string>(collect);if(!IsDisposed)text.Text=result;}catch(Exception ex){if(!IsDisposed)text.Text="Diagnóstico incompleto: "+ex.Message;}finally{if(!IsDisposed){copy.Enabled=save.Enabled=rdp.Enabled=fcError.Enabled=true;}}};
   WindowViewport.Attach(this);
  }
  // Asks the number shown in "(Error: N)" of the Fórmula Certa message.
  static int? AskErrorNumber(IWin32Window owner){
   using(var form=new Form{Text="Erro do Fórmula Certa",FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false,StartPosition=FormStartPosition.CenterParent,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Font=new Font("Segoe UI",10),AutoScaleMode=AutoScaleMode.Dpi}){
    var panel=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,AutoSize=true,Padding=new Padding(12)};
    var label=new Label{Text="Digite o número que aparece em \"(Error: N)\" na mensagem do FC:",AutoSize=true};
    var number=new NumericUpDown{Minimum=0,Maximum=99999,Value=32,Width=120};
    var ok=new Button{Text="Explicar",AutoSize=true,DialogResult=DialogResult.OK};var cancel=new Button{Text="Cancelar",AutoSize=true,DialogResult=DialogResult.Cancel};
    var row=new FlowLayoutPanel{AutoSize=true};row.Controls.AddRange(new Control[]{ok,cancel});
    panel.Controls.AddRange(new Control[]{label,number,row});form.Controls.Add(panel);form.AcceptButton=ok;form.CancelButton=cancel;
    return form.ShowDialog(owner)==DialogResult.OK?(int?)decimal.ToInt32(number.Value):null;
   }
  }
  internal static void Export(string path,string text){File.WriteAllText(path,text,System.Text.Encoding.UTF8);}
 }
}
