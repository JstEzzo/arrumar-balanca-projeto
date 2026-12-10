using System;using System.Collections.Generic;using System.Linq;using System.Threading;
namespace RepairApp {
 // A scale that transmits continuously can be mistaken by Windows (serenum) for a serial mouse.
 // The mouse driver then opens the COM port and no other program can read it.
 internal static class SerialMouse {
  const string MouseClass="{4d36e96f-e325-11ce-bfc1-08002be10318}";
  internal static bool Matches(string id,string service,string classGuid){return id!=null&&id.StartsWith(@"SERENUM\",StringComparison.OrdinalIgnoreCase)&&string.Equals(service,"sermouse",StringComparison.OrdinalIgnoreCase)&&string.Equals(classGuid,MouseClass,StringComparison.OrdinalIgnoreCase);}
  static bool Is(string id){string path=Device.EnumPath(id);return Matches(id,Device.Reg(path,"Service"),Device.Reg(path,"ClassGUID"));}
  // Only children of this exact port, and only those that are not already disabled.
  internal static List<string> Find(string portId){return Native.Children(portId).Where(x=>Is(x)&&HardwareInventory.Health(x).Problem!=22).ToList();}
  internal static string UndoCommand(string id){return "pnputil /enable-device \""+id+"\"";}
  internal static void Disable(string portId,string id,Action<string> log){
   log=DiagnosticLog.From(log).Write;
   if(!TrustedStorage.Administrator)throw new UnauthorizedAccessException("Elevação administrativa necessária.");
   if(id.IndexOfAny(new[]{'"','*','?','\r','\n'})>=0||!Find(portId).Contains(id,StringComparer.OrdinalIgnoreCase))throw new InvalidOperationException("O falso mouse não está mais ligado a esta porta. Nada foi alterado.");
   var os=Environment.OSVersion.Version;if(WindowsSupport.NeedsSetupApi(os.Major,os.Minor,os.Build))throw new NotSupportedException("Este Windows é antigo para o desligamento automático. Abra o Gerenciador de Dispositivos, em Mouses, e desabilite o mouse serial: "+id);
   log("Desabilitando somente o falso mouse "+id+". Para desfazer: "+UndoCommand(id));
   var text=new BoundedText();try{OperationDeadline.Run(delegate{DeviceController.PnpUtil(id,false,text.Add);},30000);}finally{if(text.Value.Length>0)log(text.Value);}
   for(int i=0;i<10;i++){if(HardwareInventory.Health(id).Problem==22){log("Falso mouse desabilitado (22).");return;}Thread.Sleep(1000);}
   throw new Exception("O Windows não confirmou o desligamento do falso mouse em 10 segundos.");
  }
 }
}