using NUnit.Framework;
using UnityEngine;
using XadrezRpg.Board;
using XadrezRpg.Pieces;
using XadrezRpg.Combat;
using System.Linq;
namespace XadrezRpg.Tests.EditMode
{
    public sealed class RpgMatchTests
    {
        private RpgBalance config;
        private RpgMatch match;
        private static BoardCoordinate At(int x, int y) => new BoardCoordinate(x, y);
        [SetUp] public void Setup() { config = ScriptableObject.CreateInstance<RpgBalance>(); match = new RpgMatch(config); }
        [TearDown] public void Cleanup() { Object.DestroyImmediate(config); }
        private void Empty() { match.Units.Clear(); Add(0,0,PieceType.King,PieceColor.Light); Add(7,7,PieceType.King,PieceColor.Dark); }
        private RpgUnit Add(int x,int y,PieceType type,PieceColor color,bool evolved=false)
        {
            var unit=new RpgUnit {Type=type,Color=color,Evolved=evolved,Health=config.Health(type)};
            match.Units[At(x,y)]=unit; return unit;
        }
        [Test]
        public void HealingReportsOnlyActualGainAndCannotRepeat()
        {
            Empty();
            Add(3,3,PieceType.Bishop,PieceColor.Light,true);
            var ally = Add(4,3,PieceType.Rook,PieceColor.Light);
            ally.Health--;
            var action = new RpgAction(At(3,3),At(4,3),true);
            Assert.That(match.TryResolveImpact(action, out var hits), Is.True);
            Assert.That(hits.Single().HealthAfter - hits.Single().HealthBefore, Is.EqualTo(1));
            Assert.That(match.TryResolveImpact(action, out _), Is.False);
            Assert.That(match.TurnNumber, Is.EqualTo(1));
            match.CompleteResolution();
            match.CompleteResolution();
            Assert.That(match.TurnNumber, Is.EqualTo(2));
        }

        [Test]
        public void SlashReportsOnlyRealTargetsAndChargesOnce()
        {
            Empty();
            Add(3,3,PieceType.Pawn,PieceColor.Light);
            Add(2,4,PieceType.Pawn,PieceColor.Dark);
            Add(3,4,PieceType.Pawn,PieceColor.Light);
            Add(4,4,PieceType.Pawn,PieceColor.Dark);
            match.Coins[0] = 10;
            var at = At(3,3);
            Assert.That(match.Evolve(at), Is.True);
            Assert.That(match.Evolve(at), Is.False);
            Assert.That(match.Coins[0], Is.EqualTo(10-config.Cost(PieceType.Pawn)));
            var action = new RpgAction(at,At(2,4),true);
            Assert.That(match.TryResolveImpact(action, out var hits), Is.True);
            CollectionAssert.AreEquivalent(new[]{At(2,4),At(4,4)}, hits.Select(i=>i.At));
            Assert.That(match.TryResolveImpact(action, out _), Is.False);
            Assert.That(match.Units[At(2,4)].Health, Is.EqualTo(config.Health(PieceType.Pawn) - config.slashDamage));
        }

        [Test] public void IncomeOnlyOnTurnChange()
        {
            match.Actions(At(4,1)); match.AllActions(); Assert.That(match.Coins[0],Is.EqualTo(1));
            Assert.That(match.Execute(new RpgAction(At(4,1),At(4,2))),Is.True);
            Assert.That(match.Coins[1],Is.EqualTo(1));
            Assert.That(match.Execute(new RpgAction(At(4,1),At(4,2))),Is.False);
            Assert.That(match.Coins[1],Is.EqualTo(1));
        }
        [Test]
        public void GoldCapsAtTenAndResumesAfterSpending()
        {
            match.Coins[0] = 9;
            match.Coins[1] = 10;
            Assert.That(match.Execute(new RpgAction(At(4,1), At(4,2))), Is.True);
            Assert.That(match.Coins[1], Is.EqualTo(10));
            Assert.That(match.Evolve(At(0,6)), Is.True);
            Assert.That(match.Coins[1], Is.EqualTo(7));
            Assert.That(match.Execute(new RpgAction(At(4,6), At(4,5))), Is.True);
            Assert.That(match.Coins[0], Is.EqualTo(10));
            Assert.That(match.Execute(new RpgAction(At(3,1), At(3,2))), Is.True);
            Assert.That(match.Coins[1], Is.EqualTo(8));
        }

