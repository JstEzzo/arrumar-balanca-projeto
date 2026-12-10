# 2 - Como funciona por dentro

Este documento explica como o programa decide o que fazer, como recupera uma porta e quais proteções existem em cada etapa.

[Voltar ao início](<../README.md>)

---

## 2.1 Visão geral

```mermaid
flowchart TD
    A[INICIAR] --> B[Lê as portas, uma por vez, por cerca de 10 s cada]
    B --> C{Recebeu peso válido?}
    C -->|Sim, na COM1| D[Nenhuma porta é desligada. BALANÇA FUNCIONANDO]
    C -->|Sim, em outra porta| D2[Nenhuma porta é desligada. Informa em qual porta está a balança]
    C -->|Em nenhuma| E{A porta da balança é conhecida?}
    E -->|Não| J[Nenhuma porta é desligada. Pede para escolher a porta]
    E -->|Sim| F{Conexão remota ou terminal serial aberto?}
    F -->|Sim| G[Nenhuma porta é desligada. Pede para fechar]
    F -->|Não| H[Identifica a causa e recupera somente essa porta, uma vez]
    H --> I[Lê de novo, restaura a configuração e mostra o resultado]
```

A regra central é: **ler primeiro e só alterar quando a leitura falhar, em uma única porta, no máximo uma vez.**

## 2.2 Leitura da porta

1. A porta é aberta **somente para leitura**, com o perfil escolhido (padrão: 4800 bps, 8 bits, sem paridade, 1 bit de parada).
2. Os sinais DTR e RTS são preservados, e o controle de fluxo fica desligado. **Nenhum byte é enviado.**
3. Cada mensagem recebida é interpretada pelo leitor do formato da BK400: sinal (+ ou −), número, unidade e fim de linha (CR LF), em 18 caracteres.
4. Um peso só é considerado válido quando o formato está correto. Ruído ou texto solto não contam como peso.
5. Na primeira leitura de cada porta, os primeiros 54 bytes são registrados em hexadecimal, para diagnóstico.
6. Ao final, a configuração que a porta tinha antes da leitura é devolvida.

## 2.3 Como a porta da balança é escolhida

| Situação | Decisão |
|---|---|
| Chegou peso na COM1 | Não desliga nada |
| Chegou peso em outra porta | Não desliga nada. Informa a porta e pede para conferir a configuração do Fórmula Certa |
| Nenhum peso, mas já chegou peso antes neste computador | Tenta recuperar somente a porta que funcionou por último |
| Nenhum peso e nenhuma porta conhecida | Não desliga nenhuma. Pede para escolher a porta |

## 2.4 Ciclo de recuperação

Quando é necessário recuperar a porta da balança, o programa segue estas etapas:

1. **Confere de novo**, imediatamente antes de agir, se a conexão remota abriu e se algum terminal serial está aberto. Em qualquer um desses casos, desiste.
2. **Grava a configuração original** da porta em um registro de recuperação protegido, com verificação de integridade.
3. **Procura o "mouse falso".** Uma balança que envia dados continuamente pode ser confundida pelo Windows com um mouse serial, o que bloqueia a porta. Se isso ocorrer, o programa pergunta antes de desativar somente esse dispositivo.
4. **Desliga e religa a porta uma única vez** pelo Windows (PnPUtil ou, nos Windows antigos, a interface de dispositivos), quando a porta está:
   - desligada (código 22);
   - travada pelo driver (códigos 10 ou 43);
   - aberta, mas sem entregar peso.
5. **Confirma** que a porta realmente desligou e religou.
6. **Lê de novo** para verificar se o peso voltou.
7. **Restaura a configuração original** e encerra o registro de recuperação.

Existe um limite de tempo para cada etapa. Se o Windows não responder, a operação é encerrada com segurança, e o registro permite restaurar a porta depois.

## 2.5 Porta com "acesso negado"

Às vezes a porta aparece como funcionando no Windows, mas recusa a abertura. O programa trata assim:

| Situação | O que o programa faz |
|---|---|
| Conexão remota aberta | Não altera nada. Pede para fechar a conexão |
| Terminal serial aberto (TERMINAL, PuTTY, RealTerm etc.) | Não altera nada. Cita o nome do programa e pede para fechá-lo |
| Programa identificado usando a porta | Não altera nada. Mostra o nome do programa |
| Programa que libera a porta em até 5 segundos | Lê de novo, sem religar |
| O Windows registrou falha de hardware nesta porta (evento Serial 45) | Religa a porta uma vez, automaticamente |
| Sem esse registro e sem programa identificado | Pergunta ao usuário. Só religa com a resposta Sim |

## 2.6 Detecção da conexão remota

O programa reconhece os principais clientes de Área de Trabalho Remota que podem levar a porta COM ao servidor:

- Conexão de Área de Trabalho Remota (`mstsc`);
- app Área de Trabalho Remota / Windows App (`msrdc`, `msrdcw`);
- Remote Desktop Connection Manager (RDCMan).

Com qualquer um deles aberto, o programa **nunca desliga uma porta**, porque isso derrubaria a comunicação do Fórmula Certa.

## 2.7 Integração com o Fórmula Certa

O programa não acessa o Fórmula Certa nem o servidor. Ele usa o que se sabe sobre o módulo de balança do sistema para orientar o usuário:

- **Formato da mensagem:** confere se cada peso tem o formato que o Fórmula Certa lê (18 caracteres, sinal + ou −, valor do 2º ao 12º caractere, terminado em CR).
- **Controle de fluxo herdado:** o Fórmula Certa usa a opção "DEFAULT" e herda a configuração que a porta já tem. O programa avisa se a porta estiver esperando sinais de controle (CTS/DSR) ou usando XON/XOFF.
- **Portas acima da COM4:** avisa que a tela de configuração do Fórmula Certa oferece apenas Com1 a Com4.
- **Tara:** o Fórmula Certa envia somente a letra "T" para tarar.
- **Arquivos .rdp:** confere se a conexão remota leva as portas COM ao servidor.
- **Erros 2 e 32:** explica a causa e a solução (veja [Funções do programa](<1 - Funcoes do programa.md>), seção 1.9).

## 2.8 Proteções gerais

| Proteção | Como funciona |
|---|---|
| Nenhum comando para a balança | A porta é aberta apenas para leitura |
| Um ciclo no máximo | Cada execução desliga e religa no máximo uma porta, uma vez |
| Registro de recuperação | A configuração original é gravada antes de qualquer alteração, com verificação de integridade, em pasta com permissões restritas |
| Restauração pendente | Se algo interromper o processo, o programa exige a restauração na próxima abertura antes de qualquer outra ação |
| Permissão de administrador | Solicitada antes de abrir a janela, de forma explícita |
| Histórico sem peso | O histórico registra as operações, mas não guarda valores de peso |
| Diagnóstico sem senha | A leitura de arquivos `.rdp` nunca exibe usuário ou senha |
| Limites de tempo | Cada etapa tem prazo máximo, para o programa nunca ficar travado |

## 2.9 Limites conhecidos

- O nome do programa que prende a porta só é descoberto quando a ferramenta Handle, da Microsoft, está instalada. Nos demais computadores, a pergunta ao usuário é a proteção.
- Quando a porta está travada, as configurações temporárias dela não podem ser lidas. Depois da recuperação, voltam ao padrão do Windows, e cada programa aplica as suas ao abrir a porta.
- Em versões do Windows anteriores ao Windows 10 versão 2004, o "mouse falso" precisa ser desativado manualmente.
- O programa recupera a porta, mas não impede novos travamentos.

[Voltar ao início](<../README.md>)
