using System;using System.IO;using System.Security.Cryptography;using RepairApp;
class TestJournalFaults {
 static int count;static void Check(bool ok,string name){if(!ok)throw new Exception(name);count++;Console.WriteLine("OK: "+name);}
 static bool Fails(Action action){try{action();return false;}catch{return true;}}
 static byte[] Envelope(RecoveryRecord record){var bytes=RecoveryJournal.Serialize(record);string hash;using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");return RecoveryJournal.Serialize(new JournalEnvelope{Payload=Convert.ToBase64String(bytes),Sha256=hash});}
 static void Main(){
  string root=Path.Combine(Path.GetTempPath(),"BK400_Faults_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  string path=Path.Combine(root,"pending.json");
  try{
   SelectedPort.Set("COM1");var journal=new RecoveryJournal(root,false);var record=journal.Begin("COM1",@"ACPI\PNP0501\0",null);var original=File.ReadAllBytes(path);
   using(var locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.None)){
    Check(Fails(delegate{journal.Load();}),"arquivo bloqueado nao e tratado como pendencia ausente");
    Check(Fails(delegate{journal.Begin("COM2",@"USB\OUTRO",null);}),"arquivo bloqueado impede nova operacao");
   }
   Check(Convert.ToBase64String(original)==Convert.ToBase64String(File.ReadAllBytes(path)),"tentativa recusada preserva bytes originais");
   var cases=new Action<RecoveryRecord>[] {
    delegate(RecoveryRecord r){r.Schema=1;},delegate(RecoveryRecord r){r.Machine="OUTRA_MAQUINA";},
    delegate(RecoveryRecord r){r.Operation="nao-guid";},delegate(RecoveryRecord r){r.Port="COM1 & cmd";},
    delegate(RecoveryRecord r){r.Instance="";},delegate(RecoveryRecord r){r.Utc="invalido";},
    delegate(RecoveryRecord r){r.Phase="SucessoInventado";},delegate(RecoveryRecord r){r.Timeouts="AA==";},
    delegate(RecoveryRecord r){r.Dcb="nao-base64";},delegate(RecoveryRecord r){r.Dcb=RecoveryJournal.Pack(new Native.Dcb{Length=28,Baud=4800,ByteSize=4});r.Timeouts=RecoveryJournal.Pack(new Native.Timeouts());}
   };
   string[] names={"schema antigo","maquina diferente","GUID invalido","porta com argumento","identidade vazia","data invalida","fase inventada","snapshot incompleto","DCB nao-base64","DCB com bits invalidos"};
   for(int i=0;i<cases.Length;i++){File.WriteAllBytes(path,original);var changed=journal.Load();cases[i](changed);File.WriteAllBytes(path,Envelope(changed));Check(Fails(delegate{journal.Load();}),names[i]+" rejeitado mesmo com checksum valido");Check(Fails(delegate{journal.Begin("COM2","OTHER",null);}),names[i]+" bloqueia outra porta");}
   File.WriteAllBytes(path,original);File.SetAttributes(path,FileAttributes.ReadOnly);
   Check(Fails(delegate{journal.Transition(record,"DeviceChanging");}),"falha de substituicao de arquivo somente leitura impede transicao");
   File.SetAttributes(path,FileAttributes.Normal);
   Check(journal.Load().Phase=="Prepared","falha de gravacao preserva fase anterior persistida");
   Check(Directory.GetFiles(root,"*.tmp").Length==0,"falha de gravacao limpa apenas temporario proprio");
   string collision=Path.Combine(root,"colisao");Directory.CreateDirectory(collision);Directory.CreateDirectory(Path.Combine(collision,"pending.json"));
   Check(Fails(delegate{new RecoveryJournal(collision,false).Begin("COM1",@"ACPI\PNP0501\0",null);}),"diretorio no lugar do arquivo bloqueia gravacao antes da mudanca");
   Check(Directory.Exists(Path.Combine(collision,"pending.json")),"falha nao remove caminho preexistente");
   Console.WriteLine("PASS: "+count+" cenarios de falha do diario; apenas arquivos temporarios, nenhuma COM.");
  }finally{if(File.Exists(path))File.SetAttributes(path,FileAttributes.Normal);Directory.Delete(root,true);}
 }
}
