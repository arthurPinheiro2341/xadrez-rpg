using UnityEngine;
using XadrezRpg.Pieces;

namespace XadrezRpg.Combat
{
    [CreateAssetMenu(menuName = "Xadrez RPG/Balanceamento")]
    public sealed class RpgBalance : ScriptableObject, IRpgRules
    {
        [Header("Busca local por dificuldade")]
        public BotProfile easy = BotProfile.Easy();
        public BotProfile medium = BotProfile.Medium();
        public BotProfile hard = BotProfile.Hard();
        public BotProfile Profile(RpgDifficulty level) =>
            level == RpgDifficulty.Hard ? hard : level == RpgDifficulty.Medium ? medium : easy;

        [Header("Economia e peças")]
        [Min(0)] public int income = 1;
        [Min(1)] public int maxGold = 10;
        public int[] health = { 3, 7, 6, 5, 8, 15 };
        public int[] damage = { 2, 4, 3, 3, 5, 2 };
        public int[] evolutionCost = { 3, 3, 4, 3, 5, 0 };
        [Min(0)] public int shieldBearerCost = 3;
        [Min(1)] public int shieldCapacity = 3;
        [Min(0)] public int lancerCost = 3;
        [Min(1)] public int lancerDamage = 2;
        [Range(1, 2)] public int lancerRange = 2;
        [Header("Arte das classes do Peão")]
        public Sprite lightShieldBearerSprite;
        public Sprite darkShieldBearerSprite;
        public Sprite lightLancerSprite;
        public Sprite darkLancerSprite;
        [Min(0)] public int necromancerCost = 3;
        [Min(1)] public int reviveRange = 2;
        [Min(1)] public int reviveHealth = 1;
        [Range(1, 2)] public int reviveUses = 2;
        [Min(0)] public int wallCost = 3;
        [Min(1)] public int wallShield = 4;
        [Min(0)] public int skeletonCost = 4;
        [Min(1)] public int returnHealth = 2;
        [Min(1)] public int returnUses = 1;
        [Min(0)] public int medusaCost = 5;
        [Min(1)] public int petrifyRange = 2;
        [Min(1)] public int petrifyTurns = 1;
        [Min(1)] public int petrifyUses = 1;
        public int healAmount = 3;
        public int healRange = 2;
        public int catapultRange = 2;
        public int catapultDamage = 3;
        public int valkyrieBonusMoves = 1;
        [Min(1)] public int slashDamage = 2;
        [Range(0, 2)] public int trojanCount = 2;

        [System.Serializable]
        public sealed class ClassStats
        {
            [Min(1)] public int maxHealth, attack;
            public ClassStats(int life, int damage) { maxHealth = life; attack = damage; }
        }

        [Header("Classes • vida máxima e ataque comum")]
        public ClassStats cavaleiro = new(5, 3);
        public ClassStats escudeiro = new(5, 2);
        public ClassStats lanceiro = new(4, 4);
        public ClassStats catapulta = new(8, 5);
        public ClassStats muralha = new(10, 4);
        public ClassStats troia = new(7, 3);
        public ClassStats esqueleto = new(7, 4);
        public ClassStats curandeiro = new(7, 3);
        public ClassStats necromante = new(6, 4);
        public ClassStats valkiria = new(9, 4);
        public ClassStats medusa = new(10, 5);

        private ClassStats Stats(PieceType type, RpgEvolution evolution) => (type, evolution) switch
        {
            (PieceType.Pawn, RpgEvolution.Standard) => cavaleiro,
            (PieceType.Pawn, RpgEvolution.ShieldBearer) => escudeiro,
            (PieceType.Pawn, RpgEvolution.Lancer) => lanceiro,
            (PieceType.Rook, RpgEvolution.Standard) => catapulta,
            (PieceType.Rook, RpgEvolution.Wall) => muralha,
            (PieceType.Knight, RpgEvolution.Standard) => troia,
            (PieceType.Knight, RpgEvolution.Skeleton) => esqueleto,
            (PieceType.Bishop, RpgEvolution.Standard) => curandeiro,
            (PieceType.Bishop, RpgEvolution.Necromancer) => necromante,
            (PieceType.Queen, RpgEvolution.Standard) => valkiria,
            (PieceType.Queen, RpgEvolution.Medusa) => medusa,
            _ => null
        };

        [Header("Relógio • segundos")]
        [Min(1)] public int initialSeconds = 420;
        [Min(0)] public int incrementSeconds = 3;
        [Min(1)] public int lowTimeSeconds = 30;
        [Min(0)] public int botReserveMs = 200;
        public float actionPreviewDuration = 0.7f;
        public float actionResultDuration = 0.8f;
        public float botDelay = 0.65f;
        public float jumpDuration = 0.35f;
        public float jumpHeight = 45f;
        [Header("Feedback de combate")]
        [Min(0.01f)] public float healthTransitionDuration = 0.35f;
        [Min(0.05f)] public float healthHoldDuration = 0.45f;
        public Color healthColor = new Color(0.35f, 0.88f, 0.37f, 1f);
        public Color damageColor = new Color(1f, 0.45f, 0.35f, 1f);
        public Color shieldColor = new Color(0.40f, 0.83f, 1f, 1f);
        public Color barBackgroundColor = new Color(0.09f, 0.10f, 0.14f, 0.97f);
        [Header("Pedra da catapulta")]
        public Sprite catapultProjectileSprite;
        [Min(0.05f)] public float projectileDuration = 0.42f;
        [Min(0)] public float projectileHeight = 70f;
        [Min(1)] public float projectileSize = 22f;
        public float projectileRotation = 360f;
        int IRpgRules.income => income;
        int IRpgRules.maxGold => maxGold;
        int IRpgRules.shieldCapacity => shieldCapacity;
        int IRpgRules.lancerDamage => lancerDamage;
        int IRpgRules.lancerRange => lancerRange;
        int IRpgRules.reviveRange => reviveRange;
        int IRpgRules.reviveHealth => reviveHealth;
        int IRpgRules.reviveUses => reviveUses;
        int IRpgRules.wallShield => wallShield;
        int IRpgRules.returnHealth => returnHealth;
        int IRpgRules.returnUses => returnUses;
        int IRpgRules.petrifyRange => petrifyRange;
        int IRpgRules.petrifyTurns => petrifyTurns;
        int IRpgRules.petrifyUses => petrifyUses;
        int IRpgRules.healAmount => healAmount;
        int IRpgRules.healRange => healRange;
        int IRpgRules.catapultRange => catapultRange;
        int IRpgRules.catapultDamage => catapultDamage;
        int IRpgRules.valkyrieBonusMoves => valkyrieBonusMoves;
        int IRpgRules.slashDamage => slashDamage;
        int IRpgRules.trojanCount => System.Math.Clamp(trojanCount, 0, 2);

        public int Health(PieceType type, RpgEvolution evolution = RpgEvolution.None) =>
            Stats(type, evolution)?.maxHealth ?? health[(int)type];
        public int Damage(PieceType type, RpgEvolution evolution = RpgEvolution.None) =>
            Stats(type, evolution)?.attack ?? damage[(int)type];
        public int Cost(PieceType type) => evolutionCost[(int)type];
        public int Cost(PieceType type, RpgEvolution evolution) => evolution switch
        {
            RpgEvolution.ShieldBearer => shieldBearerCost,
            RpgEvolution.Lancer => lancerCost,
            RpgEvolution.Necromancer => necromancerCost,
            RpgEvolution.Wall => wallCost,
            RpgEvolution.Skeleton => skeletonCost,
            RpgEvolution.Medusa => medusaCost,
            _ => Cost(type)
        };
    }
}
