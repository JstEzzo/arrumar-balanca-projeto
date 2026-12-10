using System;using System.IO;using System.IO.Pipes;using System.ComponentModel;using System.Runtime.InteropServices;using Microsoft.Win32.SafeHandles;
namespace RepairApp {
 internal static class MonitorPeer {
  [StructLayout(LayoutKind.Sequential)]internal struct ServiceStatus {internal uint Type,State,Controls,Win32Exit,ServiceExit,Checkpoint,WaitHint,Pid,Flags;}
  sealed class ServiceHandle:SafeHandleZeroOrMinusOneIsInvalid {public ServiceHandle():base(true){}protected override bool ReleaseHandle(){return CloseServiceHandle(handle);}}
  [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern ServiceHandle OpenSCManager(string machine,string database,uint access);
  [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern ServiceHandle OpenService(ServiceHandle manager,string name,uint access);
  [DllImport("advapi32.dll",SetLastError=true)]static extern bool QueryServiceStatusEx(ServiceHandle service,int level,out ServiceStatus status,uint size,out uint needed);
  [DllImport("advapi32.dll")]static extern bool CloseServiceHandle(IntPtr service);
  [DllImport("kernel32.dll",SetLastError=true)]static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe,out uint pid);
  internal static void Validate(uint pipePid,uint servicePid,uint state){if(state!=4||pipePid==0||servicePid==0||pipePid!=servicePid)throw new InvalidDataException("A origem do status não corresponde ao processo do monitor registrado e ativo. Nenhum comando de recuperação será aceito por esse canal.");}
  internal static void Verify(NamedPipeClientStream pipe){
   uint pipePid;if(!GetNamedPipeServerProcessId(pipe.SafePipeHandle,out pipePid))throw new Win32Exception(Marshal.GetLastWin32Error(),"Consultar a origem do canal do monitor");
   using(var manager=OpenSCManager(null,null,1)){
    if(manager.IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error(),"Consultar o gerenciador de serviços local");
    using(var service=OpenService(manager,Com1HealthService.RegisteredName,4)){
     if(service.IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error(),"Consultar o monitor registrado; nenhum serviço será criado ou iniciado");
     ServiceStatus status;uint needed;if(!QueryServiceStatusEx(service,0,out status,(uint)Marshal.SizeOf(typeof(ServiceStatus)),out needed))throw new Win32Exception(Marshal.GetLastWin32Error(),"Consultar o PID/estado do monitor registrado");
     Validate(pipePid,status.Pid,status.State);
    }
   }
  }
 }
}
