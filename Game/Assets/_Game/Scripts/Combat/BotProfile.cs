using System;
using UnityEngine;

namespace XadrezRpg.Combat
{
    [Serializable]
    public sealed class BotProfile
    {
        [Header("Limites por decisão")]
        [Min(1)] public int milliseconds;
        [Min(1)] public int nodes;
        [Min(1)] public int depth;
        [Min(0)] public int extensions;
        [Min(0)] public int tolerance;
        [Header("Valor das peças e dos recursos")]
        [Min(0)] public int health, damage, shield, king, gold, ability;
        [Header("Posição e tática")]
        [Min(0)] public int position, mobility, pressure, coordination, initiative, assault, exposure;

        public BotProfile Snapshot() => (BotProfile)MemberwiseClone();

        public static BotProfile Easy() => new BotProfile
        {
            milliseconds = 320,
            nodes = 12000,
            depth = 2,
            extensions = 0,
            tolerance = 62,
            health = 20,
            damage = 19,
            shield = 13,
            king = 25,
            gold = 11,
            ability = 9,
            position = 2,
            mobility = 0,
            pressure = 0,
            coordination = 0,
            initiative = 0,
            assault = 0,
            exposure = 0
        };

        public static BotProfile Medium() => new BotProfile
        {
            milliseconds = 720,
            nodes = 22000,
            depth = 3,
            extensions = 0,
            tolerance = 5,
            health = 25,
            damage = 32,
            shield = 19,
            king = 55,
            gold = 15,
            ability = 16,
            position = 3,
            mobility = 1,
            pressure = 9,
            coordination = 3,
            initiative = 6,
            assault = 0,
            exposure = 0
        };

        public static BotProfile Hard() => new BotProfile
        {
            milliseconds = 2300,
            nodes = 105000,
            depth = 7,
            extensions = 2,
            tolerance = 0,
            health = 27,
            damage = 55,
            shield = 21,
            king = 91,
            gold = 23,
            ability = 23,
            position = 2,
            mobility = 2,
            pressure = 16,
            coordination = 6,
            initiative = 14,
            assault = 5,
            exposure = 15
        };
    }
}
