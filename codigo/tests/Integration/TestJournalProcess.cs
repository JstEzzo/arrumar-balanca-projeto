using System;using System.IO;using System.Diagnostics;using System.Reflection;using RepairApp;
class TestJournalProcess {
 static int n;static void Check(bool b,string s){if(!b)throw new Exception(s);n++;Console.WriteLine("OK: "+s);}
 static void Main(string[] args){
  if(args.Length==3&&args[0]=="--child"){
   var journal=new RecoveryJournal(args[1],false);var saved=SerialSessionSnapshot.FromRecorded("SIMULATED\\COM2",new Native.Dcb{Length=28,Baud=4800,ByteSize=8},new Native.Timeouts{ReadConstant=200});var record=journal.Begin("COM2","SIMULATED\\COM2",saved);journal.Transition(record,args[2]);Environment.Exit(73);return;
  }
  string root=Path.Combine(Path.GetTempPath(),"BK400_Process_Test_"+Guid.NewGuid().ToString("N"));try{
   foreach(string phase in new[]{"Prepared","DeviceChanging","DeviceEnabled","SessionChanging","OutcomeUnknown"}){
    string directory=Path.Combine(root,phase);using(var child=Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"--child \""+directory+"\" "+phase){UseShellExecute=false,CreateNoWindow=true})){if(!child.WaitForExit(5000)){child.Kill();throw new Exception("Processo de teste excedeu 5 segundos.");}Check(child.ExitCode==73,"processo proprio termina sem restauracao: "+phase);}
    var recovered=new RecoveryJournal(directory,false).Load();Check(recovered!=null&&recovered.Phase==phase&&recovered.Port=="COM2","outro processo recupera diario apos saida abrupta: "+phase);
   }
   Console.WriteLine("PASS: "+n+" verificacoes entre processos; nenhuma porta, servico ou computador reiniciado.");
  }finally{if(Directory.Exists(root))Directory.Delete(root,true);}
 }
}
