using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Runtime.Serialization;using System.Security.AccessControl;using System.Security.Principal;using System.Text;
namespace RepairApp {
 [DataContract] internal sealed class HistoryEvent {
  [DataMember] public int Schema=2;
  [DataMember] public string Operation,Utc,Machine,Version,Port,Instance,Stage,Result,LocalResult,RemoteResult="Não verificado",ErrorOrigin;
  [DataMember] public int ErrorCode,Bytes,Frames;
  [DataMember] public int DiagnosticFailures;
  [DataMember] public double Seconds;
  [DataMember] public bool Restored,RestartPending;
  [DataMember] public bool CycleRequested,CycleConfirmed,ReadAttempted,WeightConfirmed,Cancelled,HasError;
 }
 internal sealed class PersistentHistory {
  internal const int MaxFileBytes=1048576,MaxFiles=10,RetentionDays=30;
  readonly string root;readonly bool protectedLocation,serviceStore;internal PersistentHistory(string path):this(path,false,false){}
  PersistentHistory(string path,bool protect,bool service){root=path;protectedLocation=protect;serviceStore=service;}
  internal static PersistentHistory Production(){bool service=TrustedStorage.LocalService;return new PersistentHistory(service?TrustedStorage.ServiceHistory:TrustedStorage.AppHistory,true,service);}
  internal static HistoryEvent Create(string operation,string port,string id,string stage,string result){return new HistoryEvent{Operation=operation,Utc=DateTime.UtcNow.ToString("o"),Machine=Environment.MachineName,Version=AppVersion.Info,Port=port,Instance=id,Stage=stage,Result=result};}
  internal void Append(HistoryEvent e){
   if(protectedLocation)TrustedStorage.EnsureDirectory(root,serviceStore,true);else Directory.CreateDirectory(root);if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)throw new IOException("Histórico redirecionado; gravação bloqueada.");
   if(!protectedLocation){
   var acl=new DirectorySecurity();acl.SetAccessRuleProtection(true,false);
   foreach(var sid in new[]{WindowsIdentity.GetCurrent().User,new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null),new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null)})acl.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.FullControl,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));Directory.SetAccessControl(root,acl);
   }
   byte[] data=JsonCodec.Serialize(e);if(data.Length>8192)throw new InvalidDataException("Evento excede o limite do histórico.");
   string path=Path.Combine(root,DateTime.UtcNow.ToString("yyyyMMdd")+".jsonl");
   if(protectedLocation&&File.Exists(path))TrustedStorage.ValidateFile(path,serviceStore);
   if(File.Exists(path)&&new FileInfo(path).Length+data.Length+1>MaxFileBytes){string rotated=Path.Combine(root,DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fffffff")+".jsonl");File.Move(path,rotated);}
   using(var f=protectedLocation?new FileStream(path,FileMode.Append,FileSystemRights.AppendData,FileShare.Read,4096,FileOptions.WriteThrough,TrustedStorage.FileTemplate(serviceStore)):new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.Read)){f.Write(data,0,data.Length);f.WriteByte(10);f.Flush(true);}
   Retain();
  }
  void Retain(){var files=new DirectoryInfo(root).GetFiles("*.jsonl").OrderByDescending(f=>f.LastWriteTimeUtc).ToArray();for(int i=0;i<files.Length;i++)if(i>=MaxFiles||files[i].LastWriteTimeUtc<DateTime.UtcNow.AddDays(-RetentionDays))files[i].Delete();}
  internal List<HistoryEvent> Query(DateTime? from,DateTime? to,string port,string search){
   var result=new List<HistoryEvent>();if(!Directory.Exists(root))return result;if(protectedLocation)TrustedStorage.EnsureDirectory(root,serviceStore,false);
   foreach(var file in new DirectoryInfo(root).GetFiles("*.jsonl").OrderByDescending(f=>f.LastWriteTimeUtc).Take(MaxFiles)){
    if(protectedLocation)TrustedStorage.ValidateFile(file.FullName,serviceStore);
    if(file.Length>MaxFileBytes+8192)throw new InvalidDataException("Arquivo de histórico excede o limite; preserve-o para o suporte.");
    using(var stream=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))using(var reader=new StreamReader(stream,Encoding.UTF8)){
     string line;while((line=reader.ReadLine())!=null){if(line.Length>8192)throw new InvalidDataException("Evento de histórico excessivo.");if(line.Length==0)continue;
      HistoryEvent e;try{e=JsonCodec.Deserialize<HistoryEvent>(Encoding.UTF8.GetBytes(line));}catch(Exception ex){throw new InvalidDataException("Histórico contém evento incompleto; a consulta não será apresentada como completa.",ex);}
      DateTime date;if((e.Schema!=1&&e.Schema!=2)||!DateTime.TryParse(e.Utc,null,System.Globalization.DateTimeStyles.RoundtripKind,out date))throw new InvalidDataException("Versão ou horário de evento inválido.");
      if(from.HasValue&&date<from.Value.ToUniversalTime()||to.HasValue&&date>to.Value.ToUniversalTime())continue;if(!string.IsNullOrEmpty(port)&&!string.Equals(e.Port,port,StringComparison.OrdinalIgnoreCase))continue;
      if(!string.IsNullOrEmpty(search)&&((e.Stage??"")+" "+(e.Result??"")+" "+(e.Instance??"")).IndexOf(search,StringComparison.OrdinalIgnoreCase)<0)continue;result.Add(e);if(result.Count>=10000)return result;
     }
    }
   }return result.OrderByDescending(e=>e.Utc,StringComparer.Ordinal).ToList();
  }
  internal static string CsvCell(string value){value=value??"";string probe=value.TrimStart(' ','\t','\r','\n');if(value.Length>0&&("=+-@\t\r\n".IndexOf(value[0])>=0||probe.Length>0&&"=+-@".IndexOf(probe[0])>=0))value="'"+value;return "\""+value.Replace("\"","\"\"")+"\"";}
  internal static void Export(string path,IEnumerable<HistoryEvent> events){using(var writer=new StreamWriter(path,false,new UTF8Encoding(true))){writer.WriteLine("UTC;Computador;Versao;COM;Dispositivo;Etapa;Resultado;Local;Remoto;Restaurado;Reinicio;Segundos;Bytes;Quadros");foreach(var e in events)writer.WriteLine(string.Join(";",new[]{e.Utc,e.Machine,e.Version,e.Port,e.Instance,e.Stage,e.Result,e.LocalResult,e.RemoteResult,e.Restored.ToString(),e.RestartPending.ToString(),e.Seconds.ToString(System.Globalization.CultureInfo.InvariantCulture),e.Bytes.ToString(),e.Frames.ToString()}.Select(CsvCell).ToArray()));}}
 }
}
