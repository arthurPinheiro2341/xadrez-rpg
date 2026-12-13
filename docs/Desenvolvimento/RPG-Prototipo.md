# RPG jogável — configuração e teste

Abra `Game/Assets/_Game/Scenes/Board.unity` e pressione Play. **Jogar** abre a preparação. Escolha o modo à esquerda e o relógio à direita. A dificuldade só aparece contra o bot. A partida começa ao clicar em **Iniciar partida**. Use Pausa ou Esc para continuar, ajustar volumes, reiniciar ou voltar ao menu. Reiniciar e abandonar exigem confirmação.

## Uso

Selecione uma peça do jogador da vez e clique no destino destacado. Passe o mouse sobre uma peça aliada ou inimiga para consultar classe, vida, dano, escudo e habilidade. Em ataques comuns, o dano ocorre quando o salto alcança o defensor. O atacante volta em arco à origem se o defensor sobreviver e ocupa o destino se ele cair. O tiro da catapulta e a estocada distante são estacionários. O turno só muda após a animação e o feedback. A ação extra da Valkíria continua no mesmo turno. A morte do Rei encerra a partida após a apresentação do golpe.

Para evoluir, selecione sua peça e arraste a carta até ela ou clique na carta e depois na mesma peça. Esc cancela a escolha. Passe o mouse para ampliar a carta. Cada opção exibe preço e efeito. É permitida uma compra antes da ação principal por turno. O Rei não evolui. A compra preserva o dano sofrido. Jogador e bot usam as mesmas validações de compra e de ação.

Ative Usar habilidade para o corte frontal do Cavaleiro, a estocada do Lanceiro, a cura, a ressurreição, a petrificação ou o tiro da catapulta. Clique no alvo destacado. A Defesa Inabalável, a invocação de Troia e a ação extra da Valkíria são passivas. Os ataques comuns diagonais do Peão Cavaleiro também aplicam o corte frontal.

## Valores editáveis

Selecione `Game/Assets/_Game/Resources/RpgBalance.asset` no Project. As listas seguem a ordem Peão, Torre, Cavalo, Bispo, Rainha, Rei. O controlador da cena referencia este asset; `Xadrez RPG/Configure RPG` restaura a associação e reimporta os sprites sem recriar o tabuleiro.

| Peça | Vida | Dano | Custo da classe |
|---|---:|---:|---:|
| Peão | 3 | 2 | 3 para cada classe |
| Torre | 7 | 4 | 3 |
| Cavalo | 6 | 3 | 4 |
| Bispo | 5 | 3 | 3 |
| Rainha | 8 | 5 | 5 |
| Rei | 15 | 2 | sem classe |

Cada jogador recebe 1 ouro no início do próprio turno, incluindo o primeiro, até o limite de 10 de ouro. Saldo inicial antes da renda: zero. Consulta de movimentos, compra e conclusão de salto não creditam renda. Uma ação extra não inicia outro turno.

## Balanceamento de 13/12/2026

A tabela compara a versão anterior com os novos valores iniciais. PV é a vida máxima. ATQ é o dano de um ataque comum sem absorção. A coluna final descreve o efeito separado do ATQ. Os custos e a renda continuam iguais.

| Peça ou classe | PV antes → agora | ATQ antes → agora | Habilidade ou escudo |
|---|---:|---:|---|
| Peão | 3 → 3 | 1 → 2 | Avanço inicial e promoção |
| Cavaleiro | 3 → 5 | 1 → 3 | Corte de 1 → 2 por inimigo |
| Escudeiro | 3 → 5 | 1 → 2 | Escudo de 2 → 3 |
| Lanceiro | 3 → 4 | 1 → 4 | Estocada de 2 → 2 |
| Torre | 7 → 7 | 4 → 4 | — |
| Muralha com Catapulta | 7 → 8 | 4 → 5 | Pedra de 1 → 3 |
| Muralha | 7 → 10 | 4 → 4 | Escudo de 4 → 4 |
| Cavalo | 6 → 6 | 3 → 3 | — |
| Cavalo de Troia | 6 → 7 | 3 → 3 | Até 1 → 2 Cavaleiros |
| Cavalo Esqueleto | 6 → 7 | 3 → 4 | Um retorno com 2 PV |
| Bispo | 5 → 5 | 3 → 3 | — |
| Curandeiro | 5 → 7 | 3 → 3 | Cura de 3 → 3 |
| Necromante | 5 → 6 | 3 → 4 | Até dois usos, um aliado por turno com 1 PV |
| Rainha | 8 → 8 | 5 → 5 | — |
| Valkíria | 8 → 9 | 3 → 4 | Uma ação extra por abate, limitada a uma por turno |
| Medusa | 8 → 10 | 5 → 5 | Uma petrificação de um turno |
| Rei | 15 → 15 | 2 → 2 | Sem evolução |

