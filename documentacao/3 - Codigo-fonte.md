# 3 - Código-fonte

[Voltar ao início](<../README.md>)

---

## 3.1 Tecnologia

| Item | Escolha | Motivo |
|---|---|---|
| Linguagem | C# | Acesso direto às portas seriais e às funções do Windows |
| Interface | Windows Forms | Funciona em qualquer Windows com .NET Framework 4, sem instalação |
| Compilador | `csc.exe` incluído no .NET Framework 4 | Não exige Visual Studio nem pacotes externos |
| Dependências externas | Nenhuma | Menor risco e distribuição em um único `.exe` |
| Formatos gerados | AnyCPU, 32 bits (x86) e 64 bits (x64) | Compatibilidade com todos os computadores das lojas |

O programa tem 54 arquivos de código, com cerca de 250 KB, e 35 arquivos de testes unitários.

## 3.2 Organização das pastas

```
codigo/
├── src/              Código do programa
│   ├── Core/         Decisões, ciclo de recuperação, registro e histórico
│   ├── Serial/       Leitura da porta serial
│   ├── Protocols/    Interpretação do peso da BK400
│   ├── Windows/      Dispositivos do Windows (desligar, religar, mouse falso)
│   ├── RDP/          Conexão remota e arquivos .rdp
│   ├── Services/     Monitor opcional (serviço do Windows)
│   ├── UI/           Janelas
│   └── Configuration/ Perfil de leitura e política de inicialização
├── tests/
│   ├── Unit/         Testes das regras, sem portas reais
│   ├── Integration/  Testes das janelas, sem portas reais
│   ├── Simulation/   Simulador de falhas
│   └── Infrastructure/ Testes dos scripts
├── scripts/          Compilação e instalação do monitor
├── tools/            Balança simulada para testes
└── assets/           Ícone, imagem e manifesto do programa
```

## 3.3 Função de cada arquivo

### Núcleo (`src/Core`)

| Arquivo | Função |
|---|---|
| `AutoRecovery.cs` | **Cérebro do modo automático.** Lê as portas, decide se é preciso recuperar alguma e escreve a mensagem final |
| `RecoveryEngine.cs` | Executa o ciclo de uma porta: grava a configuração, desliga, religa, lê e restaura |
| `RecoveryCycle.cs` | Interpreta os códigos de estado do Windows (22, 10, 43) e confirma o desligamento e o religamento |
| `RecoveryJournal.cs` | Registro de recuperação gravado em disco, com verificação de integridade |
| `RestorationSteps.cs` | Etapas da restauração da configuração original |
| `Detection.cs` | Textos curtos da tabela de portas e das etapas |
| `FcGuide.cs` | Conhecimento sobre o Fórmula Certa: formato esperado, erros 2 e 32, controle de fluxo, tara |
| `PersistentHistory.cs` | Histórico das operações, sem valores de peso |
| `HistoryStatistics.cs` | Resumo do histórico (finalizadas, ciclos, alertas) |
| `TrustedStorage.cs` | Pasta protegida em `ProgramData\ArrumarBalanca`, com permissões restritas |
| `OperationDeadline.cs`, `OperationGuards.cs` | Prazos máximos e proteções para cada etapa |
| `Reliability.cs` | Tratamento de falhas no ciclo (por exemplo, quando o religamento não conclui) e decisão de pedir reinício |
| `SerialFeedback.cs` | Traduz erros de abertura da porta (como acesso negado) em mensagens claras |
| `ErrorDetails.cs`, `DiagnosticLog.cs` | Tratamento de erros e registro técnico |
| `AppVersion.cs`, `JsonCodec.cs`, `RebootPendingException.cs` | Versão, formato JSON e aviso de reinício |

### Leitura e protocolo (`src/Serial`, `src/Protocols`)

