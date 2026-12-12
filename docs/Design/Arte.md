# Arte e apresentação

Os PNGs utilizados pela Unity ficam em `Game/Assets/_Game/Sprites`. Cada lado usa uma paleta própria. A base da peça fica alinhada ao centro inferior da casa.

| Caminho relativo a Sprites | Uso |
|---|---|
| `Scenery/Arena_Terraco.png` | Fundo do menu e da partida, com a mesa livre |
| `Board/tabuleiro_medieval.png` | Moldura e casas, com grade clicável alinhada na cena |
| `Pieces/{Bishop,Horse,King,Pawn,Queen,Rook}` | Doze peças básicas, mais Escudeiro e Lanceiro em Pawn |
| `Pieces/Resources/Classes` | Dezoito sprites carregados pelo nome em tempo de execução |
| `UI/Cartas` | Vinte e duas cartas verticais das onze classes |
| `UI/Cartas/Camadas/Destaque_Evolucao.png` | Destaque da carta |
| `Projectiles/Pedra_Catapulta.png` | Projétil da Catapulta |

A Torre usa `Muralha_Catapulta` no sprite e `Muralha_com_Catapulta` na carta. Os arquivos de peças usam os prefixos `Brancas_` e `Pretas_`. As cartas recebem os sufixos `_Clara` e `_Escura`.

## Fontes e prévias

- [Aseprite](../../Art/Aseprite/) contém 12 peças básicas, 10 sprites das cinco primeiras evoluções e o tabuleiro.
- [Cartas](../../Art/Cartas/) contém as 22 ilustrações e a moldura avulsa.
- [Conceitos](../../Art/Conceitos/) guarda o salão antigo e o estudo do terraço com o tabuleiro desenhado.
- [Prévias](../../Art/Previas/) reúne comparações visuais e amostras de áudio.

Ao substituir uma imagem em uso, conserve o nome, a transparência, a proporção e o arquivo `.meta` do destino. Confira as duas cores, a leitura das cartas e o encaixe nas casas em Play Mode.
