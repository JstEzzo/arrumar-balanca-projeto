using System;using System.IO;using System.Runtime.Serialization;
namespace RepairApp {
 [DataContract] internal sealed class SerialProfile {
  [DataMember] public int Schema=1;
  [DataMember] public string Name="BK400 observado / 4800 8N1";
  [DataMember] public int Baud=4800,DataBits=8,Parity=0,StopBits=0,Seconds=10,MaxBytes=65536;
  internal static SerialProfile Current=new SerialProfile();
  internal static bool SuppliedByCaller;
  internal static SerialProfile Decode(string value){if(value==null||value.Length>8192)throw new InvalidDataException("Perfil de inicialização excessivo.");var profile=JsonCodec.Deserialize<SerialProfile>(Convert.FromBase64String(value));if(profile==null)throw new InvalidDataException("Perfil vazio ou nulo.");profile.Validate();return profile;}
  internal SerialProfile Copy(){return (SerialProfile)MemberwiseClone();}
  internal void Validate(){
   if(Schema!=1||Name==null||Name.Length<1||Name.Length>80||Baud<110||Baud>921600||DataBits<5||DataBits>8||Parity<0||Parity>4||StopBits<0||StopBits>2||Seconds<10||Seconds>300||MaxBytes<1024||MaxBytes>4194304)throw new InvalidDataException("Perfil inválido: confira velocidade, bits, paridade, parada e limites.");
   if(StopBits==1&&DataBits!=5||StopBits==2&&DataBits==5)throw new InvalidDataException("Combinação de bits e parada não aceita pelo controle serial do Windows.");
  }
  internal string Description {get{return Name+" · "+Baud+" bps / "+DataBits+" bits / paridade "+Parity+" / stop "+StopBits+" · "+Seconds+" s";}}
  internal static string ConfigPath {get{return TrustedStorage.Administrator?Path.Combine(TrustedStorage.Configuration,"profile.json"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ArrumarBalanca","profile.json");}}
  internal static SerialProfile Load(string path){if(!File.Exists(path))return new SerialProfile();if(Path.GetFullPath(path)==Path.Combine(TrustedStorage.Configuration,"profile.json"))TrustedStorage.EnsureDirectory(TrustedStorage.Configuration,false,false);if(Path.GetFullPath(path)==Path.Combine(TrustedStorage.Configuration,"profile.json"))TrustedStorage.ValidateFile(path,false);if(new FileInfo(path).Length>8192)throw new InvalidDataException("Perfil excede o limite.");var profile=JsonCodec.Deserialize<SerialProfile>(File.ReadAllBytes(path));if(profile==null)throw new InvalidDataException("Perfil vazio ou nulo.");profile.Validate();return profile;}
  internal void Save(string path){Validate();if(Path.GetFullPath(path)==Path.Combine(TrustedStorage.Configuration,"profile.json"))TrustedStorage.EnsureDirectory(TrustedStorage.Configuration,false,true);else Directory.CreateDirectory(Path.GetDirectoryName(path));if(Path.GetFullPath(path)==Path.Combine(TrustedStorage.Configuration,"profile.json")&&File.Exists(path))TrustedStorage.ValidateFile(path,false);string temp=Path.Combine(Path.GetDirectoryName(path),Guid.NewGuid().ToString("N")+".tmp");try{using(var f=Path.GetFullPath(path)==Path.Combine(TrustedStorage.Configuration,"profile.json")?new FileStream(temp,FileMode.CreateNew,System.Security.AccessControl.FileSystemRights.Write,FileShare.None,4096,FileOptions.WriteThrough,TrustedStorage.FileTemplate(false)):new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){byte[] b=JsonCodec.Serialize(this);f.Write(b,0,b.Length);f.Flush(true);}if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}}
 }
}
