using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using XadrezRpg.Board;
using XadrezRpg.Pieces;

namespace XadrezRpg.Combat
{
    public enum RpgDifficulty { Easy, Medium, Hard }
    public enum BotStop { Depth, Time, Nodes, Cancelled, ForcedWin, ForcedLoss, NoActions }

    public readonly struct BotPlan
    {
        public readonly RpgPurchase? Purchase;
        public readonly RpgAction Action;
        public BotPlan(RpgPurchase? purchase, RpgAction action)
        {
            Purchase = purchase;
            Action = action;
        }

        public bool Legal(RpgMatch position)
        {
            if (Purchase.HasValue)
            {
                position = position.Copy();
                if (!position.Evolve(Purchase.Value)) return false;
            }
            foreach (var candidate in position.Actions(Action.From))
                if (candidate.To == Action.To && candidate.Skill == Action.Skill) return true;
            return false;
        }

        internal int Id => Action.From.ToDisplayIndex() | (Action.To.ToDisplayIndex() << 6)
            | (Action.Skill ? 4096 : 0) | (Purchase.HasValue ?
                (Purchase.Value.At.ToDisplayIndex() << 13) | ((int)Purchase.Value.Evolution << 19) : 0);
    }

    public sealed class BotResult
    {
        public BotPlan? Plan { get; internal set; }
        public int Depth { get; internal set; }
        public int Nodes { get; internal set; }
        public int Hits { get; internal set; }
        public int Deepest { get; internal set; }
        public int Score { get; internal set; }
        public double Milliseconds { get; internal set; }
        public BotStop Stop { get; internal set; }
        public ulong Key { get; internal set; }
    }

    public static class RpgBot
    {
        // The controller takes the detached copy and profile on the main thread before scheduling.
        public static BotResult Search(RpgMatch position, BotProfile profile, int seed,
            CancellationToken cancel = default) =>
            new Searcher(position.Copy(), profile.Snapshot(), seed, cancel).Run();

        // Compatibility for callers requesting only a move or specifically a purchase.
        public static RpgAction? ChooseAction(RpgMatch match, RpgBalance balance,
            RpgDifficulty difficulty, Random random) =>
            new Searcher(match.Copy(), balance.Profile(difficulty).Snapshot(), random.Next(), default,
                PurchaseMode.None).Run().Plan?.Action;

        public static RpgPurchase? ChooseEvolution(RpgMatch match, RpgBalance balance,
            RpgDifficulty difficulty, Random random) =>
            new Searcher(match.Copy(), balance.Profile(difficulty).Snapshot(), random.Next(), default,
                PurchaseMode.Required).Run().Plan?.Purchase;

        enum PurchaseMode { Any, None, Required }
        enum Bound { Exact, Lower, Upper }

        struct Entry
        {
            public int depth, extensions, ply, value, best;
            public Bound bound;
        }

        readonly struct Candidate : IComparable<Candidate>
        {
            public readonly BotPlan plan;
            public readonly int order;
            public readonly bool tactical;
            public Candidate(BotPlan plan, int order, bool tactical)
            {
                this.plan = plan;
                this.order = order;
                this.tactical = tactical;
            }
            public int CompareTo(Candidate other)
            {
                int comparison = other.order.CompareTo(order);
                return comparison != 0 ? comparison : plan.Id.CompareTo(other.plan.Id);
            }
        }

        sealed class Frame
        {
            internal readonly RpgMatch child;
            internal int killer = -1;
            internal readonly List<RpgImpact> hits = new(3);
            internal readonly List<RpgAction> moves = new(64), upgraded = new(32);
            internal readonly List<Candidate> direct = new(128);
            internal readonly List<RpgPurchase> buys = new(32);
            internal Frame(RpgMatch match) => child = match.Scratch();

