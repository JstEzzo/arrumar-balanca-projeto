# Balança de mentira: finge ser uma Gehaka BK400 em modo contínuo.
# Manda o peso pela COM9; o Windows entrega na COM1 (par com0com COM1 <-> COM9).
# Também escuta o outro lado (Fórmula Certa pela conexão remota) e anota:
#  - todo byte que ele mandar (texto e hexadecimal), por exemplo o comando de tara;
#  - os sinais do cabo: quando o outro lado abre a COM1 e liga DTR/RTS, aqui aparecem DSR/CD/CTS;
#  - se o envio travar (ninguém lendo do outro lado).
# Para parar: Ctrl+C.
# Cópia do projeto (pasta codigo/tools). Precisa do par virtual com0com COM1 <-> COM9 instalado.
# Só para teste: NUNCA rode com uma balança de verdade ligada na COM1. O registro vai para a pasta balanca-de-mentira dentro de %TEMP%.
param(
  [string]$Porta = 'COM9',
  [double]$Peso = 123.456,      # peso mostrado, em gramas
  [double]$Variacao = 0.002,    # balança real oscila um pouco; 0 = peso parado
  [int]$Intervalo = 250,        # ms entre mensagens (~4 por segundo, como na BK400 medida)
  [int]$Bits = 8,               # 8 = manual Gehaka (8N1); 7 = cadastro do FC (7N1)
  [int]$Resumo = 30,            # a cada quantos segundos anotar um resumo
  [string]$Registro = (Join-Path $env:TEMP ('balanca-de-mentira\balanca_' + (Get-Date -Format 'yyyyMMdd_HHmmss') + '.log'))
)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force (Split-Path $Registro) | Out-Null
function Anotar($t) { $l = (Get-Date -Format 'HH:mm:ss.fff') + '  ' + $t; $l; for ($i = 0; $i -lt 5; $i++) { try { Add-Content -LiteralPath $Registro -Value $l -Encoding utf8 -ErrorAction Stop; break } catch { Start-Sleep -Milliseconds 50 } } }   # o arquivo pode estar preso por outro programa (OneDrive); tenta de novo e nunca derruba a balança
function Sinais($p) { 'CTS=' + [int]$p.CtsHolding + ' DSR=' + [int]$p.DsrHolding + ' CD=' + [int]$p.CDHolding }

$p = New-Object IO.Ports.SerialPort $Porta, 4800, 'None', $Bits, 'One'
$p.Encoding = [Text.Encoding]::ASCII
$p.WriteTimeout = 500   # sem ninguém escutando, a porta segura a mensagem; aí ela é descartada
$p.Open()
Anotar "Balança de mentira ligada em $Porta, 4800 bps, $Bits bits, sem paridade, 1 stop. Peso base $Peso g."
$sin = Sinais $p
Anotar "Sinais do cabo ao ligar: $sin  (DSR/CD=1: o outro lado abriu a COM1 e ligou DTR; CTS=1: ligou RTS)"
$cmd = ''; $r = New-Object Random
$enviados = 0; $bytes = 0; $travados = 0; $recebidos = 0
$ultimoResumo = Get-Date
try {
  while ($true) {
    $v = $Peso + ($r.NextDouble() * 2 - 1) * $Variacao
    $sinal = if ($v -lt 0) { '-' } else { '+' }
    $texto = [Math]::Abs($v).ToString('0.000', [Globalization.CultureInfo]::InvariantCulture)
    $quadro = $sinal + $texto.PadLeft(10) + ' g   ' + "`r`n"   # 18 bytes, como os quadros medidos na balança real
    try { $p.Write($quadro); $enviados++; $bytes += $quadro.Length }
    catch [TimeoutException] { $p.DiscardOutBuffer(); $travados++ }   # ninguém lendo na COM1

    $n = $p.BytesToRead
    if ($n -gt 0) {
      $buf = New-Object byte[] $n; [void]$p.Read($buf, 0, $n); $recebidos += $n
      Anotar ('RECEBIDO ' + $n + ' byte(s), hex: ' + (($buf | ForEach-Object { $_.ToString('X2') }) -join ' '))
      $cmd += [Text.Encoding]::ASCII.GetString($buf)
      while ($cmd -match "^(.*?)(\r\n|\r|\n)") {
        Anotar ("COMANDO DO OUTRO LADO: [" + $matches[1] + "]")
        $cmd = $cmd.Substring($matches[0].Length)
      }
    }
    $s = Sinais $p
    if ($s -ne $sin) { Anotar "Sinais do cabo mudaram: $sin -> $s"; $sin = $s }
    if (((Get-Date) - $ultimoResumo).TotalSeconds -ge $Resumo) {
      Anotar "Resumo: $enviados pesos enviados ($bytes bytes), $travados descartados (ninguém lendo), $recebidos bytes recebidos. $sin"
      $ultimoResumo = Get-Date
    }
    Start-Sleep -Milliseconds $Intervalo
  }
} finally {
  Anotar "Balança de mentira desligada. Total: $enviados pesos enviados, $travados descartados, $recebidos bytes recebidos."
  $p.Close()
}
