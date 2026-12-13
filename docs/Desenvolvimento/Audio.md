# Áudio do Xadrez RPG · R01

O jogo usa os 64 WAVs de `R01/Jogo`, em `Game/Assets/_Game/Audio/R01/`. A pasta de cada grupo aparece na tabela. O [catálogo original](../../Art/Audio/Catalogo.json) inclui duração, amostra de contato, loudness e SHA-256 de cada arquivo. As faixas antigas e o manifesto estão em `Art/Audio/Legado`, fora do projeto Unity. O gerador antigo grava apenas nessa pasta.

## Reprodução e ajustes

- Em `Resources/HallSettings.asset`, as faixas Menu Music e Match Music repetem o clipe completo em PCM, a 48 kHz. O menu dura 96 s e a partida dura 100 s. Fade Seconds (0,8 s) controla a entrada e a saída das faixas. Os controles Geral, Música e Efeitos atualizam os volumes durante o arraste, inclusive na pausa. Silenciar preserva a posição da música. Music Gain (0,58) e Effects Gain (0,62) multiplicam as preferências correspondentes.
- O campo Cues associa o evento aos arquivos em Takes. Doze eventos alternam três gravações em sequência. O campo Contact recebe a amostra do impacto. Para a reprodução de combate, o início é antecipado em Contact dividido por 48.000 s em relação ao contato visual. Quando a animação é mais curta, a reprodução começa adiante no clipe. A interface toca o gesto inteiro ao receber a entrada.
- O hover acontece na entrada do ponteiro ou mudança de foco, com intervalo mínimo de 65 ms e sem interromper outro som de interface. A pausa congela as vozes da partida. O treino tem seus próprios efeitos no mesmo gerenciador e os interrompe ao sair. Até 12 vozes simultâneas são reutilizadas.
- O golpe e a perda de vida são distintos. Ataques em área disparam uma vez por resultado sonoro. Escudos podem bloquear e quebrar no mesmo golpe. A estocada e a pedra têm saída e impacto separados. O aviso de tempo baixo toca uma vez por lado. No modo local a vitória indica o lado que venceu.

## Mapeamento

Os contatos seguem a ordem dos arquivos. Um traço indica que o catálogo não define uma amostra de impacto.