            // An evolution changes only its owner's actions and stats, never the occupancy.
            // Generate this unit's moves after buying. Pair moves by *other* pieces lazily
            // with each legal purchase only if alpha-beta has not already cut the branch.
            internal void Generate(RpgMatch m, PurchaseMode mode, int first)
            {
                direct.Clear();
                buys.Clear();
                m.CollectAll(moves);
                if (mode != PurchaseMode.Required)
                    foreach (var action in moves) Add(m, null, action, first);
                if (mode != PurchaseMode.None && !m.Purchased && !m.HasBonus && !m.IsResolving && !m.Winner.HasValue)
                {
                    foreach (var pair in m.Units)
                    {
                        var u = pair.Value;
                        if (u.Color != m.Turn || u.Evolved || u.PetrifiedTurns > 0) continue;
                        var options = RpgMatch.EvolutionOptions(u.Type);
                        for (int i = 0; i < options.Count; i++)
                        {
                            var purchase = new RpgPurchase(pair.Key, options[i]);
                            if (!m.CanEvolve(purchase)) continue;
                            child.ResetFrom(m);
                            if (!child.Evolve(purchase)) continue;
                            buys.Add(purchase);
                            child.PrepareGeometry();
                            child.CollectUnit(pair.Key, upgraded);
                            foreach (var action in upgraded) Add(child, purchase, action, first);
                        }
                    }
                }
                direct.Sort();
            }

            internal IEnumerable<Candidate> Ordered(RpgMatch m, int first, bool tacticalOnly)
            {
                // The last iteration's principal variation may buy for a different piece.
                if (!tacticalOnly && first >= 0 && (first >> 19) != 0 && ((first >> 13) & 63) != (first & 63))
                    foreach (var buy in buys)
                        foreach (var action in moves)
                        {
                            var plan = new BotPlan(buy, action);
                            if (plan.Id == first) yield return Rank(m, plan);
                        }

                foreach (var candidate in direct) yield return candidate;
                if (tacticalOnly) yield break;
                // Attack/skill combinations before the unrelated quiet pairs.
                for (int pass = 0; pass < 2 && buys.Count != 0; pass++)
                    foreach (var move in moves)
                    {
                        var ranked = Rank(m, new BotPlan(null, move));
                        if (ranked.tactical != (pass == 0)) continue;
                        foreach (var purchase in buys)
                        {
                            if (move.From == purchase.At) continue;
                            var plan = new BotPlan(purchase, move);
                            if (plan.Id != first) yield return new Candidate(plan, ranked.order, ranked.tactical);
                        }
                    }
            }

            void Add(RpgMatch m, RpgPurchase? buy, RpgAction action, int first)
            {
                // Diagonal Cavalier attacks already exist as ordinary pawn captures.
                // Both choices have the same damage, targets, landing and turn outcome.
                if (action.Skill && action.To.File != action.From.File)
                {
                    var unit = m.Units[action.From];
                    if (unit.Type == PieceType.Pawn && unit.Evolution == RpgEvolution.Standard) return;
                }
                var plan = new BotPlan(buy, action);
                var candidate = Rank(m, plan);
                if (plan.Id == first) candidate = new Candidate(plan, candidate.order + 200000, candidate.tactical);
                direct.Add(candidate);
            }

            static Candidate Rank(RpgMatch m, BotPlan plan)
            {
                var a = plan.Action;
                var u = m.Units[a.From];
                int order = BotEvaluation.Center(a.To) - BotEvaluation.Center(a.From);
                if (plan.Purchase.HasValue) order--;
                bool tactical = a.Skill;
                if (m.Units.TryGetValue(a.To, out var target))
                {
                    tactical = true;
                    if (target.Color == u.Color)
                        order += Math.Min(m.Rules.healAmount, m.Rules.Health(target.Type) - target.Health)
                            * (target.Type == PieceType.King ? 800 : 85);
                    else
                    {
                        int damage = m.ActionDamage(a);
                        int hp = target.Health + target.Shield;
                        bool lethal = hp <= damage;
                        order += Math.Min(hp, damage) * 100 + (lethal ? 800 + 50 * m.UnitDamage(target) : 0);
                        if (target.Type == PieceType.King) order += lethal ? 100000 : 1600;
                        if (a.Skill && u.Evolution == RpgEvolution.Medusa) order += m.UnitDamage(target) * 80;
                    }
                }
                else if (a.Skill) order += 550;
                if (u.Type == PieceType.Pawn && (a.To.Rank == 0 || a.To.Rank == 7))
                {
                    order += 900;
                    tactical = true;
                }
                return new Candidate(plan, order, tactical);
            }
        }

