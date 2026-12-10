using System;using System.Collections.Generic;using System.ComponentModel;using System.Diagnostics;using System.Drawing;using System.Globalization;using System.IO;using System.Linq;using System.Reflection;using System.Runtime.InteropServices;using System.Security.Principal;using System.Text;using System.Text.RegularExpressions;using System.Threading;using System.Threading.Tasks;using System.Windows.Forms;using Microsoft.Win32;using Microsoft.Win32.SafeHandles;
namespace RepairApp {
internal static class SerialReceiver {
        internal static bool AutomaticControlActive(uint flags){return ((flags>>4)&3u)>=2u||((flags>>12)&3u)>=2u;}
        internal static SerialProfile SessionProfile(){var profile=SerialProfile.Current.Copy();profile.Validate();return profile;}
        internal static int RemainingReadLength(int bufferLength,int received,int maximum){if(bufferLength<=0||received<0||maximum<received)throw new ArgumentOutOfRangeException("Limite da sessão inválido.");return Math.Min(bufferLength,maximum-received);}
        internal static int ProbeOpen() {
            using(var handle=Native.Open(SelectedPort.Text(@"\\.\COM1"),0xC0000000,0,IntPtr.Zero,3,0,IntPtr.Zero)) {
                int error=Marshal.GetLastWin32Error();
                return handle.IsInvalid?error:0;
            }
        }
        internal static bool SameSettings(Native.Dcb a,Native.Dcb b) {
            return a.Baud==b.Baud&&a.Flags==b.Flags&&a.ByteSize==b.ByteSize&&a.Parity==b.Parity&&a.StopBits==b.StopBits&&a.XonLim==b.XonLim&&a.XoffLim==b.XoffLim&&a.XonChar==b.XonChar&&a.XoffChar==b.XoffChar&&a.ErrorChar==b.ErrorChar&&a.EofChar==b.EofChar&&a.EvtChar==b.EvtChar;
        }
        internal static bool SameTimeouts(Native.Timeouts a,Native.Timeouts b) {
            return a.Interval==b.Interval&&a.ReadMultiplier==b.ReadMultiplier&&a.ReadConstant==b.ReadConstant&&a.WriteMultiplier==b.WriteMultiplier&&a.WriteConstant==b.WriteConstant;
        }
        internal static Win32Exception OpenFailure(int code) {
            return new SerialOpenException(code);
        }
        // Compares each weight with what the Fórmula Certa register reads; warns once, keeps counting.
        internal static void CheckForFc(ReceiveResult r,string raw,Action<string> detail){
            string problem=FcGuide.FrameProblem(raw);
            if(problem!=null){r.FcMismatch++;if(r.FcProblem.Length==0){r.FcProblem=problem;detail("Formato diferente do que o Fórmula Certa lê: "+problem+". Mensagem: ["+raw+"]");}}
            if(r.FcNegative.Length==0){string negative=FcGuide.NegativeNote(raw);if(negative!=null){r.FcNegative=negative;detail(negative);}}
        }
        // Raw view of the first bytes, read only (rc12): shows what a terminal program would show, without one being opened.
        internal const int PreviewBytes=54;
        internal static string HexPreview(IList<byte> data){
            if(data==null||data.Count==0)return "";
            int n=Math.Min(data.Count,PreviewBytes);var hex=new StringBuilder();var text=new StringBuilder();bool high=false,cr=false;
            for(int i=0;i<n;i++){byte b=data[i];if(i>0)hex.Append(' ');hex.Append(b.ToString("X2"));if(b>=0x80)high=true;if(b==13)cr=true;
                text.Append(b==13?"<CR>":b==10?"<LF>":b>=32&&b<127?((char)b).ToString():"·");}
            var s=new StringBuilder("Primeiros "+n+" bytes recebidos (HEX): "+hex+" | Texto: "+text);
            if(high)s.Append(" | ATENÇÃO: há bytes com o 8º bit ligado (80 ou mais). Isso costuma indicar bits de dados diferentes entre a balança e a leitura (7 × 8).");
            if(!cr&&n>=PreviewBytes)s.Append(" | ATENÇÃO: nenhum CR (0D) nos primeiros bytes. O Fórmula Certa precisa do CR no fim de cada mensagem.");
            return s.ToString();
        }
        internal static uint ReceiveFlags(uint original) {
            return (original | 1u) & ~(2u | 4u | 8u | 64u | 128u | 256u | 512u | 1024u | 2048u | 16384u);
        }
        public static ReceiveResult Read(CancellationToken cancel,Action<WeightFrame> frame,Action<int,int> tick,Action<string> detail) {
            return Read(cancel,frame,tick,detail,null);
        }
        internal static ReceiveResult Read(CancellationToken cancel,Action<WeightFrame> frame,Action<int,int> tick,Action<string> detail,Action<Native.Dcb,Native.Timeouts> beforeChange) {
            var reporting=DiagnosticLog.From(detail);detail=reporting.Write;
            var profile=SessionProfile();var r=new ReceiveResult();
            if(Marshal.SizeOf(typeof(Native.Dcb))!=28)throw new Exception("Estrutura serial inesperada.");
            using(var h=Native.Open(SelectedPort.Text(@"\\.\COM1"),0xC0000000,0,IntPtr.Zero,3,0,IntPtr.Zero)) {
                int openError = Marshal.GetLastWin32Error();
                if (h.IsInvalid) throw OpenFailure(openError);
                var original=new Native.Dcb {Length=28}; Native.Timeouts savedTimeouts;
                Native.Check(SerialIo.GetState(h,ref original,detail),"Ler parâmetros anteriores");
                Native.Check(SerialIo.GetTimes(h,out savedTimeouts,detail),"Ler timeouts anteriores");
                r.HasOriginal=true;r.OriginalDcb=original;r.OriginalTimeouts=savedTimeouts;
                r.Before=string.Format("Antes da recepção: {0} bps / {1} bits / paridade {2} / stop {3}.",original.Baud,original.ByteSize,original.Parity,original.StopBits);
                detail(r.Before);
                detail("Indicadores anteriores: 0x" + original.Flags.ToString("X8") + "; abortar após erro de comunicação: " + ((original.Flags & 16384u) != 0));
                if(FcGuide.InheritedFlags(original.Flags).Count>0)r.FcInherited=FcGuide.InheritedText(original.Flags);detail(FcGuide.InheritedText(original.Flags));
                bool touched=false,timeTouched=false;
                try {
                    if(AutomaticControlActive(original.Flags))throw new Exception("DTR/RTS em controle automático ou estado não suportado. Teste cancelado para preservar os sinais.");
                    if(beforeChange!=null)beforeChange(original,savedTimeouts);
                    var test=original; test.Baud=(uint)profile.Baud; test.ByteSize=(byte)profile.DataBits; test.Parity=(byte)profile.Parity; test.StopBits=(byte)profile.StopBits;
                    test.Flags = ReceiveFlags(original.Flags);if(profile.Parity!=0)test.Flags|=2u;
                    touched=true; Native.Check(SerialIo.SetState(h,ref test,detail),"Aplicar perfil de recepção");
                    var confirmed = new Native.Dcb { Length = 28 };
                    Native.Check(Native.GetCommState(h, ref confirmed), "Confirmar configuração de recepção");
                    if (confirmed.Baud != profile.Baud || confirmed.ByteSize != profile.DataBits || confirmed.Parity != profile.Parity || confirmed.StopBits != profile.StopBits) {
                        throw new Exception("O driver não confirmou o perfil selecionado. Recepção cancelada.");
                    }
                    var tm=savedTimeouts; tm.Interval=uint.MaxValue; tm.ReadMultiplier=0; tm.ReadConstant=200;
                    timeTouched=true; Native.Check(SerialIo.SetTimes(h,ref tm,detail),"Definir espera de recepção");
                    detail("Configuração de recepção confirmada pelo driver: "+profile.Description);
                    uint initialErrors;
                    Native.ComStatus initialStatus;
                    Native.Check(Native.ClearCommError(h, out initialErrors, out initialStatus), "Consultar e reconhecer erros de comunicação");
                    detail("Erros anteriores reconhecidos: 0x" + initialErrors.ToString("X") + "; bytes na fila de recepção: " + initialStatus.InQueue + ".");
                    uint signals;
                    if(Native.GetCommModemStatus(h,out signals))detail("Sinais de entrada: CTS="+((signals&0x10)!=0)+"; DSR="+((signals&0x20)!=0)+"; DCD="+((signals&0x80)!=0)+". Sinais isolados não comprovam peso ou defeito no cabo.");
                    else detail("Consulta opcional dos sinais não suportada/disponível; erro "+Marshal.GetLastWin32Error()+". A leitura continuará.");
                    int lastReport=0;
                    var sw=Stopwatch.StartNew(); byte[] buffer=new byte[256];
                    bool retriedCommunicationError = false;
                    var preview=new List<byte>(PreviewBytes);bool previewLogged=false;
                    SafeFileHandle readingThread;
                    var wait=ReadWaitControl.NativeControl(cancel,out readingThread);using(readingThread)using(wait){
                    while(sw.Elapsed.TotalSeconds<profile.Seconds&&r.Parser.Bytes<profile.MaxBytes&&!cancel.IsCancellationRequested) {
                        uint count;
                        wait.Begin();bool readOk;int readError;try{readOk=Native.ReadFile(h, buffer, (uint)RemainingReadLength(buffer.Length,r.Parser.Bytes,profile.MaxBytes), out count, IntPtr.Zero);readError=Marshal.GetLastWin32Error();}finally{wait.End();}
                        if(wait.TimeoutRequested)throw new TimeoutException("ReadFile ultrapassou 2 segundos; cancelamento cooperativo solicitado. A chamada retornou e a restauração será conferida. "+wait.RequestError);
                        if(wait.CancellationRequested||cancel.IsCancellationRequested){r.Cancelled=true;break;}
                        if (!readOk) {
                            if (readError == 995 && !retriedCommunicationError && !cancel.IsCancellationRequested) {
                                uint communicationErrors;
                                Native.ComStatus communicationStatus;
                                bool queried = Native.ClearCommError(h, out communicationErrors, out communicationStatus);
                                int queryError = Marshal.GetLastWin32Error();
                                detail(queried ? "Após erro 995: indicadores de comunicação 0x" + communicationErrors.ToString("X") + "." : "Após erro 995: consulta ao driver também falhou, erro " + queryError + ".");
                                if (queried && communicationErrors != 0) {
                                    retriedCommunicationError = true;
                                    detail("Erro de comunicação reconhecido. Retomando a leitura uma única vez, com os dados da fila preservados.");
                                    continue;
                                }
                            }
                            throw new Win32Exception(readError, "Receber dados da balança | erro " + readError + " — " + new Win32Exception(readError).Message);
                        }
                        if(count>0&&!previewLogged){for(int i=0;i<count&&preview.Count<PreviewBytes;i++)preview.Add(buffer[i]);if(preview.Count>=PreviewBytes){detail(HexPreview(preview));previewLogged=true;}}
                        if(count>0)r.Parser.Feed(buffer,(int)count,delegate(WeightFrame received){r.Quality.Record(sw.Elapsed.TotalSeconds);CheckForFc(r,received.Raw,detail);frame(received);});else Thread.Sleep(10);
                        tick(Math.Min(profile.Seconds,(int)sw.Elapsed.TotalSeconds),r.Parser.Bytes);
                        int elapsed=(int)sw.Elapsed.TotalSeconds;
                        if(elapsed>=lastReport+5) {
                            lastReport=elapsed;
                            detail("Recepção: "+elapsed+" s; "+r.Parser.Bytes+" bytes; "+r.Parser.Frames+" pesos; "+r.Parser.Unrecognized+" linhas não reconhecidas.");
                        }
                        if(r.Parser.Bytes>=profile.MaxBytes){detail("Limite de bytes do perfil atingido; recepção encerrada antes do prazo se necessário.");break;}
                    }
                    }
                    if(!previewLogged&&preview.Count>0)detail(HexPreview(preview));
                    r.Elapsed=sw.Elapsed.TotalSeconds;r.Cancelled=cancel.IsCancellationRequested;
                } catch(Exception ex) { r.CaptureFailure(ex); }
                finally {
                    if(timeTouched)r.TryRestore("Restaurar timeouts",delegate{Native.Check(SerialIo.SetTimes(h,ref savedTimeouts,detail),"Restaurar timeouts");});
                    if(touched)r.TryRestore("Restaurar parâmetros",delegate{Native.Check(SerialIo.SetState(h,ref original,detail),"Restaurar parâmetros");});
                    if(r.Restored&&touched) {
                        r.TryRestore("Conferir parâmetros",delegate{var restored=new Native.Dcb {Length=28};Native.Check(SerialIo.GetState(h,ref restored,detail),"Conferir parâmetros restaurados");if(!SameSettings(original,restored))throw new InvalidOperationException("O driver não confirmou todos os parâmetros anteriores.");});
                    }
                    if(r.Restored&&timeTouched) {
                        r.TryRestore("Conferir timeouts",delegate{Native.Timeouts restored;Native.Check(SerialIo.GetTimes(h,out restored,detail),"Conferir timeouts restaurados");if(!SameTimeouts(savedTimeouts,restored))throw new InvalidOperationException("O driver não confirmou os timeouts anteriores.");});
                    }
                }
            }
            detail(r.Restored?SelectedPort.Text("COM1 fechada; parâmetros anteriores preservados/restaurados."):"ATENÇÃO: restauração incompleta. Procure o suporte.");
            return r;
        }
    }
}
