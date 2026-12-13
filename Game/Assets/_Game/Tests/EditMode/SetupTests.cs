using System.Linq;
using NUnit.Framework;
using UnityEngine;
using XadrezRpg.Combat;
using XadrezRpg.Pieces;

namespace XadrezRpg.Tests.EditMode
{
    public sealed class SetupTests
    {
        [Test]
        public void UnlimitedDoesNotSpendOrAddTimeButStillLocksActions()
        {
            var clock = new MatchClock(0,60,3,unlimited:true);
            clock.Tick(86400);
            Assert.That(clock.Expired,Is.Null);
            Assert.That(clock.Running,Is.False);
            Assert.That(clock.BotBudget(2300,60000),Is.EqualTo(2300));
            clock.Pause(86401,true);
            Assert.That(clock.TryBegin(86402,PieceColor.Light),Is.False);
            clock.Pause(86403,false);
            Assert.That(clock.TryBegin(86404,PieceColor.Light),Is.True);
            Assert.That(clock.TryBegin(86405,PieceColor.Light),Is.False);
            clock.Complete(86406,PieceColor.Light);
            Assert.That(clock.TryBegin(86407,PieceColor.Light),Is.True);
            clock.Complete(86408,PieceColor.Dark);
            Assert.That(clock.TryBegin(86409,PieceColor.Light),Is.False);
            Assert.That(clock.TryBegin(172800,PieceColor.Dark),Is.True);
            clock.Complete(172801,PieceColor.Light,true);
            Assert.That(clock.Finished,Is.True);
            Assert.That(clock.CanAct,Is.False);
            Assert.That(clock.Expired,Is.Null);
            Assert.That(clock.Remaining(PieceColor.Light),Is.EqualTo(60));
            Assert.That(clock.Remaining(PieceColor.Dark),Is.EqualTo(60));
        }

        [TestCase(0, 3, false)]
        [TestCase(1, -1, false)]
        [TestCase(61, 0, false)]
        [TestCase(30, 61, false)]
        [TestCase(60, 60, true)]
        [TestCase(1, 0, true)]
        public void Limits(int minutes, int increment, bool accepted)
        {
            Assert.That(TimeControl.TryCreate(minutes,increment,out var control),Is.EqualTo(accepted));
            Assert.That(control.Minutes,Is.EqualTo(accepted ? minutes : 7));
            Assert.That(control.Bonus,Is.EqualTo(accepted ? increment : 3));
        }

        [Test]
        public void R01HasWholeLoopsAndAllContactsInsideOriginalClips()
        {
            var art = Resources.Load<HallSettings>("HallSettings");
            Assert.That(art.menuMusic.samples, Is.EqualTo(4608000));
            Assert.That(art.matchMusic.samples, Is.EqualTo(4800000));
            Assert.That(art.cues.Select(g => g.cue).Distinct().Count(),Is.EqualTo(38));
            Assert.That(art.cues.Count(g => g.takes.Length == 3), Is.EqualTo(12));
            var clips = art.cues.SelectMany(g => g.takes).ToList();
            Assert.That(clips.Select(t => t.clip).Distinct().Count(), Is.EqualTo(62));
            foreach (var t in clips)
            {
                Assert.That(t.clip.frequency,Is.EqualTo(48000));
                Assert.That(t.contact,Is.InRange(0,t.clip.samples-1));
            }
        }
    }
}
