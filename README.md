# Xadrez RPG

Projeto de Design e Desenvolvimento de Jogos da UFOP, desenvolvido por Arthur Pinheiro.

No RPG, cada peça tem vida e dano. O jogador recebe 1 ouro por turno, acumula até 10 e pode comprar uma evolução antes de agir. A partida termina quando um dos reis é derrotado.

## Como jogar

1. Abra a pasta `Game` pelo Unity Hub usando a Unity **6000.6.10f1**.
2. Abra `Assets/_Game/Scenes/Board.unity` e pressione **Play**.
3. Clique em **Jogar**. Escolha **Contra o bot**, **RPG local** ou **Xadrez clássico local**. Contra o bot, selecione Fácil, Médio ou Difícil à direita.
4. Para ajustar o tempo ou jogar **Sem limite**, clique no valor do relógio e depois em **Aplicar**. Clique em **Iniciar partida** para começar.
5. No RPG, selecione uma peça aliada e arraste a carta até ela. Também é possível clicar na carta e depois na peça. Esc cancela a escolha ou abre a pausa.

**Como jogar** abre o tutorial. Em **Configurações**, os volumes mudam enquanto você arrasta os controles. No menu inicial do executável para Windows, essa tela também oferece **Sair do jogo**.

## Onde encontrar cada parte

| Pasta | Conteúdo |
|---|---|
| `Game/Assets/_Game/` | Cena, código, PNGs, sons, configurações e testes |
| [Art](Art/) | Originais Aseprite, ilustrações, conceitos e prévias |
| [Design](docs/Design/) | [GDD](docs/Design/GDD.md), [regras](docs/Design/Regras.md), [arte](docs/Design/Arte.md) e [decisões](docs/Design/Decisoes.md) |
| [Desenvolvimento](docs/Desenvolvimento/) | [Guia da partida](docs/Desenvolvimento/RPG-Prototipo.md), [Unity](docs/Desenvolvimento/ComecarNaUnity.md), [arquitetura](docs/Desenvolvimento/Arquitetura.md), [áudio](docs/Desenvolvimento/Audio.md) e [testes manuais](docs/Desenvolvimento/Roadmap.md) |
| [Entregas](docs/Entregas/) | [Etapa 2](docs/Entregas/EntregaEtapa2.md) e [relatório mais recente da etapa 7](docs/Entregas/Etapa_7_Xadrez_RPG_Relatorio_Com_Etapa6.pdf) |
| [Tools](Tools/) | Geradores de estrutura e áudio |

O [histórico de desenvolvimento](docs/Desenvolvimento/DevLog.md) registra a evolução do projeto. Consulte o [guia do GitHub](docs/Desenvolvimento/GitHub.md) para trabalhar com o repositório.

## Referências de design

Xadrez tradicional, Hearthstone Campos de Batalha para a economia por turno e Fire Emblem para as classes e os atributos.
