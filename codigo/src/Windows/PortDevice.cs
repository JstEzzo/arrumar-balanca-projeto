using System;using System.Collections.Generic;using System.ComponentModel;using System.Diagnostics;using System.Drawing;using System.Globalization;using System.IO;using System.Linq;using System.Reflection;using System.Runtime.InteropServices;using System.Security.Principal;using System.Text;using System.Text.RegularExpressions;using System.Threading;using System.Threading.Tasks;using System.Windows.Forms;using Microsoft.Win32;using Microsoft.Win32.SafeHandles;
namespace RepairApp {
internal sealed class Device {
        public string Id,Name; public Dictionary<string,string> Parameters,Map;
        public Dictionary<string,string> OtherStates=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        public bool OtherStatesComplete=true;
        internal static void VerifyUnchanged(IDictionary<string,string> original,IDictionary<string,string> current,string label){
            if(original==null||current==null||original.Count!=current.Count)throw new InvalidOperationException(label+": conjunto alterado; preserve o diário e procure o suporte.");
            foreach(var value in original){string actual;if(!current.TryGetValue(value.Key,out actual)||actual!=value.Value)throw new InvalidOperationException(label+": valor original não confirmado: "+value.Key+". Nenhuma correção automática será feita.");}
        }
        public static Dictionary<string,string> ReadOtherStates(string selected) {
            var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(var port in HardwareInventory.Ports())if(!port.Id.Equals(selected,StringComparison.OrdinalIgnoreCase)){
                try{var h=HardwareInventory.Health(port.Id);result[port.Id]=h.Problem+";"+h.Started+";"+h.RestartPending+";"+h.ConfigFlags;}
                catch{result[port.Id]="consulta indisponível";}
            }return result;
        }
        public static string EnumPath(string id) { return @"SYSTEM\CurrentControlSet\Enum\"+id; }
        public static string ValueString(object value) {
            if(value==null)return "<ausente>";
            if(value is byte[])return Convert.ToBase64String((byte[])value);
            if(value is string[])return string.Join("\0",(string[])value);
            return Convert.ToString(value,CultureInfo.InvariantCulture);
        }
        public static string Reg(string path,string name) { using(var k=Registry.LocalMachine.OpenSubKey(path,false))return k==null?null:Convert.ToString(k.GetValue(name,null),CultureInfo.InvariantCulture); }
        public static Dictionary<string,string> Snapshot(string path) {
            using(var k=Registry.LocalMachine.OpenSubKey(path,false)) {
                if(k==null)throw new Exception("Não foi possível ler os parâmetros da porta.");
                var d=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                foreach(string name in k.GetValueNames())d[name]=k.GetValueKind(name).ToString()+":"+ValueString(k.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames)); return d;
            }
        }
        public static Dictionary<string,string> Mapping() {
            const string path = @"HARDWARE\DEVICEMAP\SERIALCOMM";
            using (var key = Registry.LocalMachine.OpenSubKey(path, false)) {
                if (key == null) return new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                var map = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                foreach (string name in key.GetValueNames()) map[name] = ValueString(key.GetValue(name));
                return map;
            }
        }
        public static string OtherMap(Dictionary<string,string> map) { return string.Join(";",map.Where(x=>!x.Value.Equals(SelectedPort.Text("COM1"),StringComparison.OrdinalIgnoreCase)).OrderBy(x=>x.Key).Select(x=>x.Key+"="+x.Value).ToArray()); }
        public static Device Find(bool allowActiveRead = false) {
            var found=new List<Device>();
            foreach(var port in HardwareInventory.Ports()) {
                if(!string.Equals(port.Port,SelectedPort.Text("COM1"),StringComparison.OrdinalIgnoreCase))continue;
                found.Add(new Device {Id=port.Id,Name=port.Name,Parameters=Snapshot(EnumPath(port.Id)+@"\Device Parameters")});
            }
            if(found.Count!=1)throw new Exception(SelectedPort.Text("É necessária exatamente uma COM1 presente. Encontradas: ")+found.Count+". Nenhum dispositivo foi alterado.");
            var d=found[0];
            if(d.Id.IndexOfAny(new char[]{'"','*','?','\r','\n'})>=0)throw new Exception("Identificador inesperado da porta.");
            if(d.Id.StartsWith("BTH",StringComparison.OrdinalIgnoreCase))throw new Exception(SelectedPort.Text("COM1 Bluetooth não é suportada por esta recuperação."));
            if (!allowActiveRead && Native.Problem(d.Id) != 22) Native.CheckRebootPending(d.Id);
            d.Map=Mapping();
            int mappings = d.Map.Count(x => x.Value.Equals(SelectedPort.Text("COM1"), StringComparison.OrdinalIgnoreCase));
            if (!RecoveryCycle.AcceptInitialMapping(mappings, Native.Problem(d.Id))) {
                throw new Exception(mappings > 1 ? SelectedPort.Text("Mais de uma entrada de COM1 foi encontrada. Procure o suporte.") : SelectedPort.Text("COM1 identificada, mas sem mapeamento ativo e sem código 22. Procure o suporte."));
            }
            if(mappings==1 && Native.Problem(d.Id)==0)d.VerifyAlias();
            try{d.OtherStates=ReadOtherStates(d.Id);d.OtherStatesComplete=!d.OtherStates.Values.Any(x=>x=="consulta indisponível");}catch(Exception){d.OtherStatesComplete=false;}
            return d;
        }
        public void VerifyAlias() {
            string expected=Mapping().Where(x=>x.Value.Equals(SelectedPort.Text("COM1"),StringComparison.OrdinalIgnoreCase)).Select(x=>x.Key).SingleOrDefault();
            string target=HardwareInventory.Com1Target();
            if(!Compatibility.AliasMatches(target,expected))throw new Exception(SelectedPort.Text("O destino COM1 desta sessão (")+target+") difere do dispositivo local ("+expected+"). Pode haver redirecionamento remoto. Nenhuma porta será alterada.");
        }
        public void VerifyAfter() {
            if(!OtherStatesComplete)throw new Exception("Estado original das demais portas não foi confirmado; preservação global não pode ser declarada.");
            if(!string.Equals(Reg(EnumPath(Id)+@"\Device Parameters","PortName"),SelectedPort.Text("COM1"),StringComparison.OrdinalIgnoreCase))throw new Exception(SelectedPort.Text("A numeração COM1 não foi preservada. Procure o suporte."));
            var after=Mapping();
            if(after.Count(x=>x.Value.Equals(SelectedPort.Text("COM1"),StringComparison.OrdinalIgnoreCase))!=1)throw new Exception(SelectedPort.Text("Mapeamento final COM1 inesperado."));
            if(OtherMap(after)!=OtherMap(Map))throw new Exception("Mudança no mapeamento de outra porta foi observada. Nenhuma correção adicional será tentada.");
            var other=ReadOtherStates(Id);
            VerifyUnchanged(OtherStates,other,"Estado das outras portas");
            var p=Snapshot(EnumPath(Id)+@"\Device Parameters");
            VerifyUnchanged(Parameters,p,"Parâmetros persistidos");
            var health=HardwareInventory.Health(Id);
            if(health.Problem!=0||!health.Started)throw new Exception(SelectedPort.Text("COM1 não retornou ao estado iniciado (PnP 0 e DN_STARTED)."));
            VerifyAlias();
        }
    }
}
