# IA do Xadrez RPG

## Ajustes no Inspector

Em `Assets/_Game/Resources/RpgBalance.asset`, expanda **Easy**, **Medium** ou **Hard**. A cena usa esse asset na build. O modo local e o clássico não iniciam busca.

| Perfil | Tempo máximo por decisão | Nós | Profundidade nominal em ações | Extensões táticas | Tolerância em pontos |
|---|---:|---:|---:|---:|---:|
| Fácil | 320 ms | 12.000 | 2 | 0 | 62 |
| Médio | 720 ms | 22.000 | 3 | 0 | 5 |
| Difícil | 2.300 ms | 105.000 | 7 | 2 | 0 |

O primeiro limite atingido encerra a análise. A duração em milissegundos é um limite cooperativo, verificado entre expansões. Em testes com orçamento determinístico, use `milliseconds = 0` numa cópia do perfil para desligar o relógio. O atraso visual `botDelay` corre em paralelo com o cálculo.

Cada ação resolvida consome uma unidade de profundidade. A compra opcional acompanha a ação, sem trocar o turno. Duas ações podem ser da mesma Valkíria e, nesse caso, não representam uma rodada. Uma vitória já comprovada pode encerrar a busca antes do limite. A profundidade concluída conta a última iteração completa. A coluna `deepest` inclui extensões e tentativas interrompidas.

## Como a busca escolhe

1. O controlador cria uma cópia na thread principal. Copia também as regras numéricas e os pesos. A tarefa em segundo plano não acessa cenas, áudio, objetos da Unity ou comandos futuros. A busca decide para o lado ativo.
2. O gerador considera guardar ouro, comprar e agir com o próprio beneficiário ou comprar e agir com outra peça. Como a compra não muda a ocupação, as jogadas das outras peças podem ser combinadas sob demanda. O corte diagonal e o ataque comum do Cavaleiro são avaliados separadamente porque os danos do alvo principal podem diferir.
3. A partida e a busca compartilham o gerador de movimentos, a validação da compra, a resolução de impactos e a conclusão do turno. Na busca, só ações do gerador da posição podem entrar diretamente na resolução. A apresentação continua usando a validação pública. Vida, escudos, cura, petrificação, promoção, ressurreições e efeitos de morte seguem os resultados reais.
4. O minimax usa poda alfa-beta, aprofundamento iterativo e ordenação por melhor ação anterior, cortes em ramos irmãos, vitória, dano, habilidades e promoção. Não existe um limite fixo de seis candidatos. A tabela de transposição vale para uma decisão com regras e pesos fixos. A chave de 64 bits inclui lado e número do turno, moedas, compra, bônus e peça autorizada, resolução, vencedor, pilhas de mortos em ordem e todos os dados de cada unidade, inclusive casa de retorno, direito de roque, oportunidade e Peão vulnerável ao en passant. O relógio controla o orçamento da busca fora da simulação. A queda de tempo encerra a partida e invalida planos pendentes. O cache distingue valores exatos de limites e verifica a profundidade disponível.
5. A partir da terceira iteração o Difícil pode estender uma linha de ataques, habilidades, promoção ou bônus. Na extensão, a busca reduz combinações de compras alheias à tática. Quando o Rei está sob ameaça letal reconhecida ou a ação extra é obrigatória, também considera movimentos tranquilos. A avaliação estática de um ataque é uma estimativa. O resultado de vitória sempre exige a morte efetiva do Rei.
6. O resultado de uma iteração interrompida não substitui o último plano completo. Há um plano legal de reserva antes da primeira conclusão. A variação usa somente alternativas com pontuação dentro da tolerância e sem perder uma vitória demonstrada.
7. Na thread principal, a partida, a geração da tarefa, a chave do estado e a legalidade do plano são conferidas antes da execução. Pausa segura o resultado. O reinício e a saída invalidam a tarefa. Após uma compra, o controlador aguarda a animação, confere o estado novamente e executa a ação uma vez.

