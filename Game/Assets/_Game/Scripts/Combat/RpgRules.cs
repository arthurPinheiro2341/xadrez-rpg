using XadrezRpg.Pieces;

namespace XadrezRpg.Combat
{
    // Live games read the balance asset. Copies use only immutable numeric data.
    internal interface IRpgRules
    {
        int Health(PieceType type, RpgEvolution evolution = RpgEvolution.None);
        int Damage(PieceType type, RpgEvolution evolution = RpgEvolution.None);
        int Cost(PieceType type, RpgEvolution evolution);
        int income { get; }
        int maxGold { get; }
        int shieldCapacity { get; }
        int lancerDamage { get; }
        int lancerRange { get; }
        int reviveRange { get; }
        int reviveHealth { get; }
        int reviveUses { get; }
        int wallShield { get; }
        int returnHealth { get; }
        int returnUses { get; }
        int petrifyRange { get; }
        int petrifyTurns { get; }
        int petrifyUses { get; }
        int healAmount { get; }
        int healRange { get; }
        int catapultRange { get; }
        int catapultDamage { get; }
        int valkyrieBonusMoves { get; }
        int slashDamage { get; }
        int trojanCount { get; }
    }

    internal sealed class FrozenRules : IRpgRules
    {
        readonly int[,] health, damage;
        readonly int[,] costs;
        public int income { get; }
        public int maxGold { get; }
        public int shieldCapacity { get; }
        public int lancerDamage { get; }
        public int lancerRange { get; }
        public int reviveRange { get; }
        public int reviveHealth { get; }
        public int reviveUses { get; }
        public int wallShield { get; }
        public int returnHealth { get; }
        public int returnUses { get; }
        public int petrifyRange { get; }
        public int petrifyTurns { get; }
        public int petrifyUses { get; }
        public int healAmount { get; }
        public int healRange { get; }
        public int catapultRange { get; }
        public int catapultDamage { get; }
        public int valkyrieBonusMoves { get; }
        public int slashDamage { get; }
        public int trojanCount { get; }

        public FrozenRules(IRpgRules source)
        {
            int types = System.Enum.GetValues(typeof(PieceType)).Length;
            int classes = System.Enum.GetValues(typeof(RpgEvolution)).Length;
            health = new int[types, classes];
            damage = new int[types, classes];
            costs = new int[types, classes];
            for (int t = 0; t < types; t++)
            {
                for (int e = 0; e < classes; e++)
                {
                    health[t,e] = source.Health((PieceType)t, (RpgEvolution)e);
                    damage[t,e] = source.Damage((PieceType)t, (RpgEvolution)e);
                    costs[t,e] = source.Cost((PieceType)t, (RpgEvolution)e);
                }
            }
            income = source.income;
            maxGold = source.maxGold;
            shieldCapacity = source.shieldCapacity;
            lancerDamage = source.lancerDamage;
            lancerRange = source.lancerRange;
            reviveRange = source.reviveRange;
            reviveHealth = source.reviveHealth;
            reviveUses = source.reviveUses;
            wallShield = source.wallShield;
            returnHealth = source.returnHealth;
            returnUses = source.returnUses;
            petrifyRange = source.petrifyRange;
            petrifyTurns = source.petrifyTurns;
            petrifyUses = source.petrifyUses;
            healAmount = source.healAmount;
            healRange = source.healRange;
            catapultRange = source.catapultRange;
            catapultDamage = source.catapultDamage;
            valkyrieBonusMoves = source.valkyrieBonusMoves;
            slashDamage = source.slashDamage;
            trojanCount = source.trojanCount;
        }
        public int Health(PieceType type, RpgEvolution evolution = RpgEvolution.None) => health[(int)type,(int)evolution];
        public int Damage(PieceType type, RpgEvolution evolution = RpgEvolution.None) => damage[(int)type,(int)evolution];
        public int Cost(PieceType type, RpgEvolution evolution) => costs[(int)type,(int)evolution];
    }
}
