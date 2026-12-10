using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
namespace RepairApp {
 internal sealed class HandleOutput {
  internal const int Limit=16000;readonly StringBuilder text=new StringBuilder();readonly object gate=new object();bool truncated;
  internal bool Truncated {get{lock(gate)return truncated;}}
  internal string Text {get{lock(gate)return text.ToString();}}
  internal void Append(string line){if(line==null)return;lock(gate){if(truncated)return;int remaining=Limit-text.Length;if((long)line.Length+Environment.NewLine.Length>remaining){truncated=true;text.Append(line,0,Math.Min(remaining,line.Length));}else text.AppendLine(line);}}
 }
 // Remote desktop clients that can redirect a COM port: classic mstsc, the newer Remote Desktop / Windows App (msrdc),
 // and Remote Desktop Connection Manager, which hosts the same control (rc10; before, only mstsc was seen).
 internal static class RemoteClients {
  internal static readonly string[] Names={"mstsc","msrdc","msrdcw","RDCMan"};
  internal static bool IsClient(string image){if(string.IsNullOrEmpty(image))return false;string name=image.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?image.Substring(0,image.Length-4):image;return Names.Any(n=>string.Equals(n,name,StringComparison.OrdinalIgnoreCase));}
  internal static string[] Running(){var found=new List<string>();foreach(string name in Names){var all=Process.GetProcessesByName(name);try{if(all.Length>0)found.Add(name+".exe ("+all.Length+")");}finally{foreach(var p in all)p.Dispose();}}return found.ToArray();}
 }
 // Serial terminal programs that hold a COM port while connected (rc12). TERMINAL.exe (Br@y++) is used to look at the scale by hand;
 // left connected, it keeps the scale port busy and the Fórmula Certa shows an error. Only a warning: nothing is ever closed.
 internal static class SerialTerminals {
  internal static readonly string[] Names={"TERMINAL","putty","realterm","hypertrm","CoolTerm","Termite","ttermpro"};
  internal static string Describe(string[] running){return running==null||running.Length==0?"":(running.Length==1?"O programa "+running[0]+" está aberto":"Os programas "+string.Join(", ",running)+" estão abertos");}
  internal static string[] Running(){var found=new List<string>();foreach(string name in Names){var all=Process.GetProcessesByName(name);try{if(all.Length>0)found.Add(name+".exe");}finally{foreach(var p in all)p.Dispose();}}return found.ToArray();}
 }
 public sealed class RdpPortUse {
  public bool ConfirmedRdp,MstscPresent; public int Pid;internal string Owner="";public string Explanation=SelectedPort.Text("Dono da COM1 não confirmado.");
  public static RdpPortUse Parse(string target,string output) {
   var result=new RdpPortUse();
   foreach(string line in (output??"").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)) {
    var match=Regex.Match(line,@"^\s*(?:mstsc|msrdc|msrdcw|RDCMan)\.exe\s+pid:\s*(\d+)\s+type:\s*File\s+[0-9a-f]+:\s*(\\Device\\Serial\d+)\s*$",RegexOptions.IgnoreCase);
    int pid;
    if(match.Success&&string.Equals(match.Groups[2].Value,target,StringComparison.OrdinalIgnoreCase)&&int.TryParse(match.Groups[1].Value,out pid)&&pid>0) {
     result.ConfirmedRdp=true;result.Pid=pid;result.Explanation="Consulta de identificadores: cliente de conexão remota, PID "+pid+", mantém "+target+" aberto. Isso não comprova peso no FC.";break;
    }
    var other=Regex.Match(line,@"^\s*(\S.*?)\s+pid:\s*(\d+)\s+type:\s*File\s+[0-9a-f]+:\s*(\\Device\\Serial\d+)\s*$",RegexOptions.IgnoreCase);
    if(other.Success&&other.Groups[2].Value!="4"&&string.Equals(other.Groups[3].Value,target,StringComparison.OrdinalIgnoreCase))result.Owner=other.Groups[1].Value;
   }return result;
  }
  internal static RdpPortUse InterpretCompleted(string target,string output,int exitCode,bool truncated,bool mstscPresent){if(exitCode!=0||truncated)return new RdpPortUse{MstscPresent=mstscPresent,Explanation="Consulta do dono incompleta: retorno="+exitCode+"; saída truncada="+truncated+". Ocupação e porta livre não confirmadas."};var parsed=Parse(target,output);parsed.MstscPresent=mstscPresent;if(parsed.Owner.Length>0&&!parsed.ConfirmedRdp)parsed.Explanation="Consulta de identificadores: "+parsed.Owner+" mantém "+target+" aberto.";else if(!parsed.ConfirmedRdp)parsed.Explanation="Nenhum identificador mstsc correspondente foi localizado nesta amostra. Isso não comprova porta livre. mstsc presente="+mstscPresent+".";return parsed;}
  public static RdpPortUse Check(string target) {
   var result=new RdpPortUse();
   try {
    result.MstscPresent=RemoteClients.Running().Length>0;
    if(!Regex.IsMatch(target??"",@"^\\Device\\Serial\d+$",RegexOptions.IgnoreCase)){result.Explanation="Destino não é uma serial nativa identificada; diagnóstico de dono não executado.";return result;}
    if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)){result.Explanation="Consulta do dono requer administrador. mstsc presente="+result.MstscPresent+"; presença não comprova ocupação.";return result;}
    string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"handle64_BK400.exe");
    if(!File.Exists(path)){result.Explanation="Consulta do dono indisponível: ferramenta Microsoft opcional não preparada. mstsc presente="+result.MstscPresent+"; ocupação não confirmada.";return result;}
    // Keep the verified file open without write/delete sharing until execution ends.
    using(var trustedFile=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)) {
    string hash;using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(trustedFile)).Replace("-","");
    if(hash!="24BAFCC570CC9BBB6B6E6652A57A519E0464E3996891AABA6F55299CCE20B04F"){result.Explanation="Ferramenta opcional diferente da versão Microsoft verificada. Não foi executada.";return result;}
    using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Sysinternals\Handle",false))if(key==null||Convert.ToInt32(key.GetValue("EulaAccepted",0))!=1){result.Explanation="Licença da ferramenta opcional ainda não aceita pelo usuário. Nenhum aceite automático foi feito.";return result;}
    var info=new ProcessStartInfo(path,"-nobanner -a "+target){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
    using(var p=new Process{StartInfo=info}) {
     var output=new HandleOutput();
     p.OutputDataReceived+=delegate(object s,DataReceivedEventArgs e){output.Append(e.Data);};
     p.ErrorDataReceived+=delegate(object s,DataReceivedEventArgs e){output.Append(e.Data);};
     p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();
     if(!p.WaitForExit(7000)){result.Explanation="Consulta do dono sem conclusão em 7 segundos. Nenhum leitor foi encerrado; não foi confirmado que a porta esteja livre.";return result;}
     p.WaitForExit();return InterpretCompleted(target,output.Text,p.ExitCode,output.Truncated,result.MstscPresent);
    }
    }
   }catch(Exception ex){result.Explanation="Consulta do dono incompleta: "+ex.Message+". Porta livre não confirmada.";return result;}
  }
 }
}