        sealed class Searcher
        {
            const int Win = 1000000, Infinity = 2000000;
            readonly RpgMatch root;
            readonly BotProfile profile;
            readonly BotEvaluation evaluation;
            readonly Random random;
            readonly CancellationToken cancellation;
            readonly PurchaseMode rootMode;
            readonly BotResult report = new();
            readonly Stopwatch clock = new();
            readonly Dictionary<ulong, Entry> cache = new();
            readonly List<(BotPlan plan, int score)> choices = new();
            readonly Frame[] stack;
            bool interrupted;
            int iteration;

            internal Searcher(RpgMatch position, BotProfile limits, int seed, CancellationToken token, PurchaseMode mode = PurchaseMode.Any)
            {
                root = position;
                profile = limits;
                profile.depth = Math.Clamp(profile.depth, 1, 32);
                profile.extensions = Math.Clamp(profile.extensions, 0, 6);
                profile.tolerance = Math.Clamp(profile.tolerance, 0, 200);
                random = new Random(seed);
                cancellation = token;
                rootMode = mode;
                evaluation = new BotEvaluation(profile);
                stack = new Frame[profile.depth + profile.extensions + 2];
            }

            internal BotResult Run()
            {
                clock.Start();
                report.Key = root.PositionKey();
                report.Stop = BotStop.NoActions;
                for (iteration = 1; iteration <= profile.depth; iteration++)
                {
                    choices.Clear();
                    int score = Visit(root, iteration, iteration >= 3 ? profile.extensions : 0,
                        0, -Infinity, Infinity, false);
                    if (interrupted || choices.Count == 0) break;
                    int sign = root.Turn == PieceColor.Light ? 1 : -1;
                    int margin = Math.Abs(score) > Win / 2 ? 0 : profile.tolerance;
                    int eligible = 0;
                    foreach (var entry in choices)
                        if ((score - entry.score) * sign <= margin &&
                            (++eligible == 1 || (margin > 0 && random.Next(eligible) == 0)))
                            report.Plan = entry.plan;
                    report.Depth = iteration;
                    report.Score = score * sign;
                    report.Stop = BotStop.Depth;
                    if (Math.Abs(report.Score) > Win / 2)
                    {
                        report.Stop = report.Score > 0 ? BotStop.ForcedWin : BotStop.ForcedLoss;
                        break;
                    }
                }
                if (cancellation.IsCancellationRequested)
                {
                    report.Stop = BotStop.Cancelled;
                    report.Plan = null;
                }
                report.Milliseconds = clock.Elapsed.TotalMilliseconds;
                return report;
            }

            bool Stop()
            {
                if (cancellation.IsCancellationRequested) report.Stop = BotStop.Cancelled;
                else if (report.Nodes >= Math.Max(1, profile.nodes)) report.Stop = BotStop.Nodes;
                else if (profile.milliseconds > 0 && clock.ElapsedMilliseconds >= profile.milliseconds)
                    report.Stop = BotStop.Time;
                else return false;
                return interrupted = true;
            }

            static int Shift(int value, int delta) => Math.Abs(value) >= Win / 2 ? value : value + delta;