Em `RpgBalance.asset`, cada classe tem `maxHealth` e `attack` próprios. Mantive o ataque de várias classes de suporte e defesa no valor da peça base para compensar a resistência ou a habilidade. A Valkíria tem menos dano que a Rainha por conseguir saltar e encadear um segundo ataque.

- A evolução preserva a quantidade de PV perdidos. Um Peão com 1/3 vira Cavaleiro com 3/5. A promoção gratuita a Rainha comum também preserva as feridas.
- O Escudeiro absorve até `shieldCapacity` pontos. Primeiro se desconta o excedente do ataque da vida. Na quebra, a classe sai e os PV restantes ficam limitados ao máximo do Peão. Por exemplo, 5 PV viram 3 e 1 PV continua 1. Apenas o dano efetivo pode matar. A redução do teto não entra como dano no texto de impacto. A Muralha mantém a classe quando o escudo quebra.
- O corte usa `slashDamage` nas três casas à frente, sem fogo amigo. Um ataque diagonal comum do Cavaleiro causa o ATQ no alvo e o corte nos demais inimigos da frente. Não soma os dois no mesmo alvo. O corte fica em 2 por poder atingir até três peças.
- A estocada usa `lancerDamage` e `lancerRange`. Mantém 2 porque alcança uma peça até duas casas à frente e a primeira peça bloqueia. A uma casa o Lanceiro pode ocupar a casa do inimigo derrotado. A duas, fica parado.
- A catapulta atira sem se mover e ignora obstáculos até duas casas pela distância máxima entre eixos. A pedra causa 3 antes da absorção por escudo. Ajuste `catapultRange` e `catapultDamage`. O Curandeiro recupera até `healAmount` PV dentro de `healRange`, respeitando o limite da classe, inclusive na autocura.
- Troia procura até `trojanCount` casas vizinhas livres depois da ocupação pelo atacante, em ordem de fileira e depois coluna, sem usar a própria casa da morte. Cada Cavaleiro começa com os PV máximos da classe. Cada invocação gera seu próprio evento visual. A morte do Rei encerra o combate antes das invocações.
- A Valkíria salta nas oito direções até a primeira torre de qualquer cor, inclusive Muralha e Catapulta. Pode atacar a própria torre bloqueadora se ela for inimiga. O bônus fica restrito à mesma Valkíria.

## Roque e en passant

Selecione o Rei e clique duas casas para o lado. No roque pequeno o Rei termina na coluna g e a torre em f. No grande ficam em c e d. O caminho precisa estar livre e as duas peças precisam estar nas casas iniciais, disponíveis e com direito ao roque. As duas animações usam o mesmo intervalo e consomem uma jogada.

No RPG, só o Rei e as torres originais possuem esse direito. A primeira saída, mesmo um salto de ataque com retorno, gasta o direito. Evoluir ou disparar uma pedra sem sair da casa conserva o estado anterior. Peças criadas ou revividas não recebem o direito. Para cada etapa, projeta-se a ocupação com o Rei na origem, na travessia e no destino final com a torre já deslocada. Qualquer ataque legal com dano positivo de inimigo disponível, mesmo não letal, impede o roque. Inclui corte, estocada, catapulta e salto. Não se simulam compras futuras para esse teste. Inimigos petrificados não atacam. As demais jogadas do RPG não exigem escapar de xeque. O clássico mantém xeque, mate e afogamento.

No turno de resposta ao avanço de duas casas, o Peão adjacente pode atacar na diagonal para a casa vazia atravessada. Peão, Cavaleiro, Escudeiro e Lanceiro podem realizar ou sofrer en passant porque conservam o movimento de Peão. Compras e consultas preservam a oportunidade. A primeira ação executada a consome, inclusive se conceder bônus. O golpe usa o ataque comum e atinge apenas o Peão que avançou, sem corte colateral. A barra e o impacto aparecem na casa ocupada. Se sobreviver, ambos permanecem nas casas originais. Se morrer, o atacante termina na diagonal vazia. No clássico a captura é direta.

## Relógio dos três modos

Em **Jogar** ou **Novo jogo**, clique no valor do relógio, escolha **Sem limite** e clique em **Aplicar**. A opção vale para os dois lados nos três modos e permanece ao reiniciar. Sem contagem, não há incremento, aviso de tempo baixo ou derrota por tempo. O bot mantém o orçamento de análise da dificuldade. Ao voltar a **Com tempo**, os valores anteriores reaparecem.