## Pesos de avaliação

| Campos | Interpretação |
|---|---|
| `health`, `damage`, `shield`, `king` | Vida restante, poder do ataque, absorção disponível e segurança do Rei |
| `ability`, `gold` | Valor das classes, usos, peça disponível para reviver e oportunidade de compra |
| `position`, `mobility` | Centro, avanço do Peão e ações disponíveis considerando alcance e bloqueios |
| `pressure`, `coordination` | Dano possível, ameaças letais, cura útil e atacantes sobre o mesmo alvo |
| `initiative`, `assault`, `exposure` | Efeito imediato, acesso às casas próximas ao Rei e risco de perder poder ofensivo |

## Reproduzir

- No Test Runner, rode **EditMode** e **PlayMode**. Os casos de decisão usam sementes fixas. Para depuração, inspecione `RpgController.LastSearch` após a decisão. Nenhum número de diagnóstico aparece na interface da partida.
- Para uma série longa, use **Xadrez RPG → IA → Torneio local (40 partidas)**. A Console mostra o destino em `tmp/BotLeague`, ao lado da pasta Game. **Cancelar torneio** encerra a tarefa sem declarar empate. Cada arquivo CSV descreve uma partida. Os tempos dependem da máquina, do runtime e da carga. A mesma semente não elimina a variação de um corte por tempo.
- Na cena Board ou no executável para Windows, escolha cada dificuldade, faça uma jogada e pause durante “Bot pensando”. Retome e confira apenas uma resposta, exceto as ações extras concedidas por regra. Repita reiniciando e voltando ao menu durante a análise. Em RPG local, os dois lados continuam humanos. No clássico, confira que não surgem compras nem ouro.

## Resultados de 12/12/2026

Esta série é anterior ao novo balanceamento, ao roque e ao en passant do RPG e ao relógio de partida. Os resultados são históricos.

A série **FinalNET8** usou o motor e os perfis finais do projeto num executor .NET 8 local, sem a apresentação da Unity. O executor substituiu os tipos de integração da Unity, como ScriptableObject e os atributos do Inspector. Usou os valores padrão de RpgBalance e BotProfile e rodou até quatro partidas simultaneamente. Os tempos abaixo medem a busca, sem o atraso de apresentação. A velocidade no executável depende também do runtime e da máquina.

Foram dez sementes (17, 42, 91, 7, 35, 28, 11, 19, 50, 71), com zero, duas ou quatro ações legais de abertura e troca de cores em cada confronto. O limite foi de cem decisões após a abertura. Uma partida só conta como vitória se o jogo declarar um vencedor.

| Confronto | Vitórias do primeiro | Vitórias do segundo | Empates reais | Interrompidas |
|---|---:|---:|---:|---:|
| Médio × Fácil | 15 | 0 | 0 | 5 |
| Difícil × Médio | 9 | 4 | 0 | 7 |

O Médio venceu oito vezes de claras e sete de escuras contra o Fácil. Contra o Médio, o Difícil venceu cinco de claras e quatro de escuras. Com esse tamanho de amostra e sete interrupções no segundo confronto, a vantagem observada do Difícil ainda merece ser conferida em séries maiores. Houve sequências de dano e cura repetidas. Não foi introduzida uma regra de empate para esses casos.

| Nível | Decisões | Tempo médio | Nós médios | Profundidade concluída média / máxima | Maior linha visitada |
|---|---:|---:|---:|---:|---:|
| Fácil | 460 | 10,76 ms | 2.432 | 1,97 / 2 | 2 |
| Médio | 1.019 | 119,19 ms | 15.738 | 2,39 / 3 | 3 |
| Difícil | 599 | 740,75 ms | 100.881 | 2,54 / 5 | 7 |

