# Documento de design — Xadrez RPG

Atualizado em 12/12/2026. Autor do projeto: Arthur Pinheiro.

## Proposta

Transformar o xadrez em uma batalha por turnos com atributos, habilidades e escolhas de evolução. Duas partidas podem começar com as mesmas peças e terminar com composições diferentes conforme o investimento de cada jogador.

## Experiência desejada

O jogador observa o tabuleiro, escolhe onde investir suas moedas e decide entre avançar, atacar ou preservar uma unidade. Precisa reconhecer a peça original e entender como sua classe altera seu comportamento.

O combate com vida permite que uma peça resista a vários ataques. Isso muda bastante o ritmo do xadrez: precisamos testar se os jogadores continuam avançando ou apenas repetem ataques sem decisões interessantes.

## Pilares

1. **Identidade de xadrez:** peças reconhecíveis e movimentação baseada na peça original.
2. **Evoluções com função:** transformar uma peça abre uma alternativa de jogo.
3. **Informação legível:** vida, dano, moedas, casas válidas e classes fáceis de consultar.
4. **Produção simples:** sprites estáticos, saltos compartilhados e poucas habilidades.

## Ciclo de partida proposto

Iniciar turno e receber moedas → consultar peças → comprar uma evolução opcional → mover ou atacar com uma peça → resolver dano e habilidades → verificar fim da partida → trocar jogador.

Cada lado recebe 1 ouro no início do próprio turno, até 10. Pode comprar uma evolução antes da ação. Consulte as [regras](Regras.md) e o [guia da partida](../Desenvolvimento/RPG-Prototipo.md).

## Classes do RPG

| Peça | Evoluções | Ouro por escolha |
|---|---|---:|
| Peão | Cavaleiro, Escudeiro ou Lanceiro | 3 |
| Bispo | Curandeiro ou Necromante | 3 |
| Torre | Muralha com Catapulta ou Muralha | 3 |
| Cavalo | Cavalo de Troia ou Cavalo Esqueleto | 4 |
| Rainha | Valkíria ou Medusa | 5 |
| Rei | Sem evolução | — |

O RPG permite jogar localmente ou contra o bot em três dificuldades. O xadrez clássico local usa regras próprias, sem compras nem habilidades.
## Critério de sucesso

Conseguir concluir uma partida, entender de quem é o turno, selecionar e executar apenas ações válidas, comprar uma evolução e perceber seu efeito. A apresentação deve continuar clara durante e depois dos saltos.
