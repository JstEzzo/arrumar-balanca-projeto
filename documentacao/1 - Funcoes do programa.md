# 1 - Funções do programa

Este documento descreve todas as telas, opções, botões e mensagens do Arrumar Balança 1.27-rc12.

Todas as imagens foram geradas em modo de demonstração (`--demo`), com dados fictícios.

[Voltar ao início](<../README.md>)

---

## 1.1 Abertura do programa

- O programa pede a **permissão de administrador** do Windows antes de abrir a janela. Ela é necessária para desligar e religar a porta, caso seja preciso.
- Se a permissão for recusada, a janela explica o motivo e não insiste.
- O programa **abre parado**: nenhuma porta é lida ou alterada até o clique em INICIAR.
- Se uma recuperação anterior ficou incompleta (por exemplo, por falta de energia), o botão principal aparece como **RESTAURAR CONFIGURAÇÃO**. Veja a seção 1.8.

![Tela inicial](<../imagens/01_tela_inicial.png>)

## 1.2 Elementos da janela principal

| Elemento | Função |
|---|---|
| **PORTA DA BALANÇA** | "Todas as portas COM" (recomendado) ou uma porta específica (COM1, COM2…) |
| **O QUE VOCÊ QUER FAZER?** | Escolhe o modo de trabalho (seção 1.3) |
| **Linha de perfil** | Mostra a configuração de leitura em uso, por exemplo "BK400 · 4800 / 8N1" |
| **Etapas 1 a 4** | VERIFICAR, DESLIGAR, LIGAR e RECEBER PESO. Cada uma mostra o estado: Aguardando, Conferida, Não necessário, Desligada, Religada, Não realizado ou a quantidade de pesos recebidos. Verde indica sucesso; vermelho, falha |
| **PESO RECEBIDO** | Último peso lido, em letras grandes. Mostra "SEM PESO" quando nada válido chegou |
| **INICIAR** | Começa o modo escolhido. Vira RESTAURAR CONFIGURAÇÃO quando há uma restauração pendente |
| **PARAR** | Interrompe a operação. Se a porta ficar com a configuração alterada, o programa avisa para restaurá-la |
| **Faixa de resultado** | Título e explicação do resultado. Verde: funcionando; amarelo: ação necessária; vermelho: falha |
| **Tabela de portas** | Uma linha por porta: se foi desligada e ligada, o que chegou e o resultado |
| **Mostrar detalhes técnicos** | Abre o registro técnico da operação (seção 1.5) |
| **Configurações** | Perfil de leitura da porta (seção 1.6) |
| **Histórico** | Registro de todas as operações (seção 1.7) |
| **RDP / FC** | Diagnóstico da conexão remota e explicação dos erros do Fórmula Certa (seção 1.9) |

## 1.3 Modos de trabalho

| Modo | O que faz | Quando usar |
|---|---|---|
| **Recuperação automática** (padrão) | Lê primeiro. Só desliga e religa a porta se a leitura falhar, no máximo uma vez e somente na porta da balança | Uso normal nas lojas |
| **Somente receber o peso** | Apenas lê a porta e mostra o peso. Nunca desliga nada | Conferir se a balança está enviando, sem nenhum risco |
| **Recuperar e testar o peso** | Desliga e religa a porta escolhida e depois lê. Com "Todas as portas COM", pede confirmação antes, porque afetaria também as portas de outros equipamentos | Uso técnico, quando já se sabe que a porta está travada |

## 1.4 Resultados, com exemplos

### Balança funcionando

O peso chegou pela COM1. Nenhuma porta foi desligada. A mensagem também orienta sobre os erros 2 e 32 do Fórmula Certa, caso o peso não apareça nele.

![Balança funcionando](<../imagens/02_balanca_funcionando.png>)

### Porta recuperada

A porta não entregava peso. Ela foi desligada e religada uma vez, e o peso voltou. As etapas DESLIGAR e LIGAR aparecem em verde.

![Porta recuperada](<../imagens/03_porta_recuperada.png>)

### Balança em outra porta

O peso chegou pela COM3, e não pela COM1. Nenhuma porta é desligada. O programa pede para conferir se o Fórmula Certa está configurado na mesma porta.

![Balança em outra porta](<../imagens/04_balanca_em_outra_porta.png>)

### Conexão remota aberta

Com a conexão remota aberta, o programa não desliga nenhuma porta, para não interromper o Fórmula Certa. Ele informa onde a balança foi encontrada.

![Conexão remota aberta](<../imagens/05_conexao_remota_aberta.png>)

### Terminal serial aberto (novo na rc12)

Um terminal serial (no exemplo, o TERMINAL.exe) estava prendendo a porta. O programa cita o nome dele, não desliga a porta e não fecha nenhum programa sozinho.

Programas reconhecidos: TERMINAL, PuTTY, RealTerm, HyperTerminal, CoolTerm, Termite e Tera Term.

![Terminal serial aberto](<../imagens/06_terminal_serial_aberto.png>)

### Balança não encontrada

Nenhuma porta entregou peso e não há uma porta conhecida da balança. O programa não desliga nada e pede para escolher a porta.

![Balança não encontrada](<../imagens/07_balanca_nao_encontrada.png>)

### Outras mensagens

