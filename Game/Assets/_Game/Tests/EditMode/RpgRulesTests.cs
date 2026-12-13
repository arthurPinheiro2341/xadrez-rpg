using System.Linq;
using NUnit.Framework;
using UnityEngine;
using XadrezRpg.Board;
using XadrezRpg.Combat;
using XadrezRpg.Pieces;
using XadrezRpg.Turns;

namespace XadrezRpg.Tests.EditMode
{
    public sealed class RpgRulesTests
    {
        RpgBalance cfg;
        RpgMatch game;
        const PieceColor White = PieceColor.Light, Black = PieceColor.Dark;
        static BoardCoordinate A(int x, int y) => new(x, y);
        static RpgAction Move(int x, int y, int f, int r, bool skill = false) => new(A(x,y), A(f,r), skill);
        void Play(RpgAction move) => Assert.That(game.Execute(move), Is.True, $"{move.From}-{move.To}");
        RpgUnit Put(int x, int y, PieceType type, PieceColor color, bool standard = false)
        {
            var u = new RpgUnit { Type = type, Color = color, Evolved = standard };
            u.Health = game.MaxHealth(u);
            return game.Units[A(x,y)] = u;
        }

        [SetUp] public void Start()
        {
            cfg = ScriptableObject.CreateInstance<RpgBalance>();
            game = new RpgMatch(cfg);
        }

        [TearDown] public void End() => Object.DestroyImmediate(cfg);

        [Test]
        public void EmptyAndBlockedSkillRangeNeverGrantsAnAction()
        {
            game.Units.Clear();
            Put(3, 2, PieceType.Pawn, White);
            game.Coins[0] = 10;
            Assert.That(game.Evolve(new RpgPurchase(A(3,2), RpgEvolution.Lancer)), Is.True);
            var key = game.PositionKey();
            CollectionAssert.AreEquivalent(new[] { A(3,3), A(3,4) }, game.SkillRange(A(3,2)));
            Assert.That(game.Actions(A(3,2)).Any(a => a.Skill), Is.False);
            Assert.That(game.Execute(Move(3,2,3,4,true)), Is.False);
            Assert.That(game.PositionKey(), Is.EqualTo(key));
            Put(3,3,PieceType.Pawn,White);
            Put(3,4,PieceType.Rook,Black);
            CollectionAssert.AreEqual(new[] { A(3,3) }, game.SkillRange(A(3,2)));
            Assert.That(game.PreviewImpact(Move(3,2,3,4,true)), Is.Empty);
            Assert.That(game.Execute(Move(3,2,3,4,true)), Is.False);
        }

        [Test]
        public void SpentMedusaCanInspectButCannotCastAgain()
        {
            game.Units.Clear();
            game.Coins[0] = 10;
            Put(3,3,PieceType.Queen,White);
            Put(3,4,PieceType.Pawn,Black);
            Put(4,4,PieceType.Rook,Black);
            Assert.That(game.Evolve(new RpgPurchase(A(3,3), RpgEvolution.Medusa)), Is.True);
            var range = game.SkillRange(A(3,3));
            Play(Move(3,3,3,4,true));
            Play(Move(4,4,4,5));
            Assert.That(game.SkillUnavailable(A(3,3)), Does.Contain("usada"));
            CollectionAssert.AreEqual(range, game.SkillRange(A(3,3)));
            Assert.That(game.Execute(Move(3,3,4,5,true)), Is.False);
            Assert.That(game.Units[A(4,5)].PetrifiedTurns, Is.Zero);
        }

        [Test]
        public void CutFootprintIsSharedWithDamageAndMirrorsForDark()
        {
            game.Units.Clear();
            Put(0,1,PieceType.Pawn,White);
            Put(2,4,PieceType.Pawn,Black,true);
            Put(1,3,PieceType.Rook,White);
            Put(3,3,PieceType.Bishop,White);
            Play(Move(0,1,0,2));
            var cut = Move(2,4,1,3,true);
            var area = game.PreviewImpact(cut);
            CollectionAssert.AreEquivalent(new[]{A(1,3),A(2,3),A(3,3)}, area);
            Assert.That(game.TryResolveImpact(cut,out var hits), Is.True);
            CollectionAssert.AreEquivalent(new[]{A(1,3),A(3,3)}, hits.Select(h=>h.At));
        }

        [Test]
        public void SupportRangeIncludesSelfButNeedsAWoundAndRespectsConfiguredRadius()
        {
            game.Units.Clear();
            cfg.healRange = 1;
            var healer = Put(0,0,PieceType.Bishop,White,true);
            CollectionAssert.AreEquivalent(new[]{A(0,0),A(0,1),A(1,0),A(1,1)}, game.SkillRange(A(0,0)));
            Assert.That(game.Actions(A(0,0)).Any(a => a.Skill), Is.False);
            healer.Health--;
            Assert.That(game.Actions(A(0,0)).Single(a => a.Skill).To, Is.EqualTo(A(0,0)));
        }