            int Visit(RpgMatch m, int depth, int extensions, int ply, int alpha, int beta, bool unstable)
            {
                if (ply > 0 && Stop()) return 0;
                report.Nodes++;
                if (ply > report.Deepest) report.Deepest = ply;
                if (m.Winner.HasValue) return m.Winner == PieceColor.Light ? Win - ply : ply - Win;
                bool extra = depth <= 0;
                if (extra && (extensions == 0 || (!unstable && !m.HasBonus)))
                    return evaluation.Evaluate(m);

                bool maximize = m.Turn == PieceColor.Light;
                int first = -1;
                ulong key = m.PositionKey();
                int originalAlpha = alpha, originalBeta = beta;
                if (cache.TryGetValue(key, out var entry))
                {
                    first = entry.best;
                    if (ply > 0 && entry.depth == depth && entry.extensions == extensions && entry.ply == ply)
                    {
                        report.Hits++;
                        if (entry.bound == Bound.Exact) return entry.value;
                        if (entry.bound == Bound.Lower) alpha = Math.Max(alpha, entry.value);
                        else beta = Math.Min(beta, entry.value);
                        if (alpha >= beta) return entry.value;
                    }
                }

                int best = maximize ? -Infinity : Infinity;
                int bestId = -1;
                bool tacticalOnly = extra && !m.HasBonus;
                if (tacticalOnly)
                {
                    // Stand pat only in the selective extension, never for a forced bonus.
                    int stand = evaluation.Evaluate(m);
                    if (evaluation.KingInDanger) tacticalOnly = false;
                    else
                    {
                        best = stand;
                        if (maximize) alpha = Math.Max(alpha, best);
                        else beta = Math.Min(beta, best);
                        if (alpha >= beta) return best;
                    }
                }

                var frame = stack[ply] ??= new Frame(root);
                if (first < 0) first = frame.killer;
                frame.Generate(m, ply == 0 ? rootMode : PurchaseMode.Any, first);
                foreach (var candidate in frame.Ordered(m, first, tacticalOnly))
                {
                    if (tacticalOnly && !candidate.tactical) continue;
                    var plan = candidate.plan;
                    if (ply == 0 && !report.Plan.HasValue) report.Plan = plan;
                    if (Stop()) return 0;
                    var child = frame.child;
                    child.ResetFrom(m);
                    if (plan.Purchase.HasValue && !child.Evolve(plan.Purchase.Value))
                        throw new InvalidOperationException("Invalid generated purchase");
                    frame.hits.Clear();
                    child.ResolveGenerated(plan.Action, frame.hits);
                    child.CompleteResolution();

                    // A ply is one resolved action (optional purchase included). A bonus may
                    // leave the same side in control. Never negate merely because depth changed.
                    int nextDepth = extra ? 0 : depth - 1;
                    int nextExtensions = extra ? extensions - 1 : extensions;
                    // Reward immediate tempo (especially a skipped enemy action that
                    // would otherwise expire before the leaf). Keep mate distances exact.
                    int tempo = 0;
                    foreach (var hit in frame.hits)
                    {
                        int swing = Math.Abs(hit.HealthAfter - hit.HealthBefore)
                            + Math.Abs(hit.ShieldAfter - hit.ShieldBefore);
                        tempo += swing * profile.initiative;
                    }
                    if (plan.Action.Skill && child.Units.TryGetValue(plan.Action.From, out var caster) && caster.Evolution == RpgEvolution.Medusa
                        && child.Units.TryGetValue(plan.Action.To, out var victim) && victim.PetrifiedTurns > 0)
                        tempo += m.UnitDamage(victim) * profile.ability * 2;
                    tempo *= (maximize ? 1 : -1) * (ply <= 1 ? 3 : 1);
                    int score = Visit(child, nextDepth, nextExtensions, ply + 1,
                        Shift(alpha, -tempo), Shift(beta, -tempo), candidate.tactical);
                    score = Shift(score, tempo);
                    if (interrupted) return 0;
                    if (ply == 0 && score > alpha && score < beta) choices.Add((plan, score));
                    if (maximize ? score > best : score < best)
                    {
                        best = score;
                        bestId = plan.Id;
                    }
                    // Widen the root window to obtain exact scores for the near-tie lottery.
                    int slack = ply == 0 && profile.tolerance > 0 && choices.Count < (frame.buys.Count > 0 ? 3 : 12)
                        ? profile.tolerance + 1 : 0;
                    if (maximize) alpha = Math.Max(alpha, best - slack);
                    else beta = Math.Min(beta, best + slack);
                    if (alpha >= beta || (maximize ? best == Win - ply - 1 : best == ply + 1 - Win))
                    {
                        frame.killer = bestId;
                        break;
                    }
                }

                if (Math.Abs(best) == Infinity) return evaluation.Evaluate(m);
                if (bestId >= 0 && cache.Count < 65536)
                    cache[key] = new Entry
                    {
                        depth = depth, extensions = extensions, ply = ply, value = best, best = bestId,
                        bound = best <= originalAlpha ? Bound.Upper : best >= originalBeta ? Bound.Lower : Bound.Exact
                    };
                return best;
            }
        }
    }
}
