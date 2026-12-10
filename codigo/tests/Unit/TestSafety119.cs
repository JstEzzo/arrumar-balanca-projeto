using System;
using System.ComponentModel;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.IO.Pipes;
using System.Threading;
using System.Text;
using RepairApp;
class TestSafety119 {
    static int checks;
    static void Check(bool ok,string label){if(!ok)throw new Exception("FALHOU: "+label);checks++;Console.WriteLine("OK: "+label);}
    static void Main(){
        Check(Compatibility.BlockCycleForOpenError(5),"porta com acesso negado nao e reiniciada");
        var single=new ReceptionQuality();single.Record(1);Check(!single.Continuous(30),"um quadro isolado nao comprova fluxo continuo");
        var good=new ReceptionQuality();for(int i=1;i<=30;i++)good.Record(i);Check(good.Continuous(30),"fluxo regular ate o final e reconhecido");
        var stale=new ReceptionQuality();for(int i=1;i<=10;i++)stale.Record(i);Check(!stale.Continuous(30),"transmissao que parou no inicio nao recebe confirmacao continua");
        var gap=new ReceptionQuality();gap.Record(1);gap.Record(2);gap.Record(25);gap.Record(30);Check(!gap.Continuous(30),"pausa longa no meio e detectada");
        var late=new ReceptionQuality();for(int i=26;i<=30;i++)late.Record(i);Check(!late.Continuous(30),"inicio tardio e distinguido de continuidade durante o teste");
        var shortTest=new ReceptionQuality();shortTest.Record(1);shortTest.Record(2);shortTest.Record(3);Check(!shortTest.Continuous(3),"teste curto nao recebe selo de continuidade");
        int state=0,on=0;RecoveryFailureException problem=null;
        try{ReliableCycle.Execute(delegate{throw new Win32Exception(13,"original-13");},delegate{return state;},delegate{on++;},delegate(int s){},delegate{},delegate{},null);}catch(RecoveryFailureException ex){problem=ex;}
        Check(problem!=null&&problem.InitialFailure is Win32Exception&&on==0,"erro 13 com porta ativa e preservado sem habilitacao redundante");
        state=22;problem=null;
        try{ReliableCycle.Execute(delegate{throw new Win32Exception(13,"original-13");},delegate{return state;},delegate{throw new RebootPendingException("segunda-falha");},delegate(int s){},delegate{},delegate{},null);}catch(RecoveryFailureException ex){problem=ex;}
        Check(problem!=null&&problem.Message.Contains("original-13")&&problem.Message.Contains("segunda-falha")&&problem.RequiresRestart,"falhas de desligamento e religacao sao mantidas juntas");
        state=0;on=0;problem=null;
        try{ReliableCycle.Execute(delegate{state=22;throw new RebootPendingException("pendente");},delegate{return state;},delegate{on++;state=0;},delegate(int s){},delegate{},delegate{},null);}catch(RecoveryFailureException ex){problem=ex;}
        Check(problem!=null&&problem.RequiresRestart&&on==0&&state==22,"estado desabilitado pendente nao e mascarado como habilitado");
        state=0;on=0;bool cancelled=false;
        try{ReliableCycle.Execute(delegate{state=22;throw new OperationCanceledException();},delegate{return state;},delegate{on++;state=0;},delegate(int s){},delegate{},delegate{},null);}catch(OperationCanceledException){cancelled=true;}
        Check(cancelled&&on==1&&state==0,"cancelamento apos desligamento permite religar antes de propagar cancelamento");
        state=0;int offConfirmed=0,onConfirmed=0;
        ReliableCycle.Execute(delegate{state=22;},delegate{return state;},delegate{state=0;},delegate(int s){},delegate{offConfirmed++;},delegate{onConfirmed++;},null);
        Check(state==0&&offConfirmed==1&&onConfirmed==1,"ciclo saudavel continua confirmando duas transicoes reais");
        var history=new OperationHistory();history.Begin("operacao-A");history.Append("falha-inicial-preservada");for(int i=0;i<1000;i++)history.Append("linha-"+i);
        Check(history.Text.Contains("falha-inicial-preservada")&&history.Text.Contains("linha-999")&&history.Text.Contains("omitidas"),"historico limitado preserva inicio e final");
        Check(history.Text.Length<20000,"historico de uma operacao tem memoria limitada");
        for(int i=0;i<5;i++){history.Begin("operacao-nova-"+i);history.Append("fim");}
        Check(!history.Text.Contains("operacao-A")&&history.Text.Contains("operacao-nova-4"),"apenas quatro operacoes recentes ficam em memoria");
        var bounded=new OperationHistory();bounded.Begin("limite");bounded.Append(new string('X',100000));Check(bounded.Text.Length<2200,"linha individual excessiva nao ocupa memoria sem limite");
        var asm=typeof(PortHealth).Assembly;
        var snapshotType=asm.GetType("RepairApp.SerialSessionSnapshot");
        var dcbType=asm.GetType("RepairApp.Native+Dcb");var waitsType=asm.GetType("RepairApp.Native+Timeouts");
        object savedDcb=Activator.CreateInstance(dcbType),savedWaits=Activator.CreateInstance(waitsType);
        dcbType.GetField("Baud").SetValue(savedDcb,4800u);waitsType.GetField("ReadConstant").SetValue(savedWaits,123u);
        object snapshot=snapshotType.GetMethod("FromRecorded").Invoke(null,new object[]{"ACPI\\PNP0501\\0",savedDcb,savedWaits});
        snapshotType.GetField("RestoreAttempted").SetValue(snapshot,true);
        object next=snapshotType.GetMethod("NewAttempt").Invoke(snapshot,null);
        object nextDcb=snapshotType.GetField("dcb",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(next);
        Check(!(bool)snapshotType.GetField("RestoreAttempted").GetValue(next)&&(uint)dcbType.GetField("Baud").GetValue(nextDcb)==4800u,"tentativa explicita de restauracao conserva a configuracao original em memoria");
        var service=asm.GetType("RepairApp.Com1HealthService");
        var acl=(PipeSecurity)service.GetMethod("StatusSecurity",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
        bool deniedNetwork=false,readInteractive=false,writeInteractive=false,world=false;
        foreach(PipeAccessRule rule in acl.GetAccessRules(true,true,typeof(SecurityIdentifier))){string sid=rule.IdentityReference.Value;
            if(sid=="S-1-5-2"&&rule.AccessControlType==AccessControlType.Deny)deniedNetwork=true;
            if(sid=="S-1-5-4"&&rule.AccessControlType==AccessControlType.Allow){readInteractive=(rule.PipeAccessRights&PipeAccessRights.ReadData)!=0;writeInteractive=(rule.PipeAccessRights&PipeAccessRights.WriteData)!=0;}
            if(sid=="S-1-1-0")world=true;
        }
        Check(deniedNetwork&&readInteractive&&!writeInteractive&&!world,"canal do servico permite apenas leitura interativa local e nega rede");
        Check((string)service.GetField("RegisteredName",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null)=="BK400Com1Monitor","servico tem identidade unica para instalacao e remocao explicitas");
        string privateName="BK400_Review_"+Guid.NewGuid().ToString("N");Exception serverFailure=null;
        // The SSH test account need not have an INTERACTIVE token. Keep the
        // production ACL assertion above; use a private, current-user-only
        // fixture to test fragmentation independently of the logon type.
        var fixtureAcl=new PipeSecurity();fixtureAcl.SetAccessRuleProtection(true,false);
        fixtureAcl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));
        var ready=new ManualResetEvent(false);
        var serverThread=new Thread(delegate(){try{using(var pipe=new NamedPipeServerStream(privateName,PipeDirection.Out,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,0,4096,fixtureAcl)){ready.Set();pipe.WaitForConnection();byte[] a=Encoding.UTF8.GetBytes("inicio ");pipe.Write(a,0,a.Length);Thread.Sleep(50);byte[] b=Encoding.UTF8.GetBytes("resposta completa");pipe.Write(b,0,b.Length);}}catch(Exception ex){serverFailure=ex;ready.Set();}}){IsBackground=true};
        serverThread.Start();Check(ready.WaitOne(2000)&&serverFailure==null,"publicador de teste local inicia sem instalar servico");
        var statusMethod=service.GetMethod("ReadStatus",BindingFlags.NonPublic|BindingFlags.Static,null,new[]{typeof(string),typeof(bool)},null);
        string response;try{response=(string)statusMethod.Invoke(null,new object[]{privateName,false});}catch(Exception){Console.WriteLine("DEBUG servidor: "+(serverFailure==null?"aguardando conexao":serverFailure.ToString()));Console.WriteLine("DEBUG thread: "+serverThread.ThreadState);throw;}
        Check(response=="inicio resposta completa"&&serverThread.Join(2000)&&serverFailure==null,"consulta ao servico reune resposta fragmentada e fecha conexao");ready.Dispose();
        var runner=asm.GetType("RepairApp.DeviceCall").GetMethod("Run",BindingFlags.Public|BindingFlags.Static);
        bool original=false;
        try{runner.Invoke(null,new object[]{new Action(delegate{throw new Win32Exception(13,"erro-original");}),new Action<int>(delegate(int s){})});}catch(TargetInvocationException ex){original=ex.InnerException is Win32Exception&&((Win32Exception)ex.InnerException).NativeErrorCode==13;}
        Check(original,"supervisao de chamada nativa preserva tipo e codigo original");
        Console.WriteLine("TOTAL: "+checks+" verificacoes novas; nenhum servico instalado e nenhuma porta aberta.");
    }
}
