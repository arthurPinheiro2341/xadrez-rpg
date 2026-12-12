using UnityEngine;

namespace XadrezRpg.Combat
{
    public sealed class HallSettings : ScriptableObject
    {
        public Sprite hall;
        public Material litMaterial;
        [Tooltip("Lado da moldura em relação à altura da imagem.")]
        [Range(0.1f,1)] public float boardHeight = 600f / 941f;
        [Tooltip("Deslocamento a partir do centro, em frações da altura da imagem. Y positivo para cima.")]
        public Vector2 boardOffset = new Vector2(0, -3.5f / 941f);
        public Color ambient = Color.white;
        [Range(0,2)] public float ambientIntensity = 0.92f;
        public Color sunlight = new Color(1,0.86f,0.65f);
        [Range(0,2)] public float sunlightIntensity = 0.28f;
        public float sunRadius = 7;
        [InspectorName("Posição do sol")]
        public Vector2 window = new Vector2(-0.37f, 0.44f);
        [Header("Cartas e avisos")]
        [Range(0.05f, 0.5f)] public float handDuration = 0.19f;
        [Range(0, 20)] public float hoverLift = 12;
        [Range(150, 210)] public float cardWidth = 178;
        public Texture2D[] cardFaces;
        public Texture2D cardHighlight;
        [Range(1, 6)] public float messageSeconds = 3;
        public AudioClip menuMusic, matchMusic;
        public AudioClip[] landing, attack;
        public AudioClip hover, click, selection, damage, fall, launch, stoneImpact, healing, evolution, shield, victory, defeat;
    }
}
