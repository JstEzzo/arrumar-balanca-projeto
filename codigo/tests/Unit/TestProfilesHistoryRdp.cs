using System;using System.IO;using System.Linq;using RepairApp;
class TestProfilesHistoryRdp {
 static int checks;static void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;Console.WriteLine("OK: "+name);}static bool Fails(Action a){try{a();return false;}catch{return true;}}
 static void Main(){string root=Path.Combine(Path.GetTempPath(),"BK400_Config_Test_"+Guid.NewGuid().ToString("N"));try{
  var p=new SerialProfile();p.Validate();Check(p.Baud==4800&&p.DataBits==8&&p.Seconds==10,"perfil observado preservado como padrao");
  string file=Path.Combine(root,"profile.json");p.Baud=9600;p.Name="Manual";p.Seconds=30;p.Save(file);var loaded=SerialProfile.Load(file);Check(loaded.Baud==9600&&loaded.Seconds==30,"perfil manual persistido e relido");
  var forwarded=SerialProfile.Decode(Convert.ToBase64String(RecoveryJournal.Serialize(p)));Check(forwarded.Baud==9600&&forwarded.Seconds==30,"perfil escolhido preservado ao elevar outro processo");Check(Fails(delegate{SerialProfile.Decode(new string('x',8193));}),"perfil excessivo na linha de comando rejeitado");
  p.DataBits=9;Check(Fails(p.Validate),"bits invalidos rejeitados");p.DataBits=8;p.StopBits=1;Check(Fails(p.Validate),"parada 1,5 com oito bits rejeitada");p.StopBits=0;p.Parity=9;Check(Fails(p.Validate),"paridade invalida rejeitada");p.Parity=0;p.Seconds=0;Check(Fails(p.Validate),"duracao zero rejeitada");p.Seconds=10;p.MaxBytes=int.MaxValue;Check(Fails(p.Validate),"memoria ilimitada rejeitada");
  File.WriteAllText(file,"broken");Check(Fails(delegate{SerialProfile.Load(file);}),"perfil corrompido nao e aplicado silenciosamente");
  var h=new PersistentHistory(Path.Combine(root,"history"));Check(h.Query(null,null,null,null).Count==0,"historico vazio consultavel");
  var a=PersistentHistory.Create("test","COM2","USB\\EXEMPLO","Final","Recepcao confirmada");a.LocalResult="40 quadros";a.Bytes=720;a.Frames=40;a.Restored=true;h.Append(a);var b=PersistentHistory.Create("test2","COM3","ACPI\\EXEMPLO","Final","Sem dados");h.Append(b);
  Check(h.Query(null,null,"com2",null).Count==1,"filtro de porta sem diferenca de caixa");Check(h.Query(null,null,null,"sem dados").Count==1,"busca textual no historico");Check(h.Query(DateTime.UtcNow.AddDays(1),null,null,null).Count==0,"filtro por data respeitado");
  Check(h.Query(null,null,null,null).All(e=>e.RemoteResult=="Não verificado"),"recepcao local nao inventa confirmacao do FC");
  string csv=Path.Combine(root,"history.csv");PersistentHistory.Export(csv,h.Query(null,null,null,null));Check(File.ReadAllText(csv).Contains("COM2"),"CSV gerado a partir do filtro");Check(PersistentHistory.CsvCell("=cmd").StartsWith("\"'="),"formula de planilha neutralizada");
  Check(PersistentHistory.CsvCell("  =cmd").StartsWith("\"'"),"formula com espacos iniciais neutralizada");
  Check(!typeof(HistoryEvent).GetFields().Any(f=>f.Name=="Weight"||f.Name=="Raw"||f.Name=="LastDisplay"),"evento nao armazena peso individual ou quadro bruto");
  string folder=Path.Combine(root,"history");for(int i=0;i<15;i++)File.WriteAllText(Path.Combine(folder,"old"+i+".jsonl"),"");h.Append(a);Check(Directory.GetFiles(folder,"*.jsonl").Length<=PersistentHistory.MaxFiles,"retencao limita quantidade de arquivos");
  string parsed=ConnectionDiagnostics.DescribeRdp("redirectcomports:i:1\r\npassword 51:b:SEGREDO\r\nusername:s:PRIVADO\r\nredirectclipboard:i:1");Check(parsed.Contains("redirectcomports: 1"),"opcao serial RDP identificada");Check(!parsed.Contains("SEGREDO")&&!parsed.Contains("PRIVADO"),"credenciais RDP nunca exibidas");
  Check(ConnectionDiagnostics.DescribeRdp("redirectcomports:i:1\nredirectcomports:i:0").Contains("DUPLICADO"),"opcoes RDP duplicadas nao geram conclusao falsa");Check(ConnectionDiagnostics.DescribeRdp("").Contains("não definido"),"ausencia de opcao nao e presumida habilitada");Check(Fails(delegate{ConnectionDiagnostics.DescribeRdp(new string('x',262145));}),"arquivo RDP excessivo rejeitado");
  Console.WriteLine("PASS: "+checks+" verificacoes de perfil, historico e RDP; nenhuma conexao ou COM alterada.");
 }finally{if(Directory.Exists(root))Directory.Delete(root,true);}}
}
