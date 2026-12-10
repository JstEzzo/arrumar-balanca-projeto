using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace RepairApp {
    public sealed class PortHealth {
        public readonly uint Flags;
        public readonly int Problem;
        public readonly uint ConfigFlags;
        public bool Started { get { return (Flags & 8u) != 0; } }
        public bool RestartPending { get { return Problem == 14 || (Flags & 0x100u) != 0; } }
        public bool PersistedDisabled { get { return (ConfigFlags & 1u) != 0; } }
        public bool PendingDisableWhileActive { get { return Started && Problem == 0 && PersistedDisabled && RestartPending; } }
        public PortHealth(uint flags, int problem, uint configFlags) { Flags=flags;Problem=problem;ConfigFlags=configFlags; }
        public string Describe() {
            string text="Estado atual: PnP="+Problem+"; DevNode=0x"+Flags.ToString("X8")+"; ConfigFlags=0x"+ConfigFlags.ToString("X8")+"; iniciado="+Started+"; reinício pendente="+RestartPending+".";
            if(PendingDisableWhileActive) text+=SelectedPort.Text(" Esta porta ainda está ativa, mas há marca persistida de desabilitação com operação pendente. Isso pode afetar sua disponibilidade na próxima inicialização. Não será apagada nenhuma marca.");
            return text;
        }
    }
    internal sealed class PortIdentity { public string Id, Name, Port; }
    internal static class HardwareInventory {
        [StructLayout(LayoutKind.Sequential)] internal struct DevInfo {
            public uint Size; public Guid ClassGuid; public uint DevInst; public UIntPtr Reserved;
        }
        [DllImport("setupapi.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern IntPtr SetupDiGetClassDevsW(ref Guid guid,IntPtr enumerator,IntPtr parent,uint flags);
        [DllImport("setupapi.dll",SetLastError=true)]
        static extern bool SetupDiEnumDeviceInfo(IntPtr set,uint index,ref DevInfo data);
        [DllImport("setupapi.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool SetupDiGetDeviceInstanceIdW(IntPtr set,ref DevInfo data,StringBuilder id,uint size,out uint required);
        [DllImport("setupapi.dll",SetLastError=true)]
        static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern uint QueryDosDeviceW(string name,[Out] char[] targets,uint length);
        public static List<PortIdentity> Ports() {
            var result=new List<PortIdentity>();
            var guid=new Guid("4d36e978-e325-11ce-bfc1-08002be10318");
            IntPtr set=SetupDiGetClassDevsW(ref guid,IntPtr.Zero,IntPtr.Zero,2);
            if(set==new IntPtr(-1))throw new Win32Exception(Marshal.GetLastWin32Error(),"Consultar portas presentes via SetupAPI");
            try {
                for(uint index=0;;index++) {
                    var data=new DevInfo {Size=(uint)Marshal.SizeOf(typeof(DevInfo))};
                    if(!SetupDiEnumDeviceInfo(set,index,ref data)) {
                        int error=Marshal.GetLastWin32Error();
                        if(error==259)break;
                        throw new Win32Exception(error,"Enumerar portas presentes");
                    }
                    var id=new StringBuilder(4096);uint required;
                    if(!SetupDiGetDeviceInstanceIdW(set,ref data,id,(uint)id.Capacity,out required))
                        throw new Win32Exception(Marshal.GetLastWin32Error(),"Identificar uma porta presente");
                    string path=Device.EnumPath(id.ToString());
                    result.Add(new PortIdentity {Id=id.ToString(),Name=Device.Reg(path,"FriendlyName")??Device.Reg(path,"DeviceDesc")??id.ToString(),Port=Device.Reg(path+@"\Device Parameters","PortName")});
                }
            } finally {SetupDiDestroyDeviceInfoList(set);}
            return result;
        }
        public static string Com1Target() {
            var buffer=new char[32768];
            if(QueryDosDeviceW(SelectedPort.Text("COM1"),buffer,(uint)buffer.Length)==0)
                throw new Win32Exception(Marshal.GetLastWin32Error(),SelectedPort.Text("Consultar o destino efetivo da COM1 nesta sessão"));
            return Compatibility.FirstTarget(new string(buffer));
        }
        public static PortHealth Health(string id) {
            uint flags,problem;
            Native.CheckConfiguration(Native.CM_Get_DevNode_Status(out flags,out problem,Native.Node(id),0),"Consultar estado do dispositivo: "+id);
            uint config=0;
            using(var key=Registry.LocalMachine.OpenSubKey(Device.EnumPath(id),false)) {
                object raw=key==null?null:key.GetValue("ConfigFlags");
                if(raw is int)config=unchecked((uint)(int)raw);
                else if(raw!=null)config=Convert.ToUInt32(raw,CultureInfo.InvariantCulture);
            }
            return new PortHealth(flags,(int)problem,config);
        }
        public static int TransitionState(string id) {
            var health=Health(id);
            if(health.Problem==0&&!health.Started)throw new Exception("Código PnP 0, mas o Windows ainda não confirmou DN_STARTED.");
            return health.Problem;
        }
        public static void Drivers(Device device,Action<string> log) {
            string enumPath=Device.EnumPath(device.Id);
            log(Health(device.Id).Describe());
            string driver=Device.Reg(enumPath,"Driver");
            if(!string.IsNullOrEmpty(driver)) {
                string path=@"SYSTEM\CurrentControlSet\Control\Class\"+driver;
                log("Pacote: "+Device.Reg(path,"InfPath")+"; versão do pacote: "+Device.Reg(path,"DriverVersion")+"; fornecedor: "+Device.Reg(path,"ProviderName")+".");
            }
            var services=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string service=Device.Reg(enumPath,"Service");
            if(!string.IsNullOrEmpty(service))services.Add(service);
            using(var key=Registry.LocalMachine.OpenSubKey(enumPath,false)) {
                foreach(string filter in new[]{"UpperFilters","LowerFilters"}) {
                    var values=key==null?null:key.GetValue(filter) as string[];
                    log(filter+": "+(values==null?"nenhum informado":string.Join(", ",values))+".");
                    if(values!=null)foreach(string name in values)services.Add(name);
                }
            }
            string classGuid=Device.Reg(enumPath,"ClassGUID");
            if(!string.IsNullOrEmpty(classGuid))using(var key=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\"+classGuid,false)) {
                foreach(string filter in new[]{"UpperFilters","LowerFilters"}) {
                    var values=key==null?null:key.GetValue(filter) as string[];
                    log("Filtro de classe "+filter+": "+(values==null?"nenhum informado":string.Join(", ",values))+".");
                    if(values!=null)foreach(string name in values)services.Add(name);
                }
            }
            foreach(string name in services) {
                string path=Device.Reg(@"SYSTEM\CurrentControlSet\Services\"+name,"ImagePath");
                log("Serviço/filtro associado: "+name+"; arquivo: "+path+".");
                try {
                    path=ExpandSystemPath(path);
                    if(!string.IsNullOrEmpty(path)&&(path.StartsWith(@"\\")||!Path.IsPathRooted(path))){log("Metadados não consultados: o caminho do driver não é local absoluto.");continue;}
                    if(!string.IsNullOrEmpty(path)&&new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Network){log("Metadados não consultados em unidade de rede.");continue;}
                    if(string.IsNullOrEmpty(path)||!File.Exists(path)) {log("Arquivo do serviço não acessível para metadados; isso isoladamente não comprova defeito.");continue;}
                    if(new FileInfo(path).Length>16777216){log("Hash não consultado: binário acima de 16 MiB; revisão manual necessária.");continue;}
                    var version=FileVersionInfo.GetVersionInfo(path);
                    string hash=HashDriverFile(path);
                    log("Binário "+Path.GetFileName(path)+": "+version.FileMajorPart+"."+version.FileMinorPart+"."+version.FileBuildPart+"."+version.FilePrivatePart+"; SHA256="+hash+". Versão individual pode diferir do pacote.");
                } catch(Exception ex) {log("Metadados do serviço "+name+": "+ex.Message);}
            }
        }
        internal static string HashDriverFile(string path){using(var file=File.OpenRead(path)){if(file.Length>16777216)throw new InvalidDataException("Driver acima do limite de 16 MiB para hash automático.");using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");}}
        static string ExpandSystemPath(string value) {
            if(string.IsNullOrEmpty(value))return null;
            string path=Environment.ExpandEnvironmentVariables(value).Trim('"');
            string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if(path.StartsWith(@"\??\"))path=path.Substring(4);
            if(path.StartsWith(@"\SystemRoot\",StringComparison.OrdinalIgnoreCase))path=windows+path.Substring(11);
            if(path.StartsWith(@"System32\",StringComparison.OrdinalIgnoreCase))path=Path.Combine(windows,path);
            if(Environment.Is64BitOperatingSystem&&!Environment.Is64BitProcess && path.StartsWith(windows+@"\System32\",StringComparison.OrdinalIgnoreCase))path=windows+@"\Sysnative\"+path.Substring((windows+@"\System32\").Length);
            return path;
        }
    }
    public static class Compatibility {
        public static string FirstTarget(string targets) { return (targets??"").Split('\0')[0]; }
        public static bool AliasMatches(string target,string expected) {
            return !string.IsNullOrEmpty(expected)&&string.Equals(FirstTarget(target),expected,StringComparison.OrdinalIgnoreCase);
        }
        public static bool BlockCycleForOpenError(int error) { return error!=0; }
    }
}