| Pasta | WAV | Evento | Contato em amostras |
|---|---|---|---|
| Musicas | `Menu_Taverna_Loop.wav` | Tela inicial e navegação pela taverna | — |
| Musicas | `Partida_Batalha_Loop.wav` | Fundo da partida por turnos | — |
| Interface | `UI_Hover.wav` | Destacar um botão | — |
| Interface | `UI_Click.wav` | Confirmar uma escolha | 0 |
| Interface | `UI_Cancelar.wav` | Cancelar e voltar | 0 |
| Interface | `UI_Indisponivel.wav` | Indicar jogada ou comando indisponível | 0 |
| Interface | `UI_Painel_Abrir.wav` | Abrir um painel | 5520 |
| Interface | `UI_Painel_Fechar.wav` | Recolher um painel | 4656 |
| Interface | `Carta_Aparecer.wav` | Revelar a carta | 3248 |
| Interface | `Carta_Pegar.wav` | Levantar a carta | 0 |
| Interface | `Carta_Devolver.wav` | Deslizar a carta para a mão | 4737 |
| Interface | `Carta_Aplicar.wav` | Efetivar o efeito da carta | 3865 |
| Movimento | `Peca_Selecionar.wav`<br>`Peca_Selecionar_02.wav`<br>`Peca_Selecionar_03.wav` | Selecionar e levantar a peça | 0 / 0 / 0 |
| Movimento | `Peca_Pouso.wav`<br>`Peca_Pouso_02.wav`<br>`Peca_Pouso_03.wav` | Assentar a peça no tabuleiro | 0 / 0 / 0 |
| Movimento | `Ataque_Comum.wav`<br>`Ataque_Comum_02.wav`<br>`Ataque_Comum_03.wav` | Golpe físico curto | 2925 / 2490 / 3270 |
| Movimento | `Dano_Recebido.wav`<br>`Dano_Recebido_02.wav`<br>`Dano_Recebido_03.wav` | Indicar perda de vida sem voz | 0 / 0 / 0 |
| Movimento | `Peca_Derrota.wav` | Dissipar a peça retirada | 0 |
| Movimento | `Evolucao_Universal.wav` | Concluir a transformação no brilho final | 28928 |
| Habilidades | `Cavaleiro_Corte.wav`<br>`Cavaleiro_Corte_02.wav`<br>`Cavaleiro_Corte_03.wav` | Acentuar o centro do giro | 5551 / 5122 / 5922 |
| Habilidades | `Lanceiro_Estocada.wav` | Somente avanço rápido, com ápice do movimento | 2928 |
| Habilidades | `Lanceiro_Impacto.wav`<br>`Lanceiro_Impacto_02.wav`<br>`Lanceiro_Impacto_03.wav` | Contato da estocada com o alvo | 0 / 0 / 0 |
| Habilidades | `Escudo_Bloqueio.wav`<br>`Escudo_Bloqueio_02.wav`<br>`Escudo_Bloqueio_03.wav` | Bloquear o golpe no escudo | 0 / 0 / 0 |
| Habilidades | `Escudo_Quebra.wav`<br>`Escudo_Quebra_02.wav`<br>`Escudo_Quebra_03.wav` | Romper o escudo | 0 / 0 / 0 |
| Habilidades | `Curandeiro_Cura.wav` | Recuperação de vida na última nota da harpa | 11929 |
| Habilidades | `Necromante_Conjurar.wav` | Carregar o feitiço espectral | 18841 |
| Habilidades | `Necromante_Ressuscitar.wav` | Fazer reaparecer a unidade reanimada | 18044 |
| Habilidades | `Catapulta_Disparo.wav` | Liberação após tensão da corda e da armação | 9168 |
| Habilidades | `Catapulta_Impacto.wav`<br>`Catapulta_Impacto_02.wav`<br>`Catapulta_Impacto_03.wav` | Pedra atinge o terreno e solta fragmentos | 0 / 0 / 0 |
| Habilidades | `Muralha_Bloqueio.wav`<br>`Muralha_Bloqueio_02.wav`<br>`Muralha_Bloqueio_03.wav` | Conter o impacto na pedra | 0 / 0 / 0 |
| Habilidades | `Muralha_Protecao_Quebra.wav`<br>`Muralha_Protecao_Quebra_02.wav`<br>`Muralha_Protecao_Quebra_03.wav` | Rachar a proteção e desprender pedras | 0 / 0 / 0 |
| Habilidades | `Troia_Invocacao.wav` | Materializar o reforço de madeira | 13632 |
| Habilidades | `Esqueleto_Retorno.wav` | Recompor a peça com estalos secos | 10752 |
| Habilidades | `Valkiria_Ataque.wav`<br>`Valkiria_Ataque_02.wav`<br>`Valkiria_Ataque_03.wav` | Marcar o corte aéreo luminoso | 4635 / 4900 / 4269 |
| Habilidades | `Valkiria_Acao_Extra.wav` | Confirmar a jogada extra | 3216 |
| Habilidades | `Medusa_Petrificar.wav` | Endurecer a superfície até o travamento | 17136 |
| Habilidades | `Medusa_Libertar.wav` | Soltar a crosta e recuperar o movimento | 0 |
| Fluxo | `Turno_Inicio.wav` | Indicar o início do turno | 0 |
| Fluxo | `Tempo_Baixo.wav` | Avisar uma vez que resta pouco tempo | 0 |
| Fluxo | `Vitoria.wav` | Encerrar a partida com vitória | — |
| Fluxo | `Derrota.wav` | Encerrar a partida com derrota | — |

## Créditos do pacote

Amostras instrumentais de Versilian Studios, Sam Gossner e Simon Dalzell / Ivy Audio. [VCSL](https://github.com/sgossner/VCSL) e [VSCO 2 CE](http://vis.versilstudios.net/vsco-community.html), CC0 conforme o LEIA-ME do R01.