        [Test] public void EveryClassKeepsWoundsAndUsesConfiguredStatsOnCopies()
        {
            int count = 0;
            foreach (PieceType type in System.Enum.GetValues(typeof(PieceType)))
            {
                var options = RpgMatch.EvolutionOptions(type);
                Assert.That(options.Select(o => cfg.Damage(type,o)).Distinct().Count(), Is.EqualTo(options.Count));
                foreach (var option in options)
                {
                    var m = new RpgMatch(cfg);
                    var at = m.Units.First(p => p.Value.Type == type && p.Value.Color == White).Key;
                    m.Coins[0] = 10;
                    m.Units[at].Health -= 2;
                    var copy = m.Copy();
                    var buy = new RpgPurchase(at, option);
                    Assert.That(m.Evolve(buy) && copy.Evolve(buy), Is.True);
                    var u = m.Units[at];
                    Assert.That(u.Health, Is.EqualTo(cfg.Health(type, option) - 2));
                    Assert.That(m.MaxHealth(u), Is.GreaterThan(cfg.Health(type)));
                    Assert.That(m.UnitDamage(u), Is.EqualTo(cfg.Damage(type,option)));
                    Assert.That(copy.UnitDamage(copy.Units[at]), Is.EqualTo(m.UnitDamage(u)));
                    Assert.That(copy.PositionKey(), Is.EqualTo(m.PositionKey()));
                    count++;
                }
            }
            Assert.That(count, Is.EqualTo(11));
        }

        [Test] public void StoneAndSlashDoNotScaleWithNormalAttacks()
        {
            game.Units.Clear();
            cfg.catapulta.attack = 12;
            cfg.cavaleiro.attack = 6;
            Put(0,0,PieceType.Rook,White,true);
            Put(1,2,PieceType.Rook,Black);
            Assert.That(game.ActionDamage(Move(0,0,1,2,true)), Is.EqualTo(3));
            Assert.That(game.ActionDamage(Move(0,0,1,2)), Is.EqualTo(12));
            Put(3,3,PieceType.Pawn,White,true);
            var primary = Put(4,4,PieceType.Rook,Black);
            var neighbor = Put(3,4,PieceType.Rook,Black);
            Assert.That(game.ActionDamage(Move(3,3,3,4,true)), Is.EqualTo(2));
            Play(Move(3,3,4,4));
            Assert.That(primary.Health, Is.EqualTo(1));
            Assert.That(neighbor.Health, Is.EqualTo(5));
        }