        [Test] public void SurvivingTargetKeepsAttackerAtOrigin()
        {
            Empty(); var attacker=Add(3,3,PieceType.Rook,PieceColor.Light); var target=Add(3,5,PieceType.Rook,PieceColor.Dark);
            match.Execute(new RpgAction(At(3,3),At(3,5)));
            Assert.That(target.Health,Is.EqualTo(3)); Assert.That(match.Units[At(3,3)],Is.SameAs(attacker));
        }
        [Test] public void KingDeathEndsMatch()
        {
            Empty(); Add(7,5,PieceType.Queen,PieceColor.Light); match.Units[At(7,7)].Health=1;
            match.Execute(new RpgAction(At(7,5),At(7,7)));
            Assert.That(match.Winner,Is.EqualTo(PieceColor.Light)); Assert.That(match.AllActions(),Is.Empty);
        }
        [Test] public void EvolutionChargesOnceAndRejectsKing()
        {
            match.Coins[0]=10; Assert.That(match.Evolve(At(4,0)),Is.False);
            Assert.That(match.Evolve(At(0,1)),Is.True); Assert.That(match.Coins[0],Is.EqualTo(7));
            Assert.That(match.Evolve(At(1,1)),Is.False);
        }
        [Test] public void CavaleiroHitsThreeEnemies()
        {
            Empty(); Add(3,3,PieceType.Pawn,PieceColor.Light,true);
            for(int x=2;x<=4;x++) Add(x,4,PieceType.Pawn,PieceColor.Dark);
            match.Execute(new RpgAction(At(3,3),At(3,4),true));
            for(int x=2;x<=4;x++) Assert.That(match.Units[At(x,4)].Health,Is.EqualTo(1));
        }
        [Test] public void HealerRestoresLifeWithoutMoving()
        {
            Empty(); var healer=Add(3,3,PieceType.Bishop,PieceColor.Light,true);
            var target=Add(4,3,PieceType.Rook,PieceColor.Light); target.Health=1;
            match.Execute(new RpgAction(At(3,3),At(4,3),true));
            Assert.That(target.Health,Is.EqualTo(4)); Assert.That(match.Units[At(3,3)],Is.SameAs(healer));
        }
        [Test] public void CatapultStaysAfterKill()
        {
            Empty(); var catapult=Add(3,3,PieceType.Rook,PieceColor.Light,true); Add(4,5,PieceType.Pawn,PieceColor.Dark).Health=1;
            match.Execute(new RpgAction(At(3,3),At(4,5),true));
            Assert.That(match.Units.ContainsKey(At(4,5)),Is.False); Assert.That(match.Units[At(3,3)],Is.SameAs(catapult));
        }
        [Test] public void CatapultShotDealsThreeAndKillsHealthyPawn()
        {
            Empty(); Add(3,3,PieceType.Rook,PieceColor.Light,true);
            var target=Add(4,5,PieceType.Pawn,PieceColor.Dark);
            Assert.That(match.Execute(new RpgAction(At(3,3),At(4,5),true)),Is.True);
            Assert.That(target.Health, Is.Zero);
            Assert.That(match.LastAction,Does.Contain("3 de dano"));
        }
        [Test] public void CatapultShotCannotReachBeyondTwoSquares()
        {
            Empty(); Add(3,3,PieceType.Rook,PieceColor.Light,true);
            var target=Add(4,6,PieceType.Pawn,PieceColor.Dark);
            Assert.That(match.Execute(new RpgAction(At(3,3),At(4,6),true)),Is.False);
            Assert.That(target.Health,Is.EqualTo(3));
            Assert.That(match.Turn,Is.EqualTo(PieceColor.Light));
        }
        [Test] public void CatapultNormalAttackUsesItsOwnPower()
        {
            Empty(); Add(3,3,PieceType.Rook,PieceColor.Light,true);
            var target=Add(3,5,PieceType.Rook,PieceColor.Dark);
            Assert.That(match.Execute(new RpgAction(At(3,3),At(3,5))),Is.True);
            Assert.That(target.Health,Is.EqualTo(2));
        }
        [Test] public void TrojanSpawnsEvolvedPawnAfterOccupation()
        {
            Empty(); Add(3,3,PieceType.Rook,PieceColor.Light);
            Add(3,5,PieceType.Knight,PieceColor.Dark,true).Health=1;
            match.Execute(new RpgAction(At(3,3),At(3,5)));
            Assert.That(match.Units[At(3,5)].Color,Is.EqualTo(PieceColor.Light));
            Assert.That(match.Units[At(2,4)].Evolved,Is.True);
            Assert.That(match.Events.Count, Is.EqualTo(2));
            Assert.That(match.Events[0], Is.EqualTo((ResolutionEvent.Summoned, At(2,4))));
            Assert.That(match.Events[1], Is.EqualTo((ResolutionEvent.Summoned, At(3,4))));
        }
        [Test] public void ValkyrieBonusIsRestrictedAndDoesNotCreditIncome()
        {
            Empty(); Add(3,3,PieceType.Queen,PieceColor.Light,true); Add(3,4,PieceType.Pawn,PieceColor.Light); Add(3,5,PieceType.Pawn,PieceColor.Dark);
            Assert.That(match.Execute(new RpgAction(At(3,3),At(3,5))),Is.True);
            Assert.That(match.Turn,Is.EqualTo(PieceColor.Light)); Assert.That(match.Coins[0],Is.EqualTo(1));
            Assert.That(match.Events.Single(), Is.EqualTo((ResolutionEvent.ExtraAction, At(3,5))));
            Assert.That(match.Actions(At(0,0)),Is.Empty);
            Assert.That(match.Execute(new RpgAction(At(3,5),At(4,5))),Is.True);
            Assert.That(match.Turn,Is.EqualTo(PieceColor.Dark));
        }
        [Test] public void ValkyrieDealsFourWhileNormalQueenDealsFive()
        {
            Empty(); var queen=Add(3,3,PieceType.Queen,PieceColor.Light,true);
            var target=Add(3,5,PieceType.Rook,PieceColor.Dark);
            Assert.That(match.ActionDamage(new RpgAction(At(3,3),At(3,5))),Is.EqualTo(4));
            queen.Evolved=false;
            Assert.That(match.ActionDamage(new RpgAction(At(3,3),At(3,5))),Is.EqualTo(5));
            queen.Evolved=true;
            match.Execute(new RpgAction(At(3,3),At(3,5)));
            Assert.That(target.Health,Is.EqualTo(3));
            Assert.That(match.LastAction,Does.Contain("Valkíria"));
            Assert.That(match.LastAction,Does.Contain("3 restante"));
        }
        [TestCase(RpgDifficulty.Easy)]
        [TestCase(RpgDifficulty.Medium)]
        [TestCase(RpgDifficulty.Hard)]
        public void EveryDifficultyReturnsLegalActionsWithoutChangingMatch(RpgDifficulty difficulty)
        {
            Empty(); Add(3,3,PieceType.Rook,PieceColor.Light);
            Add(3,5,PieceType.Pawn,PieceColor.Dark);
            var choice=RpgBot.ChooseAction(match,config,difficulty,new System.Random(42));
            Assert.That(choice.HasValue,Is.True);
            Assert.That(match.Units[At(3,5)].Health,Is.EqualTo(3));
            Assert.That(match.Coins[0],Is.EqualTo(1));
            Assert.That(match.Execute(choice.Value),Is.True);
        }
        [TestCase(RpgDifficulty.Medium)]
        [TestCase(RpgDifficulty.Hard)]
        public void TacticalBotTakesWinningAttack(RpgDifficulty difficulty)
        {
            Empty(); Add(7,5,PieceType.Rook,PieceColor.Light);
            match.Units[At(7,7)].Health=1;
            var choice=RpgBot.ChooseAction(match,config,difficulty,new System.Random(1));
            Assert.That(choice.HasValue,Is.True);
            match.Execute(choice.Value);
            Assert.That(match.Winner,Is.EqualTo(PieceColor.Light));
        }
        [Test] public void HardBotAvoidsCaptureThatLosesRookOnReply()
        {
            Empty(); Add(3,3,PieceType.Rook,PieceColor.Light);
            Add(4,3,PieceType.Pawn,PieceColor.Dark);
            Add(3,4,PieceType.Pawn,PieceColor.Dark);
            Add(7,3,PieceType.Queen,PieceColor.Dark);
            var choice=RpgBot.ChooseAction(match,config,RpgDifficulty.Hard,new System.Random(1));
            Assert.That(choice.HasValue,Is.True);
            Assert.That(choice.Value.To,Is.EqualTo(At(3,4)));
        }

