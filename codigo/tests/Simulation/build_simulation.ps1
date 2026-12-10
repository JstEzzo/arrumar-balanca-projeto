param([Parameter(Mandatory=$true)][string]$Output,[int]$Pairs=2000,[string]$Source,[switch]$BuildOnly)
# Compiles the real engine against SimWindows.cs. Every replacement must match exactly, or the build stops.
$ErrorActionPreference='Stop'
$root=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$src=if($Source){$Source}else{Join-Path $root 'src'}
$gen=Join-Path $Output 'fontes_simuladas'
if(Test-Path -LiteralPath $gen){Remove-Item -LiteralPath $gen -Recurse -Force}
New-Item -ItemType Directory -Force $gen|Out-Null
$files=@{}
foreach($dir in 'Core','Protocols','Serial','Windows'){Get-ChildItem -LiteralPath (Join-Path $src $dir) -Filter *.cs|ForEach-Object{$files["$dir\$($_.Name)"]=[IO.File]::ReadAllText($_.FullName).Replace("`r`n","`n")}}
foreach($one in 'Configuration\SelectedPort.cs','Configuration\SerialProfile.cs','Configuration\StartupPolicy.cs','RDP\RdpPortUse.cs','RDP\ConnectionEvidence.cs'){$files[$one]=[IO.File]::ReadAllText((Join-Path $src $one)).Replace("`r`n","`n")}
$files.Remove('Windows\LegacyDeviceControl.cs')
function Edit-Source([string]$file,[string]$old,[string]$new,[int]$count=1){
 $found=([regex]::Matches($files[$file],[regex]::Escape($old))).Count
 if($found -ne $count){throw "Substituicao inesperada em ${file}: '$old' encontrada $found vez(es), esperado $count."}
 $files[$file]=$files[$file].Replace($old,$new)
}
# Device control, time and RDP query used by the engine
Edit-Source 'Core\RecoveryEngine.cs' 'pnputil.exe' 'SIMULADO_NAO_EXISTE.invalido'
Edit-Source 'Core\RecoveryEngine.cs' 'Thread.Sleep(' 'Sim.Sleep(' 4
Edit-Source 'Core\RecoveryEngine.cs' 'token.WaitHandle.WaitOne(s*1000)' 'Sim.WaitToken(token,s*1000)'
Edit-Source 'Core\RecoveryEngine.cs' 'text.Add);},30000)' 'text.Add);},Sim.DeadlineMs)'
Edit-Source 'Core\RecoveryEngine.cs' 'RdpPortUse.Check(' 'Sim.Rdp('
Edit-Source 'Core\OperationDeadline.cs' 'const string Lease=@"Global\ArrumarBalanca_DeviceCall_127";' 'static string Lease{get{return Sim.Lease;}}'
# Storage goes to a temporary folder; Windows ACL checks are covered by TestStorageAcl
Edit-Source 'Core\TrustedStorage.cs' 'return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"ArrumarBalanca");' 'return Sim.Root;'
Edit-Source 'Core\TrustedStorage.cs' 'return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);' 'return true;'
Edit-Source 'Core\TrustedStorage.cs' 'internal static void EnsureDirectory(string path,bool service,bool create){' 'internal static void EnsureDirectory(string path,bool service,bool create){if(Sim.Root!=null){Directory.CreateDirectory(path);return;}'
Edit-Source 'Core\RecoveryJournal.cs' 'Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"ArrumarBalanca","Recovery")' 'Path.Combine(Sim.Root,"Recovery")'
Edit-Source 'Core\RecoveryJournal.cs' "if(protectedLocation){`n    TrustedStorage.ValidatePrivateFileAcl" "if(Sim.Root==null){`n    TrustedStorage.ValidatePrivateFileAcl"
Edit-Source 'Core\RecoveryJournal.cs' 'using(var f=protectedLocation?' 'using(var f=Sim.Root==null?'
Edit-Source 'Core\RecoveryJournal.cs' 'void Write(RecoveryRecord r){' 'void Write(RecoveryRecord r){Sim.Point("Diario.gravar",true);'
Edit-Source 'Core\RecoveryJournal.cs' 'if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);' 'if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);Sim.Point("Diario.gravado",true);'
Edit-Source 'Core\PersistentHistory.cs' 'internal void Append(HistoryEvent e){' 'internal void Append(HistoryEvent e){if(Sim.Root!=null){Sim.Point("Historico",true);return;}'
# Serial receiver clock
Edit-Source 'Serial\SerialReceiver.cs' 'Stopwatch.StartNew()' 'SimWatch.StartNew()'
Edit-Source 'Serial\SerialReceiver.cs' 'Thread.Sleep(' 'Sim.Sleep('
# Inventory and registry
Edit-Source 'Windows\HardwareInventory.cs' 'public static List<PortIdentity> Ports() {' 'public static List<PortIdentity> Ports() {if(Sim.Root!=null)return Sim.Ports();'
Edit-Source 'Windows\HardwareInventory.cs' 'public static string Com1Target() {' 'public static string Com1Target() {if(Sim.Root!=null)return Sim.Target();'
Edit-Source 'Windows\HardwareInventory.cs' 'public static PortHealth Health(string id) {' 'public static PortHealth Health(string id) {if(Sim.Root!=null)return Sim.Health(id);'
Edit-Source 'Windows\PortDevice.cs' 'public static string Reg(string path,string name) {' 'public static string Reg(string path,string name) {if(Sim.Root!=null)return Sim.Reg(path,name);'
Edit-Source 'Windows\PortDevice.cs' 'public static Dictionary<string,string> Snapshot(string path) {' 'public static Dictionary<string,string> Snapshot(string path) {if(Sim.Root!=null)return Sim.Snapshot(path);'
Edit-Source 'Windows\PortDevice.cs' 'public static Dictionary<string,string> Mapping() {' 'public static Dictionary<string,string> Mapping() {if(Sim.Root!=null)return Sim.Mapping();'
# False mouse: validation and confirmation stay real, only the Windows request is simulated
Edit-Source 'Windows\SerialMouse.cs' 'if(WindowsSupport.NeedsSetupApi(os.Major,os.Minor,os.Build))' 'if(false)'
Edit-Source 'Windows\SerialMouse.cs' 'DeviceController.PnpUtil(id,false,text.Add);},30000)' 'Sim.MouseOff(id);},Sim.DeadlineMs)'
Edit-Source 'Windows\SerialMouse.cs' 'Thread.Sleep(' 'Sim.Sleep('
# SerialLock.cs only reads the event log and is never called by the simulation
# Every native declaration in NativeMethods.cs becomes a call to the simulator
$n='Windows\NativeMethods.cs'
$before=([regex]::Matches($files[$n],'\[DllImport')).Count;if($before -ne 14){throw "NativeMethods.cs mudou: $before declaracoes nativas, esperado 14."}
$files[$n]=[regex]::Replace($files[$n],'(?m)^\s*\[DllImport[^\n]*\n(\s*internal static extern[^\n]*\n)?','')
Edit-Source $n 'internal static class Native {' @'
internal static class Native {
 internal static SafeFileHandle Open(string name,uint access,uint share,IntPtr sec,uint creation,uint flags,IntPtr template){if(share!=0)throw new InvalidOperationException("VIOLACAO: abertura sem exclusividade");return Sim.Open(name);}
 internal static bool GetCommState(SafeFileHandle h,ref Dcb d){return Sim.GetState(ref d);}
 internal static bool SetCommState(SafeFileHandle h,ref Dcb d){return Sim.SetState(ref d);}
 internal static bool GetCommTimeouts(SafeFileHandle h,out Timeouts t){return Sim.GetTimes(out t);}
 internal static bool SetCommTimeouts(SafeFileHandle h,ref Timeouts t){return Sim.SetTimes(ref t);}
 internal static bool ReadFile(SafeFileHandle h,byte[] b,uint n,out uint read,IntPtr ov){return Sim.Read(b,n,out read);}
 internal static bool ClearCommError(SafeFileHandle h,out uint errors,out ComStatus status){return Sim.Clear(out errors,out status);}
 internal static bool GetCommModemStatus(SafeFileHandle h,out uint status){return Sim.Modem(out status);}
 internal static uint Locate(out uint node,string id,uint flags){return Sim.Locate(out node,id);}
 internal static uint CM_Get_DevNode_Status(out uint status,out uint problem,uint node,uint flags){return Sim.Status(out status,out problem,node);}
 internal static uint CM_Get_Child(out uint child,uint node,uint flags){return Sim.Child(out child,node);}
 internal static uint CM_Get_Sibling(out uint sibling,uint node,uint flags){sibling=0;return 13;}
 internal static uint CM_Get_Parent(out uint parent,uint node,uint flags){parent=0;return 13;}
 internal static uint GetId(uint node,StringBuilder id,uint length,uint flags){return Sim.NodeId(node,id);}
'@
if($files[$n].Contains('DllImport')){throw 'Declaracao nativa restante em NativeMethods.cs.'}
$paths=@();foreach($key in $files.Keys){$path=Join-Path $gen ($key.Replace('\','_'));[IO.File]::WriteAllText($path,$files[$key],(New-Object Text.UTF8Encoding($false)));$paths+=$path}
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe';$exe=Join-Path $Output 'SimTests.exe'
& $csc /nologo /utf8output /nowarn:0162 /target:exe /platform:anycpu /optimize+ /debug:pdbonly ('/out:'+$exe) /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.ServiceProcess.dll /reference:System.Runtime.Serialization.dll /reference:System.Security.dll @paths (Join-Path $PSScriptRoot 'SimWindows.cs') (Join-Path $PSScriptRoot 'SimTests.cs')
if($LASTEXITCODE){throw 'Compilacao da simulacao falhou.'}
if(-not $BuildOnly){& $exe $Pairs;exit $LASTEXITCODE}