| Arquivo | Função |
|---|---|
| `SerialReceiver.cs` | Lê a porta, conta pesos válidos, compara com o formato do Fórmula Certa e gera a visão em HEX |
| `SerialIo.cs` | Abertura da porta somente para leitura, preservando DTR e RTS |
| `ReadWaitControl.cs` | Espera e cancelamento da leitura |
| `ReceiveResult.cs` | Resultado de uma leitura |
| `Bk400Parser.cs` | Interpreta a mensagem da BK400 (sinal, valor, unidade) |
| `WeightFrame.cs`, `LocalWeightAssessment.cs` | Representação e avaliação de cada peso |

### Windows (`src/Windows`)

| Arquivo | Função |
|---|---|
| `PortDevice.cs` | Localiza o dispositivo da porta COM no Windows |
| `HardwareInventory.cs` | Lista as portas e os dispositivos ligados a elas |
| `LegacyDeviceControl.cs` | Desliga e religa dispositivos em Windows sem PnPUtil |
| `PnpResult.cs`, `NativeToolText.cs` | Interpretação das respostas do PnPUtil |
| `SerialMouse.cs` | Detecta o "mouse falso" criado pelo Windows na porta da balança |
| `SerialLock.cs` | Detecta o travamento registrado pelo driver serial (evento 45) |
| `NativeMethods.cs` | Chamadas diretas às funções do Windows |

### Conexão remota (`src/RDP`)

| Arquivo | Função |
|---|---|
| `RdpPortUse.cs` | Detecta conexão remota aberta e terminais seriais abertos |
| `ConnectionDiagnostics.cs` | Diagnóstico da tela RDP / FC |
| `FcRdp.cs` | Lê os arquivos `.rdp` e verifica se trazem as portas COM |
| `ConnectionEvidence.cs` | Separa o que foi observado localmente do que depende do servidor |

### Janelas (`src/UI`) e configuração (`src/Configuration`)

| Arquivo | Função |
|---|---|
| `MainWindow.cs` | Janela principal |
| `ProfileDialog.cs` | Tela Configurações |
| `HistoryDialog.cs` | Tela Histórico |
| `DiagnosticsDialog.cs` | Tela RDP / FC |
| `ResponsiveLayout.cs`, `WindowViewport.cs` | Ajuste da janela a diferentes tamanhos e escalas de tela, sem tremor |
| `UiDispatcher.cs`, `ClipboardMessages.cs` | Atualização segura da tela e mensagens de cópia |
| `SerialProfile.cs` | Perfil de leitura (velocidade, bits, paridade) |
| `StartupPolicy.cs` | Permissão de administrador e restauração pendente na abertura |
| `SelectedPort.cs` | Porta escolhida pelo usuário |

### Monitor opcional (`src/Services`)

| Arquivo | Função |
|---|---|
| `PortMonitorService.cs` | Serviço `BK400Com1Monitor`: observa a COM1 sem abri-la |
| `MonitorPeer.cs`, `MonitorChanges.cs` | Comunicação de mão única entre o serviço e o programa |

## 3.4 Como compilar

Não é necessário instalar o Visual Studio. Na pasta do projeto, no PowerShell:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File codigo\scripts\build.ps1 -Platform anycpu -Tests
```

- Também aceita `-Platform x86` e `-Platform x64`.
- O programa é gerado em `codigo\build\candidate\<formato>`.
- Com `-Tests`, os 49 grupos de testes são executados em seguida.
- Para abrir em modo de demonstração, sem usar portas reais: `"Arrumar Balança v1.27-rc12.exe" --demo`.

**Simulador de falhas** (cerca de 10 minutos):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File codigo\tests\Simulation\build_simulation.ps1 -Output <pasta temporária> -Pairs 2000
```

Esses comandos não acessam portas reais.

## 3.5 Testes automáticos no GitHub

A cada alteração na pasta `codigo`, o GitHub Actions (`.github/workflows/testes.yml`) compila o programa em um Windows limpo, executa todos os testes e guarda o programa e os registros gerados.

## 3.6 Como gerar uma nova versão

1. Alterar o número em `codigo\src\Properties\AssemblyInfo.cs`.
2. Alterar o nome do arquivo em `codigo\scripts\build.ps1`.
3. Compilar com `-Tests` nos três formatos e conferir que todos os testes passaram.

[Voltar ao início](<../README.md>)
