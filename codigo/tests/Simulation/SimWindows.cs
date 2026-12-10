using System;using System.Collections.Generic;using System.ComponentModel;using System.Linq;using System.Runtime.InteropServices;using System.Runtime.Remoting.Messaging;using System.Text;using System.Threading;using Microsoft.Win32.SafeHandles;
// In-memory Windows used only by build_simulation.ps1. No device, COM, registry or ProgramData access.
namespace RepairApp {
 internal enum Fault {None,Cancel,FailOnce,FailSame,FailAll,Crash}
 internal sealed class Injection {internal Fault Mode;internal int At;internal string Name;internal bool Fired;}
 internal sealed class SimPort {
  internal string Id,Name,Target;internal int Problem;internal bool Started,Restart;internal uint Config;internal Native.Dcb Dcb;internal Native.Timeouts Times;
  internal bool Active {get{return Problem==0&&Started;}}
 }
 internal static class Sim {
  internal const string Id1=@"ACPI\PNP0501\0",Id2=@"ACPI\PNP0501\1";
  internal static readonly Native.Dcb Original=new Native.Dcb{Length=28,Baud=9600,Flags=0x1013,ByteSize=8,Parity=2,StopBits=0,XonLim=2048,XoffLim=512,XonChar=17,XoffChar=19};
  internal static readonly Native.Timeouts OriginalTimes=new Native.Timeouts{Interval=5,ReadMultiplier=6,ReadConstant=7,WriteMultiplier=8,WriteConstant=9};
  internal static readonly Native.Dcb Default=new Native.Dcb{Length=28,Baud=1200,Flags=0x1011,ByteSize=7,XonLim=2048,XoffLim=512,XonChar=17,XoffChar=19};
  internal static string Root;internal static int Gen,DeadlineMs=5000;static int serial;
  internal const string MouseId=@"SERENUM\MOUSE\5&SIM&0&0000";
  // Mouse: child of COM1 that keeps the port open while active. Born: created when COM1 is enabled. Stays: the port fails again.
  internal static SimPort Mouse;internal static bool MouseBorn,StaysStuck,SilentUntilCycle;
  // Locked: code 0, but every open is denied until a cycle. External: another program really uses the port.
  internal static bool Locked,External,RemoteClient;
  internal static SimPort P1,P2;internal static double Now;
  internal static List<Injection> Faults=new List<Injection>();
  internal static readonly List<KeyValuePair<string,bool>> Trace=new List<KeyValuePair<string,bool>>();
  internal static CancellationTokenSource Cancel;internal static ManualResetEvent Crashed=new ManualResetEvent(false);
  internal static string Hang;internal static ManualResetEvent HangEntered=new ManualResetEvent(false),HangRelease=new ManualResetEvent(false);
  internal static string RebootOn;internal static Action<string> Hook;
  static readonly object gate=new object();static SafeFileHandle last;static int handles=100;
  internal static string Lease {get{return @"Local\SIM_"+System.Diagnostics.Process.GetCurrentProcess().Id+"_"+Gen;}}
  internal static bool HandleOpen {get{return last!=null&&!last.IsClosed;}}

