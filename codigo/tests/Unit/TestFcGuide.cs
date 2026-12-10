using System;using System.Collections.Generic;using System.Globalization;using System.IO;using System.Text;using RepairApp;
// Fórmula Certa guide (rc.9): only texts and checks; no COM is opened and nothing is sent.
// The frames come from the same format as codigo\tools\balanca-de-mentira.ps1, the fake scale used with the FC on 07/12/2026.
class TestFcGuide {
 static int n;static void Check(bool ok,string name){if(!ok)throw new Exception(name);n++;Console.WriteLine("OK: "+name);}
 // Same line the fake scale builds: sign + value padded to 10 + " g   " (+ CR LF on the wire).
 static string FakeFrame(double weight){string text=Math.Abs(weight).ToString("0.000",CultureInfo.InvariantCulture);return (weight<0?"-":"+")+text.PadLeft(10)+" g   ";}
 static ReceiveResult Receive(params string[] lines){var r=new ReceiveResult();var log=new List<string>();foreach(string line in lines){byte[] b=Encoding.ASCII.GetBytes(line+"\r\n");r.Parser.Feed(b,b.Length,delegate(WeightFrame f){SerialReceiver.CheckForFc(r,f.Raw,log.Add);});}return r;}
 static void Main(){
  // 1. Error N of the FC message.
  Check(FcGuide.ExplainError(2).Contains("Portas")&&FcGuide.ExplainError(2).Contains("redirectcomports:i:1"),"Error 2 manda marcar Portas");
  Check(FcGuide.ExplainError(32).Contains("SERVIDOR")&&FcGuide.ExplainError(32).Contains("NÃO resolve")&&FcGuide.ExplainError(32).Contains("Reconectar"),"Error 32 diz que o problema esta no servidor e que desligar a COM daqui nao resolve");
  Check(FcGuide.ExplainError(1167).Contains("USB"),"Error 1167 aponta aparelho que saiu");
  Check(FcGuide.ExplainError(4242).Contains("4242"),"codigo desconhecido ainda mostra o numero");
  Check(FcGuide.Table().Contains("Error 2")&&FcGuide.Table().Contains("Error 32"),"tabela de erros traz 2 e 32");
  // 3. Server hint replaces the old sentence and never asks to cycle.
  Check(FcGuide.ServerHint.Contains("Error 32")&&FcGuide.ServerHint.Contains("Não é necessário desligar"),"dica do servidor nao pede ciclo");
  // 7. Ports offered by the FC.
  Check(FcGuide.OfferedByFc("COM1")&&FcGuide.OfferedByFc("com4")&&FcGuide.PortWarning("COM3")==null,"COM1 a COM4 sem aviso");
  Check(!FcGuide.OfferedByFc("COM5")&&FcGuide.PortWarning("COM5").Contains("Com1 a Com4"),"COM5 avisa que o FC nao oferece");
  Check(!FcGuide.OfferedByFc("COM10")&&!FcGuide.OfferedByFc("COM")&&!FcGuide.OfferedByFc(null)&&!FcGuide.OfferedByFc("COM+1"),"nomes estranhos nao passam como Com1-4");
  // 4. DCB flags inherited with flow DEFAULT.
  Check(FcGuide.InheritedFlags(0x1u).Count==0&&FcGuide.InheritedText(0x1u).Contains("Bom para a BK400"),"porta limpa nao gera aviso");
  Check(FcGuide.InheritedFlags(0x4000u).Count==1&&FcGuide.InheritedText(0x4000u).Contains("fAbortOnError"),"fAbortOnError aparece");
  Check(FcGuide.InheritedFlags(0x4u)[0].Contains("CTS"),"espera de CTS aparece");
  Check(FcGuide.InheritedFlags(0x100u|0x200u).Count==1,"XON/XOFF entrada e saida viram um aviso so");
  Check(FcGuide.InheritedFlags(0x2u<<12).Count==1&&FcGuide.InheritedFlags(0x1u<<4).Count==0,"RTS handshake avisa, DTR ligado comum nao");
  // 6. Frame against the FC register (18 characters, sign, value at 2..12).
  string good=FakeFrame(123.456);
  Check(good.Length==16&&FcGuide.FrameProblem(good)==null,"quadro da balanca de mentira passa no formato do FC");
  Check(FcGuide.FrameProblem(FakeFrame(-5))==null&&FcGuide.NegativeNote(FakeFrame(-5))!=null&&FcGuide.NegativeNote(good)==null,"peso negativo passa e gera nota do sinal");
  Check(FcGuide.FrameProblem("S 123.456g").Contains("18"),"quadro curto avisa os 18 caracteres");
  Check(FcGuide.FrameProblem("    123.456 g   ").Contains("sinal"),"sem sinal avisa a validacao +-");
  Check(FcGuide.FrameProblem("+   OVER    g   ").Contains("Erro Convertendo"),"texto no lugar do numero avisa Erro Convertendo");
  Check(FcGuide.FrameProblem(null)!=null,"mensagem nula nao quebra");
  // The fake scale script really builds that frame (guards the copy in codigo\tools).
  string tools=FindTools();
  if(tools==null)Console.WriteLine("NOT_EXECUTED: codigo\\tools\\balanca-de-mentira.ps1 nao localizado a partir da pasta do teste.");
  else{string text=File.ReadAllText(tools);Check(text.Contains("$sinal + $texto.PadLeft(10) + ' g   ' + \"`r`n\"")&&text.Contains("4800"),"script da balanca de mentira monta o mesmo quadro de 18 bytes");Check(!text.Contains("$p.Write(\"T")&&!text.Contains("Write('Z"),"balanca de mentira nao manda comandos, so peso");}
  // SerialReceiver.CheckForFc and RecoveryEngine.FcNotes.
  var ok=Receive(good,good,FakeFrame(123.457));Check(ok.Parser.Frames==3&&ok.FcMismatch==0&&ok.FcProblem.Length==0,"quadros do FC nao contam como diferentes");
  Check(RecoveryEngine.FcNotes("COM1",ok)=="","COM1 com formato certo nao gera aviso");
  Check(RecoveryEngine.FcNotes("COM6",ok).Contains("Com1 a Com4"),"COM6 com peso gera aviso de porta");
  var other=Receive("S 123.456g","S 123.457g");Check(other.Parser.Frames==2&&other.FcMismatch==2&&RecoveryEngine.FcNotes("COM1",other).Contains("FORMATO: 2 de 2"),"quadro de outro modo da balanca gera aviso de formato");
  var neg=Receive(FakeFrame(-5));Check(neg.FcNegative.Length>0&&RecoveryEngine.FcNotes("COM1",neg).Length>0,"peso negativo aparece nas notas");
  Check(RecoveryEngine.FcNotes("COM9",new ReceiveResult())=="","sem peso nao inventa aviso do FC");
  // 8. Tara note.
  Check(FcGuide.TaraNote.Contains("só a letra T")&&FcGuide.TaraNote.Contains("Z"),"nota de tara explica T sem Enter e Z da BK400");
  // 2. .rdp found by content; never shows user name or password.
  var on=FcRdp.ReadRdp("C:\\x\\qualquer nome.rdp","full address:s:10.0.0.5\r\nusername:s:SEGREDO\\fulano\r\nredirectcomports:i:1\r\n");
  var off=FcRdp.ReadRdp("C:\\x\\conexao.rdp","full address:s:10.0.0.5\r\nredirectcomports:i:0\r\nsignature:s:AAAA\r\n");
  var none=FcRdp.ReadRdp("C:\\x\\vazio.rdp","screen mode id:i:2\r\n");
  Check(on.Ports==true&&off.Ports==false&&none.Ports==null&&off.Signed&&!on.Signed&&none.Address=="(sem endereço)","leitura do .rdp pelo conteudo");
  string described=FcRdp.DescribeRdp(new[]{on,off,none});
  Check(described.Contains("Portas LIGADO")&&described.Contains("Portas DESLIGADO")&&described.Contains("Error 2"),"descricao mostra portas e o Error 2 esperado");
  Check(!described.Contains("SEGREDO")&&!described.Contains("fulano"),"descricao nao mostra usuario");
  Check(FcRdp.DescribeRdp(new FcRdp.RdpFile[0]).Contains("Nenhum arquivo"),"sem arquivos explica o botao de analisar");
  string dir=Path.Combine(Path.GetTempPath(),"TestFcGuide_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
  try{File.WriteAllText(Path.Combine(dir,"a.rdp"),"full address:s:1.2.3.4\r\nredirectcomports:i:1\r\n",Encoding.Unicode);File.WriteAllText(Path.Combine(dir,"b.txt"),"redirectcomports:i:1");
   var found=FcRdp.FindRdp(new[]{dir,dir,null,Path.Combine(dir,"nao existe")});Check(found.Count==1&&found[0].Ports==true&&found[0].Address=="1.2.3.4","busca acha .rdp UTF-16, ignora outros arquivos, pastas repetidas e inexistentes");}
  finally{Directory.Delete(dir,true);}
  Console.WriteLine("PASS: "+n+" cenarios do guia do Formula Certa; somente texto e arquivos temporarios, sem COM.");
 }
 static string FindTools(){string dir=AppDomain.CurrentDomain.BaseDirectory;for(int i=0;i<6&&dir!=null;i++){string p=Path.Combine(dir,"tools\\balanca-de-mentira.ps1");if(File.Exists(p))return p;dir=Path.GetDirectoryName(dir.TrimEnd('\\'));}return null;}
}