        [TestCase(1, 2, 5, RpgEvolution.ShieldBearer)]
        [TestCase(3, 0, 3, RpgEvolution.None)]
        [TestCase(6, 0, 2, RpgEvolution.None)]
        public void ShieldAbsorbsOwnDamageAndBreaksWithoutChangingRemainingLife(int damage, int shield, int life, RpgEvolution evolution)
        {
            Empty();
            var defender = Add(3, 3, PieceType.Pawn, PieceColor.Light);
            Add(3, 5, PieceType.Rook, PieceColor.Dark);
            var ally = Add(4, 3, PieceType.Pawn, PieceColor.Light);
            match.Coins[0] = config.shieldBearerCost;
            Assert.That(match.Evolve(new RpgPurchase(At(3, 3), RpgEvolution.ShieldBearer)), Is.True);
            Assert.That(match.Execute(new RpgAction(At(0, 0), At(0, 1))), Is.True);
            config.damage[(int)PieceType.Rook] = damage;

            Assert.That(match.TryResolveImpact(new RpgAction(At(3, 5), At(3, 3)), out var impacts), Is.True);
            Assert.That(defender.Shield, Is.EqualTo(shield));
            Assert.That(defender.Health, Is.EqualTo(life));
            Assert.That(defender.Type, Is.EqualTo(PieceType.Pawn));
            Assert.That(defender.Evolution, Is.EqualTo(evolution));
            Assert.That(ally.Health, Is.EqualTo(3));
            Assert.That(impacts.Single().ShieldBefore, Is.EqualTo(config.shieldCapacity));
            Assert.That(impacts.Single().ShieldBroken, Is.EqualTo(shield == 0));
            Assert.That(match.Copy().Units[At(3, 3)].Shield, Is.EqualTo(shield));
        }

