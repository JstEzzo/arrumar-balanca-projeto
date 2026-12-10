using System;using RepairApp;
class TestHistoryStatistics {
 static int n;static void Check(bool b,string s){if(!b)throw new Exception(s);n++;Console.WriteLine("OK: "+s);}
 static HistoryEvent E(string id){var e=PersistentHistory.Create(id,"COM1","DEVICE","Final","");e.Restored=true;return e;}
 static void Main(){
  var denied=E("denied");denied.HasError=true;var noData=E("silence");noData.ReadAttempted=true;var read=E("read");read.ReadAttempted=read.WeightConfirmed=true;
  var cycle=E("cycle");cycle.CycleRequested=cycle.CycleConfirmed=cycle.ReadAttempted=true;cycle.HasError=true;
  var stopped=E("cancel");stopped.Cancelled=true;stopped.ReadAttempted=true;var old=E("old");old.Schema=1;
  var reboot=E("reboot");reboot.WeightConfirmed=reboot.RestartPending=true;
  var before=PersistentHistory.Create("interrupted","COM2","DEVICE","Before","");var monitor=PersistentHistory.Create("monitor","ALL","DEVICE","Monitor","");
  var s=HistoryStatistics.From(new[]{denied,noData,read,cycle,stopped,old,reboot,before,monitor});
  Check(s.Finished==7,"eventos de monitor e inicio nao contam como operacoes concluidas");Check(s.CyclesConfirmed==1&&s.CyclesRequested==1,"ciclo PnP contado separadamente da recepcao");Check(s.ReadsConfirmed==2,"leitura local nao exige declarar FC recuperado");Check(s.Alerts==4,"acesso negado, silencio, falha posterior ao ciclo e reboot geram alerta");Check(s.Cancelled==1,"parada nao e contada como falha por falta de peso");Check(s.LegacyUnknown==1,"registro antigo sem novos campos nao e inventado como sucesso");Check(s.WithoutFinal==1,"inicio sem final e indicado sem afirmar causa fisica");
  Console.WriteLine("PASS: "+n+" verificacoes de estatisticas; dados sinteticos, sem COM ou servico.");
 }
}
