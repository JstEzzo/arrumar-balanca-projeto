using System;using System.IO;using System.Linq;using System.Text;using System.Security.Cryptography;using RepairApp;
class TestConnectionEvidence {
 static int n;static void Check(bool ok,string text){if(!ok)throw new Exception(text);n++;Console.WriteLine("OK: "+text);}
 static string Hash(string path){using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)));}
 static void Main(){
  Check(ConnectionDiagnostics.SerialRedirection("redirectcomports:i:1")==true,"RDP habilitado identificado sem abrir sessao");Check(ConnectionDiagnostics.SerialRedirection("redirectcomports:i:0")==false,"RDP explicitamente desabilitado nao e habilitado por suposicao");
  Check(!ConnectionDiagnostics.SerialRedirection("redirectcomports:i:1\nredirectcomports:i:0").HasValue,"opcao duplicada permanece indeterminada");Check(!ConnectionDiagnostics.SerialRedirection("redirectcomports:i:2").HasValue&&!ConnectionDiagnostics.SerialRedirection("redirectcomports:s:1").HasValue,"valor ou tipo invalido nao confirma configuracao");Check(!ConnectionDiagnostics.SerialRedirection("").HasValue,"ausencia de opcao nao confirma redirecionamento");
  var configured=ConnectionEvidence.ConfiguredFile(true);Check(configured.RedirectionConfigured==EvidenceState.Confirmed&&configured.PortFound==EvidenceState.NotChecked,"arquivo configurado nao inventa porta fisica encontrada");
  foreach(var local in new[]{ConnectionEvidence.Local(true,false,false),ConnectionEvidence.Local(true,true,false),ConnectionEvidence.Local(true,true,true)}){
   Check(!local.FullFcRecovery&&local.RemotePort==EvidenceState.NotChecked&&local.VmWeight==EvidenceState.NotChecked&&local.FcWeight==EvidenceState.NotChecked,"observacao local nao confirma porta remota, peso na VM ou FC; etapa local="+local.LocalWeight);
  }
  bool invalid=false;try{ConnectionEvidence.Local(false,true,true);}catch(ArgumentException){invalid=true;}Check(invalid,"evidencia local contraditoria rejeitada");
  string root=Path.Combine(Path.GetTempPath(),"BK400_RdpProof_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);try{string file=Path.Combine(root,"Nome_Qualquer.rdp");File.WriteAllText(file,"redirectcomports:i:1\r\nusername:s:USUARIO_FIXTURE\r\npassword 51:b:SEGREDO_FIXTURE",Encoding.Unicode);string before=Hash(file);DateTime time=File.GetLastWriteTimeUtc(file);string report=ConnectionDiagnostics.DescribeRdp(File.ReadAllText(file));Check(Hash(file)==before&&File.GetLastWriteTimeUtc(file)==time,"analise conserva bytes e data de modificacao de arquivo RDP UTF16");Check(!report.Contains("USUARIO_FIXTURE")&&!report.Contains("SEGREDO_FIXTURE"),"diagnostico omite credenciais sinteticas");Check(report.Contains("7. Peso no Fórmula Certa: Não verificado"),"diagnostico exibe limite da cadeia no FC");}finally{Directory.Delete(root,true);}
  Console.WriteLine("PASS: "+n+" provas locais/RDP/FC; nenhuma sessao remota, porta COM ou configuracao alterada.");
 }
}
