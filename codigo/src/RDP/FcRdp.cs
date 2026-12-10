using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Text;
namespace RepairApp {
 // .rdp files on the desktops: which ones bring the COM ports to the Fórmula Certa server.
 // Kept apart from FcGuide (Core) so the simulation build, which has no ConnectionDiagnostics, still compiles.
 internal static class FcRdp {
  internal sealed class RdpFile {internal string Path,Address;internal bool? Ports;internal bool Signed;}
  internal static IList<RdpFile> FindRdp(IEnumerable<string> folders){
   var found=new List<RdpFile>();
   foreach(string folder in folders.Where(f=>!string.IsNullOrEmpty(f)).Distinct(StringComparer.OrdinalIgnoreCase)){
    string[] files;try{if(!Directory.Exists(folder))continue;files=Directory.GetFiles(folder,"*.rdp",SearchOption.TopDirectoryOnly);}catch(Exception){continue;}
    foreach(string file in files.Take(50)){try{if(new FileInfo(file).Length>262144)continue;found.Add(ReadRdp(file,File.ReadAllText(file)));}catch(Exception){}}
   }
   return found;
  }
  internal static RdpFile ReadRdp(string path,string text){
   var lines=text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
   var address=lines.Where(x=>x.StartsWith("full address:s:",StringComparison.OrdinalIgnoreCase)).Select(x=>x.Substring(15).Trim()).FirstOrDefault();
   return new RdpFile{Path=path,Address=string.IsNullOrEmpty(address)?"(sem endereço)":address,Ports=ConnectionDiagnostics.SerialRedirection(text),Signed=lines.Any(x=>x.StartsWith("signature:s:",StringComparison.OrdinalIgnoreCase))};
  }
  internal static string DescribeRdp(IList<RdpFile> files){
   var b=new StringBuilder();b.AppendLine("ARQUIVOS .RDP NA ÁREA DE TRABALHO — só leitura, pelo conteúdo e não pelo nome:");
   if(files.Count==0){b.AppendLine("  Nenhum arquivo .rdp encontrado. Se a conexão é aberta por outro atalho, use \"Analisar arquivo .rdp\".");return b.ToString();}
   foreach(var f in files){
    string state=f.Ports==true?"Portas LIGADO":f.Ports==false?"Portas DESLIGADO":"Portas não definido";
    b.AppendLine("  "+System.IO.Path.GetFileName(f.Path)+" → servidor "+f.Address+" | "+state+" | "+(f.Signed?"assinado":"sem assinatura"));
    if(f.Ports!=true)b.AppendLine("    Se esta é a conexão do Fórmula Certa, a balança NÃO chega ao servidor (o FC mostra Error 2). Peça para ligar redirectcomports:i:1 e marque Portas ao conectar.");
    else if(!f.Signed)b.AppendLine("    Sem assinatura: o Windows pode perguntar os recursos a cada conexão. Marque Portas.");
   }
   return b.ToString();
  }
  internal static IEnumerable<string> DesktopFolders(){return new[]{Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)};}
 }
}
