$ErrorActionPreference='Stop'
$root=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$script=Join-Path $root 'scripts\monitor_servico.ps1'
$tokens=$null;$errors=$null
$ast=[Management.Automation.Language.Parser]::ParseFile($script,[ref]$tokens,[ref]$errors)
if($errors){throw ($errors.Message -join ' / ')}
$function=$ast.Find({param($node) $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq 'New-MonitorExecutableAcl'},$true)
if(-not $function){throw 'Funcao de permissoes nao localizada'}
# Evaluate only the locally-authored pure function definition, never installer top level.
. ([scriptblock]::Create($function.Extent.Text))
$acl=New-MonitorExecutableAcl
if(-not $acl.AreAccessRulesProtected){throw 'Heranca nao bloqueada'}
if($acl.GetOwner([Security.Principal.SecurityIdentifier]).Value -ne 'S-1-5-32-544'){throw 'Proprietario nao e grupo Administradores'}
$rules=@($acl.GetAccessRules($true,$true,[Security.Principal.SecurityIdentifier]))
$expected=@('S-1-5-32-544','S-1-5-18','S-1-5-32-545','S-1-5-19')
if($rules.Count -ne 4){throw 'Conjunto de identidades inesperado'}
foreach($rule in $rules){
 $sid=$rule.IdentityReference.Value
 if($sid -notin $expected -or $rule.AccessControlType -ne 'Allow'){throw 'Regra inesperada'}
 if($sid -in @('S-1-5-32-545','S-1-5-19')){
  $writes=[Security.AccessControl.FileSystemRights]'Write,Delete,ChangePermissions,TakeOwnership'
  if(($rule.FileSystemRights -band $writes) -ne 0){throw 'Usuario/servico pode modificar executavel'}
  if(($rule.FileSystemRights -band [Security.AccessControl.FileSystemRights]::ReadAndExecute) -ne [Security.AccessControl.FileSystemRights]::ReadAndExecute){throw 'Leitura/execucao nao permitida ao servico'}
 }elseif(($rule.FileSystemRights -band [Security.AccessControl.FileSystemRights]::FullControl) -ne [Security.AccessControl.FileSystemRights]::FullControl){throw 'Administrador/SYSTEM sem controle'}
}
'PASS: politica de ACL do executavel do monitor validada em memoria; nenhum arquivo protegido ou servico foi alterado.'
