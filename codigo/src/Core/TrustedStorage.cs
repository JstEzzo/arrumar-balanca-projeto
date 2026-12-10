using System;using System.IO;using System.Security.AccessControl;using System.Security.Principal;
namespace RepairApp {
 internal static class TrustedStorage {
  internal static string Root {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"ArrumarBalanca");}}
  internal static string AppHistory {get{return Path.Combine(Root,"History","App");}}
  internal static string ServiceHistory {get{return Path.Combine(Root,"History","Service");}}
  internal static string Configuration {get{return Path.Combine(Root,"Configuration");}}
  internal static string Recovery {get{return Path.Combine(Root,"Recovery");}}
  internal static bool Administrator {get{return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);}}
  internal static bool LocalService {get{return WindowsIdentity.GetCurrent().User.IsWellKnown(WellKnownSidType.LocalServiceSid);}}
  static SecurityIdentifier Sid(WellKnownSidType type){return new SecurityIdentifier(type,null);}
  internal static DirectorySecurity Template(bool service){
   var acl=new DirectorySecurity();acl.SetAccessRuleProtection(true,false);acl.SetOwner(Sid(WellKnownSidType.BuiltinAdministratorsSid));
   foreach(var sid in new[]{Sid(WellKnownSidType.BuiltinAdministratorsSid),Sid(WellKnownSidType.LocalSystemSid)})acl.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.FullControl,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
   acl.AddAccessRule(new FileSystemAccessRule(Sid(WellKnownSidType.BuiltinUsersSid),FileSystemRights.ReadAndExecute,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
   acl.AddAccessRule(new FileSystemAccessRule(Sid(WellKnownSidType.LocalServiceSid),FileSystemRights.ReadAndExecute,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
   if(service)acl.AddAccessRule(new FileSystemAccessRule(Sid(WellKnownSidType.LocalServiceSid),FileSystemRights.Modify,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));return acl;
  }
  internal static void ValidateAcl(DirectorySecurity acl,bool service){
   ValidateRules(acl,service,false);
  }
  internal static FileSecurity FileTemplate(bool service){
   var acl=new FileSecurity();acl.SetAccessRuleProtection(true,false);acl.SetOwner(Sid(service?WellKnownSidType.LocalServiceSid:WellKnownSidType.BuiltinAdministratorsSid));
   foreach(var sid in new[]{Sid(WellKnownSidType.BuiltinAdministratorsSid),Sid(WellKnownSidType.LocalSystemSid)})acl.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.FullControl,AccessControlType.Allow));
   foreach(var sid in new[]{Sid(WellKnownSidType.BuiltinUsersSid),Sid(WellKnownSidType.LocalServiceSid)})acl.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.Read,AccessControlType.Allow));
   if(service)acl.AddAccessRule(new FileSystemAccessRule(Sid(WellKnownSidType.LocalServiceSid),FileSystemRights.Modify,AccessControlType.Allow));return acl;
  }
  internal static void ValidateFileAcl(FileSecurity acl,bool service){ValidateRules(acl,service,true);}
  internal static FileSecurity PrivateFileTemplate(){var acl=new FileSecurity();acl.SetAccessRuleProtection(true,false);acl.SetOwner(Sid(WellKnownSidType.BuiltinAdministratorsSid));foreach(var sid in new[]{Sid(WellKnownSidType.BuiltinAdministratorsSid),Sid(WellKnownSidType.LocalSystemSid)})acl.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.FullControl,AccessControlType.Allow));return acl;}
  internal static void ValidatePrivateFileAcl(FileSecurity acl){ValidateFileAcl(acl,false);foreach(FileSystemAccessRule rule in acl.GetAccessRules(true,true,typeof(SecurityIdentifier))){var sid=(SecurityIdentifier)rule.IdentityReference;if(rule.AccessControlType==AccessControlType.Allow&&!sid.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid)&&!sid.IsWellKnown(WellKnownSidType.LocalSystemSid))throw new IOException("O snapshot privado concede acesso a outra identidade; preserve o arquivo para revisão administrativa.");}}
  internal static void ValidateFile(string path,bool service){if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Arquivo protegido redirecionado; acesso bloqueado.");ValidateFileAcl(File.GetAccessControl(path),service);}
  static void ValidateRules(FileSystemSecurity acl,bool service,bool file){
   var owner=(SecurityIdentifier)acl.GetOwner(typeof(SecurityIdentifier));if(!owner.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid)&&!owner.IsWellKnown(WellKnownSidType.LocalSystemSid)&&!(file&&service&&owner.IsWellKnown(WellKnownSidType.LocalServiceSid)))throw new IOException("Proprietário do armazenamento protegido inválido. Nenhum arquivo será gravado.");
   var writes=FileSystemRights.Write|FileSystemRights.Delete|FileSystemRights.DeleteSubdirectoriesAndFiles|FileSystemRights.ChangePermissions|FileSystemRights.TakeOwnership;
   foreach(FileSystemAccessRule rule in acl.GetAccessRules(true,true,typeof(SecurityIdentifier))){var sid=(SecurityIdentifier)rule.IdentityReference;if(rule.AccessControlType==AccessControlType.Allow&&(rule.FileSystemRights&writes)!=0&&!sid.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid)&&!sid.IsWellKnown(WellKnownSidType.LocalSystemSid)&&!(service&&sid.IsWellKnown(WellKnownSidType.LocalServiceSid)))throw new IOException("Pasta protegida permite gravação por identidade não autorizada.");}
  }
  static void One(string path,bool service,bool create){
   if(!Directory.Exists(path)){if(!create)throw new DirectoryNotFoundException(path);if(!Administrator)throw new UnauthorizedAccessException("A pasta protegida deve ser preparada pelo administrador/instalador.");Directory.CreateDirectory(path,Template(service));}
   if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Pasta protegida redirecionada; acesso bloqueado.");ValidateAcl(Directory.GetAccessControl(path),service);
  }
  internal static void EnsureDirectory(string path,bool service,bool create){
   path=Path.GetFullPath(path);if(path!=AppHistory&&path!=ServiceHistory&&path!=Configuration&&path!=Recovery)throw new InvalidOperationException("Destino de armazenamento não autorizado.");
   One(Root,false,create);if(path==AppHistory||path==ServiceHistory)One(Path.Combine(Root,"History"),false,create);One(path,service,create);
  }
 }
}
