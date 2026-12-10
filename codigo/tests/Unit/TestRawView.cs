using System;using System.Collections.Generic;using System.Linq;using System.Text;using RepairApp;
// rc12: raw HEX view of the first bytes and the serial terminal names. Only texts; no COM is opened and nothing is sent.
// The frames follow codigo\tools\cenarios-balanca.ps1, used with the Fórmula Certa on 07/12/2026.
class TestRawView {
 static int n;static void Check(bool ok,string name){if(!ok)throw new Exception(name);n++;Console.WriteLine("OK: "+name);}
 static List<byte> Bytes(string s){return Encoding.ASCII.GetBytes(s).ToList();}
 static void Main(){
  string frame="+   123.456 g   \r\n";
  string one=SerialReceiver.HexPreview(Bytes(frame));
  Check(one.StartsWith("Primeiros 18 bytes recebidos (HEX): 2B 20 20 20 31 32 33 2E 34 35 36 20 67 20 20 20 0D 0A"),"mensagem normal em HEX");
  Check(one.Contains("| Texto: +   123.456 g   <CR><LF>"),"mensagem normal em texto, com CR e LF visiveis");
  Check(!one.Contains("ATENÇÃO"),"mensagem normal sem aviso");
  string three=SerialReceiver.HexPreview(Bytes(frame+frame+frame+frame));
  Check(three.StartsWith("Primeiros 54 bytes")&&!three.Contains("ATENÇÃO"),"no maximo 54 bytes e sem aviso");
  var high=Bytes(frame+frame+frame).Select(b=>(byte)(b|0x80)).ToList();
  string h=SerialReceiver.HexPreview(high);
  Check(h.Contains("AB A0")&&h.Contains("8º bit ligado")&&h.Contains("7 × 8"),"8 bit ligado avisa 7 x 8");
  Check(h.Contains("·"),"byte nao imprimivel vira ponto");
  string noCr=SerialReceiver.HexPreview(Bytes("+    55.555 g   +    55.555 g   +    55.555 g   +    55.555 g   "));
  Check(noCr.Contains("nenhum CR")&&noCr.Contains("Fórmula Certa precisa do CR"),"sem CR em 54 bytes avisa");
  string onlyLf=SerialReceiver.HexPreview(Bytes("+    77.777 g   \n+    77.777 g   \n+    77.777 g   \n+    77.777 g   \n"));
  Check(onlyLf.Contains("<LF>")&&onlyLf.Contains("nenhum CR"),"so LF tambem avisa falta de CR");
  Check(!SerialReceiver.HexPreview(Bytes("+    44.4")).Contains("nenhum CR"),"pouco dado nao gera aviso de CR");
  Check(SerialReceiver.HexPreview(new List<byte>())==""&&SerialReceiver.HexPreview(null)=="","sem dados nao escreve nada");
  Check(SerialTerminals.Names.Contains("TERMINAL")&&SerialTerminals.Names.Contains("putty"),"lista inclui TERMINAL e putty");
  Check(!SerialTerminals.Names.Any(x=>x.Equals("WindowsTerminal",StringComparison.OrdinalIgnoreCase)||x.Equals("mstsc",StringComparison.OrdinalIgnoreCase)),"lista nao inclui o Terminal do Windows nem a conexao remota");
  Check(SerialTerminals.Describe(new[]{"TERMINAL.exe"})=="O programa TERMINAL.exe está aberto","descricao de um programa");
  Check(SerialTerminals.Describe(new[]{"TERMINAL.exe","putty.exe"})=="Os programas TERMINAL.exe, putty.exe estão abertos","descricao de dois programas");
  Check(SerialTerminals.Describe(new string[0])==""&&SerialTerminals.Describe(null)=="","sem programas, sem texto");
  var running=SerialTerminals.Running();Check(running!=null&&running.All(x=>x.EndsWith(".exe")),"consulta de processos responde sem erro");
  Console.WriteLine("TestRawView: "+n+" verificacoes aprovadas.");
 }
}