Em **Com tempo**, ajuste de 1 a 60 minutos por lado e de 0 a 60 segundos por turno. **Restaurar 7 min + 3 s** repõe o padrão. **Aplicar** salva a última escolha em PlayerPrefs. Cancelar descarta a edição. A configuração é igual para ambos os lados, fica fixa na partida e se repete ao reiniciar. **Novo jogo** permite alterá-la. O relógio ativo fica dourado e sublinhado. O aviso vermelho começa em 30 s (`lowTimeSeconds`). A referência é `Time.realtimeSinceStartupAsDouble`. A pausa oficial e as animações obrigatórias suspendem a cobrança. O tempo de escolha da promoção, das cartas e de busca do bot conta. A contagem começa ao entrar na partida. Reiniciar cria saldos novos. Voltar ao menu encerra a contagem.

Ao aceitar uma ação, primeiro se desconta o tempo transcorrido. Se o saldo chegou a zero, vence o adversário e a ação é rejeitada. Uma vez aceita, a resolução fica protegida até o fim da animação. Só a passagem efetiva para o adversário credita o incremento escolhido (padrão de 3 s). Compras, ações extras e fim da partida não dão incremento. O tempo real não avança em cópias da busca. A IA usa no máximo um terço do saldo disponível e tenta reservar `botReserveMs` (200 ms) para a execução, respeitando também o limite do perfil. A reserva não dá tempo adicional.

O salto usa `jumpDuration` (0,35 s) e `jumpHeight` (45 unidades de Canvas). A barra temporária aparece no impacto, com a vida anterior, e transita para a vida final em `healthTransitionDuration` (0,35 s). Ela exibe o resultado por `healthHoldDuration` (0,45 s), inclusive a barra vazia antes de remover a peça derrotada. Escudo e vida têm barras e textos distintos. As cores são ajustáveis em `healthColor`, `damageColor`, `shieldColor` e `barBackgroundColor`. Comandos e reinício ficam bloqueados durante a animação, o resultado e a resposta do bot.

A pedra da catapulta usa `projectileDuration` (0,42 s), `projectileHeight` (70), `projectileSize` (22) e `projectileRotation` (360° por disparo). O voo usa o mesmo tempo até o impacto enquanto o sprite estiver ausente.

O menu oferece Fácil, Médio (padrão) e Difícil. Os três níveis simulam compras, jogadas e respostas. A escolha se mantém ao reiniciar durante a sessão. O Fácil compara posições com pesos simples e varia entre opções próximas. O Médio considera também mobilidade, vulnerabilidade e ataques coordenados. O Difícil avalia aproximações ao Rei, exposição de peças poderosas e continua sequências táticas. A busca usa o turno real da posição, inclusive quando a Valkíria joga outra vez. Todos seguem as mesmas regras de vida, dano, alcance, ações e renda. Consulte [configuração, limites e torneio da IA](IA.md).

Cada ação do bot tem uma prévia de 0,7 s e uma pausa de resultado de 0,8 s, configuráveis em `actionPreviewDuration` e `actionResultDuration`. Origem e destino ficam destacados até a próxima seleção. Acompanhe a mensagem breve da jogada do bot.


## Alternativas de evolução

As classes abaixo usam os parâmetros de RpgBalance. A distância das habilidades considera o maior deslocamento entre linha e coluna. Ressurreição e petrificação gastam a ação, mantêm a peça na origem e ignoram obstáculos.

- **Necromante (3 de ouro)** tem duas ressurreições por peça. Cada uso consome a ação do turno e revive o último aliado eliminado disponível, sem classe e com 1 PV, em casa livre a até 2 casas. O Rei não pode ser revivido. Passe o mouse na carta ou selecione o Necromante para ver no canto superior esquerdo o sprite, o nome e os usos restantes. Clique em Ressuscitar e escolha a casa destacada.
- **Muralha (3 de ouro)** ganha 4 de escudo sem prazo. O excesso de dano atinge a vida. Ao perder o escudo, mantém a classe e o ataque comum da Torre.
- **Cavalo Esqueleto (4 de ouro)** retorna uma vez com 2 PV à casa onde evoluiu. A ocupação do atacante é resolvida primeiro. Se a casa estiver ocupada, busca uma vizinha livre em ordem de fileira e coluna crescentes. Sem vaga, a morte é definitiva. O retorno bem-sucedido não gera uma segunda peça para ressurreição.
- **Medusa (5 de ouro)** petrifica uma vez um inimigo a até 2 casas, exceto o Rei. A peça azulada permanece no tabuleiro e não pode agir nem evoluir durante seu próximo turno. O efeito termina ao concluir esse turno, inclusive se houver ação extra da Valkíria.

