using System;
using System.Collections.Generic;
using XadrezRpg.Board;
using XadrezRpg.Pieces;

namespace XadrezRpg.Combat
{
    // Scores are always from Light's perspective. Only an actual King death earns a mate score.
    internal sealed class BotEvaluation
    {
        readonly BotProfile w;
        readonly List<RpgAction> moves = new(48);
        readonly int[] attackers = new int[64], strongest = new int[64], seen = new int[64];
        int serial;
        internal bool KingInDanger { get; private set; }

        internal BotEvaluation(BotProfile weights) => w = weights;

        internal static int Center(BoardCoordinate at) =>
            7 - (Math.Abs(7 - 2 * at.File) + Math.Abs(7 - 2 * at.Rank)) / 2;

        internal int Evaluate(RpgMatch m)
        {
            KingInDanger = false;
            var rules = m.Rules;
            int score = 0;
            bool map = w.pressure != 0 || w.mobility != 0 || w.coordination != 0;
            if (map)
            {
                Array.Clear(attackers, 0, 64);
                Array.Clear(strongest, 0, 64);
                m.PrepareGeometry();
            }
            BoardCoordinate lightKing = default, darkKing = default;
            if (w.assault != 0)
                foreach (var pair in m.Units)
                    if (pair.Value.Type == PieceType.King)
                    {
                        if (pair.Value.Color == PieceColor.Light) lightKing = pair.Key;
                        else darkKing = pair.Key;
                    }
            int lightCost = int.MaxValue, darkCost = int.MaxValue;
            foreach (var pair in m.Units)
            {
                var u = pair.Value;
                int sign = u.Color == PieceColor.Light ? 1 : -1;
                int power = m.UnitDamage(u);
                int value = u.Health * w.health + power * w.damage + u.Shield * w.shield;
                int center = Center(pair.Key);
                int advance = sign > 0 ? pair.Key.Rank : 7 - pair.Key.Rank;
                if (u.Type == PieceType.King)
                    value += u.Health * w.king - center * w.position;
                else
                    value += (center + (u.Type == PieceType.Pawn ? advance * advance / 2 : 0)) * w.position;

                if (!u.Evolved && u.Type != PieceType.King && u.PetrifiedTurns == 0)
                {
                    var options = RpgMatch.EvolutionOptions(u.Type);
                    for (int i = 0; i < options.Count; i++)
                    {
                        int cost = rules.Cost(u.Type, options[i]);
                        if (sign > 0) lightCost = Math.Min(lightCost, cost);
                        else darkCost = Math.Min(darkCost, cost);
                    }
                }
                if (w.assault != 0 && u.Type != PieceType.King)
                {
                    var king = sign > 0 ? darkKing : lightKing;
                    int distance = Math.Max(Math.Abs(king.File - pair.Key.File), Math.Abs(king.Rank - pair.Key.Rank));
                    // Develop long-range attackers and occupy the approaches to the enemy King.
                    value += w.assault * power * (7 - distance);
                }
                if (w.exposure != 0 && u.Type != PieceType.King)
                {
                    // A battered attacker with high damage can lose much more firepower
                    // on the next exchange than a pawn at the same health.
                    int threat = power;
                    value += w.exposure * threat * threat * u.Health / Math.Max(1, m.MaxHealth(u));
                }
                value += Ability(m, u);
                if (u.PetrifiedTurns > 0) value -= u.PetrifiedTurns * (power * w.ability + w.initiative);
                else if (map)
                {
                    moves.Clear();
                    m.Collect(pair.Key, moves, u.Color);
                    value += Math.Min(moves.Count, 18) * w.mobility;
                    serial++;
                    int bestHeal = 0;
                    int entries = 0;
                    var enemyKing = sign > 0 ? darkKing : lightKing;
                    foreach (var move in moves)
                    {
                        if (w.assault > 0 && !move.Skill && u.Type != PieceType.King &&
                            Math.Abs(move.To.File - enemyKing.File) <= 1 && Math.Abs(move.To.Rank - enemyKing.Rank) <= 1)
                            entries++;
                        var targetSquare = m.TargetSquare(move);
                        if (!m.Units.TryGetValue(targetSquare, out var target)) continue;
                        if (target.Color == u.Color)
                        {
                            int healed = Math.Min(rules.healAmount, m.MaxHealth(target) - target.Health);
                            bestHeal = Math.Max(bestHeal, healed * (target.Type == PieceType.King ? 3 : 1));
                            continue;
                        }
                        int hit = move.Skill ? m.ActionDamage(move) : power;
                        if (hit <= 0) continue;
                        int i = targetSquare.ToDisplayIndex();
                        if (seen[i] != serial) { attackers[i]++; seen[i] = serial; }
                        strongest[i] = Math.Max(strongest[i], hit);
                    }
                    value += bestHeal * w.pressure;
                    value += Math.Min(3, entries) * power * w.assault * 3;
                }
                score += sign * value;
            }

            if (map)
                foreach (var pair in m.Units)
                {
                    int i = pair.Key.ToDisplayIndex();
                    if (attackers[i] == 0) continue;
                    var u = pair.Value;
                    bool activeThreat = u.Color != m.Turn;
                    int hp = u.Health + u.Shield;
                    int risk = w.pressure * Math.Min(hp, strongest[i])
                        + (attackers[i] - 1) * w.coordination * (1 + m.UnitDamage(u));
                    if (strongest[i] >= hp) risk += w.pressure * (2 + m.UnitDamage(u));
                    if (u.Type == PieceType.King)
                    {
                        if (!activeThreat && strongest[i] >= hp) KingInDanger = true;
                        risk += Math.Min(hp, strongest[i]) * (w.king + w.assault * 9);
                        if (activeThreat && strongest[i] >= hp) risk += 50000;
                    }
                    if (!activeThreat) risk /= 4;
                    else risk += w.initiative;
                    score += u.Color == PieceColor.Dark ? risk : -risk;
                }
            score += Savings(m.Coins[0], lightCost) - Savings(m.Coins[1], darkCost);
            return Math.Clamp(score, -200000, 200000);
        }

        int Savings(int gold, int cost) => cost == int.MaxValue ? 0 :
            gold * w.gold + (gold >= cost ? w.ability : 0);

        int Ability(RpgMatch m, RpgUnit u)
        {
            var rules = m.Rules;
            switch (u.Evolution)
            {
                case RpgEvolution.Skeleton:
                    return u.UsesLeft * (rules.returnHealth * w.health + w.ability);
                case RpgEvolution.Medusa:
                    return u.UsesLeft * rules.petrifyTurns * w.ability * 2;
                case RpgEvolution.Necromancer:
                    var fallen = m.LastFallen(u.Color);
                    return u.UsesLeft * w.ability + (u.UsesLeft > 0 && fallen.HasValue
                        ? rules.Damage(fallen.Value) * w.ability / 2 : 0);
                case RpgEvolution.Lancer:
                    return rules.lancerDamage * w.ability;
                case RpgEvolution.Standard:
                    return u.Type switch
                    {
                        PieceType.Pawn => rules.slashDamage * w.ability,
                        PieceType.Knight => rules.trojanCount * (rules.Health(PieceType.Pawn, RpgEvolution.Standard) * w.health / 2 + w.ability),
                        PieceType.Queen => rules.valkyrieBonusMoves * w.ability * 3,
                        PieceType.Rook => rules.catapultDamage * w.ability,
                        PieceType.Bishop => rules.healAmount * w.ability,
                        _ => w.ability
                    };
                default: return 0;
            }
        }
    }
}
