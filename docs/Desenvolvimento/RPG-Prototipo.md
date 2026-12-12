# RPG jogável — configuração e teste

Abra `Game/Assets/_Game/Scenes/Board.unity` e pressione Play. O menu oferece RPG contra o bot (três dificuldades), RPG local e xadrez clássico local. Use Pausar ou Esc para continuar, ajustar volumes, reiniciar ou voltar ao menu. Reiniciar e abandonar exigem confirmação.

## Uso

Selecione uma peça do jogador da vez e clique no destino destacado. Passe o mouse sobre uma peça aliada ou inimiga para consultar classe, vida, dano, escudo e habilidade. Em ataques comuns, o dano ocorre quando o salto alcança o defensor. O atacante volta em arco à origem se o defensor sobreviver e ocupa o destino se ele cair. O tiro da catapulta e a estocada distante são estacionários. O turno só muda após a animação e o feedback. A ação extra da Valkíria continua no mesmo turno. A morte do Rei encerra a partida após a apresentação do golpe.

Para evoluir, selecione sua peça e arraste a carta até ela ou clique na carta e depois na mesma peça. Esc cancela a escolha. Passe o mouse para ampliar a carta. Cada opção exibe preço e efeito. É permitida uma compra antes da ação principal por turno. O Rei não evolui. A compra preserva a vida atual. Jogador e bot usam as mesmas validações de compra e de ação.

Ative Usar habilidade para o corte frontal do Cavaleiro, a estocada do Lanceiro, a cura, a ressurreição, a petrificação ou o tiro da catapulta. Clique no alvo destacado. A Defesa Inabalável, a invocação de Troia e a ação extra da Valkíria são passivas. Os ataques comuns diagonais do Peão Cavaleiro também aplicam o corte frontal.

## Valores editáveis

Selecione `Game/Assets/_Game/Resources/RpgBalance.asset` no Project. As listas seguem a ordem Peão, Torre, Cavalo, Bispo, Rainha, Rei. O controlador da cena referencia este asset; `Xadrez RPG/Configure RPG` restaura a associação e reimporta os sprites sem recriar o tabuleiro.

| Peça | Vida | Dano | Custo da classe |
|---|---:|---:|---:|
| Peão | 3 | 1 | 3 para cada classe |
| Torre | 7 | 4 | 3 |
| Cavalo | 6 | 3 | 4 |
| Bispo | 5 | 3 | 3 |
| Rainha | 8 | 5 | 5 |
| Rei | 15 | 2 | sem classe |

Cada jogador recebe 1 ouro no início do próprio turno, incluindo o primeiro, até o limite de 10 de ouro. Saldo inicial antes da renda: zero. Consulta de movimentos, compra e conclusão de salto não creditam renda. Uma ação extra não inicia outro turno.

Escolhas de protótipo para valores não fechados:

- Cavaleiro: dano básico em cada inimigo das três casas frontais, sem fogo amigo; não possui recarga além de consumir a ação.
- Escudeiro: Defesa Inabalável absorve até 2 de dano próprio. O dano que exceder o saldo do escudo atinge a vida. Ao esgotar o escudo, volta a ser Peão comum com a vida restante e pode comprar uma evolução em um turno elegível. Campos `shieldBearerCost` e `shieldCapacity`.
- Lanceiro: proposta nova para playtest. Conserva o movimento do Peão. A estocada causa 2 de dano na primeira peça inimiga à frente, até 2 casas. Um aliado bloqueia a habilidade. A uma casa, salta e ocupa o destino em caso de eliminação. A duas casas, permanece na origem. A estocada consome a ação do turno e não tem recarga adicional. Campos `lancerCost`, `lancerDamage` e `lancerRange` (1–2).
- Curandeiro: cura direcionada de 3 pontos, até 2 casas pela distância máxima entre eixos; ignora obstáculos, admite autocura, nunca ultrapassa a vida máxima. A área de cura por rodadas fica para uma expansão futura.
- Catapulta: tiro em qualquer direção até 2 casas pela mesma distância; ignora obstáculos, causa 1 de dano e permanece na origem. O ataque comum da Torre continua causando 4 de dano. Alcance e dano do tiro são configuráveis em `catapultRange` e `catapultDamage`.
- Troia: ao morrer, cria exatamente um Peão Cavaleiro na primeira casa vizinha vazia. Busca da fileira inferior para superior, esquerda para direita; exclui a casa da morte. Se nenhuma estiver livre, não invoca. Não invoca após a morte do Rei.
- Valkíria: atravessa obstáculos nas oito direções da Rainha, mas não aterrissa sobre aliado. Causa 3 de dano (configurável em `valkyrieDamage`); a Rainha comum conserva 5 de dano. Uma captura letal concede uma única ação adicional, restrita à mesma Valkíria; essa ação não encadeia novos bônus.
- RPG: sem roque/en passant/xeque. Mantém o avanço duplo inicial e promove gratuitamente o Peão a Rainha comum na última fileira, preservando o dano sofrido. São decisões deste protótipo, separadas do clássico.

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

O menu e a partida usam `Assets/_Game/Sprites/Scenery/Arena_Terraco.png`. A mesa livre recebe o tabuleiro no Canvas. Ajuste altura, deslocamento, cartas e iluminação em `Assets/_Game/Resources/HallSettings.asset`. Confira a seleção nos cantos da grade após qualquer ajuste.
As duas músicas e as três variantes de movimento e ataque estão associadas. Para completar a sonorização, coloque os WAVs em `Assets/_Game/Audio/SFX/` e arraste cada arquivo ao campo correspondente em HallSettings.

| Arquivo sugerido | Campo |
|---|---|
| UI_Hover.wav | Hover |
| UI_Click.wav | Click |
| Peca_Selecao.wav | Selection |
| Dano.wav | Damage |
| Peca_Derrota.wav | Fall |
| Catapulta_Disparo.wav | Launch |
| Catapulta_Impacto.wav | Stone Impact |
| Cura.wav | Healing |
| Evolucao.wav | Evolution |
| Escudo_Bloqueio.wav | Shield |
| Vitoria.wav | Victory |
| Derrota.wav | Defeat |

### Conferência na Unity

1. Abra Board e dê Play. Verifique a música e a ausência de RpgController até escolher o modo. Entre no RPG contra bot em cada dificuldade e confira a resposta do bot.
2. Em 16:9 e 4:3, selecione casas nos quatro cantos, mova um peão e confira a chegada, a seleção e o histórico.
3. Pause durante o salto, o voo da catapulta e a espera do bot. Clique sobre casas e pressione Enter. Ao continuar, confira uma única resolução do golpe e um único turno do bot.
4. Altere Geral, Música e Efeitos, saia das configurações e reinicie o Play. Confira os três valores e a troca suave das faixas.
5. Cancele e depois confirme Reiniciar e Voltar ao menu. Confira a posição inicial, o modo e uma única música após a transição. Repita nos dois modos locais, incluindo uma promoção no clássico.
6. Abra Window > General > Test Runner e execute EditMode e PlayMode. Confira visualmente as peças escuras, a taça fora das casas e o sincronismo dos impactos também com som habilitado.
