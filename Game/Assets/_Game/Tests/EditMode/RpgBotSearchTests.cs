using System.Linq;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using XadrezRpg.Board;
using XadrezRpg.Combat;
using XadrezRpg.Pieces;

namespace XadrezRpg.Tests.EditMode
{
    public sealed class RpgBotSearchTests
    {
        RpgBalance cfg;
        RpgMatch m;
        static BoardCoordinate At(int x, int y) => new(x,y);

        [SetUp]
        public void Setup()
        {
            cfg = ScriptableObject.CreateInstance<RpgBalance>();
            m = new RpgMatch(cfg);
            m.Units.Clear();
            Add(0,0,PieceType.King);
            Add(7,7,PieceType.King, true);
        }

        [TearDown]
        public void Cleanup() => Object.DestroyImmediate(cfg);

        RpgUnit Add(int x, int y, PieceType type, bool dark = false)
        {
            var u = new RpgUnit { Type = type, Health = cfg.Health(type),
                Color = dark ? PieceColor.Dark : PieceColor.Light };
            m.Units[At(x,y)] = u;
            return u;
        }

        BotResult Think(RpgDifficulty level = RpgDifficulty.Hard, int depth = 3)
        {
            var limits = cfg.Profile(level).Snapshot();
            limits.depth = depth;
            limits.milliseconds = 0;
            limits.nodes = 35000;
            var key = m.PositionKey();
            var result = RpgBot.Search(m, limits, 1234);
            Assert.That(result.Key, Is.EqualTo(key));
            Assert.That(m.PositionKey(), Is.EqualTo(key));
            Assert.That(result.Plan.HasValue && result.Plan.Value.Legal(m), Is.True);
            return result;
        }

        void Play(BotPlan plan)
        {
            if (plan.Purchase.HasValue) Assert.That(m.Evolve(plan.Purchase.Value), Is.True);
            Assert.That(m.Execute(plan.Action), Is.True);
        }

        [TestCase(RpgDifficulty.Easy)]
        [TestCase(RpgDifficulty.Medium)]
        [TestCase(RpgDifficulty.Hard)]
        public void DecisivePurchaseIsPlannedWithTheLethalAction(RpgDifficulty level)
        {
            Add(7,5,PieceType.Pawn);
            m.Coins[0] = 3;
            m.Units[At(7,7)].Health = 2;
            var plan = Think(level).Plan.Value;
            Assert.That(plan.Purchase.Value.Evolution, Is.EqualTo(RpgEvolution.Lancer));
            Assert.That(m.Coins[0], Is.EqualTo(3));
            Play(plan);
            Assert.That(m.Winner, Is.EqualTo(PieceColor.Light));
            Assert.That(m.Coins[0], Is.Zero);
            Assert.That(plan.Legal(m), Is.False);
        }

        [TestCase(RpgDifficulty.Easy)]
        [TestCase(RpgDifficulty.Medium)]
        [TestCase(RpgDifficulty.Hard)]
        public void ProtectsKingInsteadOfCapturingQueen(RpgDifficulty level)
        {
            m.Units[At(0,0)].Health = 1;
            Add(0,7,PieceType.Rook,true);
            Add(4,3,PieceType.Rook);
            Add(4,4,PieceType.Queen,true).Health = 1;
            var r = Think(level, 2);
            Assert.That(r.Depth, Is.EqualTo(2));
            Play(r.Plan.Value);
            Assert.That(m.Units.ContainsKey(At(4,4)), Is.True);
            foreach (var reply in m.AllActions())
            {
                var copy = m.Copy();
                copy.Execute(reply);
                Assert.That(copy.Winner, Is.Null);
            }
        }

