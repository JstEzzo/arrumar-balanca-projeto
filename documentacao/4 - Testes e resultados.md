# 4 - Testes e resultados

[Voltar ao início](<../README.md>)

---

## 4.1 Resumo

| Tipo de teste | Resultado |
|---|---|
| Testes automáticos da 1.27-rc12 | **49 grupos aprovados** em AnyCPU, 32 bits e 64 bits |
| Simulador de falhas (rc10) | **11.825 execuções** com falhas provocadas, **nenhuma violação** das regras de segurança |
| Simulador de falhas (rc8) | 12.499 execuções, nenhuma violação |
| Balança real, computador de testes, rc5 | A COM1 foi desligada de propósito; o programa a religou e o peso voltou |
| Balança real, computador de testes, rc6, rc7 e rc11 | 40 a 41 pesos recebidos em 10 segundos, sem desligar nenhuma porta |
| Balança real, após reiniciar o computador | 39 pesos em 10 segundos, somente leitura |
| Balança real até o Fórmula Certa, pela conexão remota | O peso chegou ao Fórmula Certa |
| Balança simulada pela conexão remota | O peso chegou ao Fórmula Certa; o Error 32 foi reproduzido e explicado |
| Situações de defeito simuladas no Fórmula Certa | 20 situações testadas (seção 4.4) |

## 4.2 Testes automáticos

Os testes rodam sem tocar em nenhuma porta real: as portas, o Windows e a conexão remota são simulados. Eles verificam, entre outros pontos:

- **Regras de decisão:** nunca desligar uma porta com peso, com conexão remota aberta ou com terminal serial aberto; no máximo um ciclo por execução.
- **Ciclo de recuperação:** desligamento e religamento confirmados, restauração da configuração, interrupção no meio do ciclo.
- **Registro de recuperação:** gravação, corrupção do arquivo, permissões da pasta e restauração na abertura seguinte.
- **Leitura:** formato da BK400, pesos negativos, ruído, mensagens cortadas, falta de CR, 8º bit ligado e visão em HEX.
- **Fórmula Certa:** explicação dos erros, leitura de arquivos `.rdp` sem expor usuário e senha, controle de fluxo herdado.
- **Janelas:** textos de cada resultado, ausência de sobreposição em resoluções de 640×480 a 1040×790 e em escalas de 100%, 125% e 150%, ausência de tremor e de piscadas.
- **Histórico e prazos:** estatísticas, filtros, exportação e limite de tempo de cada etapa.

Os testes também rodam automaticamente no GitHub a cada alteração do código.

## 4.3 Simulador de falhas

O simulador executa milhares de recuperações completas com falhas provocadas: porta travada, acesso negado, porta realmente em uso por outro programa, conexão remota aberta e interrupção no meio do ciclo, entre outras.

Em cada execução, ele verifica as regras de segurança: nenhuma porta com peso desligada, nunca mais de um ciclo, configuração sempre restaurada ou marcada como pendente.

**Resultado:** nenhuma violação em 11.825 execuções (rc10) e em 12.499 execuções (rc8).

## 4.4 Situações de defeito no Fórmula Certa

Com uma balança simulada, foram enviadas ao Fórmula Certa 20 situações de defeito, para entender como ele reage. As constatações mais importantes:

| Situação | Reação do Fórmula Certa | Risco |
|---|---|---|
| Peso normal, negativo, zero, rápido ou lento | Correta | — |
| A balança para de enviar (20 e 45 segundos) | **Continua mostrando o último peso, sem aviso** | Alto: a equipe pode pesar com um valor antigo |
| Mensagem cortada ou sem fim de linha (CR) | Mantém o peso anterior | Médio |
| Ruído no cabo | Pode virar um peso falso | Médio |
| Indicação de sobrecarga | Aparece como 0,0000 | Baixo |
| Unidade diferente (kg) | É ignorada | Baixo |

**Recomendação para as lojas:** se o peso não mudar ao colocar algo na balança, ela pode estar travada, mesmo com um número na tela. Nesse caso, usar o Arrumar Balança.

Esses resultados originaram dois recursos da rc12: a visão em HEX e os avisos de falta de CR e de 8º bit ligado.

## 4.5 Pendências

- Confirmar o peso dentro do Fórmula Certa com a balança real e a rc12.
- Repetir as situações de defeito na tela de pesagem do dia a dia.
- Testar em outros computadores, com adaptador USB–serial e com os antivírus das lojas.
- Observar um travamento natural sendo corrigido pelo programa.
- Investigar a causa dos travamentos.

[Voltar ao início](<../README.md>)
