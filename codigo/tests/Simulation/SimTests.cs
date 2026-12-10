using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Text;using System.Threading;using RepairApp;
// Real engine, journal, cycle and receiver; only the Windows borders are simulated.
class SimTests {
 enum Kind {Ciclo,Leitura,JaDesligada,Travada}
 static readonly SortedDictionary<string,int> violations=new SortedDictionary<string,int>(StringComparer.Ordinal),conservative=new SortedDictionary<string,int>(StringComparer.Ordinal);
 static readonly Dictionary<string,string> examples=new Dictionary<string,string>();
 static bool stuckWorld;static int runs,recovered,divergent;static string context="";static List<string> log=new List<string>();
 static void Bad(string what){string key=context+" => "+what;int n;violations.TryGetValue(key,out n);violations[key]=n+1;if(!examples.ContainsKey(key)){string[] copy;lock(log)copy=log.ToArray();examples[key]=string.Join(Environment.NewLine,copy.Skip(Math.Max(0,copy.Length-14)).ToArray());}}
 static void Expect(bool ok,string what){if(!ok)Bad(what);}

 sealed class Result {internal RecoveryEngine Engine;internal PortOutcome Outcome;internal Exception Error;internal bool Crashed;}
 static Result Guard(RecoveryEngine engine,Func<PortOutcome> work){
  var r=new Result{Engine=engine};var done=new ManualResetEvent(false);var crash=Sim.Crashed;
  var t=new Thread(delegate(){try{r.Outcome=work();}catch(Exception ex){r.Error=ex;}done.Set();},262144);t.IsBackground=true;t.Start();
  int i=WaitHandle.WaitAny(new WaitHandle[]{done,crash},30000);if(i==WaitHandle.WaitTimeout){Bad("TRAVOU: sem retorno em 30 s");r.Crashed=true;}else r.Crashed=i==1;return r;
 }
 static void Log(string s){lock(log)log.Add(s);}
 static Result Execute(RecoveryEngine engine,bool readOnly){
  Sim.Cancel=new CancellationTokenSource();var token=Sim.Cancel.Token;
  return Guard(engine,delegate{return engine.Execute("COM1",readOnly,token,delegate(int i,string m){Log("STEP "+i+" "+m);},Log,delegate(WeightFrame f){},delegate(int a,int b){});});
 }
 static Result Restore(RecoveryEngine engine){return Guard(engine,delegate{Make(engine,CancellationToken.None,null).RestorePending("COM1",delegate{engine.Restore(Log);});return null;});}
 static void CleanDisk(){string d=Path.Combine(Sim.Root,"Recovery");if(Directory.Exists(d))Directory.Delete(d,true);}
 static RecoveryEngine Reopen(){Sim.NewProcess();var e=new RecoveryEngine();try{e.LoadDurable();}catch(Exception ex){Bad("diario ilegivel ao reabrir: "+ex.Message);return null;}return e;}
 static bool Same(SimPort p,bool wasDisabled){return SerialReceiver.SameSettings(p.Dcb,wasDisabled?Sim.Default:Sim.Original)&&SerialReceiver.SameTimeouts(p.Times,wasDisabled?new Native.Timeouts():Sim.OriginalTimes);}
 static bool Healthy(bool wasDisabled){return Sim.P1.Active&&!Sim.P1.Restart&&(Sim.P1.Config&1)==0&&Same(Sim.P1,wasDisabled);}
 static void Other(){Expect(Sim.P2.Active&&Same(Sim.P2,false)&&Sim.P2.Target==@"\Device\Serial1","COM2 foi alterada");}