        [Test]
        public void JumpsBlockerKillsThenWinsWithSameValkyrie()
        {
            m.Units.Remove(At(7,7));
            Add(5,3,PieceType.King,true).Health = 3;
            Add(1,0,PieceType.Queen);
            Add(1,1,PieceType.Pawn);
            Add(1,3,PieceType.Pawn,true);
            m.Coins[0] = 5;
            var first = Think();
            Assert.That(first.Stop, Is.EqualTo(BotStop.ForcedWin));
            Assert.That(first.Depth, Is.EqualTo(2));
            Assert.That(first.Plan.Value.Purchase.Value.Evolution, Is.EqualTo(RpgEvolution.Standard));
            Play(first.Plan.Value);
            Assert.That(m.TurnNumber, Is.EqualTo(1));
            Assert.That(m.Turn, Is.EqualTo(PieceColor.Light));
            Assert.That(m.Coins[1], Is.Zero);
            var second = Think().Plan.Value;
            Assert.That(second.Purchase.HasValue, Is.False);
            Assert.That(second.Action.From, Is.EqualTo(At(1,3)));
            Play(second);
            Assert.That(m.Winner, Is.EqualTo(PieceColor.Light));
        }

        [Test]
        public void SavesGoldWhenUpgradeHasNoUsefulTarget()
        {
            // The pawn can promote immediately. Buying before promotion loses the class for no gain.
            Add(3,6,PieceType.Pawn);
            m.Coins[0] = 3;
            Assert.That(m.CanEvolve(At(3,6)), Is.True);
            var plan = Think(RpgDifficulty.Hard,2).Plan.Value;
            Assert.That(plan.Purchase.HasValue, Is.False);
            Play(plan);
            Assert.That(m.Coins[0], Is.EqualTo(3));
        }

        [Test]
        public void HealsActualDamageAndLeavesRealBoardIntact()
        {
            Add(1,1,PieceType.Bishop).Evolved = true;
            m.Units[At(0,0)].Health = 6;
            var plan = Think().Plan.Value;
            Assert.That(m.Units[At(0,0)].Health, Is.EqualTo(6));
            Assert.That(plan.Action.Skill, Is.True);
            Play(plan);
            Assert.That(m.Units[At(0,0)].Health, Is.EqualTo(9));
        }

        [TestCase(RpgEvolution.Standard,ResolutionEvent.Summoned)]
        [TestCase(RpgEvolution.Skeleton,ResolutionEvent.Returned)]
        public void SearchPreservesDeathEffectsAndTheReturnSquare(RpgEvolution evolution, ResolutionEvent kind)
        {
            Add(2,2,PieceType.Queen);
            Add(2,5,PieceType.Knight,true).Health = 1;
            m.Coins[1] = 3;
            Assert.That(m.Execute(new RpgAction(At(0,0),At(1,0))), Is.True);
            Assert.That(m.Evolve(new RpgPurchase(At(2,5),evolution)), Is.True);
            Assert.That(m.Execute(new RpgAction(At(7,7),At(7,6))), Is.True);
            var copy = m.Copy();
            Think(RpgDifficulty.Medium,2);
            Assert.That(copy.PositionKey(), Is.EqualTo(m.PositionKey()));
            Assert.That(copy.Execute(new RpgAction(At(2,2),At(2,5))), Is.True);
            Assert.That(copy.Events.Count(e => e.kind == kind), Is.EqualTo(kind == ResolutionEvent.Summoned ? 2 : 1));
            var evt = copy.Events.First(e => e.kind == kind);
            Assert.That(evt.at, Is.Not.EqualTo(At(2,5)));
            Assert.That(copy.Units[evt.at].Color, Is.EqualTo(PieceColor.Dark));
            Assert.That(m.Events, Is.Empty);
            Assert.That(m.Units[At(2,5)].Health, Is.EqualTo(2));
        }

        [Test]
        public void CopiesFreezeNumbersAndDoNotShareUnitState()
        {
            var at = At(2,2);
            Add(2,2,PieceType.Pawn);
            m.Coins[0] = 4;
            var copy = m.Copy();
            cfg.shieldCapacity = 7;
            cfg.shieldBearerCost = 4;
            Assert.That(copy.Evolve(new RpgPurchase(at,RpgEvolution.ShieldBearer)), Is.True);
            Assert.That(copy.Units[at].Shield, Is.EqualTo(3));
            Assert.That(copy.Coins[0], Is.EqualTo(1));
            Assert.That(m.Units[at].Shield, Is.Zero);
            Assert.That(m.Purchased, Is.False);
            Assert.That(m.Coins[0], Is.EqualTo(4));
            Assert.That(copy.PositionKey(), Is.Not.EqualTo(m.PositionKey()));
        }

