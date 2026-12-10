using System;using System.Collections.Generic;using System.ComponentModel;using System.Diagnostics;using System.Drawing;using System.Globalization;using System.IO;using System.Linq;using System.Reflection;using System.Runtime.InteropServices;using System.Security.Principal;using System.Text;using System.Text.RegularExpressions;using System.Threading;using System.Threading.Tasks;using System.Windows.Forms;using Microsoft.Win32;using Microsoft.Win32.SafeHandles;
namespace RepairApp {
internal static class Native {
        [StructLayout(LayoutKind.Sequential)] internal struct Dcb {
            public uint Length,Baud,Flags; public ushort Reserved,XonLim,XoffLim;
            public byte ByteSize,Parity,StopBits; public sbyte XonChar,XoffChar,ErrorChar,EofChar,EvtChar; public ushort Reserved1;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct Timeouts { public uint Interval,ReadMultiplier,ReadConstant,WriteMultiplier,WriteConstant; }
        [StructLayout(LayoutKind.Sequential)] internal struct ComStatus { public uint Flags, InQueue, OutQueue; }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true,EntryPoint="CreateFileW")]
        internal static extern SafeFileHandle Open(string name,uint access,uint share,IntPtr sec,uint creation,uint flags,IntPtr template);
        [DllImport("kernel32.dll",SetLastError=true)] internal static extern bool GetCommState(SafeFileHandle h,ref Dcb d);
        [DllImport("kernel32.dll",SetLastError=true)] internal static extern bool SetCommState(SafeFileHandle h,ref Dcb d);
        [DllImport("kernel32.dll",SetLastError=true)] internal static extern bool GetCommTimeouts(SafeFileHandle h,out Timeouts t);
        [DllImport("kernel32.dll",SetLastError=true)] internal static extern bool SetCommTimeouts(SafeFileHandle h,ref Timeouts t);
        [DllImport("kernel32.dll",SetLastError=true)] internal static extern bool ReadFile(SafeFileHandle h,byte[] b,uint n,out uint read,IntPtr ov);
        [DllImport("kernel32.dll",SetLastError=true)] internal static extern bool ClearCommError(SafeFileHandle h,out uint errors,out ComStatus status);
        [DllImport("kernel32.dll",SetLastError=true)] internal static extern bool GetCommModemStatus(SafeFileHandle h,out uint status);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,EntryPoint="CM_Locate_DevNodeW")] internal static extern uint Locate(out uint node,string id,uint flags);
        [DllImport("cfgmgr32.dll")] internal static extern uint CM_Get_DevNode_Status(out uint status,out uint problem,uint node,uint flags);
        [DllImport("cfgmgr32.dll")] internal static extern uint CM_Get_Child(out uint child,uint node,uint flags);
        [DllImport("cfgmgr32.dll")] internal static extern uint CM_Get_Sibling(out uint sibling,uint node,uint flags);
        [DllImport("cfgmgr32.dll")] internal static extern uint CM_Get_Parent(out uint parent,uint node,uint flags);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,EntryPoint="CM_Get_Device_IDW")] internal static extern uint GetId(uint node,StringBuilder id,uint length,uint flags);
        internal static void Check(bool ok, string action) {
            if (ok) return;
            int code = Marshal.GetLastWin32Error();
            throw new Win32Exception(code, action + " | erro " + code + " — " + new Win32Exception(code).Message);
        }
        internal static void CheckConfiguration(uint code,string action){if(code!=0)throw new ConfigurationManagerException(code,action);}
        internal static uint Node(string id) { uint n; uint code=Locate(out n,id,0);CheckConfiguration(code,"Localizar dispositivo: "+id); return n; }
        internal static int Problem(string id) { uint s,p; uint code=CM_Get_DevNode_Status(out s,out p,Node(id),0);if(code!=0)throw new ConfigurationManagerException(code,"Consultar estado do dispositivo"); return (int)p; }
        internal static bool IsRebootPending(string id) {
            uint flags, problem;
            CheckConfiguration(CM_Get_DevNode_Status(out flags, out problem, Node(id), 0),SelectedPort.Text("Consultar a pendência de reinício da COM1"));
            return problem == 14 || (flags & 0x100u) != 0;
        }
        internal static void CheckRebootPending(string id) {
            if (IsRebootPending(id)) {
                throw new RebootPendingException(SelectedPort.Text("O Windows marcou a COM1 como dependente de reinicialização. Salve o trabalho e reinicie este computador."));
            }
        }
        internal static string Id(uint node) { StringBuilder b=new StringBuilder(1024); if(GetId(node,b,1024,0)!=0)throw new Exception("Não foi possível identificar o dispositivo."); return b.ToString(); }
        internal static string Parent(string id) { uint n; if(CM_Get_Parent(out n,Node(id),0)!=0)throw new Exception("Não foi possível confirmar o pai do dispositivo."); return Id(n); }
        internal static List<string> Children(string id) {
            var result=new List<string>(); uint c;
            uint code=CM_Get_Child(out c,Node(id),0);
            if(code==13)return result;
            if(code!=0)throw new Exception("Consulta de dispositivos filhos não disponível. Nenhuma alteração será feita.");
            for(int i=0;i<128;i++) {
                result.Add(Id(c)); uint next; code=CM_Get_Sibling(out next,c,0);
                if(code==13)return result;
                if(code!=0)throw new Exception("Não foi possível verificar todos os dispositivos filhos."); c=next;
            }
            throw new Exception("Quantidade inesperada de dispositivos filhos.");
        }
    }
}