        [TestCase(PieceColor.Light, 1)]
        [TestCase(PieceColor.Dark, -1)]
        public void LancerTargetsFirstEnemyStraightAheadAndStaysOnDistantKill(PieceColor color, int forward)
        {
            Empty();
            if (color == PieceColor.Dark) Assert.That(match.Execute(new RpgAction(At(0, 0), At(0, 1))), Is.True);
            var enemy = color == PieceColor.Light ? PieceColor.Dark : PieceColor.Light;
            var origin = At(3, 3);
            var near = At(3, 3 + forward);
            var far = At(3, 3 + 2 * forward);
            var lancer = Add(origin.File, origin.Rank, PieceType.Pawn, color);
            var victim = Add(far.File, far.Rank, PieceType.Pawn, enemy);
            victim.Health = config.lancerDamage;
            var purchase = new RpgPurchase(origin, RpgEvolution.Lancer);
            Assert.That(match.Evolve(purchase), Is.False);
            match.Coins[(int)color] = config.lancerCost;
            Assert.That(match.Evolve(purchase), Is.True);
            Assert.That(match.Actions(origin).Any(a => !a.Skill && a.To == near), Is.True);
            Add(near.File, near.Rank, PieceType.Pawn, color);
            Assert.That(match.Actions(origin).Any(a => a.Skill), Is.False);
            Add(near.File, near.Rank, PieceType.Pawn, enemy);
            Assert.That(match.Actions(origin).Single(a => a.Skill).To, Is.EqualTo(near));
            Assert.That(match.Execute(new RpgAction(origin, far, true)), Is.False);
            match.Units.Remove(near);
            Add(3, 3 + 3 * forward, PieceType.Pawn, enemy);
            Assert.That(match.Actions(origin).Single(a => a.Skill).To, Is.EqualTo(far));
            Assert.That(match.Execute(new RpgAction(origin, far, true)), Is.True);
            Assert.That(match.Units[origin], Is.SameAs(lancer));
            Assert.That(match.Units.ContainsKey(far), Is.False);
        }