        [TestCase(RpgDifficulty.Easy)]
        [TestCase(RpgDifficulty.Medium)]
        [TestCase(RpgDifficulty.Hard)]
        public void DefendsAgainstLancerBoughtWithTheNextIncome(RpgDifficulty level)
        {
            m.Units[At(0,0)].Health = 2;
            Add(0,2,PieceType.Pawn,true);
            Add(4,3,PieceType.Rook);
            Add(4,4,PieceType.Queen,true).Health = 1;
            m.Coins[1] = 2;
            Play(Think(level, 2).Plan.Value);
            Assert.That(m.Coins[1], Is.EqualTo(3));
            Assert.That(m.Units.ContainsKey(At(4,4)), Is.True);
            Assert.That(m.Evolve(new RpgPurchase(At(0,2),RpgEvolution.Lancer)), Is.True);
            foreach (var reply in m.AllActions())
            {
                var copy = m.Copy();
                copy.Execute(reply);
                Assert.That(copy.Winner, Is.Null);
            }
        }

        [Test]
        public void SearchCountsShieldBeforeChoosingTheWinningTarget()
        {
            Add(3,3,PieceType.Queen);
            Add(3,5,PieceType.Rook,true).Health = 2;
            m.Coins[1] = 2;
            m.Execute(new RpgAction(At(0,0),At(1,0)));
            Assert.That(m.Evolve(new RpgPurchase(At(3,5),RpgEvolution.Wall)), Is.True);
            m.Execute(new RpgAction(At(7,7),At(6,6)));
            m.Units[At(6,6)].Health = 5;
            var result = Think();
            Assert.That(m.Units[At(3,5)].Shield, Is.EqualTo(4));
            Assert.That(result.Plan.Value.Action.To, Is.EqualTo(At(6,6)));
            Play(result.Plan.Value);
            Assert.That(m.Winner, Is.EqualTo(PieceColor.Light));
        }

        [Test]
        public void SameSeedAndNodeBudgetGiveTheSameDecision()
        {
            m = new RpgMatch(cfg);
            foreach (var level in new[] {RpgDifficulty.Easy, RpgDifficulty.Medium, RpgDifficulty.Hard})
            {
                var a = Think(level,3);
                var b = Think(level,3);
                Assert.That(b.Plan, Is.EqualTo(a.Plan));
                Assert.That(b.Nodes, Is.EqualTo(a.Nodes));
                Assert.That(b.Depth, Is.EqualTo(a.Depth));
                Assert.That(b.Score, Is.EqualTo(a.Score));
            }
        }

        [Test]
        public void InterruptedIterationKeepsLastCompletedPlanAndCancelledSearchReturnsNothing()
        {
            m = new RpgMatch(cfg);
            var config = cfg.hard.Snapshot();
            config.milliseconds = 0;
            config.depth = 2;
            var baseline = RpgBot.Search(m,config,5);
            config.depth = 6;
            config.nodes = baseline.Nodes + 3;
            var limited = RpgBot.Search(m,config,5);
            Assert.That(limited.Depth, Is.EqualTo(2));
            Assert.That(limited.Stop, Is.EqualTo(BotStop.Nodes));
            Assert.That(limited.Plan, Is.EqualTo(baseline.Plan));
            config.nodes = 1;
            var fallback = RpgBot.Search(m,config,5);
            Assert.That(fallback.Depth, Is.Zero);
            Assert.That(fallback.Plan.Value.Legal(m), Is.True);
            var cancelled = RpgBot.Search(m,config,5,new CancellationToken(true));
            Assert.That(cancelled.Stop, Is.EqualTo(BotStop.Cancelled));
            Assert.That(cancelled.Plan.HasValue, Is.False);
            var stale = fallback.Key;
            m.Coins[1]++;
            Assert.That(m.PositionKey(), Is.Not.EqualTo(stale));
        }
    }
}
