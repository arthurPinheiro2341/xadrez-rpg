using System;
using System.Collections.Generic;
using System.Linq;
using XadrezRpg.Board;
using XadrezRpg.Pieces;

namespace XadrezRpg.Combat
{
    public enum RpgDifficulty { Easy, Medium, Hard }

    // Difficulty changes decisions only; all levels execute the same legal actions and prices.
    public static class RpgBot
    {
        private const int CandidateLimit = 6;
        private const int ReplyLimit = 6;
        private const float KingValue = 10000;

        public static RpgPurchase? ChooseEvolution(RpgMatch match, RpgBalance balance,
            RpgDifficulty difficulty, Random random)
        {
            var available = match.Units.SelectMany(entry => RpgMatch.EvolutionOptions(entry.Value.Type)
                .Select(evolution => new RpgPurchase(entry.Key, evolution))).Where(match.CanEvolve).ToArray();
            if (available.Length == 0) return null;
            if (difficulty == RpgDifficulty.Easy)
                return random.NextDouble() < 0.5 ? available[random.Next(available.Length)] : (RpgPurchase?)null;
            return available.OrderByDescending(purchase => EvolutionValue(match, balance, purchase)).First();
        }

        private static float EvolutionValue(RpgMatch match, RpgBalance balance, RpgPurchase purchase)
        {
            var unit = match.Units[purchase.At];
            float value = unit.Type == PieceType.Rook ? 6 : unit.Type == PieceType.Knight ? 5
                : unit.Type == PieceType.Bishop ? 4 : unit.Type == PieceType.Queen ? 4 : 3;
            if (purchase.Evolution == RpgEvolution.Wall)
                value = balance.wallShield + (unit.Health < balance.Health(unit.Type) ? 4 : 1);
            if (purchase.Evolution == RpgEvolution.Skeleton)
                value = 2 + balance.returnHealth * 2;
            if (purchase.Evolution == RpgEvolution.Necromancer || purchase.Evolution == RpgEvolution.Medusa)
            {
                var upgraded = match.Copy();
                upgraded.Evolve(purchase);
                value = upgraded.Actions(purchase.At).Where(action => action.Skill)
                    .Select(action => ImmediateScore(upgraded, balance, action) * 0.6f).DefaultIfEmpty(1).Max();
            }
            if (purchase.Evolution == RpgEvolution.ShieldBearer)
                value = 2 + match.ShieldCapacity;
            if (purchase.Evolution == RpgEvolution.Lancer)
            {
                var next = match.Copy();
                next.Evolve(purchase);
                value = 2.5f + next.Actions(purchase.At).Where(a => a.Skill)
                    .Select(a => ImmediateScore(next, balance, a) * 0.35f).DefaultIfEmpty(0).Max();
            }
            return value * unit.Health / balance.Health(unit.Type) /
                Math.Max(1, balance.Cost(unit.Type, purchase.Evolution));
        }

        public static RpgAction? ChooseAction(RpgMatch match, RpgBalance balance,
            RpgDifficulty difficulty, Random random)
        {
            var actions = match.AllActions();
            if (actions.Count == 0) return null;
            if (difficulty == RpgDifficulty.Easy) return actions[random.Next(actions.Count)];
            var ranked = actions.Select(a => (action: a, score: ImmediateScore(match, balance, a)))
                .OrderByDescending(entry => entry.score).ToArray();
            if (difficulty == RpgDifficulty.Medium)
            {
                float best = ranked[0].score;
                var tied = ranked.Where(entry => Math.Abs(entry.score - best) < 0.001f).ToArray();
                return tied[random.Next(tied.Length)].action;
            }
            var side = match.Turn;
            float bestScore = float.NegativeInfinity;
            RpgAction bestAction = ranked[0].action;
            foreach (var entry in ranked.Take(CandidateLimit))
            {
                var next = match.Copy();
                next.Execute(entry.action);
                float score = Evaluate(next, side, balance);
                if (!next.Winner.HasValue)
                {
                    // Include the opponent's purchasable upgrade in the reply position.
                    if (next.Turn != side)
                    {
                        var upgrade = ChooseEvolution(next, balance, RpgDifficulty.Hard, random);
                        if (upgrade.HasValue) next.Evolve(upgrade.Value);
                    }
                    var replies = next.AllActions().OrderByDescending(a => ImmediateScore(next, balance, a)).Take(ReplyLimit).ToArray();
                    if (replies.Length > 0)
                    {
                        var values = new List<float>();
                        foreach (var reply in replies)
                        {
                            var response = next.Copy(); response.Execute(reply);
                            values.Add(Evaluate(response, side, balance));
                        }
                        score = next.Turn == side ? values.Max() : values.Min();
                    }
                }
                score += entry.score * 0.01f;
                if (score > bestScore) { bestScore = score; bestAction = entry.action; }
            }
            return bestAction;
        }

        private static float ImmediateScore(RpgMatch match, RpgBalance balance, RpgAction action)
        {
            var unit = match.Units[action.From];
            if (action.Skill && unit.Evolution == RpgEvolution.Necromancer && match.ReviveTarget.HasValue)
                return balance.Damage(match.ReviveTarget.Value) * 3 + balance.reviveHealth * 2;
            if (match.Units.TryGetValue(action.To, out var target))
            {
                if (action.Skill && unit.Evolution == RpgEvolution.Medusa)
                    return match.UnitDamage(target) * 2 + target.Health;
                if (target.Color == unit.Color)
                    return action.Skill ? Math.Min(balance.healAmount, balance.Health(target.Type) - target.Health) * 2 : 0;
                int damage = match.ActionDamage(action);
                int healthDamage = Math.Max(0, damage - target.Shield);
                bool lethal = target.Health <= healthDamage;
                return Math.Min(target.Health, healthDamage) * 3 + Math.Min(target.Shield, damage) * 2
                    + (lethal ? Value(target, balance) : 0)
                    + (target.Type == PieceType.King ? (lethal ? KingValue : 8) : 0);
            }
            float advance = unit.Color == PieceColor.Light ? action.To.Rank - action.From.Rank : action.From.Rank - action.To.Rank;
            float center = 3.5f - Math.Abs(3.5f - action.To.File);
            return advance * 0.15f + center * 0.1f;
        }

        private static float Value(RpgUnit unit, RpgBalance balance)
        {
            return unit.Type == PieceType.King ? KingValue : balance.Health(unit.Type) * 2
                + balance.Damage(unit.Type) * 3 + (unit.Evolved ? balance.Cost(unit.Type, unit.Evolution) : 0)
                + unit.Shield * 2 - unit.PetrifiedTurns * balance.Damage(unit.Type) * 2
                + (unit.Evolution == RpgEvolution.Skeleton ? unit.UsesLeft * balance.returnHealth * 2 : 0);
        }

        private static float Evaluate(RpgMatch match, PieceColor side, RpgBalance balance)
        {
            if (match.Winner.HasValue) return match.Winner == side ? KingValue * 10 : -KingValue * 10;
            return match.Units.Values.Sum(unit => (unit.Color == side ? 1 : -1)
                * (Value(unit, balance) + unit.Health * 3));
        }
    }
}