        [Test]
        public void ImpactAppliesOnceAndHoldsTurnAndPurchasesUntilCompletion()
        {
            Empty();
            var attacker = Add(3, 3, PieceType.Rook, PieceColor.Light);
            var defender = Add(3, 5, PieceType.Pawn, PieceColor.Dark);
            var action = new RpgAction(At(3, 3), At(3, 5));
            Assert.That(match.TryResolveImpact(action, out var impacts), Is.True);
            Assert.That(impacts.Single().HealthBefore, Is.EqualTo(3));
            Assert.That(impacts.Single().HealthAfter, Is.Zero);
            Assert.That(defender.Health, Is.Zero);
            Assert.That(match.Units[action.To], Is.SameAs(attacker));
            Assert.That(match.TryResolveImpact(action, out _), Is.False);
            Assert.That(match.AllActions(), Is.Empty);
            Assert.That(match.Turn, Is.EqualTo(PieceColor.Light));
            Assert.That(match.Coins[1], Is.Zero);
            match.CompleteResolution();
            match.CompleteResolution();
            Assert.That(match.Turn, Is.EqualTo(PieceColor.Dark));
            Assert.That(match.Coins[1], Is.EqualTo(config.income));
        }

        [TestCase(RpgDifficulty.Easy, RpgEvolution.Lancer)]
        [TestCase(RpgDifficulty.Medium, RpgEvolution.Lancer)]
        [TestCase(RpgDifficulty.Hard, RpgEvolution.Lancer)]
        [TestCase(RpgDifficulty.Easy, RpgEvolution.ShieldBearer)]
        [TestCase(RpgDifficulty.Medium, RpgEvolution.ShieldBearer)]
        [TestCase(RpgDifficulty.Hard, RpgEvolution.ShieldBearer)]
        public void BotBuysNewClassesThroughSharedRules(RpgDifficulty difficulty, RpgEvolution evolution)
        {
            Empty();
            Add(3, 3, PieceType.Pawn, PieceColor.Light);
            var target = Add(3, 5, PieceType.King, PieceColor.Dark);
            target.Health = config.lancerDamage;
            config.evolutionCost[(int)PieceType.Pawn] = 100;
            config.shieldBearerCost = evolution == RpgEvolution.ShieldBearer ? 2 : 100;
            match.Coins[0] = 2;
            config.lancerCost = evolution == RpgEvolution.Lancer ? 2 : 100;
            var approach = new RpgAction(At(3, 3), At(3, 5), true);
            var random = new LastOptionRandom();
            var choice = RpgBot.ChooseEvolution(match, config, difficulty, random);
            Assert.That(choice.HasValue, Is.True);
            Assert.That(choice.Value.Evolution, Is.EqualTo(evolution));
            Assert.That(match.Coins[0], Is.EqualTo(2));
            Assert.That(match.Evolve(choice.Value), Is.True);
            Assert.That(match.Evolve(choice.Value), Is.False);
            var action = RpgBot.ChooseAction(match, config, difficulty, random);
            Assert.That(action.HasValue, Is.True);
            if (evolution == RpgEvolution.Lancer)
            {
                Assert.That(action.Value.Skill, Is.True);
                Assert.That(action.Value.To, Is.EqualTo(approach.To));
            }
            else Assert.That(match.Units[choice.Value.At].Shield, Is.EqualTo(config.shieldCapacity));
            Assert.That(match.Execute(action.Value), Is.True);
        }

        private void Buy(BoardCoordinate at, RpgEvolution option)
        {
            match.Coins[0] = config.maxGold;
            var purchase = new RpgPurchase(at, option);
            Assert.That(match.Evolve(purchase), Is.True);
            Assert.That(match.Evolve(purchase), Is.False);
            Assert.That(match.Coins[0], Is.EqualTo(config.maxGold - config.Cost(match.Units[at].Type, option)));
        }

        [Test]
        public void WallAbsorbsDamageWithoutCatapultOrLossOfClass()
        {
            Empty();
            var wall = Add(3,3,PieceType.Rook,PieceColor.Light);
            Add(3,5,PieceType.Queen,PieceColor.Dark);
            Buy(At(3,3), RpgEvolution.Wall);
            Assert.That(match.Actions(At(3,3)).Any(a => a.Skill), Is.False);
            Assert.That(match.Execute(new RpgAction(At(0,0), At(0,1))), Is.True);
            Assert.That(match.Execute(new RpgAction(At(3,5), At(3,3))), Is.True);
            Assert.That(wall.Health, Is.EqualTo(config.muralha.maxHealth - 1));
            Assert.That(wall.Shield, Is.Zero);
            Assert.That(wall.Evolution, Is.EqualTo(RpgEvolution.Wall));
        }

