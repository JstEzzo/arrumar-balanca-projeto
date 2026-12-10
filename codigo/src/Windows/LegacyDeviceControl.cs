using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace RepairApp {
    public static class WindowsSupport {
        public static bool Supported(int major,int minor,int build) {
            return major>6 || (major==6 && (minor>1 || (minor==1 && build>=7601)));
        }
        public static bool NeedsSetupApi(int major,int minor,int build) {
            return major<10 || (major==10 && build<19041);
        }
    }
    // Compatibility backend for Windows versions without PnPUtil enable/disable.
    // This uses documented DIF_PROPERTYCHANGE on one exact COM1 devnode.
    internal static class LegacyDeviceControl {
        [StructLayout(LayoutKind.Sequential)] internal struct Header {
            public uint Size,Function;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct ChangeParams {
            public Header Header;public uint State,Scope,Profile;
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] internal struct InstallParams {
            public uint Size,Flags,FlagsEx;
            public IntPtr Parent,Callback,Context,Queue;
            public UIntPtr ClassReserved;
            public uint Reserved;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string DriverPath;
        }
        [DllImport("setupapi.dll",SetLastError=true)]
        static extern IntPtr SetupDiCreateDeviceInfoList(ref Guid guid,IntPtr parent);
        [DllImport("setupapi.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool SetupDiOpenDeviceInfoW(IntPtr set,string id,IntPtr parent,uint flags,ref HardwareInventory.DevInfo data);
        [DllImport("setupapi.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool SetupDiSetClassInstallParamsW(IntPtr set,ref HardwareInventory.DevInfo data,ref ChangeParams parameters,uint size);
        [DllImport("setupapi.dll",SetLastError=true)]
        static extern bool SetupDiCallClassInstaller(uint function,IntPtr set,ref HardwareInventory.DevInfo data);
        [DllImport("setupapi.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool SetupDiGetDeviceInstallParamsW(IntPtr set,ref HardwareInventory.DevInfo data,ref InstallParams parameters);
        [DllImport("setupapi.dll",SetLastError=true)]
        static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        internal static void Change(string id,bool enable,Action<string> log) {
            if(!string.Equals(Device.Reg(Device.EnumPath(id)+@"\Device Parameters","PortName"),SelectedPort.Text("COM1"),StringComparison.OrdinalIgnoreCase))
                throw new Exception(SelectedPort.Text("A instância selecionada deixou de corresponder à COM1. Nenhum dispositivo será alterado."));
            var guid=new Guid("4d36e978-e325-11ce-bfc1-08002be10318");
            IntPtr set=SetupDiCreateDeviceInfoList(ref guid,IntPtr.Zero);
            if(set==new IntPtr(-1))throw new Win32Exception(Marshal.GetLastWin32Error(),"Preparar controle de dispositivo via SetupAPI");
            try {
                var data=new HardwareInventory.DevInfo {Size=(uint)Marshal.SizeOf(typeof(HardwareInventory.DevInfo))};
                if(!SetupDiOpenDeviceInfoW(set,id,IntPtr.Zero,0,ref data))
                    throw new Win32Exception(Marshal.GetLastWin32Error(),SelectedPort.Text("Localizar instância exata da COM1 via SetupAPI"));
                if(data.ClassGuid!=guid)throw new Exception("Instância fora da classe Ports. Nenhuma alteração solicitada.");
                var parameters=new ChangeParams {Header=new Header {Size=8,Function=0x12},State=enable?1u:2u,Scope=1,Profile=0};
                if(!SetupDiSetClassInstallParamsW(set,ref data,ref parameters,(uint)Marshal.SizeOf(typeof(ChangeParams))))
                    throw new Win32Exception(Marshal.GetLastWin32Error(),SelectedPort.Text("Preparar alteração de estado da COM1"));
                log("Parâmetros SetupAPI: tamanho="+Marshal.SizeOf(typeof(ChangeParams))+"; ação="+parameters.State+"; escopo="+parameters.Scope+"; perfil="+parameters.Profile+". A aceitação pelo driver ainda será verificada.");
                log("SetupAPI DIF_PROPERTYCHANGE: "+(enable?"habilitar":"desabilitar")+"; instância exata: "+id+".");
                bool success=SetupDiCallClassInstaller(0x12,set,ref data);
                int error=Marshal.GetLastWin32Error();
                log("SetupAPI: sucesso="+success+"; erro="+(success?0:error)+".");
                var observed=new InstallParams {Size=(uint)Marshal.SizeOf(typeof(InstallParams)),DriverPath=""};
                if(SetupDiGetDeviceInstallParamsW(set,ref data,ref observed))log("Flags de instalação após solicitação: 0x"+observed.Flags.ToString("X8")+".");
                if(!success) {
                    if(error==3010||error==1641)throw new RebootPendingException(SelectedPort.Text("O Windows exige reinício após a solicitação de alteração da COM1. Código ")+error+".");
                    throw new Win32Exception(error,SelectedPort.Text("O Windows recusou a alteração da COM1 via SetupAPI | erro ")+error+" — "+new Win32Exception(error).Message);
                }
                var install=new InstallParams {Size=(uint)Marshal.SizeOf(typeof(InstallParams)),DriverPath=""};
                if(!SetupDiGetDeviceInstallParamsW(set,ref data,ref install))
                    throw new Exception(SelectedPort.Text("A solicitação foi aceita, mas não foi possível consultar a exigência de reinício. Confira o estado final da COM1. Erro ")+Marshal.GetLastWin32Error()+".");
                log("SetupAPI: flags de instalação=0x"+install.Flags.ToString("X8")+".");
                if((install.Flags&0x180u)!=0)throw new RebootPendingException(SelectedPort.Text("O Windows marcou DI_NEEDRESTART/DI_NEEDREBOOT após a operação da COM1. O ciclo ainda não foi confirmado."));
            } finally {SetupDiDestroyDeviceInfoList(set);}
        }
    }
}