| Mensagem | Quando aparece |
|---|---|
| A BALANÇA ESTÁ SE COMUNICANDO, mas com interrupções | Chegaram poucos pesos. Pode indicar que a balança não está no modo de envio contínuo |
| O WINDOWS IDENTIFICOU A BALANÇA COMO UM MOUSE | O Windows confundiu a balança com um mouse serial, o que bloqueia a porta. O programa pergunta antes de desativar esse "mouse falso" |
| A COM*n* ESTÁ COM ACESSO NEGADO | A porta recusa a abertura e o religamento foi recusado pelo usuário |
| A COM*n* CONTINUA OCUPADA | Outro programa voltou a usar a porta logo após a recuperação |
| REINICIE O COMPUTADOR UMA VEZ | O Windows exige reinício para concluir a mudança na porta |
| FALTA RESTAURAR | A configuração original ainda não foi devolvida |
| OPERAÇÃO INTERROMPIDA | O usuário clicou em PARAR |

Quando chega peso, o programa também confere o formato que o Fórmula Certa espera e acrescenta um **AVISO PARA O FÓRMULA CERTA** se encontrar algo diferente, como controle de fluxo herdado, formato fora do padrão ou peso negativo.

## 1.5 Detalhes técnicos

O link **Mostrar detalhes técnicos** abre o registro da operação. Ele mostra:

- os **primeiros 54 bytes recebidos**, em hexadecimal e em texto, com os caracteres de fim de linha visíveis (`<CR>`, `<LF>`), novo na rc12;
- um aviso quando há **bytes com o 8º bit ligado**, o que indica configuração diferente de bits de dados (7 × 8);
- um aviso quando **não há CR** no fim das mensagens, pois o Fórmula Certa precisa dele;
- cada etapa da operação, com data e hora, porta, configuração usada e respostas do Windows.

![Detalhes técnicos](<../imagens/08_detalhes_tecnicos.png>)

## 1.6 Configurações (perfil de leitura)

Define como a porta é lida. **Não altera a balança**, não envia dados e preserva os sinais DTR/RTS.

| Opção | Valores |
|---|---|
| Perfil pronto | "BK400 observado — 4800/8N1" (padrão), "BK400 no manual FC — 4800/7N1" ou "Manual" |
| Velocidade | Em bps, por exemplo 4800 |
| Bits de dados | 7 ou 8 |
| Paridade | Nenhuma, ímpar, par, marca ou espaço |
| Bits de parada | 1, 1,5 ou 2 |
| Tempo de leitura | Segundos de leitura por porta (padrão: 10) |

O perfil fica salvo para o usuário do Windows.

![Configurações](<../imagens/09_configuracoes.png>)

<sub>Observação: desde 07/12/2026, o Fórmula Certa foi configurado em 8 bits em todas as estações. O texto de ajuda desta tela ainda cita a recomendação antiga de 7 bits e será atualizado em uma próxima versão.</sub>

## 1.7 Histórico

Lista todas as operações já feitas no computador, **sem guardar os valores de peso**.

- **Filtros:** porta COM, texto livre e intervalo de datas.
- **Colunas:** data e hora (UTC), porta, etapa, resultado, resultado local e remoto, se a configuração foi restaurada e se é necessário reiniciar.
- **Resumo:** operações finalizadas, ciclos confirmados, leituras com peso, alertas, cancelamentos e reinícios pendentes.
- **Exportar CSV:** gera uma planilha para análise.

O histórico fica em uma pasta do Windows com permissões restritas (`ProgramData\ArrumarBalanca`), para evitar alterações indevidas.

![Histórico](<../imagens/10_historico.png>)

## 1.8 Restauração pendente

Antes de desligar uma porta, o programa grava a configuração original em um **registro de recuperação** protegido. Se o processo for interrompido (programa fechado, falta de energia, travamento do Windows):

- na próxima abertura, o botão INICIAR aparece como **RESTAURAR CONFIGURAÇÃO**;
- o programa mostra a porta e a identificação do dispositivo, para conferência;
- ao clicar, a configuração original é devolvida, e o programa volta ao normal.

## 1.9 RDP / FC: diagnóstico da conexão

Tela **somente de consulta**: não abre nenhuma porta e não altera nada.

| Botão | Função |
|---|---|
| (abertura) | Verifica se há conexão remota aberta, lista as portas COM e lê os arquivos `.rdp` da Área de Trabalho, informando se trazem as portas COM para o servidor (`redirectcomports:i:1`). Usuário e senha nunca são exibidos |
| **Copiar** | Copia o diagnóstico para enviar ao suporte |
| **Exportar diagnóstico** | Salva o diagnóstico em um arquivo `.txt` |
| **Analisar arquivo .rdp** | Analisa um arquivo de conexão escolhido pelo usuário |
| **Explicar erro do FC** | Pede o número do "Error N" exibido pelo Fórmula Certa e explica a causa e a solução |

Erros mais comuns:

- **Error 2:** a porta não existe no computador em que o Fórmula Certa está aberto. Normalmente a conexão remota foi aberta sem a opção **Portas** marcada.
- **Error 32:** a porta já está aberta por outro programa **dentro do servidor**. Desligar e religar a porta do computador não resolve. A ordem indicada é: botão Reconectar da tela de pesagem; fechar e abrir a tela da balança; fechar o Fórmula Certa; por último, fechar e abrir a conexão remota.

![RDP / FC](<../imagens/11_rdp_fc.png>)

## 1.10 Monitor opcional (serviço do Windows)

Há um serviço opcional, `BK400Com1Monitor`, instalado pelo script `codigo\scripts\monitor_servico.ps1`.

- Ele apenas **observa** o estado da porta COM1, inclusive antes do login, e publica esse estado para o programa.
- Não abre a porta, não recebe comandos e não faz recuperação.
- O script confere o código SHA256 do programa antes de instalar e só instala com confirmação.

[Voltar ao início](<../README.md>)
