using System;using System.Collections.Generic;using System.IO;using RepairApp;
class TestRecoveryContext {
 static int n;static void Check(bool b,string s){if(!b)throw new Exception(s);n++;Console.WriteLine("OK: "+s);}static bool Fails(Action a){try{a();return false;}catch{return true;}}
 static Device DeviceState(){return new Device{Id=@"ACPI\PNP0501\0",Parameters=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{"PortName","String:COM1"},{"Baud","DWord:1200"}},Map=new Dictionary<string,string>{{@"\Device\Serial5","COM1"},{@"\Device\Serial1","COM2"}},OtherStates=new Dictionary<string,string>{{"OTHER","0;True;False;0"}}};}
 static void Main(){string root=Path.Combine(Path.GetTempPath(),"BK400_Context_"+Guid.NewGuid().ToString("N"));try{
  SelectedPort.Set("COM1");var journal=new RecoveryJournal(root,false);var original=DeviceState();var record=journal.Begin("COM1",original.Id,null,original);Check(record.Schema==2,"schema identifica diario com contexto de preservacao");
  original.Parameters["Baud"]="DWord:9600";Check(record.Parameters["Baud"]=="DWord:1200","snapshot persistido nao acompanha mutacoes do objeto original");
  record=new RecoveryJournal(root,false).Load();RecoveryJournal.VerifySavedContext(record,DeviceState());Check(true,"contexto completo recuperado do disco e conferido");
  var current=DeviceState();current.Parameters["Baud"]="DWord:9600";Check(Fails(delegate{RecoveryJournal.VerifySavedContext(record,current);}),"DCB restaurado nao autoriza sucesso se parametro persistido divergir");
  current=DeviceState();current.Parameters["NovoControleFluxo"]="DWord:1";Check(Fails(delegate{RecoveryJournal.VerifySavedContext(record,current);}),"parametro persistido acrescentado nao e ocultado pela comparacao parcial");
  current=DeviceState();current.OtherStates["NOVO_DISPOSITIVO"]="22;False;False;1";Check(Fails(delegate{RecoveryJournal.VerifySavedContext(record,current);}),"conjunto de outras portas alterado nao permite concluir preservacao global");
  current=DeviceState();current.Map[@"\Device\Serial1"]="COM3";Check(Fails(delegate{RecoveryJournal.VerifySavedContext(record,current);}),"alteracao de outra COM mantem a pendencia");
  current=DeviceState();current.OtherStates["OTHER"]="22;False;False;1";Check(Fails(delegate{RecoveryJournal.VerifySavedContext(record,current);}),"outro dispositivo desabilitado nao e ocultado pela restauracao local");
  current=DeviceState();current.Map.Remove(@"\Device\Serial5");current.Map.Add(@"\Device\Serial9","COM1");RecoveryJournal.VerifySavedContext(record,current);Check(true,"novo SerialN da mesma COM nao e confundido com renumeracao externa");
  current=DeviceState();current.Id="USB\\OUTRO";Check(Fails(delegate{RecoveryJournal.VerifySavedContext(record,current);}),"outra identidade nunca conclui o diario");
  current=DeviceState();current.OtherStatesComplete=false;Check(Fails(delegate{RecoveryJournal.VerifySavedContext(record,current);}),"contexto incompleto nao vira preservacao confirmada");
  Check(Fails(delegate{RecoveryJournal.VerifySavedContext(new RecoveryRecord(),DeviceState());}),"sem snapshot original nao ha conclusao automatica");
  var engine=new RecoveryEngine();engine.AdoptRecord(record,null);Check(engine.HasPending&&engine.PendingPort=="COM1","diario sem DCB ainda sinaliza habilitacao pendente");engine.AdoptRecord(null,SerialSessionSnapshot.FromRecorded("OLD",new Native.Dcb(),new Native.Timeouts()));Check(!engine.HasPending&&engine.PendingPort==null,"releitura sem pendencia elimina snapshot antigo da memoria");
  engine.AdoptRecord(record,null);Check(Fails(delegate{engine.RefreshRecord(null,null,false);})&&engine.HasPending,"arquivo desaparecido nao apaga a unica copia em memoria");
  Console.WriteLine("PASS: "+n+" verificacoes de contexto de recuperacao; sem registro do Windows ou COM alterados.");
 }finally{if(Directory.Exists(root))Directory.Delete(root,true);}}
}