        [Test]
        public void NecromancerRevivesWithoutClassAndCopiesHaveIndependentGraves()
        {
            Empty();
            var bishop = At(1,2);
            Add(1,2,PieceType.Bishop,PieceColor.Light);
            Add(3,3,PieceType.Pawn,PieceColor.Light,true);
            Add(3,6,PieceType.Rook,PieceColor.Dark);
            Buy(bishop, RpgEvolution.Necromancer);
            Assert.That(match.Actions(bishop).Any(a => a.Skill), Is.False);
            Assert.That(match.Execute(new RpgAction(At(0,0),At(0,1))), Is.True);
            Assert.That(match.Execute(new RpgAction(At(3,6),At(3,3))), Is.True);
            Assert.That(match.Execute(new RpgAction(bishop, At(3,3), true)), Is.False);
            Assert.That(match.Execute(new RpgAction(bishop, At(5,2), true)), Is.False);
            var revive = new RpgAction(bishop, At(3,2), true);
            Assert.That(match.Copy().Execute(revive), Is.True);
            Assert.That(match.ReviveTarget, Is.EqualTo(PieceType.Pawn));
            Assert.That(RpgBot.ChooseAction(match, config, RpgDifficulty.Medium, new System.Random(1)).Value.Skill, Is.True);
            Assert.That(match.Execute(revive), Is.True);
            var restored = match.Units[revive.To];
            Assert.That(restored.Type, Is.EqualTo(PieceType.Pawn));
            Assert.That(restored.Health, Is.EqualTo(1));
            Assert.That(restored.Evolved, Is.False);
            Assert.That(match.Units[bishop].UsesLeft, Is.EqualTo(1));
        }

