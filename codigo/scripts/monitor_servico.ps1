[CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
param([Parameter(Mandatory=$true)][ValidateSet('Instalar','Remover','Consultar')][string]$Acao,[switch]$Iniciar,[ValidateSet('Manual','Automatico')][string]$Inicio='Manual',[ValidatePattern('^[A-Fa-f0-9]{64}$')][string]$Sha256Esperado)
$ErrorActionPreference='Stop'
$name='BK400Com1Monitor'
$target=Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'ArrumarBalanca'
$sc=Join-Path ([Environment]::SystemDirectory) 'sc.exe'
$root=Split-Path $PSScriptRoot -Parent
# Same version that build.ps1 generates, so the script never points at an old candidate (it was fixed at rc3 until rc10).
$buildVersion=Select-String -LiteralPath (Join-Path $PSScriptRoot 'build.ps1') -Pattern "a v([0-9][0-9A-Za-z.\-]*)\.exe'" | Select-Object -First 1
if(-not $buildVersion){throw 'Versao atual nao encontrada em build.ps1; nenhuma acao executada.'}
$fileName='Arrumar Balan'+[char]0xE7+'a v'+$buildVersion.Matches[0].Groups[1].Value+'.exe'
$source=Join-Path $root ('build\candidate\anycpu\'+$fileName)
if(-not (Test-Path -LiteralPath $source)){$source=Join-Path $root $fileName}
$dest=Join-Path $target 'ArrumarBalancaMonitor.exe'
if($Acao -eq 'Consultar'){Get-Service -Name $name -ErrorAction SilentlyContinue;return}
if(-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Abra como administrador somente apos autorizar a instalacao ou remocao do monitor.'}
function Prepare-ProtectedFolder([string]$Folder,[bool]$ServiceWritable){
 $admin=[Security.Principal.SecurityIdentifier]::new('S-1-5-32-544');$system=[Security.Principal.SecurityIdentifier]::new('S-1-5-18');$users=[Security.Principal.SecurityIdentifier]::new('S-1-5-32-545');$localService=[Security.Principal.SecurityIdentifier]::new('S-1-5-19')
 if(-not (Test-Path -LiteralPath $Folder)){
  $acl=[Security.AccessControl.DirectorySecurity]::new();$acl.SetAccessRuleProtection($true,$false);$acl.SetOwner($admin)
  foreach($sid in @($admin,$system)){$acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($sid,[Security.AccessControl.FileSystemRights]::FullControl,[Security.AccessControl.InheritanceFlags]'ContainerInherit,ObjectInherit',[Security.AccessControl.PropagationFlags]::None,[Security.AccessControl.AccessControlType]::Allow))}
  $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($users,[Security.AccessControl.FileSystemRights]::ReadAndExecute,[Security.AccessControl.InheritanceFlags]'ContainerInherit,ObjectInherit',[Security.AccessControl.PropagationFlags]::None,[Security.AccessControl.AccessControlType]::Allow))
  $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($localService,[Security.AccessControl.FileSystemRights]::ReadAndExecute,[Security.AccessControl.InheritanceFlags]'ContainerInherit,ObjectInherit',[Security.AccessControl.PropagationFlags]::None,[Security.AccessControl.AccessControlType]::Allow))
  if($ServiceWritable){$acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($localService,[Security.AccessControl.FileSystemRights]::Modify,[Security.AccessControl.InheritanceFlags]'ContainerInherit,ObjectInherit',[Security.AccessControl.PropagationFlags]::None,[Security.AccessControl.AccessControlType]::Allow))}
  [void][IO.Directory]::CreateDirectory($Folder,$acl)
 }
 if((Get-Item -LiteralPath $Folder).Attributes -band [IO.FileAttributes]::ReparsePoint){throw ('Pasta redirecionada: '+$Folder)}
 $actual=[IO.Directory]::GetAccessControl($Folder);$owner=$actual.GetOwner([Security.Principal.SecurityIdentifier]).Value
 if($owner -notin @('S-1-5-32-544','S-1-5-18')){throw ('Proprietario inesperado; pasta nao modificada: '+$Folder)}
 $writes=[Security.AccessControl.FileSystemRights]'Write,Delete,DeleteSubdirectoriesAndFiles,ChangePermissions,TakeOwnership'
 foreach($rule in $actual.GetAccessRules($true,$true,[Security.Principal.SecurityIdentifier])){if($rule.AccessControlType -eq 'Allow' -and ($rule.FileSystemRights -band $writes) -ne 0 -and $rule.IdentityReference.Value -notin @('S-1-5-32-544','S-1-5-18') -and -not ($ServiceWritable -and $rule.IdentityReference.Value -eq 'S-1-5-19')){throw ('Permissoes de escrita inseguras; pasta nao modificada: '+$Folder)}}
}
function New-MonitorExecutableAcl {
 $acl=[Security.AccessControl.FileSecurity]::new();$acl.SetAccessRuleProtection($true,$false);$acl.SetOwner([Security.Principal.SecurityIdentifier]::new('S-1-5-32-544'))
 foreach($sid in @('S-1-5-32-544','S-1-5-18')){$acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new([Security.Principal.SecurityIdentifier]::new($sid),[Security.AccessControl.FileSystemRights]::FullControl,[Security.AccessControl.AccessControlType]::Allow))}
 foreach($sid in @('S-1-5-32-545','S-1-5-19')){$acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new([Security.Principal.SecurityIdentifier]::new($sid),[Security.AccessControl.FileSystemRights]::ReadAndExecute,[Security.AccessControl.AccessControlType]::Allow))}
 return $acl
}
function Get-MonitorScBinaryPathArgument([string]$Path){
 # Windows PowerShell 5.1 must preserve the quotes inside the native argument.
 return '\"'+$Path+'\" --service'
}
if($Acao -eq 'Instalar'){
 if($PSVersionTable.PSEdition -eq 'Core' -or $PSVersionTable.PSVersion.Major -lt 5){throw 'Para instalar use Windows PowerShell 5.1 com politica corporativa permitida; nenhuma politica sera alterada pelo script.'}
 if(Get-Service -Name $name -ErrorAction SilentlyContinue){throw 'Servico existente: nao sera substituido automaticamente. Registre sua versao e prepare rollback antes de migrar.'}
 if(-not (Test-Path -LiteralPath $source)){throw ('Candidato nao localizado: '+$source)}
 if(-not $Sha256Esperado){throw 'Informe -Sha256Esperado obtido do pacote revisado pela equipe responsavel. Nenhum arquivo sera instalado sem conferir a identidade.'}
 $inputStream=[IO.FileStream]::new($source,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::Read)
 try{
  if($inputStream.Length -gt 67108864){throw 'Executavel acima do limite de 64 MiB; nenhuma copia executada.'}
  $sourceBytes=New-Object byte[] ([int]$inputStream.Length);$offset=0
  while($offset -lt $sourceBytes.Length){$read=$inputStream.Read($sourceBytes,$offset,$sourceBytes.Length-$offset);if($read -eq 0){throw 'Origem truncada durante leitura; nenhuma instalacao.'};$offset+=$read}
 }finally{$inputStream.Dispose()}
 $sha=[Security.Cryptography.SHA256]::Create();try{$actualHash=[BitConverter]::ToString($sha.ComputeHash($sourceBytes)).Replace('-','')}finally{$sha.Dispose()}
 if($actualHash -ine $Sha256Esperado){throw 'Hash da origem diverge do aprovado; nenhuma instalacao executada.'}
 Write-Output 'Este monitor consulta todas as portas; nao abre COM, nao recebe peso, nao limpa comunicacao nem recupera automaticamente. Inicia antes do login se autorizado.'
 if($PSCmdlet.ShouldProcess($dest,('Copiar candidato e registrar servico como LocalService; inicio '+$Inicio))){
  if((Test-Path -LiteralPath $target) -and ((Get-Item -LiteralPath $target).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Pasta de destino redirecionada; nenhuma copia executada.'}
  Prepare-ProtectedFolder $target $false
  if(Test-Path -LiteralPath $dest){
   if((Get-Item -LiteralPath $dest).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Executavel de destino redirecionado; nenhuma copia executada.'}
   $existingAcl=Get-Acl -LiteralPath $dest;$owner=$existingAcl.GetOwner([Security.Principal.SecurityIdentifier]).Value
   if($owner -notin @('S-1-5-32-544','S-1-5-18')){throw 'Executavel existente com proprietario inesperado; nao sera substituido.'}
   $writes=[Security.AccessControl.FileSystemRights]'Write,Delete,ChangePermissions,TakeOwnership'
   foreach($rule in $existingAcl.GetAccessRules($true,$true,[Security.Principal.SecurityIdentifier])){if($rule.AccessControlType -eq 'Allow' -and ($rule.FileSystemRights -band $writes) -ne 0 -and $rule.IdentityReference.Value -notin @('S-1-5-32-544','S-1-5-18')){throw 'Executavel existente permite escrita insegura; nenhuma substituicao.'}}
  }
  $fileAcl=New-MonitorExecutableAcl
  $staged=Join-Path $target ([Guid]::NewGuid().ToString('N')+'.tmp')
  try{
   $stream=[IO.FileStream]::new($staged,[IO.FileMode]::CreateNew,[Security.AccessControl.FileSystemRights]::Write,[IO.FileShare]::None,4096,[IO.FileOptions]::WriteThrough,$fileAcl)
   try{$stream.Write($sourceBytes,0,$sourceBytes.Length);$stream.Flush($true)}finally{$stream.Dispose()}
   if(Test-Path -LiteralPath $dest){[IO.File]::Replace($staged,$dest,$null)}else{[IO.File]::Move($staged,$dest)}
  }finally{if(Test-Path -LiteralPath $staged){Remove-Item -LiteralPath $staged}}
  if((Get-FileHash -LiteralPath $dest).Hash -ine $Sha256Esperado){throw 'Copia divergente; servico nao registrado.'}
  $startMode=if($Inicio -eq 'Automatico'){'auto'}else{'demand'}
  $dataRoot=Join-Path ([Environment]::GetFolderPath('CommonApplicationData')) 'ArrumarBalanca'
  Prepare-ProtectedFolder $dataRoot $false
  Prepare-ProtectedFolder (Join-Path $dataRoot 'History') $false
  Prepare-ProtectedFolder (Join-Path $dataRoot 'History\App') $false
  Prepare-ProtectedFolder (Join-Path $dataRoot 'History\Service') $true
  & $sc create $name binPath= (Get-MonitorScBinaryPathArgument $dest) start= $startMode obj= 'NT AUTHORITY\LocalService' DisplayName= 'Arrumar Balanca - Monitor multiporta'
  if($LASTEXITCODE){throw 'Windows recusou o registro; confira a copia antes de remover arquivos.'}
  $registered=Get-CimInstance Win32_Service -Filter "Name='BK400Com1Monitor'"
  $expectedPath='"'+$dest+'" --service'
  $expectedMode=if($Inicio -eq 'Automatico'){'Auto'}else{'Manual'}
  if(-not $registered -or $registered.PathName -cne $expectedPath -or $registered.StartName -ine 'NT AUTHORITY\LocalService' -or $registered.StartMode -ne $expectedMode){throw 'Registro do monitor divergente do caminho/conta/inicio autorizados; nao sera iniciado. Preserve o estado para revisao antes de repetir.'}
  & $sc description $name 'Monitor de metadados PnP. Nao reinicia portas e nao disputa a leitura com FC/RDP.'
  if($LASTEXITCODE){throw 'Descricao do monitor nao confirmada; nenhum inicio foi solicitado.'}
  if($Iniciar){Start-Service -Name $name}
  Write-Output ('Arquivo instalado: '+$dest)
 }
}else{
 $service=Get-CimInstance Win32_Service -Filter "Name='BK400Com1Monitor'"
 if(-not $service){Write-Output 'Servico nao instalado.';return}
 if($service.PathName -ne ('"'+$dest+'" --service')){throw 'Caminho do servico difere do esperado. Nenhum processo ou arquivo sera removido.'}
 if($PSCmdlet.ShouldProcess($name,'Parar e remover apenas o monitor; preservar diario, historico e arquivos para rollback')){
  Stop-Service -Name $name
  & $sc delete $name
  if($LASTEXITCODE){throw 'Remocao do registro nao confirmada.'}
  Write-Output ('Registro removido. Arquivo preservado para rollback: '+$dest)
 }
}
