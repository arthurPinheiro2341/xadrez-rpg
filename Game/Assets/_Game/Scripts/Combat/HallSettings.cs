using UnityEngine;

namespace XadrezRpg.Combat
{
    public enum HallCue
    {
        UI_Hover = 0,
        UI_Click = 1,
        UI_Cancelar = 2,
        UI_Indisponivel = 3,
        UI_Painel_Abrir = 4,
        UI_Painel_Fechar = 5,
        Carta_Aparecer = 6,
        Carta_Pegar = 7,
        Carta_Devolver = 8,
        Carta_Aplicar = 9,
        Peca_Selecionar = 10,
        Peca_Pouso = 11,
        Ataque_Comum = 12,
        Dano_Recebido = 13,
        Peca_Derrota = 14,
        Evolucao_Universal = 15,
        Cavaleiro_Corte = 16,
        Lanceiro_Estocada = 17,
        Lanceiro_Impacto = 18,
        Escudo_Bloqueio = 19,
        Escudo_Quebra = 20,
        Curandeiro_Cura = 21,
        Necromante_Conjurar = 22,
        Necromante_Ressuscitar = 23,
        Catapulta_Disparo = 24,
        Catapulta_Impacto = 25,
        Muralha_Bloqueio = 26,
        Muralha_Protecao_Quebra = 27,
        Troia_Invocacao = 28,
        Esqueleto_Retorno = 29,
        Valkiria_Ataque = 30,
        Valkiria_Acao_Extra = 31,
        Medusa_Petrificar = 32,
        Medusa_Libertar = 33,
        Turno_Inicio = 34,
        Tempo_Baixo = 35,
        Vitoria = 36,
        Derrota = 37,
    }

    [System.Serializable]
    public struct AudioTake
    {
        public AudioClip clip;
        [Tooltip("Amostra de contato no WAV original de 48 kHz.")]
        [Min(0)] public int contact;
    }

    [System.Serializable]
    public struct HallSound
    {
        public HallCue cue;
        public AudioTake[] takes;
    }

    public sealed class HallSettings : ScriptableObject
    {
        public Sprite hall;
        [Tooltip("Fundo do terraço atrás da mesa com placar.")]
        public Sprite terrace;
        public Material litMaterial;
        [Header("Enquadramento")]
        [Tooltip("Escala da mesa após o ajuste à largura da janela. Diminua para mostrar mais do terraço.")]
        [Range(.85f,1.35f)] public float sceneryZoom = .94f;
        [Tooltip("Recorte vertical. O limite superior protege o placar pintado na mesa.")]
        [Range(-1,1)] public float cropBias = -.68f;
        [Tooltip("Lado da moldura em relação à altura da janela.")]
        [Range(0.1f,1)] public float boardHeight = .596f;
        [Tooltip("Deslocamento a partir do centro, em frações da altura da janela. Y positivo para cima.")]
        public Vector2 boardOffset = new Vector2(0, .055f);
        [Header("Placar da mesa")]
        [Tooltip("Centro dos encaixes, medido a partir do topo da arte.")]
        [Range(.06f,.14f)] public float scoreCenterY = .096f;
        [Tooltip("Distância de cada saldo ao centro, em frações da largura da arte.")]
        [Range(.15f,.25f)] public float walletOffset = .205f;
        [Header("Iluminação")]
        public Color ambient = Color.white;
        [Range(0,2)] public float ambientIntensity = 0.92f;
        public Color sunlight = new Color(1,0.86f,0.65f);
        [Range(0,2)] public float sunlightIntensity = 0.28f;
        public float sunRadius = 7;
        [InspectorName("Posição do sol")]
        public Vector2 window = new Vector2(-0.37f, 0.44f);
        [Header("Tabuleiro e menus")]
        [Range(0, 1)] public float boardTurnDuration = .30f;
        [Range(0, 5)] public float buttonLift = 2.5f;
        [Range(.04f, .35f)] public float buttonTransition = .11f;
        [Header("Interface medieval • sprites opcionais")]
        public Sprite mainBackground, pausePanel, confirmationPanel, victoryPanel, defeatPanel;
        public Sprite historyFrame, tooltipFrame, historyRail, historyThumb;
        public Sprite buttonFace, buttonHover, buttonPressed, buttonDisabled;
        public Sprite pauseIcon, historyIcon, settingsIcon, continueIcon, restartIcon, backIcon;
        [Header("Cartas e avisos")]
        [Range(0.05f, 0.5f)] public float handDuration = 0.19f;
        [Range(0, 20)] public float hoverLift = 4;
        [Tooltip("Largura máxima na escala de referência. A mão se ajusta ao espaço abaixo do tabuleiro.")]
        [Range(100, 210)] public float cardWidth = 186;
        [Tooltip("Largura máxima da prévia à esquerda ao passar o mouse sobre uma carta.")]
        [Range(180, 400)] public float cardPreviewWidth = 250;
        [Range(0, 7)] public float fanAngle = 4;
        [Range(0, .12f)] public float overlap = .04f;
        [Range(1, 1.25f)] public float hoverZoom = 1.045f;
        [Range(.26f, .32f)] public float coinDiameter = .30f;
        public Texture2D[] cardFaces;
        public Texture2D cardHighlight;
        [Range(1, 6)] public float messageSeconds = 3;
        [Header("Áudio R01")]
        public AudioClip menuMusic, matchMusic;
        [Range(0,1)] public float musicGain = .58f, effectsGain = .62f;
        [Range(.2f,2)] public float fadeSeconds = .8f;
        public HallSound[] cues;
    }
}
