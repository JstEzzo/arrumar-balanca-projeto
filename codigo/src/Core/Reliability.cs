using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;

namespace RepairApp {
    public sealed class RecoveryFailureException : Exception {
        public readonly Exception InitialFailure, EnableFailure;
        public bool RequiresRestart {get{return InitialFailure is RebootPendingException || EnableFailure is RebootPendingException;}}
        public RecoveryFailureException(Exception initial,Exception enable) : base(
            "Ciclo não concluído. "+(initial==null?"":"Desligar: "+initial.Message+" ")+(enable==null?"":"Religar/confirmar: "+enable.Message),
            new AggregateException(new[]{initial,enable}.Where(x=>x!=null))) {InitialFailure=initial;EnableFailure=enable;}
    }
    public static class ReliableCycle {
        public static void Execute(Action disable,Func<int> state,Action enable,Action<int> wait,Action off,Action on,Action<string> log) {
            var reporting=DiagnosticLog.From(log);log=reporting.Write;
            Exception initial=null,cleanup=null;bool confirmedOff=false;
            try {disable();RecoveryCycle.WaitForState(state,22,wait,log);confirmedOff=true;reporting.Notify(off);wait(3);}
            catch(Exception ex){initial=ex;}
            if(initial is OutcomeUnknownException)throw initial;
            if(initial is RebootPendingException) {
                if(log!=null)log(SelectedPort.Text("Windows exige reinício: nenhuma repetição será feita. COM1 habilitada não está garantida; confira o estado final."));
            } else {
                try {
                    int current=state();
                    if(current==22){enable();RecoveryCycle.WaitForState(state,0,wait,log);reporting.Notify(on);}
                    else if(current==0&&initial==null&&confirmedOff){reporting.Notify(on);}
                    else if(initial==null)throw new Exception("Estado inesperado antes de religar: "+current+".");
                    else if(log!=null)log("Desligamento falhou e a porta não está desabilitada (estado "+current+"). Habilitação redundante não solicitada.");
                } catch(Exception ex){cleanup=ex;}
            }
            if(initial is OperationCanceledException && cleanup==null)throw initial;
            if(initial!=null||cleanup!=null)throw new RecoveryFailureException(initial,cleanup);
        }
    }
    public sealed class ReceptionQuality {
        public int Samples; public double First=-1,Last=-1,MaxGap;
        public void Record(double seconds){if(Samples==0)First=seconds;else MaxGap=Math.Max(MaxGap,seconds-Last);Last=seconds;Samples++;}
        public bool Continuous(double elapsed){return elapsed>=10&&Samples>=3&&First<=5&&Last>=0&&elapsed-Last<=3&&MaxGap<=5;}
    }
    public sealed class OperationHistory {
        sealed class Entry {public string Title;public List<string> First=new List<string>();public Queue<string> Last=new Queue<string>();public int Removed;}
        readonly Queue<Entry> entries=new Queue<Entry>();Entry current;
        public void Begin(string title){current=new Entry{Title=title};entries.Enqueue(current);while(entries.Count>4)entries.Dequeue();}
        public void Append(string line){if(current==null)Begin("Diagnóstico");line=line??"";if(line.Length>2048)line=line.Substring(0,2048)+" [linha abreviada]";if(current.First.Count<20)current.First.Add(line);else{current.Last.Enqueue(line);if(current.Last.Count>300){current.Last.Dequeue();current.Removed++;}}}
        public string Text {get{var b=new StringBuilder();foreach(var e in entries){b.AppendLine("=== "+e.Title+" ===");foreach(string line in e.First)b.AppendLine(line);if(e.Removed>0)b.AppendLine("["+e.Removed+" linhas intermediárias omitidas; início e final preservados]");foreach(string line in e.Last)b.AppendLine(line);}return b.ToString();}}
    }
    internal sealed class SerialSessionSnapshot {
        Native.Dcb dcb;Native.Timeouts timeouts;readonly string id;public bool RestoreAttempted;
        SerialSessionSnapshot(string instance){id=instance;}
        internal string PackedDcb {get{return RecoveryJournal.Pack(dcb);}}
        internal string PackedTimeouts {get{return RecoveryJournal.Pack(timeouts);}}
        public static SerialSessionSnapshot FromRecorded(string instance,Native.Dcb state,Native.Timeouts waits){return new SerialSessionSnapshot(instance){dcb=state,timeouts=waits};}
        public SerialSessionSnapshot NewAttempt(){return FromRecorded(id,dcb,timeouts);}
        public string Description {get{return dcb.Baud+" bps; "+dcb.ByteSize+" bits; paridade (código)="+dcb.Parity+"; stop (código)="+dcb.StopBits+"; controles=0x"+dcb.Flags.ToString("X8")+"; timeouts de leitura="+timeouts.Interval+"/"+timeouts.ReadMultiplier+"/"+timeouts.ReadConstant+".";}}
        public static SerialSessionSnapshot Capture(string id) {
            var saved=new SerialSessionSnapshot(id);
            using(var h=Native.Open(SelectedPort.Text(@"\\.\COM1"),0xC0000000,0,IntPtr.Zero,3,0,IntPtr.Zero)){
                int error=Marshal.GetLastWin32Error();if(h.IsInvalid)throw SerialReceiver.OpenFailure(error);
                saved.dcb=new Native.Dcb{Length=28};Native.Check(SerialIo.GetState(h,ref saved.dcb,null),"Guardar DCB anterior ao ciclo");Native.Check(SerialIo.GetTimes(h,out saved.timeouts,null),"Guardar timeouts anteriores ao ciclo");
            }return saved;
        }
        public void Restore(Action<string> log){
            log=DiagnosticLog.From(log).Write;
            if(RestoreAttempted)return;RestoreAttempted=true;
            if(!string.Equals(Device.Reg(Device.EnumPath(id)+@"\Device Parameters","PortName"),SelectedPort.Text("COM1"),StringComparison.OrdinalIgnoreCase))throw new Exception(SelectedPort.Text("Não foi possível garantir a identidade COM1 para restaurar a sessão pré-ciclo."));
            var health=HardwareInventory.Health(id);if(health.Problem!=0||!health.Started)throw new Exception(SelectedPort.Text("COM1 não está iniciada para restauração pré-ciclo."));
            string expected=Device.Mapping().Where(x=>x.Value.Equals(SelectedPort.Text("COM1"),StringComparison.OrdinalIgnoreCase)).Select(x=>x.Key).SingleOrDefault();
            if(!Compatibility.AliasMatches(HardwareInventory.Com1Target(),expected))throw new Exception(SelectedPort.Text("Alias COM1 mudou; restauração pré-ciclo não solicitada."));
            using(var h=Native.Open(SelectedPort.Text(@"\\.\COM1"),0xC0000000,0,IntPtr.Zero,3,0,IntPtr.Zero)){
                int error=Marshal.GetLastWin32Error();if(h.IsInvalid)throw SerialReceiver.OpenFailure(error);
                RestorationSteps.Run(delegate{Native.Check(SerialIo.SetState(h,ref dcb,log),"Restaurar DCB pré-ciclo");},delegate{Native.Check(SerialIo.SetTimes(h,ref timeouts,log),"Restaurar timeouts pré-ciclo");},delegate{var actual=new Native.Dcb{Length=28};Native.Check(SerialIo.GetState(h,ref actual,log),"Conferir DCB pré-ciclo");if(!SerialReceiver.SameSettings(dcb,actual))throw new Exception("DCB pré-ciclo não confirmado integralmente pelo driver.");},delegate{Native.Timeouts actual;Native.Check(SerialIo.GetTimes(h,out actual,log),"Conferir timeouts pré-ciclo");if(!SerialReceiver.SameTimeouts(timeouts,actual))throw new Exception("Timeouts pré-ciclo não confirmados integralmente pelo driver.");});
            }log(SelectedPort.Text("DCB e timeouts capturados ANTES do ciclo restaurados e conferidos; COM1 fechada."));
        }
    }
    internal static class DeviceCall {
        public static void Run(Action action,Action<int> waiting) {
            OperationDeadline.Run(action,30000);
        }
    }
}
