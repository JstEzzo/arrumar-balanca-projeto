using System;
using System.IO.Pipes;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;

namespace RepairApp {
    // Pre-login, low-privilege health monitoring only. No serial handle is opened.
    // The one-way pipe publishes status, and cannot accept recovery commands.
    internal sealed class Com1HealthService : ServiceBase {
        internal const string RegisteredName="BK400Com1Monitor";
        internal const string PipeName="BK400_COM1_Health_7CF987ED";
        readonly object sync=new object();readonly ManualResetEvent stop=new ManualResetEvent(false);
        Thread monitor,publisher;NamedPipeServerStream activePipe;string current="Serviço iniciado; aguardando primeira consulta.",publisherError="";
        public Com1HealthService(){ServiceName=RegisteredName;AutoLog=false;CanStop=true;CanShutdown=true;}
        protected override void OnStart(string[] args){stop.Reset();monitor=new Thread(Monitor){IsBackground=true};publisher=new Thread(Publish){IsBackground=true};monitor.Start();publisher.Start();}
        protected override void OnStop(){stop.Set();lock(sync){if(activePipe!=null)activePipe.Dispose();}if(monitor!=null)monitor.Join(2000);if(publisher!=null)publisher.Join(2000);}
        protected override void OnShutdown(){OnStop();}
        static string Health(){
            try{
                return DescribePorts(HardwareInventory.Ports(),HardwareInventory.Health);
            }catch(Exception ex){return "Consulta de estado incompleta: "+ex.Message;}
        }
        internal static string DescribePorts(System.Collections.Generic.IEnumerable<PortIdentity> inventory,Func<string,PortHealth> health){
            var ports=inventory.Where(x=>SelectedPort.Valid(x.Port)).OrderBy(x=>int.Parse(x.Port.Substring(3))).ToList();var text=new StringBuilder();text.AppendLine("Portas COM presentes: "+ports.Count);
            foreach(var port in ports.Take(128)){text.AppendLine(port.Port+" | "+(port.Id.Length>120?port.Id.Substring(0,120)+" [identidade abreviada]":port.Id));try{text.AppendLine(health(port.Id).Describe());}catch(Exception ex){text.AppendLine("Consulta incompleta: "+ex.GetType().Name);}}
            if(ports.Count>128)text.AppendLine("Inventário abreviado: limite de 128 portas no resumo.");return text.ToString();
        }
        void Monitor(){var changes=new MonitorChanges();do{string health=Health();if(changes.Observe(health,DateTime.UtcNow))try{var e=PersistentHistory.Create(Guid.NewGuid().ToString("D"),"ALL","PnP inventory","Monitor","Inventário/estado PnP atualizado; comunicação não verificada");using(var sha=System.Security.Cryptography.SHA256.Create())e.LocalResult="Snapshot SHA256="+BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(health))).Replace("-","");PersistentHistory.Production().Append(e);}catch(Exception ex){lock(sync){publisherError="Histórico do monitor: "+ex.GetType().Name+": "+ex.Message;}}string text="Monitor multiporta v"+AppVersion.Info+" — "+Environment.MachineName+Environment.NewLine+"Atualizado: "+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+Environment.NewLine+health+Environment.NewLine+changes.Summary+Environment.NewLine+"Somente estado PnP; não abre portas, não recebe peso, não limpa filas e não reinicia dispositivos. FC: não verificado.";lock(sync){current=text;}}while(!stop.WaitOne(60000));}
        internal static PipeSecurity StatusSecurity(){
            var acl=new PipeSecurity();acl.SetAccessRuleProtection(true,false);
            acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,AccessControlType.Deny));
            acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null),PipeAccessRights.FullControl,AccessControlType.Allow));
            acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalServiceSid,null),PipeAccessRights.FullControl,AccessControlType.Allow));
            acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.InteractiveSid,null),PipeAccessRights.Read|PipeAccessRights.Synchronize,AccessControlType.Allow));
            return acl;
        }
        void Publish(){
            while(!stop.WaitOne(0)){
                try{
                    using(var pipe=new NamedPipeServerStream(PipeName,PipeDirection.Out,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,0,4096,StatusSecurity())){
                        lock(sync){if(stop.WaitOne(0))return;activePipe=pipe;}
                        pipe.WaitForConnection();string text;lock(sync){text=current+(publisherError.Length==0?"":Environment.NewLine+"Última falha do publicador: "+publisherError);}
                        if(text.Length>16000)text=text.Substring(0,16000)+" [resposta incompleta por limite; execute diagnóstico local]";
                        byte[] bytes=Encoding.UTF8.GetBytes(text);var write=pipe.BeginWrite(bytes,0,bytes.Length,null,null);try{if(!write.AsyncWaitHandle.WaitOne(2000)){pipe.Dispose();throw new System.TimeoutException("Leitor do status não consumiu a resposta em 2 segundos.");}pipe.EndWrite(write);}finally{write.AsyncWaitHandle.Close();}
                    }
                }catch(Exception ex){lock(sync){publisherError=ex.GetType().Name+": "+ex.Message;}if(stop.WaitOne(1000))return;}
                finally{lock(sync){activePipe=null;}}
            }
        }
        internal static string ReadStatus(){return ReadStatus(PipeName,true);}
        internal static string DecodeStatus(byte[] bytes,int count){
            if(bytes==null||count<=0||count>bytes.Length||count>=65536)throw new InvalidDataException("Resposta do monitor vazia ou fora do limite.");
            string value=new UTF8Encoding(false,true).GetString(bytes,0,count);
            if(value.Any(c=>char.IsControl(c)&&c!='\r'&&c!='\n'&&c!='\t'))throw new InvalidDataException("Resposta do monitor contém controles inesperados.");
            return value;
        }
        internal static string ReadStatus(string pipeName){return ReadStatus(pipeName,true);}
        internal static string ReadStatus(string pipeName,bool verifyRegisteredService){
            if(!verifyRegisteredService&&string.Equals(pipeName,PipeName,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("A verificação de origem não pode ser desativada no canal de produção.");
            using(var client=new NamedPipeClientStream(".",pipeName,PipeDirection.In,PipeOptions.Asynchronous,TokenImpersonationLevel.Identification)){
                client.Connect(1000);if(verifyRegisteredService)MonitorPeer.Verify(client);var buffer=new byte[65536];int count=0;var clock=System.Diagnostics.Stopwatch.StartNew();
                while(count<buffer.Length){
                    var result=client.BeginRead(buffer,count,buffer.Length-count,null,null);
                    try{
                        int remaining=2000-(int)clock.ElapsedMilliseconds;
                        if(remaining<=0||!result.AsyncWaitHandle.WaitOne(remaining)){client.Dispose();throw new System.TimeoutException("Serviço não concluiu a resposta em 2 segundos.");}
                        int n=client.EndRead(result);if(n==0)return DecodeStatus(buffer,count);count+=n;
                    }finally{result.AsyncWaitHandle.Close();}
                }
                throw new IOException("Resposta do serviço excedeu o limite esperado.");
            }
        }
    }
}