  internal static void NewWorld(bool disabled){
   Locked=External=RemoteClient=false;Mouse=null;MouseBorn=StaysStuck=SilentUntilCycle=false;serial=0;Now=0;RebootOn=null;Hang=null;Hook=null;DeadlineMs=5000;
   P1=new SimPort{Id=Id1,Name="COM1",Target=@"\Device\Serial0",Started=!disabled,Problem=disabled?22:0,Config=disabled?1u:0u,Dcb=disabled?Default:Original,Times=disabled?new Native.Timeouts():OriginalTimes};
   P2=new SimPort{Id=Id2,Name="COM2",Target=@"\Device\Serial1",Started=true,Dcb=Original,Times=OriginalTimes};
   NewProcess();
  }
  internal static void Stick(int code){P1.Problem=code;P1.Started=false;P1.Config=0;P1.Dcb=Default;P1.Times=new Native.Timeouts();}
  internal static void Lock(){Stick(0);P1.Started=true;Locked=true;}
  internal static void AddMouse(){Mouse=new SimPort{Id=MouseId,Started=true};}
  static bool MouseHolds {get{return Mouse!=null&&Mouse.Active&&P1.Active;}}
  internal static uint Child(out uint child,uint node){child=3;if(Hit("Filho",true)){child=0;return 19;}if(node==1&&Mouse!=null&&P1.Active)return 0;child=0;return 13;}
  internal static uint NodeId(uint node,StringBuilder id){id.Append(node==3?MouseId:node==1?P1.Id:P2.Id);return 0;}
  internal static void MouseOff(string id){Point("FalsoMouse",true);if(Mouse==null||id!=MouseId)throw new InvalidOperationException("VIOLACAO: outro dispositivo desligado "+id);Mouse.Problem=22;Mouse.Started=false;Mouse.Config|=1;Point("FalsoMouse.depois",true);}
  // Everything that dies with the process is reset; the world and the files on disk survive.
  internal static void NewProcess(){
   Interlocked.Increment(ref Gen);CallContext.LogicalSetData("simgen",Gen);last=null;Crashed=new ManualResetEvent(false);HangEntered=new ManualResetEvent(false);HangRelease=new ManualResetEvent(false);Hang=null;
   Faults=new List<Injection>();lock(gate)Trace.Clear();
   typeof(OperationDeadline).GetField("active",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).SetValue(null,0);
  }
  internal static void Reboot(){Locked=false;foreach(var p in new[]{P1,P2}){bool off=(p.Config&1)!=0;p.Restart=false;p.Problem=off?22:0;p.Started=!off;p.Dcb=Default;p.Times=new Native.Timeouts();}NewProcess();}
  static void Park(){Thread.Sleep(Timeout.Infinite);}
  internal static bool Hit(string name,bool canFail){
   object g=CallContext.LogicalGetData("simgen");if(!(g is int)||(int)g!=Gen||Crashed.WaitOne(0))Park();
   bool fail=false,crash=false;
   lock(gate){
    Trace.Add(new KeyValuePair<string,bool>(name,canFail));int n=Trace.Count;
    foreach(var f in Faults){
     if(!f.Fired&&n==f.At){f.Fired=true;f.Name=name;if(f.Mode==Fault.Cancel&&Cancel!=null)Cancel.Cancel();else if(f.Mode==Fault.Crash)crash=true;else if(f.Mode!=Fault.None&&canFail)fail=true;}
     else if(f.Fired&&canFail&&(f.Mode==Fault.FailAll||f.Mode==Fault.FailSame&&f.Name==name))fail=true;
    }
   }
   if(crash){Crashed.Set();Park();}
   if(Hook!=null)Hook(name);
   return fail;
  }
  internal static void Point(string name,bool canFail){if(Hit(name,canFail))throw new Win32Exception(31,"falha simulada em "+name);}
  [DllImport("kernel32.dll",SetLastError=true)]static extern void SetLastError(uint code);
  internal static bool Bad(string name){if(Hit(name,true)){SetLastError(31);return true;}return false;}
  internal static void Sleep(int ms){Hit("Sleep",false);Now+=ms/1000.0;}
  internal static bool WaitToken(CancellationToken token,int ms){Hit("WaitToken",false);if(token.IsCancellationRequested)return true;Now+=ms/1000.0;return false;}

  static SimPort ById(string id){return Mouse!=null&&string.Equals(id,MouseId,StringComparison.OrdinalIgnoreCase)?Mouse: string.Equals(id,P1.Id,StringComparison.OrdinalIgnoreCase)?P1:string.Equals(id,P2.Id,StringComparison.OrdinalIgnoreCase)?P2:null;}
  static SimPort Need(string id){var p=ById(id);if(p==null)throw new ConfigurationManagerException(13,"dispositivo simulado ausente: "+id);return p;}
  internal static List<PortIdentity> Ports(){Point("Ports",true);return new[]{P1,P2}.Select(p=>new PortIdentity{Id=p.Id,Name=p.Name,Port=p.Name}).ToList();}
  internal static string Target(){Point("Target",true);var p=new[]{P1,P2}.FirstOrDefault(x=>x.Name==SelectedPort.Name&&x.Active);if(p==null)throw new Win32Exception(2,"alias simulado ausente");return p.Target;}
  internal static PortHealth Health(string id){Point("Health",true);var p=Need(id);return new PortHealth(Flags(p),p.Problem,p.Config);}
  static uint Flags(SimPort p){return (p.Started?8u:0u)|(p.Restart?0x100u:0u);}
  internal static string Reg(string path,string name){Point("Reg",true);if(path.EndsWith(MouseId,StringComparison.OrdinalIgnoreCase))return name=="Service"?"sermouse":name=="ClassGUID"?"{4d36e96f-e325-11ce-bfc1-08002be10318}":null;foreach(var p in new[]{P1,P2})if(name=="PortName"&&path.IndexOf(p.Id,StringComparison.OrdinalIgnoreCase)>=0)return p.Name;return null;}
  internal static Dictionary<string,string> Snapshot(string path){Point("Snapshot",true);foreach(var p in new[]{P1,P2})if(path.IndexOf(p.Id,StringComparison.OrdinalIgnoreCase)>=0)return new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{"PortName","String:"+p.Name},{"PollingPeriod","DWord:0"}};throw new Exception("parametros simulados ausentes");}
  internal static Dictionary<string,string> Mapping(){Point("Mapping",true);return new[]{P1,P2}.Where(p=>p.Active).ToDictionary(p=>p.Target,p=>p.Name,StringComparer.OrdinalIgnoreCase);}
  internal static RdpPortUse Rdp(string target){Hit("Rdp",false);return new RdpPortUse{MstscPresent=RemoteClient};}