        [Test]
        public void NecromancerRevivesTwoInReverseOrderOnSeparateTurns()
        {
            Empty();
            var bishop = At(1,2);
            Add(1,2,PieceType.Bishop,PieceColor.Light);
            Add(3,4,PieceType.Pawn,PieceColor.Light);
            Add(3,3,PieceType.Knight,PieceColor.Light).Health = 1;
            Add(3,6,PieceType.Rook,PieceColor.Dark);
            Buy(bishop, RpgEvolution.Necromancer);
            Assert.That(match.Execute(new RpgAction(At(0,0),At(0,1))), Is.True);
            Assert.That(match.Execute(new RpgAction(At(3,6),At(3,4))), Is.True);
            Assert.That(match.Execute(new RpgAction(At(0,1),At(0,0))), Is.True);
            Assert.That(match.Execute(new RpgAction(At(3,4),At(3,3))), Is.True);
            Assert.That(match.ReviveTarget, Is.EqualTo(PieceType.Knight));
            var first = new RpgAction(bishop, At(3,2), true);
            var second = new RpgAction(bishop, At(1,1), true);
            Assert.That(match.TryResolveImpact(first, out _), Is.True);
            Assert.That(match.Events.Single(), Is.EqualTo((ResolutionEvent.Revived, first.To)));
            Assert.That(match.Execute(second), Is.False);
            match.CompleteResolution();
            Assert.That(match.Units[first.To].Type, Is.EqualTo(PieceType.Knight));
            Assert.That(match.Execute(second), Is.False);
            Assert.That(match.Units[bishop].UsesLeft, Is.EqualTo(1));
            Assert.That(match.Execute(new RpgAction(At(7,7),At(7,6))), Is.True);
            Assert.That(match.ReviveTarget, Is.EqualTo(PieceType.Pawn));
            Assert.That(match.Execute(second), Is.True);
            Assert.That(match.Units[second.To].Type, Is.EqualTo(PieceType.Pawn));
            Assert.That(match.Execute(new RpgAction(At(3,3),At(3,2))), Is.True);
            Assert.That(match.ReviveTarget, Is.EqualTo(PieceType.Knight));
            Assert.That(match.Execute(new RpgAction(bishop, At(2,2), true)), Is.False);
            Assert.That(match.Units[bishop].UsesLeft, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SkeletonReturnsOnceAfterOccupation(bool occupied)
        {
            Empty();
            var home = At(2,2);
            var knight = Add(2,2,PieceType.Knight,PieceColor.Light);
            var target = occupied ? home : At(4,3);
            Add(target.File,6,PieceType.Rook,PieceColor.Dark);
            knight.Health = 1;
            Buy(home,RpgEvolution.Skeleton);
            var first = occupied ? new RpgAction(At(0,0),At(0,1)) : new RpgAction(home,target);
            Assert.That(match.Execute(first), Is.True);
            Assert.That(match.Execute(new RpgAction(At(target.File,6),target)), Is.True);
            var square = occupied ? At(1,1) : home;
            Assert.That(match.Units[target].Color, Is.EqualTo(PieceColor.Dark));
            Assert.That(match.Units[square], Is.SameAs(knight));
            Assert.That(match.Events.Single(), Is.EqualTo((ResolutionEvent.Returned, square)));
            Assert.That(knight.Health, Is.EqualTo(2));
            Assert.That(knight.UsesLeft, Is.Zero);
            Assert.That(match.ReviveTarget, Is.Null);
            Add(square.File,5,PieceType.Rook,PieceColor.Dark);
            Assert.That(match.Execute(new RpgAction(occupied ? At(0,1) : At(0,0), At(1,0))), Is.True);
            Assert.That(match.Execute(new RpgAction(At(square.File,5),square)), Is.True);
            Assert.That(match.Units.Values.Contains(knight), Is.False);
            Assert.That(match.ReviveTarget, Is.EqualTo(PieceType.Knight));
        }

        [Test]
        public void SurroundedSkeletonCannotOverwriteOccupants()
        {
            Empty();
            var knight = Add(0,7,PieceType.Knight,PieceColor.Light);
            knight.Health = 1;
            Add(1,7,PieceType.Pawn,PieceColor.Dark);
            Add(1,6,PieceType.Pawn,PieceColor.Dark);
            Add(0,6,PieceType.Rook,PieceColor.Dark);
            Buy(At(0,7), RpgEvolution.Skeleton);
            Assert.That(match.Execute(new RpgAction(At(0,0),At(1,0))), Is.True);
            Assert.That(match.Execute(new RpgAction(At(0,6),At(0,7))), Is.True);
            // The attacker vacated a neighbour. It must become available for the return.
            Assert.That(match.Units[At(0,6)], Is.SameAs(knight));
        }

        [Test]
        public void BlockedReturnHasNoFreeNeighbourAndCreatesNoTrojan()
        {
            Empty();
            var knight = Add(0,7,PieceType.Knight,PieceColor.Light);
            knight.Health = 1;
            Add(1,7,PieceType.Pawn,PieceColor.Dark);
            Add(1,6,PieceType.Pawn,PieceColor.Dark);
            Add(0,6,PieceType.Pawn,PieceColor.Dark);
            Add(2,6,PieceType.Knight,PieceColor.Dark);
            Buy(At(0,7),RpgEvolution.Skeleton);
            Assert.That(match.Execute(new RpgAction(At(0,0),At(1,0))), Is.True);
            Assert.That(match.Execute(new RpgAction(At(2,6),At(0,7))), Is.True);
            Assert.That(match.Units.Values.Contains(knight), Is.False);
            Assert.That(match.Units[At(0,7)].Color, Is.EqualTo(PieceColor.Dark));
            Assert.That(match.Units.Count, Is.EqualTo(6));
            Assert.That(match.Events, Is.Empty);
            Assert.That(match.ReviveTarget, Is.EqualTo(PieceType.Knight));
        }

        [Test]
        public void MedusaBlocksOnlyOneEnemyTurnAndNeverTargetsKing()
        {
            Empty();
            var queen = At(5,5);
            var enemy = At(5,3);
            var medusa = Add(5,5,PieceType.Queen,PieceColor.Light);
            var victim = Add(5,3,PieceType.Rook,PieceColor.Dark);
            Add(5,4,PieceType.Pawn,PieceColor.Light);
            Add(2,5,PieceType.Pawn,PieceColor.Dark);
            Buy(queen,RpgEvolution.Medusa);
            Assert.That(match.UnitDamage(medusa), Is.EqualTo(config.Damage(PieceType.Queen)));
            Assert.That(match.Actions(queen).Any(a => !a.Skill && a.To == enemy), Is.False);
            Assert.That(match.Execute(new RpgAction(queen, At(7,7), true)), Is.False);
            Assert.That(match.Execute(new RpgAction(queen, At(2,5), true)), Is.False);
            Assert.That(match.Execute(new RpgAction(queen, enemy, true)), Is.True);
            Assert.That(match.Events.Single(), Is.EqualTo((ResolutionEvent.Petrified, enemy)));
            Assert.That(match.Units[queen], Is.SameAs(medusa));
            Assert.That(victim.Health, Is.EqualTo(config.Health(PieceType.Rook)));
            match.Coins[1] = 10;
            Assert.That(match.CanEvolve(enemy), Is.False);
            Assert.That(match.Copy().Actions(enemy), Is.Empty);
            Assert.That(match.Actions(enemy), Is.Empty);
            Assert.That(match.Execute(new RpgAction(At(7,7),At(6,7))), Is.True);
            Assert.That(victim.PetrifiedTurns, Is.Zero);
            Assert.That(match.Events.Single(), Is.EqualTo((ResolutionEvent.Released, enemy)));
            Assert.That(match.Actions(queen).Any(a => a.Skill), Is.False);
            Assert.That(match.Execute(new RpgAction(At(0,0),At(0,1))), Is.True);
            Assert.That(match.Actions(enemy), Is.Not.Empty);
        }

        [TestCase(PieceType.Knight, RpgEvolution.Skeleton)]
        [TestCase(PieceType.Bishop, RpgEvolution.Necromancer)]
        [TestCase(PieceType.Rook, RpgEvolution.Wall)]
        [TestCase(PieceType.Queen, RpgEvolution.Medusa)]
        public void BotCanPurchaseEachAlternative(PieceType type, RpgEvolution option)
        {
            Empty();
            Add(3,3,type,PieceColor.Light);
            config.evolutionCost[(int)type] = 20;
            match.Coins[0] = 10;
            foreach (RpgDifficulty level in System.Enum.GetValues(typeof(RpgDifficulty)))
            {
                var copy = match.Copy();
                var choice = RpgBot.ChooseEvolution(copy,config,level,new LastOptionRandom());
                Assert.That(choice.Value.Evolution, Is.EqualTo(option));
                Assert.That(copy.Evolve(choice.Value), Is.True);
                Assert.That(match.Units[At(3,3)].Evolved, Is.False);
            }
        }

        [Test]
        public void MedusaBotPetrifiesWithoutDamagingAndCopiesExpireIndependently()
        {
            Empty();
            var from = At(2,4);
            var target = At(4,3);
            Add(2,4,PieceType.Queen,PieceColor.Light);
            var enemy = Add(4,3,PieceType.Queen,PieceColor.Dark);
            Buy(from, RpgEvolution.Medusa);
            var action = RpgBot.ChooseAction(match, config, RpgDifficulty.Medium, new System.Random(0)).Value;
            Assert.That(action.Skill, Is.True);
            Assert.That(action.To, Is.EqualTo(target));
            Assert.That(match.Execute(action), Is.True);
            var simulation = match.Copy();
            Assert.That(simulation.Execute(new RpgAction(At(7,7), At(7,6))), Is.True);
            Assert.That(simulation.Units[target].PetrifiedTurns, Is.Zero);
            Assert.That(enemy.PetrifiedTurns, Is.EqualTo(1));
            Assert.That(enemy.Health, Is.EqualTo(config.Health(PieceType.Queen)));
        }

        [Test]
        public void MedusaCaptureDoesNotTriggerValkyrieBonus()
        {
            Empty();
            Add(2,2,PieceType.Queen,PieceColor.Light);
            Add(2,4,PieceType.Pawn,PieceColor.Dark);
            Buy(At(2,2), RpgEvolution.Medusa);
            Assert.That(match.Execute(new RpgAction(At(2,2),At(2,4))), Is.True);
            Assert.That(match.Turn, Is.EqualTo(PieceColor.Dark));
        }

        private sealed class LastOptionRandom : System.Random
        {
            public override double NextDouble() => 0.25;
            public override int Next(int maxValue) => maxValue - 1;
        }
    }
}
