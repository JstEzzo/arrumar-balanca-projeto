$ErrorActionPreference='Stop'
$root=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$echo=Join-Path $root 'build\tools\EchoArguments.exe'
$echoSource=Join-Path $root 'tools\EchoArguments.cs'
if(-not (Test-Path -LiteralPath $echoSource)){throw 'Fonte da ferramenta de eco ausente no pacote.'}
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(-not (Test-Path -LiteralPath $compiler)){$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'}
New-Item -ItemType Directory -Path (Split-Path $echo -Parent) -Force|Out-Null
& $compiler /nologo /target:exe ('/out:'+$echo) $echoSource
if($LASTEXITCODE){throw 'Compilacao da ferramenta de eco falhou.'}
$tokens=$null;$errors=$null;$source=Join-Path $root 'scripts\monitor_servico.ps1'
$ast=[Management.Automation.Language.Parser]::ParseFile($source,[ref]$tokens,[ref]$errors)
if($errors){throw 'Sintaxe do instalador invalida'}
$function=$ast.Find({param($node) $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq 'Get-MonitorScBinaryPathArgument'},$true)
if(-not $function){throw 'Preparador de argumentos nao localizado'}
. ([scriptblock]::Create($function.Extent.Text))
$name='BK400Com1Monitor';$startMode='demand'
foreach($dest in @('C:\Program Files\ArrumarBalanca\ArrumarBalancaMonitor.exe','D:\Software Corporativo\Filial 01\ArrumarBalancaMonitor.exe',('C:\Aplica'+[char]231+[char]245+'es\ArrumarBalancaMonitor.exe'))){
 $encoded=& $echo create $name binPath= (Get-MonitorScBinaryPathArgument $dest) start= $startMode obj= 'NT AUTHORITY\LocalService' DisplayName= 'Arrumar Balanca - Monitor multiporta'
 $received=@($encoded|ForEach-Object {[Text.Encoding]::Unicode.GetString([Convert]::FromBase64String($_))})
 $expected='"'+$dest+'" --service'
 [pscustomobject]@{Expected=$expected;ReceivedBinaryPath=$received[3];Matches=($expected -ceq $received[3]);Count=$received.Count}|ConvertTo-Json -Compress
 if($expected -cne $received[3] -or $received.Count -ne 10 -or $received[7] -cne 'NT AUTHORITY\LocalService'){throw 'Argumentos nativos divergentes'}
}
'PASS: tres caminhos com espacos/Unicode preservados pelo Windows PowerShell 5.1; eco proprio, nenhum servico consultado ou alterado.'