 // Whatever happened before, the next start must either find nothing to do or restore everything.
 static void Settle(bool wasDisabled,bool noFault){
  Sim.StaysStuck=false;
  var next=Reopen();if(next==null)return;Other();
  if(!next.HasPending){
   bool untouched=wasDisabled&&(Sim.P1.Problem==22&&!stuckWorld||stuckWorld&&RecoveryCycle.FailedStart(Sim.P1.Problem)&&(Sim.P1.Config&1)==0);
   Expect(untouched||Sim.P1.Active,"porta DESLIGADA sem pendencia no diario");
   Expect(untouched||!Sim.P1.Active||Same(Sim.P1,wasDisabled),"parametros alterados sem pendencia no diario");
   return;
  }
  if(noFault)Bad("pendencia falsa sem nenhuma falha");
  else if(Healthy(wasDisabled)){string k=context;int n;conservative.TryGetValue(k,out n);conservative[k]=n+1;}
  var r=Restore(next);if(r.Error!=null&&stuckWorld&&RecoveryCycle.FailedStart(Sim.P1.Problem)&&!next.HasPending){var closed=Reopen();Expect(closed!=null&&!closed.HasPending,"porta travada ficou presa em pendencia");return;}if(r.Error!=null){Bad("restauracao recusada depois que a falha passou: "+r.Error.Message);return;}
  Expect(Healthy(wasDisabled),"restauracao terminou sem devolver a porta");recovered++;
  var final=Reopen();if(final!=null)Expect(!final.HasPending,"pendencia continua depois da restauracao");Other();
 }
 static bool World(Kind kind){bool off=kind==Kind.JaDesligada||kind==Kind.Travada;lock(log)log=new List<string>();CleanDisk();Sim.NewWorld(off);stuckWorld=kind==Kind.Travada;if(stuckWorld)Sim.Stick(43);return off;}
 static void Case(Kind kind,params Injection[] faults){
  runs++;bool off=World(kind);
  var engine=new RecoveryEngine();engine.LoadDurable();lock(Sim.Trace)Sim.Trace.Clear();foreach(var f in faults)Sim.Faults.Add(f);
  var r=Execute(engine,kind==Kind.Leitura);
  if(!r.Crashed){
   if(r.Error!=null)Bad("Execute lancou excecao para a interface: "+r.Error.GetType().Name+" "+r.Error.Message);
   else {
    Sim.Faults.Clear();Expect(!Sim.HandleOpen,"identificador da porta ficou aberto");
    Expect(r.Outcome.Restored==!engine.HasPending,"resultado na tela nao corresponde a pendencia em memoria");
    if(r.Outcome.WeightConfirmed)Expect(Sim.P1.Active&&r.Outcome.Error.Length==0,"peso confirmado com erro");
    if(r.Outcome.CycleOk)Expect(r.Outcome.OffConfirmed&&r.Outcome.OnConfirmed,"ciclo confirmado sem as duas etapas");
    bool memory=engine.HasPending;
    // MainWindow.Work reloads the journal before every operation; after that both must agree.
    try{engine.LoadDurable();}catch(Exception ex){Bad("releitura do diario recusada: "+ex.Message);}
    if(memory!=engine.HasPending)divergent++;
    bool reloaded=engine.HasPending;var disk=Reopen();if(disk!=null)Expect(disk.HasPending==reloaded,"memoria diz pendente="+reloaded+", disco diz "+disk.HasPending);
   }
  }
  Settle(off,faults.All(f=>f.Mode==Fault.Cancel));
 }
 static List<KeyValuePair<string,bool>> Baseline(Kind kind){
  context=kind+"/sem falha";Case(kind);
  bool off=World(kind);var e=new RecoveryEngine();e.LoadDurable();lock(Sim.Trace)Sim.Trace.Clear();var r=Execute(e,kind==Kind.Leitura);
  Expect(r.Outcome!=null&&r.Outcome.WeightConfirmed&&!e.HasPending&&Healthy(off),"linha de base nao conclui com peso: "+(r.Outcome==null?""+r.Error:r.Outcome.Error));
  lock(Sim.Trace)return Sim.Trace.ToList();
 }
 static void Exhaustive(Kind kind){
  var trace=Baseline(kind);int before=runs;
  for(int i=1;i<=trace.Count;i++)foreach(var mode in new[]{Fault.Cancel,Fault.FailOnce,Fault.FailSame,Fault.FailAll,Fault.Crash}){
   if(!trace[i-1].Value&&mode!=Fault.Cancel&&mode!=Fault.Crash)continue;
   context=kind+"/"+mode+"/"+trace[i-1].Key;Case(kind,new Injection{Mode=mode,At=i});
  }
  Console.WriteLine(kind+": "+trace.Count+" pontos, "+(runs-before)+" execucoes com uma interrupcao.");
 }
 static void Pairs(Kind kind,int count,int seed){
  var trace=Baseline(kind);var random=new Random(seed);var modes=new[]{Fault.Cancel,Fault.FailOnce,Fault.FailSame,Fault.FailAll,Fault.Crash};
  for(int i=0;i<count;i++){int a=random.Next(1,trace.Count+1),b=a+random.Next(1,40);var m1=modes[random.Next(3)];var m2=modes[random.Next(5)];context=kind+"/par "+m1+"("+trace[a-1].Key+")+"+m2;Case(kind,new Injection{Mode=m1,At=a},new Injection{Mode=m2,At=b});}
  Console.WriteLine(kind+": "+count+" combinacoes de duas interrupcoes (semente "+seed+").");
 }
 // Process dies with COM1 disabled; every later restoration attempt is interrupted once, then retried.
 static void RestoreFaults(){
  Func<RecoveryEngine> dead=delegate{
   CleanDisk();Sim.NewWorld(false);var e=new RecoveryEngine();e.LoadDurable();lock(Sim.Trace)Sim.Trace.Clear();
   var f=new Injection{Mode=Fault.Crash,At=-1};Sim.Faults.Add(f);Sim.Hook=delegate(string name){if(name=="Desligar.depois"&&!f.Fired){f.Fired=true;f.At=0;Sim.Crashed.Set();Thread.Sleep(Timeout.Infinite);}};
   Execute(e,false);Sim.Hook=null;return Reopen();
  };
  context="Restaurar/sem falha";var first=dead();Expect(first!=null&&first.HasPending&&Sim.P1.Problem==22,"queda com porta desligada nao deixou diario");lock(Sim.Trace)Sim.Trace.Clear();Restore(first);List<KeyValuePair<string,bool>> trace;lock(Sim.Trace)trace=Sim.Trace.ToList();Expect(Healthy(false),"restauracao normal apos queda");
  int count=0;
  for(int i=1;i<=trace.Count;i++)foreach(var mode in new[]{Fault.FailOnce,Fault.FailSame,Fault.FailAll,Fault.Crash}){
   if(!trace[i-1].Value&&mode!=Fault.Crash)continue;context="Restaurar/"+mode+"/"+trace[i-1].Key;runs++;count++;lock(log)log=new List<string>();
   var e=dead();if(e==null)continue;lock(Sim.Trace)Sim.Trace.Clear();Sim.Faults.Add(new Injection{Mode=mode,At=i});var r=Restore(e);
   if(!r.Crashed){Sim.Faults.Clear();Expect(!Sim.HandleOpen,"identificador da porta ficou aberto");if(r.Error!=null&&e.HasPending){var again=Restore(e);if(again.Error!=null)Bad("segundo clique em restaurar recusado: "+again.Error.Message);}}
   Settle(false,false);
  }
  Console.WriteLine("Restaurar apos queda: "+trace.Count+" pontos, "+count+" execucoes.");
 }
 static void Hangs(){
  foreach(string call in new[]{"Desligar","Ligar"})foreach(bool die in new[]{false,true}){
   context="Windows nao responde ao "+call+(die?" e o programa cai":"");runs++;lock(log)log=new List<string>();CleanDisk();Sim.NewWorld(false);var e=new RecoveryEngine();e.LoadDurable();Sim.Hang=call;Sim.DeadlineMs=150;
   var r=Execute(e,false);Expect(r.Outcome!=null&&OperationDeadline.Active,"prazo nao devolveu resultado indeterminado");Expect(e.HasPending&&r.Outcome!=null&&!r.Outcome.Restored,"resultado indeterminado sem pendencia");
   var second=Execute(e,false);Expect(second.Error is InvalidOperationException,"nova operacao aceita com chamada ativa");
   var early=Restore(e);Expect(early.Error is InvalidOperationException,"restauracao aceita com chamada ativa");
   var release=Sim.HangRelease;Sim.DeadlineMs=5000;Sim.Hang=null;
   if(die){Sim.NewProcess();if(call=="Desligar"){Sim.P1.Problem=22;Sim.P1.Started=false;Sim.P1.Config|=1;}Settle(false,false);continue;}
   release.Set();for(int i=0;i<200&&OperationDeadline.Active;i++)Thread.Sleep(10);Expect(!OperationDeadline.Active,"chamada liberada nao terminou");
   var back=Restore(e);Expect(back.Error==null&&Healthy(false)&&!e.HasPending,"restauracao depois da resposta tardia: "+(back.Error==null?"":back.Error.Message));Settle(false,false);
  }
  Console.WriteLine("Windows sem resposta: 4 cenarios.");
 }
 static void Reboots(){
  foreach(string call in new[]{"Desligar","Ligar"})foreach(bool early in new[]{false,true}){
   context="Windows exige reinicio ao "+call+(early?"; usuario restaura ANTES de reiniciar":"; usuario reinicia e restaura");runs++;lock(log)log=new List<string>();CleanDisk();Sim.NewWorld(false);var e=new RecoveryEngine();e.LoadDurable();Sim.RebootOn=call;
   var r=Execute(e,false);Expect(r.Outcome!=null&&r.Outcome.NeedsRestart,"reinicio nao informado");Expect(e.HasPending,"reinicio sem pendencia");Sim.RebootOn=null;
   if(early){var x=Restore(e);Log("restaurar antes do reinicio: "+(x.Error==null?"aceito":x.Error.Message)+"; pendente="+e.HasPending);Expect(x.Error is RebootPendingException&&e.HasPending,"restauracao aceita antes do reinicio");}
   Sim.Reboot();var next=Reopen();if(next==null)continue;
   if(!next.HasPending){Expect(Sim.P1.Active,"depois do reinicio a porta ficou DESLIGADA sem pendencia no diario");continue;}
   var b=Restore(next);Expect(b.Error==null&&Healthy(false),"restauracao depois do reinicio: "+(b.Error==null?"porta nao devolvida":b.Error.Message));
  }
  context="leitura com reinicio ja pendente por outro motivo";runs++;CleanDisk();Sim.NewWorld(false);Sim.P1.Restart=true;var read=new RecoveryEngine();read.LoadDurable();var ok=Execute(read,true);
  Expect(ok.Outcome!=null&&!read.HasPending&&Same(Sim.P1,false),"leitura deixou pendencia por causa de reinicio alheio");
  context="queda na leitura com reinicio ja pendente";runs++;CleanDisk();Sim.NewWorld(false);Sim.P1.Restart=true;read=new RecoveryEngine();read.LoadDurable();var fired=false;
  Sim.Hook=delegate(string n){if(n=="ReadFile"&&!fired){fired=true;Sim.Crashed.Set();Thread.Sleep(Timeout.Infinite);}};Execute(read,true);Sim.Hook=null;
  var after=Reopen();Expect(after.HasPending,"queda na leitura sem diario");var fix=Restore(after);Expect(fix.Error==null&&Same(Sim.P1,false)&&!after.HasPending,"recepcao interrompida ficou presa ao reinicio: "+(fix.Error==null?"":fix.Error.Message));
  Console.WriteLine("Reinicio exigido: 6 cenarios.");
 }
 static void Identity(){
  context="COM2 muda durante o ciclo interrompido";runs++;lock(log)log=new List<string>();CleanDisk();Sim.NewWorld(false);var e=new RecoveryEngine();e.LoadDurable();
  Sim.Hook=delegate(string n){if(n=="Desligar.depois"){Sim.P2.Problem=10;Sim.P2.Started=false;Sim.Cancel.Cancel();}};var r=Execute(e,false);Sim.Hook=null;
  Expect(e.HasPending,"mudanca em outra porta foi ignorada");Expect(Sim.P1.Active,"COM1 nao foi religada");Sim.P2.Problem=0;Sim.P2.Started=true;Settle(false,false);
  context="COM1 vira outro dispositivo com pendencia";runs++;CleanDisk();Sim.NewWorld(false);e=new RecoveryEngine();e.LoadDurable();Sim.RebootOn="Desligar";Execute(e,false);Sim.RebootOn=null;Sim.P1.Id=@"USB\VID_TESTE\9";Sim.P1.Dcb=Sim.Default;
  var next=Reopen();var x=Restore(next);Expect(x.Error!=null&&next.HasPending&&SerialReceiver.SameSettings(Sim.P1.Dcb,Sim.Default),"parametros aplicados em outro dispositivo");
  Console.WriteLine("Identidade: 2 cenarios.");
 }
 // Same wiring as MainWindow.RunAutomatic, with the person accepting the false mouse question.
 static AutoResult automatic;static bool elsewhere; // COM1 plays the part of "another port"; since rc10 it delivers weight and must not be cycled
 static AutoRecovery Make(RecoveryEngine engine,CancellationToken token,Func<string,bool,PortOutcome> execute){return new AutoRecovery{Log=Log,Pending=delegate{return engine.HasPending;},Restore=delegate{try{engine.Restore(Log);}catch(Exception ex){if(ex is OutcomeUnknownException)throw;Log("restaurar: "+ex.Message);}},Wait=delegate(int s){Sim.WaitToken(token,s*1000);},RemoteOpen=delegate{return Sim.RemoteClient;},DriverLocked=delegate(string p){return Sim.Locked;},AskLocked=delegate(string p){return false;},AllowLocked=delegate(string p){engine.LockedPort=p;},Execute=execute,
   FindMouse=delegate(string p){SelectedPort.Set(p);return SerialMouse.Find(Sim.Id1);},DisableMouse=delegate(string p,string id){SerialMouse.Disable(Sim.Id1,id,Log);return true;}};}
 static Result Auto(RecoveryEngine engine){
  Sim.Cancel=new CancellationTokenSource();var token=Sim.Cancel.Token;automatic=null;
  return Guard(engine,delegate{PortOutcome lastOutcome=null;var auto=Make(engine,token,delegate(string p,bool read){return lastOutcome=engine.Execute(p,read,token,delegate(int i,string m){},Log,delegate(WeightFrame f){},delegate(int a,int b){});});
   if(elsewhere)auto.Usual="COM9";automatic=auto.Run("COM1");return lastOutcome;});
 }
 static void Automatic(){
  var worlds=new Dictionary<string,Action>{{"porta travada 43",delegate{Sim.Stick(43);}},{"porta travada 10",delegate{Sim.Stick(10);}},{"falso mouse prende a porta",delegate{Sim.AddMouse();}},{"travada e falso mouse nasce ao religar",delegate{Sim.Stick(43);Sim.MouseBorn=true;}},{"sem dados e falso mouse nasce ao religar",delegate{Sim.SilentUntilCycle=true;Sim.MouseBorn=true;}},{"codigo 0 mas travada com acesso negado",delegate{Sim.Lock();}},{"codigo 0, travada e falso mouse nasce ao religar",delegate{Sim.Lock();Sim.MouseBorn=true;}},{"peso chega em outra porta",delegate{}},{"travada que nao volta",delegate{Sim.Stick(43);Sim.StaysStuck=true;}}};
  foreach(var world in worlds){
   elsewhere=world.Key.Contains("outra porta");bool stuck=world.Key.Contains("travada");Action build=delegate{lock(log)log=new List<string>();CleanDisk();Sim.NewWorld(stuck);world.Value();stuckWorld=stuck;};
   context="Automatico/"+world.Key+"/sem falha";build();var e=new RecoveryEngine();e.LoadDurable();lock(Sim.Trace)Sim.Trace.Clear();Auto(e);bool hopeless=world.Key.Contains("nao volta");
   Expect(automatic!=null&&!e.HasPending&&(hopeless?automatic.Verdict==AutoVerdict.PortFailed:automatic.Verdict==AutoVerdict.Working&&(elsewhere?!automatic.Repaired:automatic.Repaired)&&Healthy(stuck)),"automatico nao arrumou: "+(automatic==null?"sem resultado":automatic.Verdict+" "+automatic.Text));
   List<KeyValuePair<string,bool>> trace;lock(Sim.Trace)trace=Sim.Trace.ToList();runs++;int before=runs;
   for(int i=1;i<=trace.Count;i++)foreach(var mode in new[]{Fault.Cancel,Fault.FailOnce,Fault.FailSame,Fault.FailAll,Fault.Crash}){
    if(!trace[i-1].Value&&mode!=Fault.Cancel&&mode!=Fault.Crash)continue;runs++;context="Automatico/"+world.Key+"/"+mode+"/"+trace[i-1].Key;build();e=new RecoveryEngine();e.LoadDurable();lock(Sim.Trace)Sim.Trace.Clear();Sim.Faults.Add(new Injection{Mode=mode,At=i});
    var r=Auto(e);if(!r.Crashed){Sim.Faults.Clear();Expect(!Sim.HandleOpen,"identificador da porta ficou aberto");if(r.Error!=null)Bad("automatico lancou excecao: "+r.Error.GetType().Name+" "+r.Error.Message);else if(automatic.Verdict==AutoVerdict.Working)Expect(Sim.P1.Active&&!e.HasPending,"FUNCIONANDO informado com porta parada ou pendencia");}
    Settle(stuck,false);
   }
   Console.WriteLine("Automatico, "+world.Key+": "+trace.Count+" pontos, "+(runs-before)+" execucoes com uma interrupcao.");
  }
  stuckWorld=elsewhere=false;
  foreach(bool remote in new[]{false,true}){
   context="Automatico/porta realmente em uso"+(remote?" pela conexao remota":"");runs++;lock(log)log=new List<string>();CleanDisk();Sim.NewWorld(false);Sim.External=true;Sim.RemoteClient=remote;var e=new RecoveryEngine();e.LoadDurable();lock(Sim.Trace)Sim.Trace.Clear();Auto(e);
   bool touched;lock(Sim.Trace)touched=Sim.Trace.Any(t=>t.Key.StartsWith("Desligar")||t.Key.StartsWith("Ligar"));Expect(automatic!=null&&automatic.Verdict==AutoVerdict.PortBusy&&!touched&&!e.HasPending&&Healthy(false),"porta em uso foi mexida");
  }
  context="Permissao de porta travada vale uma vez e nunca com conexao remota";runs++;CleanDisk();Sim.NewWorld(false);Sim.Lock();Sim.RemoteClient=true;var once=new RecoveryEngine();once.LoadDurable();once.LockedPort="COM1";Execute(once,false);Expect(Sim.Locked&&Sim.P1.Active&&once.LockedPort==null,"religou com conexao remota aberta");
  Sim.RemoteClient=false;Execute(once,false);Expect(Sim.Locked&&Sim.P1.Active&&!once.HasPending,"permissao usada duas vezes");
  Console.WriteLine("Porta em uso e permissao unica: 4 cenarios.");
 }
 static string Frames(byte[] data,Func<int> size){var p=new WeightParser();var b=new StringBuilder();int at=0;while(at<data.Length){int n=Math.Min(size(),data.Length-at);var part=new byte[n];Array.Copy(data,at,part,0,n);p.Feed(part,n,delegate(WeightFrame f){b.Append(f.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(f.Unit).Append(';');});at+=n;}return b+"|"+p.Frames+"|"+p.Unrecognized+"|"+p.Oversize+"|"+p.Bytes;}
 static void Parser(int count,int seed){
  var random=new Random(seed);string alphabet="S  ?+-0123456789.,gkmG\r\n\t\0ÿ";
  for(int i=0;i<count;i++){
   context="Interpretador de peso";var list=new List<byte>();int expected=0;bool clean=i%2==0;int lines=random.Next(1,30);
   for(int l=0;l<lines;l++){if(clean||random.Next(3)>0){list.AddRange(Encoding.ASCII.GetBytes("S "+(random.Next(0,99999)/1000m).ToString("0.000",System.Globalization.CultureInfo.InvariantCulture).PadLeft(10)+"g\n\r"));expected++;}else{int n=random.Next(1,random.Next(10)==0?1500:40);for(int c=0;c<n;c++)list.Add((byte)alphabet[random.Next(alphabet.Length)]);list.Add(10);}}
   var data=list.ToArray();try{string whole=Frames(data,delegate{return data.Length;}),single=Frames(data,delegate{return 1;}),mixed=Frames(data,delegate{return random.Next(1,64);});Expect(whole==single&&whole==mixed,"resultado muda conforme a divisao dos blocos");if(clean)Expect(whole.Contains("|"+expected+"|0|0|"),"quadro valido perdido");}catch(Exception ex){Bad("excecao com dados aleatorios: "+ex.GetType().Name);}
  }
  Console.WriteLine("Interpretador de peso: "+count+" fluxos aleatorios, cada um dividido de tres formas (semente "+seed+").");
 }
 static int Main(string[] args){
  Sim.Root=Path.Combine(Path.GetTempPath(),"BK400_Sim_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(Sim.Root);int pairs=args.Length>0?int.Parse(args[0]):2000;var clock=System.Diagnostics.Stopwatch.StartNew();
  try{
   SerialProfile.Current=new SerialProfile();
   foreach(Kind k in Enum.GetValues(typeof(Kind)))Exhaustive(k);
   stuckWorld=false;Automatic();RestoreFaults();Hangs();Reboots();Identity();
   Pairs(Kind.Ciclo,pairs,20261204);Pairs(Kind.Leitura,pairs/4,41202);Pairs(Kind.JaDesligada,pairs/4,12042);Pairs(Kind.Travada,pairs/4,43043);
   Parser(20000,400);
  }finally{try{Directory.Delete(Sim.Root,true);}catch(IOException){}}
  Console.WriteLine();Console.WriteLine("PENDENCIA CONSERVADORA (houve falha, porta ja saudavel; um clique em restaurar resolve): "+conservative.Values.Sum()+" execucoes");
  foreach(var c in conservative.GroupBy(x=>x.Key.Contains("/par ")?x.Key.Substring(0,x.Key.IndexOf("/par "))+"/pares":string.Join("/",x.Key.Split('/').Take(2).ToArray())))Console.WriteLine("  "+c.Key+": "+c.Sum(x=>x.Value));
  Console.WriteLine("Diario gravado, mas confirmacao da gravacao falhou; corrigido pela releitura que a tela faz: "+divergent+" execucoes");
  Console.WriteLine("VIOLACOES: "+violations.Values.Sum()+" em "+violations.Count+" situacoes");
  foreach(var v in violations){Console.WriteLine("  ["+v.Value+"x] "+v.Key);}
  foreach(var group in violations.Keys.GroupBy(k=>k.Substring(k.IndexOf("=> ")+3))){Console.WriteLine();Console.WriteLine("--- exemplo: "+group.First());Console.WriteLine(examples[group.First()]);}
  Console.WriteLine();Console.WriteLine("TOTAL: "+runs+" execucoes simuladas do motor; "+recovered+" recuperacoes concluidas; "+(int)clock.Elapsed.TotalSeconds+" s; nenhuma COM, registro ou servico acessado.");
  return violations.Count==0?0:1;
 }
}