        [Test] public void ShieldBreakCannotHealOrKillAWoundedPawnByChangingTheCap()
        {
            game.Coins[0] = 3;
            var p = game.Units[A(1,1)];
            Assert.That(game.Evolve(new RpgPurchase(A(1,1),RpgEvolution.ShieldBearer)), Is.True);
            p.Health = 1;
            Put(1,4,PieceType.Rook,Black);
            cfg.damage[(int)PieceType.Rook] = cfg.shieldCapacity;
            Play(Move(0,1,0,2));
            Play(Move(1,4,1,1));
            Assert.That(p.Health, Is.EqualTo(1));
            Assert.That(p.Evolved, Is.False);
            Assert.That(game.Units[A(1,1)], Is.SameAs(p));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void TrojanAtCornerRespectsActualFreeSquares(int spaces)
        {
            game.Units.Clear();
            var attacker = Put(1,2,PieceType.Knight,White);
            Put(0,0,PieceType.Knight,Black,true).Health = 1;
            var blocker = Put(1,1,PieceType.Rook,Black);
            if (spaces < 2) Put(1,0,PieceType.Pawn,Black);
            if (spaces == 0) Put(0,1,PieceType.Pawn,Black);
            Play(Move(1,2,0,0));
            Assert.That(game.Units[A(0,0)], Is.SameAs(attacker));
            Assert.That(game.Units[A(1,1)], Is.SameAs(blocker));
            Assert.That(game.Events.Select(e=>e.at).Distinct().Count(), Is.EqualTo(spaces));
            foreach (var e in game.Events)
            {
                Assert.That(e.kind, Is.EqualTo(ResolutionEvent.Summoned));
                Assert.That(game.Units[e.at].Evolution, Is.EqualTo(RpgEvolution.Standard));
                Assert.That(game.Units[e.at].Health, Is.EqualTo(cfg.cavaleiro.maxHealth));
            }
        }

        [TestCase(White, false)]
        [TestCase(Black, false)]
        [TestCase(White, true)]
        [TestCase(Black, true)]
        public void ValkyrieStopsAtFirstRook(PieceColor owner, bool catapult)
        {
            game.Units.Clear();
            Put(1,1,PieceType.Queen,White,true);
            Put(2,2,PieceType.Pawn,White);
            Put(4,4,PieceType.Rook,owner,catapult);
            var copy = game.Copy();
            var legal = copy.Actions(A(1,1)).Select(a=>a.To).ToArray();
            Assert.That(legal, Does.Contain(A(3,3)));
            Assert.That(legal.Contains(A(4,4)), Is.EqualTo(owner == Black));
            Assert.That(legal.Contains(A(5,5)), Is.False);
            Assert.That(game.Execute(Move(1,1,5,5)), Is.False);
        }

        void ClearHome()
        {
            for (int x = 1; x < 7; x++)
                if (x != 4) game.Units.Remove(A(x,0));
        }

        [TestCase(2, 0, 3)]
        [TestCase(6, 7, 5)]
        public void CastleMovesBothExactlyOnce(int destination, int corner, int crossing)
        {
            ClearHome();
            var rook = game.Units[A(corner,0)];
            var king = game.Units[A(4,0)];
            Assert.That(game.Copy().Execute(Move(4,0,destination,0)), Is.True);
            Play(Move(4,0,destination,0));
            Assert.That(game.Units[A(crossing,0)], Is.SameAs(rook));
            Assert.That(game.Units[A(destination,0)], Is.SameAs(king));
            Assert.That(king.CastleEligible || rook.CastleEligible, Is.False);
            Assert.That(game.TurnNumber, Is.EqualTo(2));
            Assert.That(game.Coins, Is.EqualTo(new[] {1,1}));
        }

        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        public void CastleRejectsNonLethalThreatAtEachKingSquare(int file)
        {
            ClearHome();
            game.Units.Remove(A(file,1));
            Put(file,3,PieceType.Rook,Black);
            Assert.That(game.Execute(Move(4,0,6,0)), Is.False);
            Assert.That(game.Actions(A(4,0)).Any(a=>a.To == A(5,0)), Is.True);
        }

        [Test] public void CatapultCanForbidCastlingThroughAPawnScreen()
        {
            ClearHome();
            Put(5,2,PieceType.Rook,Black,true);
            Assert.That(game.Execute(Move(4,0,6,0)), Is.False);
            game.Units[A(5,2)].Evolved = false;
            Play(Move(4,0,6,0));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ReturningHomeAndEvolvingDoesNotGiveBackCastling(bool kingMoves)
        {
            ClearHome();
            int x = kingMoves ? 4 : 7;
            Play(Move(x,0,5,0));
            Play(Move(0,6,0,5));
            Play(Move(5,0,x,0));
            Play(Move(0,5,0,4));
            Assert.That(game.Evolve(A(7,0)), Is.True);
            Assert.That(game.Copy().Execute(Move(4,0,6,0)), Is.False);
            Assert.That(game.Units[A(x,0)].CastleEligible, Is.False);
        }

        [Test] public void CastleRightBelongsOnlyToOriginalPiecesAndAffectsHash()
        {
            Assert.That(game.Execute(Move(4,0,6,0)), Is.False);
            ClearHome();
            var original = game.Copy();
            Put(7,0,PieceType.Rook,White);
            Assert.That(game.PositionKey(), Is.Not.EqualTo(original.PositionKey()));
            Assert.That(game.Execute(Move(4,0,6,0)), Is.False);
            original.Coins[0] = 3;
            Assert.That(original.Evolve(A(7,0)), Is.True);
            Assert.That(original.Execute(Move(4,0,6,0)), Is.True);
        }

        void PreparePassant()
        {
            Play(Move(4,1,4,3));
            Play(Move(0,6,0,5));
            Play(Move(4,3,4,4));
            Play(Move(3,6,3,4));
        }

        [TestCase(RpgEvolution.None, false)]
        [TestCase(RpgEvolution.ShieldBearer, false)]
        [TestCase(RpgEvolution.Standard, true)]
        [TestCase(RpgEvolution.Lancer, true)]
        public void PassantOnlyHitsThePassedPawn(RpgEvolution option, bool kill)
        {
            PreparePassant();
            var action = Move(4,4,3,5);
            var from = game.Units[action.From];
            var victim = game.Units[A(3,4)];
            var nearby = Put(5,5,PieceType.Pawn,Black);
            var copy = game.Copy();
            Assert.That(copy.EnPassantTarget, Is.EqualTo(action.To));
            Assert.That(copy.TargetSquare(action), Is.EqualTo(A(3,4)));
            if (option != RpgEvolution.None)
                Assert.That(game.Evolve(new RpgPurchase(action.From,option)), Is.True);
            game.AllActions();
            Assert.That(game.TryResolveImpact(action,out var hits), Is.True);
            Assert.That(hits.Single().At, Is.EqualTo(A(3,4)));
            Assert.That(game.Units[kill ? action.To : action.From], Is.SameAs(from));
            Assert.That(victim.Health, Is.EqualTo(kill ? 0 : 1));
            Assert.That(nearby.Health, Is.EqualTo(3));
            Assert.That(game.LastAction, Does.Contain("en passant"));
            game.CompleteResolution();
            Assert.That(game.EnPassantTarget, Is.Null);
            Assert.That(copy.Units[A(3,4)].Health, Is.EqualTo(3));
            Assert.That(copy.Execute(action), Is.True);
        }

        [Test] public void PassantExpiresOnOtherActionEvenWithBonusAndCannotRetarget()
        {
            PreparePassant();
            var clone = game.Copy();
            var victim = clone.Units[A(3,4)];
            clone.Units[A(3,4)] = new RpgUnit { Type = victim.Type, Color = Black, Health = victim.Health };
            Assert.That(clone.PositionKey(), Is.Not.EqualTo(game.PositionKey()));
            Assert.That(clone.Execute(Move(4,4,3,5)), Is.False);
            Put(2,3,PieceType.Queen,White,true);
            Play(Move(2,3,2,6));
            Assert.That(game.Turn, Is.EqualTo(White));
            Assert.That(game.EnPassantTarget, Is.Null);
            Play(Move(2,6,2,5));
            Play(Move(0,5,0,4));
            Assert.That(game.Execute(Move(4,4,3,5)), Is.False);
        }

        [Test] public void ClassicBothSidesAndCastlingThroughCheck()
        {
            var classic = new ChessGame();
            classic.LoadFen("r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1");
            Assert.That(classic.TryMove(A(4,0),A(2,0),PieceType.Queen,out var move) && move.IsCastle, Is.True);
            Assert.That(classic.GetPiece(A(3,0)).Type, Is.EqualTo(PieceType.Rook));
            Assert.That(classic.TryMove(A(4,7),A(6,7),PieceType.Queen,out move) && move.IsCastle, Is.True);
            classic.LoadFen("4kr2/8/8/8/8/8/8/4K2R w K - 0 1");
            Assert.That(classic.GetLegalMovesFrom(A(4,0)).Any(m=>m.IsCastle), Is.False);
            classic.LoadFen("4k3/8/8/3pP3/8/8/8/4K3 w - d6 0 1");
            Assert.That(classic.TryMove(A(4,0),A(5,0),PieceType.Queen,out _), Is.True);
            Assert.That(classic.EnPassantTarget, Is.Null);
        }

        [Test] public void FischerCountsDecisionsOnlyAndIncrementsOnceAfterValkyrie()
        {
            var clock = new MatchClock(10,420,3);
            clock.Tick(20);
            clock.Pause(22,true);
            clock.Pause(100,true);
            clock.Pause(200,false);
            Assert.That(clock.Remaining(White), Is.EqualTo(408));
            Assert.That(clock.TryBegin(208,White), Is.True);
            clock.Complete(300,White); // purchase
            Assert.That(clock.TryBegin(301,White), Is.True);
            clock.Complete(400,White); // bonus
            Assert.That(clock.TryBegin(401,White), Is.True);
            Assert.That(clock.TryBegin(402,White), Is.False);
            clock.Complete(500,Black);
            clock.Complete(501,Black);
            clock.Tick(502);
            Assert.That(clock.Remaining(White), Is.EqualTo(401));
            Assert.That(clock.Remaining(Black), Is.EqualTo(418));
            Assert.That(clock.BotBudget(2300,200), Is.EqualTo(2300));
        }

        [Test] public void FlagFallBeatsAQueuedMoveAndCannotBeRescuedByIncrement()
        {
            var clock = new MatchClock(0,420,3);
            var key = game.PositionKey();
            clock.Tick(419);
            Assert.That(clock.BotBudget(2300,200), Is.LessThan(800));
            Assert.That(clock.TryBegin(420,White), Is.False);
            clock.Complete(425,Black);
            Assert.That(clock.Expired, Is.EqualTo(White));
            Assert.That(clock.Remaining(White), Is.Zero);
            Assert.That(game.LoseOnTime(White), Is.True);
            Assert.That(game.LoseOnTime(Black), Is.False);
            Assert.That(game.Winner, Is.EqualTo(Black));
            Assert.That(game.Execute(Move(4,1,4,3)), Is.False);
            Assert.That(game.PositionKey(), Is.Not.EqualTo(key));
            var classic = new ChessGame();
            Assert.That(classic.LoseOnTime(White), Is.True);
            Assert.That(classic.Winner, Is.EqualTo(Black));
            Assert.That(classic.TryMove(A(4,1),A(4,3),PieceType.Queen,out _), Is.False);
        }
    }
}
