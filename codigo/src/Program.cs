using System;using System.Collections.Generic;using System.ComponentModel;using System.Diagnostics;using System.Drawing;using System.Globalization;using System.IO;using System.Linq;using System.Reflection;using System.Runtime.InteropServices;using System.Security.Principal;using System.Text;using System.Text.RegularExpressions;using System.Threading;using System.Threading.Tasks;using System.Windows.Forms;using Microsoft.Win32;using Microsoft.Win32.SafeHandles;
namespace RepairApp {
internal static class Program {
        [STAThread] static void Main(string[] args) {
            if(args.Contains("--service")){System.ServiceProcess.ServiceBase.Run(new Com1HealthService());return;}
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            var profiles=args.Where(x=>x.StartsWith("--profile=",StringComparison.Ordinal)).ToArray();if(profiles.Length>1){MessageBox.Show("Perfil duplicado; nenhuma operação executada.");return;}if(profiles.Length==1)try{SerialProfile.Current=SerialProfile.Decode(profiles[0].Substring(10));SerialProfile.SuppliedByCaller=true;}catch(Exception ex){MessageBox.Show("Perfil inválido: "+ex.Message);return;}
            string port=args.FirstOrDefault(x=>x.StartsWith("--port="));if(port!=null&&!port.Equals("--port=ALL",StringComparison.OrdinalIgnoreCase)){if(!SelectedPort.Valid(port.Substring(7))){MessageBox.Show("Nome de porta inválido. Nenhuma operação executada.");return;}SelectedPort.Set(port.Substring(7));}
            string action=args.FirstOrDefault(x=>x.StartsWith("--action="));if(action!=null)action=action.Substring(9);
            if(!StartupPolicy.ValidAction(action)){MessageBox.Show("Opção de inicialização antiga ou inválida. Nenhuma operação executada. Abra a interface e escolha a ação desejada.");return;}
            // Asks for permission before any window exists; otherwise one window would open, close and open again.
            bool demo=args.Contains("--demo"),asked=args.Contains("--elevated");string notice=null;
            if(StartupPolicy.NeedsPermission(demo,action)&&!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)){
                if(!asked)try{Process.Start(new ProcessStartInfo(Application.ExecutablePath,StartupPolicy.Elevated(args)){UseShellExecute=true,Verb="runas"});return;}catch(Win32Exception){}
                action=null;notice="FALTA A PERMISSÃO DO WINDOWS — nada foi feito. Clique em INICIAR e responda Sim.";
            }
            Application.Run(new MainWindow(demo,action){Notice=notice});
        }
    }
}
