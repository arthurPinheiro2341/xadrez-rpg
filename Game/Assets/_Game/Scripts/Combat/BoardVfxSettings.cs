using System;
using UnityEngine;

namespace XadrezRpg.Combat
{
    public enum BoardEffect
    {
        Catapulta_Disparo, Catapulta_Impacto, Cavaleiro_Corte, Curandeiro_Cura,
        Escudo_Bloqueio, Escudo_Quebra, Esqueleto_Retorno, Evolucao_Universal,
        Impacto_Fisico, Lanceiro_Estocada, Lanceiro_Impacto, Medusa_Libertar,
        Medusa_Petrificada_Loop, Medusa_Petrificar, Medusa_Raio, Muralha_Bloqueio,
        Muralha_Escudo_Quebra, Necromante_Conjuracao, Necromante_Ressurreicao,
        Peca_Derrota, Pouso_Poeira, Troia_Invocacao, Valkiria_Acao_Extra,
        Valkiria_Impacto, Valkiria_Rastro
    }

    [CreateAssetMenu(menuName = "Xadrez RPG/Efeitos do tabuleiro")]
    public sealed class BoardVfxSettings : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public BoardEffect effect;
            public AnimationClip clip;
            [Tooltip("Sprites na ordem das chaves do clip, sem repetir a chave de encerramento")]
            public Sprite[] frames;
            public Sprite FrameAt(float elapsed)
            {
                if (!clip || frames == null || frames.Length == 0) return null;
                int index = Mathf.FloorToInt(elapsed * Mathf.Max(.05f, speed) * clip.frameRate + .0001f);
                return frames[Mathf.Clamp(index, 0, frames.Length - 1)];
            }
            [Min(0.05f)] public float speed = 1;
            [Min(0.01f)] public float scale = 1.5f;
            [Tooltip("Deslocamento em casas a partir do centro")]
            public Vector2 offset;
            public float rotation;
            [Range(0, 1)] public float opacity = 1;
            [Tooltip("Quadro de troca, lançamento ou contato, contado a partir de zero")]
            [Range(0, 15)] public int impactFrame;
            public float Duration => clip ? clip.length / Mathf.Max(.05f, speed) : 0;
            public float Contact => clip ? Mathf.Min(Duration, impactFrame / (clip.frameRate * Mathf.Max(.05f, speed))) : 0;
        }

        public Color stoneTint = new Color(.61f, .68f, .72f);
        public Entry[] effects = Array.Empty<Entry>();
        public Entry Find(BoardEffect effect) => Array.Find(effects, e => e != null && e.effect == effect && e.clip && e.frames?.Length > 0);
    }
}
