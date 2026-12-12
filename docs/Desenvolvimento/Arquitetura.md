# Arquitetura do Xadrez RPG

A cena `Game/Assets/_Game/Scenes/Board.unity` contém o Canvas, a moldura, as 64 casas e a formação inicial. Os caminhos da tabela são relativos a `Game/Assets/_Game/Scripts`.

| Componente | Responsabilidade |
|---|---|
| `Board/BoardView` e `BoardTileView` | Coordenadas, áreas de clique e destaques |
| `Pieces/PieceView` | Sprite e alinhamento da base da peça |
| `Turns/ChessGameController` | Inicialização após a escolha do modo e fluxo clássico |
| `Turns/ChessGame` | Regras clássicas e geração dos movimentos básicos usados pelo RPG |
| `Combat/HallMenu` e `HallSettings` | Menu, pausa, cenário, iluminação, som e referências das cartas |
| `Combat/RpgMatch` e `RpgBalance` | Estado da partida, turnos, compras, evolução, dano, habilidades e vitória |
| `Combat/RpgBot`, `BotEvaluation` e `BotProfile` | Busca adversarial local, avaliação e orçamentos por nível. [Guia de testes](IA.md) |
| `Combat/RpgMatch.Search` e `RpgRules` | Cópias isoladas, identificação de posições e dados numéricos sem dependência do Editor |
| `Combat/RpgController` e `RpgController.Hud` | Entrada, cartas, seleção, histórico e atualização das peças |
| `Combat/RpgCombatPresentation` | Salto, projétil e barras de vida e escudo |

## Resolução de uma ação

O controlador bloqueia a entrada e exibe o movimento. No impacto, `TryResolveImpact` valida a ação e aplica as mudanças de estado uma vez. A apresentação mostra o resultado. Em seguida, `CompleteResolution` conclui a ação e verifica a troca de turno. O bot usa essas mesmas regras.

Os testes ficam em `Assets/_Game/Tests/EditMode` e `Assets/_Game/Tests/PlayMode`. Consulte [Como abrir o projeto](ComecarNaUnity.md) e [Arte](../Design/Arte.md).
