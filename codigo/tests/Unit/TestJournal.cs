using System;using System.IO;using RepairApp;
class TestJournal {
 static int checks;static void Check(bool value,string name){if(!value)throw new Exception(name);checks++;Console.WriteLine("OK: "+name);}
 static bool Fails(Action a){try{a();return false;}catch{return true;}}
 static void Main(){
  string root=Path.Combine(Path.GetTempPath(),"BK400_Journal_Test_"+Guid.NewGuid().ToString("N"));
  try{
   var j=new RecoveryJournal(root,false);Check(j.Load()==null,"ausencia nao cria pendencia");
   var d=new Native.Dcb{Length=28,Baud=1200,ByteSize=7,Flags=0x1011,XonChar=17,XoffChar=19,XonLim=128,XoffLim=256};
   var t=new Native.Timeouts{Interval=uint.MaxValue,ReadConstant=200,WriteConstant=1000};var snapshot=SerialSessionSnapshot.FromRecorded(@"ACPI\PNP0501\0",d,t);
   var record=j.Begin("COM1",@"ACPI\PNP0501\0",snapshot);Check(File.Exists(Path.Combine(root,"pending.json")),"snapshot persistido antes da alteracao");
   var restart=new RecoveryJournal(root,false);var recovered=restart.Load();Check(recovered.Operation==record.Operation&&recovered.Phase=="Prepared","nova instancia recupera operacao interrompida");
   Check(SerialReceiver.SameSettings(RecoveryJournal.Unpack<Native.Dcb>(recovered.Dcb),d),"DCB completo preservado");Check(SerialReceiver.SameTimeouts(RecoveryJournal.Unpack<Native.Timeouts>(recovered.Timeouts),t),"timeouts completos preservados");
   Check(restart.Snapshot(recovered)!=null,"snapshot reconstruido sem acesso a COM");Check(Fails(delegate{restart.Begin("COM2","OUTRA",snapshot);}),"pendencia bloqueia segunda porta");
   restart.Transition(recovered,"DeviceChanging");Check(j.Load().Phase=="DeviceChanging","crash durante desligamento mantem etapa");
   restart.Transition(recovered,"OutcomeUnknown");Check(j.Load()!=null,"resultado desconhecido nunca vira sucesso");restart.Transition(recovered,"Completed");Check(j.Load()==null,"conclusao confirmada libera operacao seguinte");
   var next=j.Begin("COM26","USB\\TEST",null);Check(j.Load().Dcb==null,"habilitacao registra identidade sem inventar DCB");Check(Fails(delegate{j.Transition(next,"SucessoInventado");}),"fase invalida rejeitada");
   var bytes=File.ReadAllBytes(Path.Combine(root,"pending.json"));File.WriteAllText(Path.Combine(root,"pending.json"),"{broken");Check(Fails(delegate{j.Load();}),"arquivo truncado bloqueia novas alteracoes");
   var env=RecoveryJournal.Deserialize<JournalEnvelope>(bytes);env.Sha256=new string('0',64);File.WriteAllBytes(Path.Combine(root,"pending.json"),RecoveryJournal.Serialize(env));Check(Fails(delegate{j.Load();}),"corrupcao detectada pelo hash");
   File.WriteAllText(Path.Combine(root,"pending.json"),new string('x',32769));Check(Fails(delegate{j.Load();}),"limite de tamanho impede leitura ilimitada");Check(Fails(delegate{RecoveryJournal.Unpack<Native.Dcb>(Convert.ToBase64String(new byte[2]));}),"estrutura com tamanho invalido rejeitada");
   Check(Directory.GetFiles(root,"*.tmp").Length==0,"gravacao atomica sem temporarios apos sucesso");Console.WriteLine("PASS: "+checks+" verificacoes do diario; arquivos temporarios apenas, nenhuma COM acessada.");
  }finally{if(Directory.Exists(root))Directory.Delete(root,true);}
 }
}
