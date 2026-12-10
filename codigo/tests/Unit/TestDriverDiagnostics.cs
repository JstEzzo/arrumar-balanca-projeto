using System;using System.IO;using System.Linq;using System.Collections.Generic;using RepairApp;
class TestDriverDiagnostics {
 static int n;static void Check(bool ok,string message){if(!ok)throw new Exception(message);n++;Console.WriteLine("OK: "+message);}
 static void Main(){var ports=new[]{new PortIdentity{Port="COM1",Id="ACPI\\A",Name="A"},new PortIdentity{Port="COM7",Id="USB\\B",Name="B"}};var seen=new List<string>();
  var output=ConnectionDiagnostics.DriverDetails(ports,delegate(Device d,Action<string> log){seen.Add(d.Id);log("Pacote simulado");});Check(seen.SequenceEqual(new[]{"ACPI\\A","USB\\B"})&&output.Contains("COM7")&&output.Contains("Pacote simulado"),"diagnostico inclui metadados dos drivers da identidade correta");
  seen.Clear();output=ConnectionDiagnostics.DriverDetails(ports,delegate(Device d,Action<string> log){seen.Add(d.Id);if(d.Id.StartsWith("ACPI"))throw new IOException("indisponivel");log("SEGUNDA CONSULTADA");});Check(seen.Count==2&&output.Contains("Consulta de driver incompleta")&&output.Contains("SEGUNDA CONSULTADA"),"falha de uma consulta nao elimina diagnostico das demais portas");
  int count=0;output=ConnectionDiagnostics.DriverDetails(Enumerable.Range(1,20).Select(i=>new PortIdentity{Port="COM"+i,Id="SIM\\"+i,Name="Sim"}),delegate{count++;});Check(count==16&&output.Contains("mais de 16 portas"),"consulta limitada e explicitamente abreviada");
  string file=Path.Combine(Path.GetTempPath(),"BK400_Hash_"+Guid.NewGuid().ToString("N"));try{File.WriteAllText(file,"abc",System.Text.Encoding.ASCII);Check(HardwareInventory.HashDriverFile(file)=="BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD","hash dos bytes preservado em arquivo de teste");using(var f=File.OpenWrite(file))f.SetLength(16777217);bool limited=false;try{HardwareInventory.HashDriverFile(file);}catch(InvalidDataException){limited=true;}Check(limited,"arquivo grande nao e processado integralmente para hash");}finally{if(File.Exists(file))File.Delete(file);}
  Console.WriteLine("PASS: "+n+" consultas de driver simuladas e hashes de arquivos proprios; nenhuma COM acessada.");
 }
}
