# Arrumar Balança

Programa para Windows que **restabelece a comunicação da balança Gehaka BK400 com o computador** quando a porta serial (COM) trava. É destinado aos computadores que usam a balança no sistema **Fórmula Certa**, acessado por conexão remota (Área de Trabalho Remota).

| | |
|---|---|
| **Versão atual** | 1.27-rc12, de 08/12/2026 (versão de testes) |
| **Última versão estável** | 1.26 |
| **Linguagem** | C# com Windows Forms, .NET Framework 4 |
| **Instalação** | Não é necessária: é um único arquivo `.exe` |
| **Autor** | Enzo |

![Tela do programa depois de verificar as portas](<imagens/02_balanca_funcionando.png>)

<sub>Todas as imagens deste documento foram geradas em modo de demonstração, com dados fictícios. Nenhuma porta real foi usada.</sub>

## Download

**[Baixar o Arrumar Balança 1.27-rc12](https://github.com/JstEzzo/arrumar-balanca-projeto/releases/tag/v1.27.0-rc.12)**: abra a página e clique em `ArrumarBalanca-v1.27-rc12.exe`, em *Assets*. Não é necessário instalar.

- Código de conferência (SHA256): `1C9B724F9463BEC9E006B305B048D8C04854E832CBE32C478752B8B010AC6680`
- Todas as versões publicadas ficam em [Releases](https://github.com/JstEzzo/arrumar-balanca-projeto/releases).

---

## 1. O problema

A balança BK400 envia o peso continuamente por um cabo serial ligado à porta COM do computador. O Fórmula Certa roda em um servidor e recebe essa porta pela conexão remota.

Com frequência, a porta **trava**: o Fórmula Certa deixa de mostrar o peso ou exibe mensagens como "Error 2" ou "Error 32". Até agora, a solução era reiniciar o computador ou desligar e religar a porta manualmente no Gerenciador de Dispositivos. Isso exige conhecimento técnico e interrompe o atendimento.

## 2. A solução

O Arrumar Balança faz esse diagnóstico e essa correção **com um clique**, sempre na ordem mais segura:

1. **Lê** as portas COM, uma por vez, e verifica se chega peso válido.
2. Se a balança já está funcionando, **não altera nada** e apenas informa o resultado.
3. Se a porta da balança está travada, **desliga e religa somente essa porta, uma única vez**, e lê de novo.
4. Ao final, **restaura a configuração original** da porta e explica o resultado em linguagem simples.

O programa **nunca envia comandos para a balança**: ele apenas escuta. Assim, não há risco de tarar, zerar ou descalibrar o equipamento.

## 3. Como usar

1. Feche a conexão remota do Fórmula Certa.
2. Abra o programa e aceite a permissão de administrador do Windows. Nenhuma ação é executada antes do botão INICIAR.
3. Mantenha **Todas as portas COM** e **Recuperação automática** selecionados.
4. Clique em **INICIAR** e aguarde cerca de 10 segundos por porta.
5. Leia o resultado e abra o Fórmula Certa novamente.

![Tela inicial](<imagens/01_tela_inicial.png>)

## 4. Resultados possíveis

| Mensagem | Significado | O que fazer |
|---|---|---|
| **BALANÇA FUNCIONANDO NESTE COMPUTADOR** | O peso chegou. Nenhuma alteração foi necessária | Se o peso não aparecer no Fórmula Certa, a causa está na conexão remota ou no servidor |
| **PORTA RECUPERADA** | A porta estava travada e foi desligada e religada; o peso voltou | Abrir o Fórmula Certa novamente |
| **A balança está na COM*n*** | O peso chegou por outra porta que não a COM1 | Conferir se o Fórmula Certa está configurado nessa porta |
| **A CONEXÃO REMOTA ESTÁ USANDO A COM*n*** | A porta está em uso pelo Fórmula Certa | Fechar a conexão e clicar em INICIAR |
| **OUTRO PROGRAMA ESTÁ USANDO A COM*n*** | Um programa (por exemplo, um terminal serial) prende a porta. O nome dele aparece na mensagem | Fechar o programa citado e clicar em INICIAR |
| **BALANÇA NÃO ENCONTRADA** | Nenhuma porta entregou peso | Escolher a porta da balança na lista |
| **A BALANÇA NÃO ENVIOU DADOS** | A porta abre, mas não chega nada | Verificar se a balança está ligada, o cabo e o modo de envio contínuo |
| **REINICIE O COMPUTADOR UMA VEZ** | O Windows só conclui a mudança após reiniciar | Salvar o trabalho e reiniciar |
| **FALTA RESTAURAR** | A configuração original ainda não foi devolvida | Clicar em RESTAURAR CONFIGURAÇÃO |

Exemplos de cada tela estão em [Funções do programa](<documentacao/1 - Funcoes do programa.md>).

## 5. Regras de segurança do modo automático

- Nunca desliga uma porta que esteja entregando peso.
- Nunca desliga uma porta com a conexão remota aberta (Conexão de Área de Trabalho Remota, app Área de Trabalho Remota / Windows App ou RDCMan).
- Nunca desliga uma porta presa por outro programa, como um terminal serial.
- Desliga e religa no máximo uma vez, e somente a porta da balança.
- Nunca envia comandos para a balança.
- Registra a configuração da porta antes de qualquer alteração e a restaura ao final, mesmo que o programa seja fechado ou o computador desligue no meio do processo.

## 6. Documentação completa

| Documento | Conteúdo |
|---|---|
| [1 - Funções do programa](<documentacao/1 - Funcoes do programa.md>) | Todas as telas, botões, modos e mensagens, com imagens |
| [2 - Como funciona por dentro](<documentacao/2 - Como funciona por dentro.md>) | Fluxo de decisão, ciclo de recuperação, proteções e integração com o Fórmula Certa |
| [3 - Código-fonte](<documentacao/3 - Codigo-fonte.md>) | Organização do código, função de cada arquivo, compilação e testes automáticos |
| [4 - Testes e resultados](<documentacao/4 - Testes e resultados.md>) | Testes automáticos, simulador de falhas e testes com a balança real |
| [5 - Histórico de versões](<documentacao/5 - Historico de versoes.md>) | Evolução da 1.26 à 1.27-rc12 |

## 7. Situação atual

- **Testado:** 49 grupos de testes automáticos aprovados em 32 bits, 64 bits e AnyCPU; simulador de falhas com mais de 11.800 execuções sem nenhuma violação das regras de segurança; leitura e recuperação da porta com a balança real em um computador de testes.
- **Pendente:** confirmação completa dentro do Fórmula Certa com a balança real, uso em outros computadores e com adaptador USB–serial, e observação de um travamento natural sendo corrigido.
- **Limite conhecido:** o programa recupera a porta, mas não impede novos travamentos. A causa dos travamentos ainda está sendo investigada.
- **Assinatura digital:** o programa ainda não é assinado. O Windows ou o antivírus pode exibir um aviso. Nesse caso, não desative o antivírus: procure a equipe de TI.

## 8. Conteúdo desta pasta

| Pasta | Conteúdo |
|---|---|
| `programa` | `Arrumar Balança v1.27-rc12.exe`, o mesmo arquivo da [release](https://github.com/JstEzzo/arrumar-balanca-projeto/releases/tag/v1.27.0-rc.12) |
| `documentacao` | Os cinco documentos da tabela acima |
| `imagens` | Telas do programa, em modo de demonstração |
| `codigo` | Código-fonte em C#, testes automáticos e scripts de compilação |

---

Desenvolvido por Enzo.
