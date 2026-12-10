param([ValidateSet('anycpu','x86','x64')][string]$Platform='anycpu',[switch]$Tests)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(-not (Test-Path -LiteralPath $compiler)){$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'}
if(-not (Test-Path -LiteralPath $compiler)){throw 'Compilador .NET Framework nao localizado.'}
$out=Join-Path $root ('build\candidate\'+$Platform);New-Item -ItemType Directory -Path $out -Force|Out-Null
$sources=@(Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' -Recurse | Sort-Object FullName | ForEach-Object {$_.FullName})
$refs=@('/reference:System.dll','/reference:System.Core.dll','/reference:System.Drawing.dll','/reference:System.Windows.Forms.dll','/reference:System.ServiceProcess.dll','/reference:System.Runtime.Serialization.dll','/reference:System.Security.dll')
$exe=Join-Path $out ('Arrumar Balan'+[char]0xE7+'a v1.27-rc12.exe')
& $compiler /nologo /utf8output /target:winexe ('/platform:'+$Platform) /optimize+ ('/out:'+$exe) ('/win32icon:'+(Join-Path $root 'assets\balance.ico')) ('/win32manifest:'+(Join-Path $root 'assets\app.manifest')) ('/resource:'+(Join-Path $root 'assets\balance.png')+',balance.png') @refs @sources
if($LASTEXITCODE){throw 'Build candidato falhou.'}
if($Tests){
 $logs=Join-Path $root ('build\testes\'+$Platform);New-Item -ItemType Directory -Path $logs -Force|Out-Null
 $suite=@(@('tests\Unit\TestGuards121.cs','TestGuards121'),@('tests\Unit\TestRepair.cs','Tests'),@('tests\Unit\TestRdp120.cs','TestRdp120'),@('tests\Unit\TestSafety119.cs','TestSafety119'),@('tests\Unit\TestFeedback1191.cs','TestFeedback1191'),@('tests\Integration\TestInterface.cs','TestSimple126'))
 $suite+=,@('tests\Unit\TestJournal.cs','TestJournal')
 $suite+=,@('tests\Unit\TestDeadline.cs','TestDeadline')
 $suite+=,@('tests\Unit\TestProfilesHistoryRdp.cs','TestProfilesHistoryRdp')
 $suite+=,@('tests\Unit\TestMultiportMonitor.cs','TestMultiportMonitor')
 $suite+=,@('tests\Unit\TestReadWait.cs','TestReadWait')
 $suite+=,@('tests\Integration\TestLayout.cs','TestLayout')
 $suite+=,@('tests\Integration\TestJournalProcess.cs','TestJournalProcess')
 $suite+=,@('tests\Unit\TestErrorsParser.cs','TestErrorsParser')
 $suite+=,@('tests\Integration\TestAdvancedLayout.cs','TestAdvancedLayout')
 $suite+=,@('tests\Unit\TestStartupPolicy.cs','TestStartupPolicy')
 $suite+=,@('tests\Unit\TestStorageAcl.cs','TestStorageAcl')
 $suite+=,@('tests\Unit\TestRecoveryContext.cs','TestRecoveryContext')
 $suite+=,@('tests\Unit\TestHistoryStatistics.cs','TestHistoryStatistics')
 $suite+=,@('tests\Unit\TestJournalFaults.cs','TestJournalFaults')
 $suite+=,@('tests\Unit\TestSessionBudget.cs','TestSessionBudget')
 $suite+=,@('tests\Integration\TestDiagnosticsAsync.cs','TestDiagnosticsAsync')
 $suite+=,@('tests\Unit\TestMonitorMessages.cs','TestMonitorMessages')
 $suite+=,@('tests\Unit\TestSerialIoFailures.cs','TestSerialIoFailures')
 $suite+=,@('tests\Integration\TestLayoutOverlap.cs','TestLayoutOverlap')
 $suite+=,@('tests\Integration\TestDiagnosticsActions.cs','TestDiagnosticsActions')
 $suite+=,@('tests\Unit\TestDriverDiagnostics.cs','TestDriverDiagnostics')
 $suite+=,@('tests\Unit\TestMonitorPeer.cs','TestMonitorPeer')
 $suite+=,@('tests\Integration\TestSmallDialogs.cs','TestSmallDialogs')
 $suite+=,@('tests\Unit\TestDiagnosticFaults.cs','TestDiagnosticFaults')
 $suite+=,@('tests\Unit\TestDiagnosticPolicy.cs','TestDiagnosticPolicy')
 $suite+=,@('tests\Unit\TestSerialControlModes.cs','TestSerialControlModes')
 $suite+=,@('tests\Unit\TestWeightImitation.cs','TestWeightImitation')
 $suite+=,@('tests\Unit\TestFcGuide.cs','TestFcGuide')
 $suite+=,@('tests\Unit\TestRawView.cs','TestRawView')
 $suite+=,@('tests\Unit\TestSerialNoTransmit.cs','TestSerialNoTransmit')
 $suite+=,@('tests\Unit\TestRdpCompletion.cs','TestRdpCompletion')
 $suite+=,@('tests\Unit\TestConnectionEvidence.cs','TestConnectionEvidence')
 $suite+=,@('tests\Integration\TestClipboardFailures.cs','TestClipboardFailures')
 $suite+=,@('tests\Unit\TestRestorationStages.cs','TestRestorationStages')
 $suite+=,@('tests\Integration\TestUiNonBlocking.cs','TestUiNonBlocking')
 $suite+=,@('tests\Integration\TestUiDispatcher.cs','TestUiDispatcher')
 $suite+=,@('tests\Unit\TestStartupRecoveryPriority.cs','TestStartupRecoveryPriority')
 $suite+=,@('tests\Unit\TestNativeToolText.cs','TestNativeToolText')
 $suite+=,@('tests\Unit\TestInterruptedCycle.cs','TestInterruptedCycle')
 $suite+=,@('tests\Unit\TestAutoRecovery.cs','TestAutoRecovery')
 $suite+=,@('tests\Integration\TestFlicker.cs','TestFlicker')
 $suite+=,@('tests\Integration\TestResultScreen.cs','TestResultScreen')
 if([Environment]::OSVersion.Version.Major -ge 10 -and [Environment]::OSVersion.Version.Build -ge 14393){$suite+=,@('tests\Integration\TestNativeDpiViewport.cs','TestNativeDpiViewport')}else{Write-Output 'NOT_EXECUTED: TestNativeDpiViewport requer Windows10_1607 ou posterior; nao contabilizar como aprovado.'}
 foreach($test in $suite){$testExe=Join-Path $out ($test[1]+'.exe');& $compiler /nologo /utf8output /target:exe ('/platform:'+$Platform) ('/main:'+$test[1]) ('/out:'+$testExe) ('/win32manifest:'+(Join-Path $root 'assets\app.manifest')) ('/resource:'+(Join-Path $root 'assets\balance.png')+',balance.png') @refs @sources (Join-Path $root $test[0]);if($LASTEXITCODE){throw ('Build do teste falhou: '+$test[1])};$result=& $testExe;$code=$LASTEXITCODE;$result|Set-Content -LiteralPath (Join-Path $logs ($test[1]+'.txt')) -Encoding UTF8;$result|Select-Object -Last 1;if($code){throw ('Teste falhou: '+$test[1])}}
}
Get-FileHash -LiteralPath $exe|Select-Object Path,Hash
