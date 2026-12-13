using System;
using XadrezRpg.Board;
using XadrezRpg.Pieces;

namespace XadrezRpg.Combat
{
    public sealed partial class RpgMatch
    {
        readonly bool simulation;
        readonly RpgUnit[] pool;
        internal IRpgRules Rules => balance;
        internal bool HasBonus => bonusPiece.HasValue;
        internal PieceType? LastFallen(PieceColor side)
        {
            var grave = fallen[(int)side];
            return grave.Count == 0 ? null : grave[^1];
        }

        private RpgMatch(IRpgRules rules, bool scratch)
        {
            balance = rules;
            simulation = scratch;
            if (scratch) pool = new RpgUnit[64];
        }

        public RpgMatch Copy()
        {
            var result = new RpgMatch(balance as FrozenRules ?? new FrozenRules(balance), false);
            result.ResetFrom(this);
            result.events.AddRange(events);
            return result;
        }

        internal RpgMatch Scratch() => new RpgMatch(balance as FrozenRules ?? new FrozenRules(balance), true);

        // Search owns one scratch position per ply. No piece or grave belongs to two positions.
        internal void ResetFrom(RpgMatch source)
        {
            Turn = source.Turn;
            EnPassantTarget = source.EnPassantTarget;
            vulnerable = null;
            TimedOut = source.TimedOut;
            Winner = source.Winner;
            TurnNumber = source.TurnNumber;
            Purchased = source.Purchased;
            LastAction = source.LastAction;
            bonusMoves = source.bonusMoves;
            bonusPiece = source.bonusPiece;
            resolving = source.resolving;
            extraAction = source.extraAction;
            events.Clear();
            Array.Copy(source.Coins, Coins, Coins.Length);
            for (int i = 0; i < fallen.Length; i++)
            {
                fallen[i].Clear();
                fallen[i].AddRange(source.fallen[i]);
            }
            Units.Clear();
            int index = 0;
            foreach (var pair in source.Units)
            {
                var other = pair.Value;
                var unit = simulation ? (pool[index++] ??= new RpgUnit()) : new RpgUnit();
                unit.Type = other.Type;
                unit.Color = other.Color;
                unit.Health = other.Health;
                unit.CastleEligible = other.CastleEligible;
                if (ReferenceEquals(other, source.vulnerable)) vulnerable = unit;
                unit.Shield = other.Shield;
                unit.Evolution = other.Evolution;
                unit.UsesLeft = other.UsesLeft;
                unit.PetrifiedTurns = other.PetrifiedTurns;
                unit.ReturnSquare = other.ReturnSquare;
                Units.Add(pair.Key, unit);
            }
        }

        // Rules are fixed per search. Exclude only presentation (history, events and VFX).
        // Mix each unit separately so dictionary insertion order does not affect transpositions.
        public ulong PositionKey()
        {
            static ulong Add(ulong h, int n) => unchecked((h ^ (uint)n) * 1099511628211UL);
            static ulong Mix(ulong x)
            {
                unchecked
                {
                    x = (x ^ (x >> 30)) * 0xbf58476d1ce4e5b9UL;
                    x = (x ^ (x >> 27)) * 0x94d049bb133111ebUL;
                    return x ^ (x >> 31);
                }
            }
            ulong key = Add(14695981039346656037UL, TurnNumber);
            key = Add(key, (int)Turn);
            key = Add(key, Winner.HasValue ? (int)Winner.Value : -1);
            key = Add(key, (Purchased ? 1 : 0) | (resolving ? 2 : 0) | (extraAction ? 4 : 0));
            key = Add(key, bonusMoves);
            key = Add(key, EnPassantTarget?.ToDisplayIndex() ?? -1);
            key = Add(key, TimedOut ? 1 : 0);
            key = Add(key, bonusPiece?.ToDisplayIndex() ?? -1);
            for (int i = 0; i < 2; i++)
            {
                key = Add(key, Coins[i]);
                key = Add(key, fallen[i].Count);
                foreach (var type in fallen[i]) key = Add(key, (int)type);
            }
            foreach (var pair in Units)
            {
                var unit = pair.Value;
                ulong h = Add(14695981039346656037UL, pair.Key.ToDisplayIndex());
                h = Add(h, (int)unit.Type);
                h = Add(h, (int)unit.Color);
                h = Add(h, (int)unit.Evolution);
                h = Add(h, unit.Health);
                h = Add(h, (unit.CastleEligible ? 1 : 0) | (ReferenceEquals(unit, vulnerable) ? 2 : 0));
                h = Add(h, unit.Shield);
                h = Add(h, unit.PetrifiedTurns);
                h = Add(h, unit.UsesLeft);
                key ^= Mix(Add(h, unit.ReturnSquare.ToDisplayIndex()));
            }
            return key;
        }
    }
}
