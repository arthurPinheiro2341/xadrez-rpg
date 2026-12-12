# Estado do projeto e testes manuais

A cena Board reúne os três modos, a apresentação do terraço, a pausa e o áudio. O RPG inclui 11 evoluções, combate com vida e escudo, efeitos de morte e habilidades ativas. O [guia do protótipo](RPG-Prototipo.md) detalha custos e limites.

## Verificação antes de uma entrega

- [ ] Executar EditMode e PlayMode na versão da Unity registrada no projeto.
- [ ] Jogar contra o bot nas três dificuldades e conferir pausa durante o turno dele.
- [ ] Verificar troca de jogador no RPG local e promoção no clássico.
- [ ] Testar o executável e conferir os volumes depois de reabrir.
- [ ] Registrar problemas de legibilidade, duração das partidas e balanceamento no [DevLog](DevLog.md).

| Caso | Resultado esperado |
|---|---|
| Clique repetido no salto | Um impacto e uma resolução |
| Peça selecionada | Mão correta para tipo e cor, sem cartas para o Rei |
| Arraste cancelado ou saldo insuficiente | Ouro e classe preservados |
| Compra válida | Um desconto, novo sprite na mesma casa |
| Início de turno | 1 ouro até o máximo de 10 |
| Necromante | Prévia do aliado e até duas ressurreições, uma por turno |
| Muralha | Escudo absorve dano e não se regenera |
| Cavalo Esqueleto | Retorno único em casa livre |
| Medusa | Petrificação termina após o turno da vítima |
| Rei derrotado no RPG | Vitória e bloqueio de novas ações |