  internal static uint Locate(out uint node,string id){node=0;var p=ById(id);if(p==null)return 13;node=p==P1?1u:p==P2?2u:3u;return 0;}
  internal static uint Status(out uint flags,out uint problem,uint node){flags=problem=0;if(Hit("DevNode",true))return 19;var p=node==1?P1:node==2?P2:Mouse;flags=Flags(p);problem=(uint)p.Problem;return 0;}
  internal static SafeFileHandle Open(string name){
   bool fail=Hit("Open",true);var p=new[]{P1,P2}.FirstOrDefault(x=>name.EndsWith(x.Name,StringComparison.OrdinalIgnoreCase));
   if(fail||p==null||!p.Active||HandleOpen||p==P1&&(MouseHolds||Locked||External)){SetLastError(p==null||!p.Active?2u:5u);return new SafeFileHandle(new IntPtr(-1),false);}
   if(p!=P1)throw new InvalidOperationException("VIOLACAO: outra porta aberta "+name);
   last=new SafeFileHandle(new IntPtr(++handles),false);SetLastError(0);return last;
  }
  internal static bool GetState(ref Native.Dcb d){if(Bad("GetState"))return false;d=P1.Dcb;return true;}
  internal static bool SetState(ref Native.Dcb d){if(Bad("SetState"))return false;P1.Dcb=d;return !Bad("SetState.depois");}
  internal static bool GetTimes(out Native.Timeouts t){t=new Native.Timeouts();if(Bad("GetTimes"))return false;t=P1.Times;return true;}
  internal static bool SetTimes(ref Native.Timeouts t){if(Bad("SetTimes"))return false;P1.Times=t;return !Bad("SetTimes.depois");}
  static readonly byte[] frames=Encoding.ASCII.GetBytes("S         0.021g\n\rS         0.021g\n\rS         0.022g\n\r");
  internal static bool Read(byte[] buffer,uint size,out uint count){count=0;if(Bad("ReadFile"))return false;Now+=1;if(!P1.Active){SetLastError(433);return false;}if(SilentUntilCycle)return true;int n=Math.Min((int)size,frames.Length);Array.Copy(frames,buffer,n);count=(uint)n;return true;}
  internal static bool Clear(out uint errors,out Native.ComStatus status){errors=0;status=new Native.ComStatus();return !Bad("ClearError");}
  internal static bool Modem(out uint status){status=0;return !Bad("Modem");}

  internal static void Change(string id,bool enable,Action<string> log){
   string name=enable?"Ligar":"Desligar";Point(name,true);var p=Need(id);if(p!=P1)throw new InvalidOperationException("VIOLACAO: outra porta alterada "+id);
   if(External)throw new InvalidOperationException("VIOLACAO: porta em uso foi alterada");if(HandleOpen)throw new InvalidOperationException("VIOLACAO: porta alterada com identificador aberto");
   if(Hang==name){var release=HangRelease;HangEntered.Set();release.WaitOne();}
   if(RebootOn==name){p.Restart=true;p.Config=enable?p.Config&~1u:p.Config|1u;throw new RebootPendingException("reinicio simulado ao "+name);}
   if(enable){if(p.Problem==22&&StaysStuck){p.Config&=~1u;p.Problem=43;}else if(p.Problem==22){SilentUntilCycle=Locked=false;if(MouseBorn)AddMouse();p.Problem=0;p.Started=true;p.Config&=~1u;p.Dcb=Default;p.Times=new Native.Timeouts();p.Target=@"\Device\Serial"+(10+serial++);}}
   else {p.Problem=22;p.Started=false;p.Config|=1u;}
   Point(name+".depois",true);
  }
 }
 internal sealed class SimWatch {double start;internal static SimWatch StartNew(){return new SimWatch{start=Sim.Now};}internal TimeSpan Elapsed {get{return TimeSpan.FromSeconds(Sim.Now-start);}}}
 public static class WindowsSupport {
  public static bool Supported(int major,int minor,int build){return true;}
  public static bool NeedsSetupApi(int major,int minor,int build){return true;} // the PnPUtil path is never reached
 }
 internal static class LegacyDeviceControl {internal static void Change(string id,bool enable,Action<string> log){Sim.Change(id,enable,log);}}
}
