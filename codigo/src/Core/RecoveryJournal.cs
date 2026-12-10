using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Collections.Generic;

namespace RepairApp {
 [DataContract] internal sealed class RecoveryRecord {
  [DataMember] public int Schema=2;
  [DataMember] public string Operation,Machine,Port,Instance,Phase,Utc,Dcb,Timeouts;
  [DataMember] public Dictionary<string,string> Parameters,OtherStates;
  [DataMember] public string OtherMap;
 }
 [DataContract] internal sealed class JournalEnvelope {
  [DataMember] public string Payload,Sha256;
 }
 // The checksum detects corruption. Authenticity depends on the restricted directory ACL.
 internal sealed class RecoveryJournal {
  readonly string directory,path; readonly bool protectedLocation;
  internal RecoveryJournal(string root,bool protect){directory=Path.GetFullPath(root);path=Path.Combine(directory,"pending.json");protectedLocation=protect;}
  internal static RecoveryJournal Production(){return new RecoveryJournal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"ArrumarBalanca","Recovery"),true);}
  internal bool ExistsWithoutReading(){if(!Directory.Exists(directory))return false;TrustedStorage.EnsureDirectory(directory,false,false);return Directory.GetFiles(directory,"pending.json").Length!=0;}
  internal static byte[] Serialize<T>(T value){return JsonCodec.Serialize(value);}
  internal static T Deserialize<T>(byte[] value){return JsonCodec.Deserialize<T>(value);}
  static string Hash(byte[] data){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");}
  internal static string Pack<T>(T value) where T:struct {
   int size=Marshal.SizeOf(typeof(T));IntPtr p=Marshal.AllocHGlobal(size);
   try{Marshal.StructureToPtr(value,p,false);var bytes=new byte[size];Marshal.Copy(p,bytes,0,size);return Convert.ToBase64String(bytes);}finally{Marshal.FreeHGlobal(p);}
  }
  internal static T Unpack<T>(string value) where T:struct {
   byte[] bytes=Convert.FromBase64String(value);int size=Marshal.SizeOf(typeof(T));if(bytes.Length!=size)throw new InvalidDataException("Tamanho de configuração inválido no diário.");
   IntPtr p=Marshal.AllocHGlobal(size);try{Marshal.Copy(bytes,0,p,size);return (T)Marshal.PtrToStructure(p,typeof(T));}finally{Marshal.FreeHGlobal(p);}
  }
  void PrepareDirectory(){
   if(protectedLocation)TrustedStorage.EnsureDirectory(directory,false,true);else Directory.CreateDirectory(directory);
  }
  internal RecoveryRecord Load(){
   if(!File.Exists(path))return null;
   if(protectedLocation){
    TrustedStorage.ValidatePrivateFileAcl(File.GetAccessControl(path));
    if((File.GetAttributes(Path.GetDirectoryName(directory))&FileAttributes.ReparsePoint)!=0||(File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Diário redirecionado; operação bloqueada.");
    foreach(FileSystemSecurity acl in new FileSystemSecurity[]{Directory.GetAccessControl(Path.GetDirectoryName(directory)),Directory.GetAccessControl(directory),File.GetAccessControl(path)}){
     var owner=(SecurityIdentifier)acl.GetOwner(typeof(SecurityIdentifier));if(!owner.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid)&&!owner.IsWellKnown(WellKnownSidType.LocalSystemSid))throw new IOException("Proprietário do diário não confiável; procure o suporte.");
     foreach(FileSystemAccessRule rule in acl.GetAccessRules(true,true,typeof(SecurityIdentifier))){
      var sid=(SecurityIdentifier)rule.IdentityReference;var writes=FileSystemRights.Write|FileSystemRights.Delete|FileSystemRights.DeleteSubdirectoriesAndFiles|FileSystemRights.ChangePermissions|FileSystemRights.TakeOwnership;
      if(rule.AccessControlType==AccessControlType.Allow&&(rule.FileSystemRights&writes)!=0&&!sid.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid)&&!sid.IsWellKnown(WellKnownSidType.LocalSystemSid))throw new IOException("Permissões de gravação inseguras no diário; nenhuma restauração solicitada.");
     }
    }
   }
   var info=new FileInfo(path);if(info.Length>32768)throw new InvalidDataException("Diário maior que o limite; nenhuma operação iniciada.");
   try{
    var env=Deserialize<JournalEnvelope>(File.ReadAllBytes(path));var bytes=Convert.FromBase64String(env.Payload);
    if(!string.Equals(Hash(bytes),env.Sha256,StringComparison.Ordinal))throw new InvalidDataException("Integridade do diário não confirmada.");
    var r=Deserialize<RecoveryRecord>(bytes);Validate(r);if(protectedLocation&&(r.Parameters==null||r.OtherStates==null||r.OtherMap==null))throw new InvalidDataException("Contexto original de preservação ausente; suporte necessário.");return r.Phase=="Completed"?null:r;
   }catch(Exception ex){throw new InvalidDataException("Diário de recuperação ilegível ou inválido. Preserve o arquivo e procure o suporte. "+path,ex);}
  }
  static void Validate(RecoveryRecord r){
   Guid operation;DateTime utc;
   if(r==null||r.Schema!=2||!Guid.TryParse(r.Operation,out operation)||!SelectedPort.Valid(r.Port)||string.IsNullOrWhiteSpace(r.Instance)||r.Instance.Length>1024||r.Instance.IndexOf('"')>=0||!DateTime.TryParse(r.Utc,null,System.Globalization.DateTimeStyles.RoundtripKind,out utc)||r.Machine!=Environment.MachineName)throw new InvalidDataException("Identidade ou versão do diário inválida.");
   if(r.Phase!="Prepared"&&r.Phase!="DeviceChanging"&&r.Phase!="DeviceEnabled"&&r.Phase!="SessionChanging"&&r.Phase!="OutcomeUnknown"&&r.Phase!="Completed")throw new InvalidDataException("Etapa desconhecida no diário.");
   if(r.Dcb!=null){var d=Unpack<Native.Dcb>(r.Dcb);Unpack<Native.Timeouts>(r.Timeouts);if(d.Length!=28||d.Baud==0||d.ByteSize<5||d.ByteSize>8||d.Parity>4||d.StopBits>2)throw new InvalidDataException("DCB inválido.");}
   else if(r.Timeouts!=null)throw new InvalidDataException("Snapshot incompleto.");
  }
  internal RecoveryRecord Begin(string port,string id,SerialSessionSnapshot saved){
   return Begin(port,id,saved,null);
  }
  internal RecoveryRecord Begin(string port,string id,SerialSessionSnapshot saved,Device context){
   if(Load()!=null)throw new InvalidOperationException("Há recuperação pendente. Restaure antes de iniciar outra operação.");
   var r=new RecoveryRecord{Operation=Guid.NewGuid().ToString("D"),Machine=Environment.MachineName,Port=port,Instance=id,Phase="Prepared",Utc=DateTime.UtcNow.ToString("o")};
   if(protectedLocation&&(context==null||!context.OtherStatesComplete))throw new InvalidDataException("Contexto original incompleto; nenhuma mudança será solicitada.");
   if(context!=null){if(context.Id!=id)throw new InvalidDataException("Identidade do snapshot divergente.");r.Parameters=new Dictionary<string,string>(context.Parameters,StringComparer.OrdinalIgnoreCase);r.OtherStates=new Dictionary<string,string>(context.OtherStates,StringComparer.OrdinalIgnoreCase);r.OtherMap=Device.OtherMap(context.Map);}
   if(saved!=null){r.Dcb=saved.PackedDcb;r.Timeouts=saved.PackedTimeouts;}
   if(protectedLocation)VerifySavedContext(r,Device.Find(true));
   Write(r);return r;
  }
  internal static void VerifySavedContext(RecoveryRecord r,Device current){
   if(r.Parameters==null||r.OtherStates==null||r.OtherMap==null)throw new InvalidDataException("Contexto original não disponível; a pendência não pode ser liberada automaticamente.");
   if(!string.Equals(r.Instance,current.Id,StringComparison.OrdinalIgnoreCase)||!current.OtherStatesComplete)throw new InvalidOperationException("Identidade ou estado das outras portas não confirmado.");
   Device.VerifyUnchanged(r.Parameters,current.Parameters,"Parâmetros persistidos originais");
   if(Device.OtherMap(current.Map)!=r.OtherMap)throw new InvalidOperationException("Mapeamento de outra porta mudou; a pendência permanece protegida.");
   Device.VerifyUnchanged(r.OtherStates,current.OtherStates,"Estado original das outras portas");
  }
  internal void VerifyForCompletion(RecoveryRecord r){var current=Device.Find(true);VerifySavedContext(r,current);var health=HardwareInventory.Health(current.Id);if(health.Problem!=0||!health.Started)throw new InvalidOperationException("A porta não está iniciada para concluir a restauração.");current.VerifyAlias();}
  internal void Transition(RecoveryRecord r,string phase){r.Phase=phase;r.Utc=DateTime.UtcNow.ToString("o");Write(r);}
  void Write(RecoveryRecord r){
   Validate(r);PrepareDirectory();var payload=Serialize(r);var data=Serialize(new JournalEnvelope{Payload=Convert.ToBase64String(payload),Sha256=Hash(payload)});
   if(data.Length>32768)throw new InvalidDataException("Contexto excede o limite do diário; nenhuma alteração autorizada por esse snapshot.");
   string temp=Path.Combine(directory,Guid.NewGuid().ToString("N")+".tmp");
   try{
    using(var f=protectedLocation?new FileStream(temp,FileMode.CreateNew,FileSystemRights.Write,FileShare.None,4096,FileOptions.WriteThrough,TrustedStorage.PrivateFileTemplate()):new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.WriteThrough)){f.Write(data,0,data.Length);f.Flush(true);}
    if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
    // Read back before the caller can change a device or serial configuration.
    var check=Deserialize<JournalEnvelope>(File.ReadAllBytes(path));if(check.Sha256!=Hash(payload)||check.Payload!=Convert.ToBase64String(payload))throw new IOException("Diário não confirmado após gravação.");
    if(protectedLocation)Load();
   }finally{if(File.Exists(temp))File.Delete(temp);}
  }
  internal SerialSessionSnapshot Snapshot(RecoveryRecord r){return r.Dcb==null?null:SerialSessionSnapshot.FromRecorded(r.Instance,Unpack<Native.Dcb>(r.Dcb),Unpack<Native.Timeouts>(r.Timeouts));}
 }
}
