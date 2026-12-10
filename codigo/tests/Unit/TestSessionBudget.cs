using System;using RepairApp;
class TestSessionBudget {
 static int n;static void Check(bool value,string name){if(!value)throw new Exception(name);n++;Console.WriteLine("OK: "+name);}static bool Fails(Action a){try{a();return false;}catch{return true;}}
 static void Main(){var saved=SerialProfile.Current;try{
  SerialProfile.Current=new SerialProfile{Seconds=45,DataBits=7,MaxBytes=1024};var session=SerialReceiver.SessionProfile();
  Check(session.Seconds==45&&session.DataBits==7&&session.MaxBytes==1024,"sessao usa prazo e limites do mesmo perfil serial validado");
  SerialProfile.Current.Seconds=20;SerialProfile.Current.MaxBytes=2048;Check(session.Seconds==45&&session.MaxBytes==1024,"alteracao posterior do perfil global nao muda sessao em andamento");
  SerialProfile.Current.Seconds=0;Check(Fails(delegate{SerialReceiver.SessionProfile();}),"perfil invalido e rejeitado antes da abertura serial");
  Check(SerialReceiver.RemainingReadLength(256,0,1024)==256,"bloco normal respeita tamanho do buffer");
  Check(SerialReceiver.RemainingReadLength(256,1023,1024)==1,"ultimo bloco nao ultrapassa limite de bytes do perfil");
  Check(SerialReceiver.RemainingReadLength(256,1024,1024)==0,"limite atingido nao autoriza outro bloco");
  Check(Fails(delegate{SerialReceiver.RemainingReadLength(256,1025,1024);}),"contagem acima do limite e inconsistencia explicita");
  Check(Fails(delegate{SerialReceiver.RemainingReadLength(0,0,1024);}),"buffer vazio nao autoriza chamada nativa");
  bool nullRejected=false;try{SerialProfile.Decode(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("null")));}catch(System.IO.InvalidDataException){nullRejected=true;}Check(nullRejected,"perfil nulo recebido por argumento gera erro de dados em vez de referencia nula");
  string file=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"BK400_NullProfile_"+Guid.NewGuid().ToString("N")+".json");try{System.IO.File.WriteAllText(file,"null");nullRejected=false;try{SerialProfile.Load(file);}catch(System.IO.InvalidDataException){nullRejected=true;}Check(nullRejected,"perfil nulo salvo tambem recebe diagnostico explicito");}finally{if(System.IO.File.Exists(file))System.IO.File.Delete(file);}
  Console.WriteLine("PASS: "+n+" cenarios de perfil e orcamento da sessao; nenhuma COM aberta.");
 }finally{SerialProfile.Current=saved;}}
}