## Arte

Dos 22 sprites de evolução, 18 ficam em `Pieces/Resources/Classes` e os quatro de Escudeiro e Lanceiro em `Pieces/Pawn`. As 22 cartas ficam em `UI/Cartas`. Consulte o [inventário de arte](../Design/Arte.md) para localizar os originais e conferir os nomes.

O PNG da pedra está em `Game/Assets/_Game/Sprites/Projectiles/Pedra_Catapulta.png` e está associado a `catapultProjectileSprite` no balanceamento. Guarde a fonte editável fora de `Resources`.

## Verificação

Abra a cena `Board`, escolha **RPG local** e jogue até o terceiro turno das claras para acumular saldo. Compre Escudeiro, ataque-o e confira o saldo, a quebra e a volta a Peão. Em outra compra, ative a estocada do Lanceiro e compare uma coluna livre com outra bloqueada por uma peça. Para conferir a catapulta, evolua uma Torre, ative a habilidade e dispare de até duas casas. Passe o mouse sobre o atacante e o defensor para verificar o painel e clique nas casas para conferir a seleção. Troque para **RPG contra bot**, exercite as três dificuldades e abra **Xadrez clássico local** pelo mesmo menu.

Na Unity, abra **Window > General > Test Runner**. Execute as suítes **EditMode** e **PlayMode**. Confira também o [roteiro de regressão](Roadmap.md).

## Apresentação do terraço

O menu usa o fundo de `Sprites/UI/InterfaceMedieval`. O tabuleiro da partida continua no Canvas sobre a mesa. Em `Assets/_Game/Resources/HallSettings.asset`, ajuste o cenário, as referências de sprites, a elevação dos botões (`buttonLift`), a duração do destaque (`buttonTransition`) e a do giro (`boardTurnDuration`, 0,3 s).

No RPG local o giro ocorre depois dos efeitos, somente quando o lado muda. Durante o giro os dois relógios ficam suspensos e os comandos bloqueados. A ação extra da Valkíria conserva a orientação. Contra o bot e no clássico as claras ficam embaixo.

O ponto indica movimento, o anel indica ataque e o anel com cruz indica suporte. Em **Usar habilidade**, os cantos marcados mostram o alcance mesmo sem alvo ou sem usos. Passe o cursor sobre um alvo válido para conferir a área afetada. A execução continua limitada às ações legais da partida.

**Histórico** abre e fecha o registro. No resultado, **Reiniciar** repete o modo e a dificuldade, **Novo jogo** permite escolher outros e **Voltar ao menu** encerra a sessão. Use Tab ou as setas para percorrer os botões e Enter ou espaço para ativá-los.

A altura desejada da moldura é 59,6% da tela (`boardHeight`). O limite superior acompanha a mesa. A mão usa a borda inferior da moldura nas duas orientações para reservar a elevação e a ampliação (`hoverLift`, `hoverZoom`). A abertura da mão não reposiciona o tabuleiro.

**Como jogar** inicia uma demonstração com cinco peças e sem relógio. Mova o Peão claro de e2 para e3, ataque d4 duas vezes, selecione o Peão em d4 e aplique o Lanceiro por arraste ou clique. Use a habilidade no alvo marcado. A demonstração usa o combate real e respostas programadas do Rei escuro. Se entrar pela pausa, **Sair do tutorial** devolve a partida ainda pausada. A posição, os saldos, o histórico e a orientação ficam no tabuleiro original.

Veja o [mapa de sons, variações e impactos](Audio.md) para ajustar a mixagem e conferir os arquivos do pacote R01.

### Conferência na Unity

1. Abra Board e dê Play. Verifique a música e a ausência de RpgController até iniciar a partida. Entre no RPG contra bot em cada dificuldade e confira a resposta do bot.
2. Em 16:9 e 4:3, selecione casas nos quatro cantos, mova um peão e confira a chegada, a seleção e o histórico.
3. Pause durante o salto, o voo da catapulta e a espera do bot. Clique sobre casas e pressione Enter. Ao continuar, confira uma única resolução do golpe e um único turno do bot.
4. Arraste Geral, Música e Efeitos no menu e na pausa. Confira a resposta imediata, saia das configurações e reinicie o Play. Confira os três valores e a troca suave das faixas.
5. Cancele e depois confirme Reiniciar e Voltar ao menu. Confira a posição inicial, o modo e uma única música após a transição. Repita nos dois modos locais, incluindo uma promoção no clássico.
6. Abra Window > General > Test Runner e execute EditMode e PlayMode. Confira visualmente as peças escuras, a taça fora das casas e o sincronismo dos impactos também com som habilitado.
