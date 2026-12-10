using System;using System.Collections.Generic;using System.Linq;using System.Reflection;using System.Reflection.Emit;using System.Runtime.InteropServices;using RepairApp;
class TestSerialNoTransmit {
 static readonly string[] Forbidden={"WriteFile","WriteFileEx","TransmitCommChar","EscapeCommFunction","SetCommBreak","ClearCommBreak","PurgeComm","LoadLibrary","LoadLibraryW","LoadLibraryA","GetProcAddress"};
 static readonly Dictionary<short,OpCode> Ops=typeof(OpCodes).GetFields(BindingFlags.Public|BindingFlags.Static).Where(f=>f.FieldType==typeof(OpCode)).Select(f=>(OpCode)f.GetValue(null)).ToDictionary(o=>o.Value);
 static int n;static void Check(bool ok,string name){if(!ok)throw new Exception(name);n++;Console.WriteLine("OK: "+name);}
 static List<string> Inspect(Type type){var result=new List<string>();var flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly;
  foreach(var method in type.GetMethods(flags).Cast<MethodBase>().Concat(type.GetConstructors(flags))){
   var import=method.GetCustomAttributes(typeof(DllImportAttribute),false).Cast<DllImportAttribute>().FirstOrDefault();
   if(import!=null&&Forbidden.Contains(string.IsNullOrEmpty(import.EntryPoint)?method.Name:import.EntryPoint))result.Add("PInvoke:"+method.Name);
   var body=method.GetMethodBody();if(body==null)continue;var bytes=body.GetILAsByteArray();int position=0;
   while(position<bytes.Length){short code=bytes[position++];if(code==0xfe)code=(short)(0xfe00|bytes[position++]);OpCode op;if(!Ops.TryGetValue(code,out op))throw new Exception("Opcode desconhecido");int size;
    switch(op.OperandType){case OperandType.InlineNone:size=0;break;case OperandType.ShortInlineBrTarget:case OperandType.ShortInlineI:case OperandType.ShortInlineVar:size=1;break;case OperandType.InlineVar:size=2;break;case OperandType.InlineI8:case OperandType.InlineR:size=8;break;case OperandType.InlineSwitch:size=4+4*BitConverter.ToInt32(bytes,position);break;default:size=4;break;}
    if(op.OperandType==OperandType.InlineMethod){var info=method as MethodInfo;var called=type.Module.ResolveMethod(BitConverter.ToInt32(bytes,position),type.GetGenericArguments(),info==null?Type.EmptyTypes:info.GetGenericArguments());if(called.DeclaringType!=null&&called.DeclaringType.FullName=="System.IO.Ports.SerialPort"&&(called.Name.StartsWith("Write",StringComparison.Ordinal)||called.Name=="get_BaseStream"))result.Add("ManagedSerial:"+called.Name);}
    position+=size;if(position>bytes.Length)throw new Exception("Operando truncado");
   }
  }return result;
 }
 static void Main(){
  var types=typeof(Native).Assembly.GetTypes().Where(t=>t.Namespace=="RepairApp").ToArray();var violations=types.SelectMany(Inspect).ToArray();Check(violations.Length==0,"tipos do produto sem chamadas de escrita serial, controle explicito de linha ou carregador nativo dinamico proibido");
  Check(Inspect(typeof(FakeWriteFile)).Count==1,"backend simulado com WriteFile e detectado sem executar chamada");
  Check(Inspect(typeof(FakeLineControl)).Count==1,"backend simulado com EscapeCommFunction e detectado sem alterar sinais");
  Check(Inspect(typeof(FakeTransmit)).Count==1,"backend simulado com TransmitCommChar e detectado sem transmitir caractere");
  Check(Inspect(typeof(FakeManagedWrite)).Count==1,"tentativa simulada de SerialPort.Write e detectada no IL sem abrir porta");
  Check(Inspect(typeof(FakeStorageWrite)).Count==0,"gravacao de arquivo nao e confundida com envio serial");
  Check(Inspect(typeof(FakeDynamicNative)).Count==1,"backend com resolucao nativa dinamica exige revisao em vez de escapar do detector");
  Console.WriteLine("PASS: "+n+" verificacoes de nao transmissao; "+types.Length+" tipos inspecionados; fixtures inseguras nunca invocadas. Limite: nao monitora o driver ou efeitos eletricos de abrir/fechar.");
 }
}
class FakeWriteFile {[DllImport("kernel32.dll",EntryPoint="WriteFile")]static extern bool Send();}
class FakeLineControl {[DllImport("kernel32.dll",EntryPoint="EscapeCommFunction")]static extern bool Send();}
class FakeTransmit {[DllImport("kernel32.dll",EntryPoint="TransmitCommChar")]static extern bool Send();}
class FakeDynamicNative {[DllImport("kernel32.dll",EntryPoint="GetProcAddress")]static extern IntPtr Load();}
class FakeManagedWrite {static void Send(System.IO.Ports.SerialPort port){port.Write("NAO_EXECUTAR");}}
class FakeStorageWrite {static void Save(System.IO.Stream stream){stream.Write(new byte[1],0,1);}}
