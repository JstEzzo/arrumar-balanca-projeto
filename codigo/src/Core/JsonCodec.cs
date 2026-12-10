using System.IO;using System.Runtime.Serialization.Json;
namespace RepairApp {
 internal static class JsonCodec {
  internal static byte[] Serialize<T>(T value){using(var s=new MemoryStream()){new DataContractJsonSerializer(typeof(T)).WriteObject(s,value);return s.ToArray();}}
  internal static T Deserialize<T>(byte[] value){using(var s=new MemoryStream(value)){return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(s);}}
 }
}
