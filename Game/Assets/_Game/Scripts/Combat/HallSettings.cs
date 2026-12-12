using UnityEngine;

namespace XadrezRpg.Combat
{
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
        [Range(0.1f,1)] public float boardHeight = .55f;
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
        [Header("Cartas e avisos")]
        [Range(0.05f, 0.5f)] public float handDuration = 0.19f;
        [Range(0, 20)] public float hoverLift = 16;
        [Range(150, 210)] public float cardWidth = 186;
        [Range(0, 7)] public float fanAngle = 4;
        [Range(0, .12f)] public float overlap = .04f;
        [Range(1, 1.25f)] public float hoverZoom = 1.14f;
        [Range(.26f, .32f)] public float coinDiameter = .30f;
        public Texture2D[] cardFaces;
        public Texture2D cardHighlight;
        [Range(1, 6)] public float messageSeconds = 3;
        public AudioClip menuMusic, matchMusic;
        public AudioClip[] landing, attack;
        public AudioClip hover, click, selection, damage, fall, launch, stoneImpact, healing, evolution, shield, victory, defeat;
    }
}