| Nível | Limite de nós | Limite de tempo | Profundidade máxima | Vitória prevista | Derrota prevista |
|---|---:|---:|---:|---:|---:|
| Fácil | 10 | 2 | 434 | 0 | 14 |
| Médio | 573 | 3 | 410 | 23 | 10 |
| Difícil | 572 | 0 | 0 | 15 | 12 |

A diferença média de profundidade entre Médio e Difícil foi de 0,15 ação. Compras combinadas com ações de outras unidades aumentam muito o número de respostas. Em 317 das 599 buscas do Difícil, a última iteração completa ficou em duas ações. Em 54 ele completou quatro ou cinco. O Fácil concluiu duas ações em 448 das 460 decisões. A análise de resposta pode ficar incompleta quando o orçamento acaba ou há vitória imediata.

Na calibração inicial, o Difícil ficou em 3 a 3 com o Médio. Os ajustes incluíram pesos para a pressão perto do Rei e exposição de peças de alto dano, ordenação das compras e remoção de jogadas equivalentes. O orçamento nominal é um teto e a qualidade da avaliação também afeta a escolha.

O [registro das decisões](IA-decisoes.csv) contém as 2.078 decisões da série final e, em separado, **EditorMonoInicial**, com 530 decisões de uma versão de calibração na Unity. Nessa segunda série, as sementes 42 e 93 repetiram a posição inicial, e 17 usou outra abertura. O Médio venceu cinco contra o Fácil, com uma interrupção. Difícil e Médio venceram duas cada e houve duas interrupções. Os tempos médios foram 57,02 / 463,34 / 2.234,74 ms, respectivamente para Fácil, Médio e Difícil. A primeira execução gravou os 12 resultados, mas excedeu o limite de 180 s do Test Runner. O torneio passou a ser um comando independente. Não se devem somar essas séries nem tratar os tempos do .NET como previsão de tempo da build.

No CSV, filtre por `serie`, `seed`, `light` e `dark` para isolar uma partida. `result` na última linha indica o lado vencedor ou `Limit`. O campo `stop` descreve o motivo de encerramento da **busca** de cada ação. `hits` conta reaproveitamentos de posições. As escolhas de evolução ficam em `buy` e `square`, e a ação em `from`, `to` e `skill`.

## Verificações realizadas

- Unity 6000.6.10f1, 91 de 91 testes em Edit Mode e 13 de 13 em Play Mode. A suíte inclui vitória, proteção do Rei, ameaça por compra com a próxima renda, economia, bônus de Valkíria, cópias independentes, interrupção, pausa e rejeição de decisões obsoletas.
- Comparação local com as regras anteriores em 30 partidas geradas por código. Foram comparadas 90.847 opções legais, 2.934 ações e 606 compras cobrindo as 11 classes, sem divergência encontrada.
- Build Windows x64 concluída sem erros ou avisos. Teste manual no Difícil com e2–e4, pausa e retomada. O bot jogou g8–f6 e o turno 3 abriu para as claras, com saldos 2 e 1. Não houve teste manual de uma partida inteira em cada nível no executável.

## Arquivos do projeto

- Em `Game/Assets/_Game/Scripts/Combat`, a implementação usa `RpgBot.cs`, `BotProfile.cs`, `BotEvaluation.cs`, `RpgMatch.cs`, `RpgMatch.Search.cs`, `RpgRules.cs`, `RpgBalance.cs`, `RpgController.cs` e `HallMenu.cs`.
- A geração compartilhada usa `Scripts/Turns/ChessGame.cs` e `Scripts/Board/BoardCoordinate.cs`. Os parâmetros ficam em `Resources/RpgBalance.asset`.
- Em `Game/Assets/_Game/Tests`, os casos e o torneio ficam em `EditMode/RpgBotSearchTests.cs`, `EditMode/RpgBotLeague.cs` e `PlayMode/HallFlowTests.cs`. Os novos scripts incluem os respectivos arquivos .meta.
- A documentação em `docs/Desenvolvimento` inclui este guia, o CSV, `Arquitetura.md` e `RPG-Prototipo.md`.
