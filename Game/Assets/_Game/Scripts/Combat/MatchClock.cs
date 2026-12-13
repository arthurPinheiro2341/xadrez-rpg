using System;
using XadrezRpg.Pieces;

namespace XadrezRpg.Combat
{
    // The caller supplies monotonic timestamps. No Unity dependency, frame counters or ticking coroutines.
    public sealed class MatchClock
    {
        private readonly double[] left;
        private readonly double increment;
        private double last;
        public PieceColor Active { get; private set; } = PieceColor.Light;
        public PieceColor? Expired { get; private set; }
        public bool Paused { get; private set; }
        public bool Resolving { get; private set; }
        public bool Finished { get; private set; }
        public bool Unlimited { get; }
        // An untimed game still uses the same turn and resolution locks.
        public bool CanAct => !Finished && !Paused && !Resolving;
        public bool Running => !Unlimited && CanAct;
        public double Remaining(PieceColor side) => left[(int)side];

        public MatchClock(double now, double seconds, double bonus, bool unlimited = false)
        {
            Unlimited = unlimited;
            left = new[] { seconds, seconds };
            increment = Math.Max(0, bonus);
            last = now;
        }

        public void Tick(double now)
        {
            double elapsed = Math.Max(0, now - last);
            last = Math.Max(last, now);
            if (!Running) return;
            int index = (int)Active;
            left[index] = Math.Max(0, left[index] - elapsed);
            if (left[index] > 0) return;
            Expired = Active;
            Finished = true;
        }

        public void Pause(double now, bool paused)
        {
            Tick(now);
            Paused = paused;
        }

        public bool TryBegin(double now, PieceColor player)
        {
            Tick(now);
            if (!CanAct || player != Active) return false;
            Resolving = true;
            return true;
        }

        public void Complete(double now, PieceColor next, bool gameOver = false)
        {
            if (Finished || !Resolving) return;
            Tick(now);
            Resolving = false;
            if (gameOver) { Finished = true; return; }
            if (next == Active) return;
            if (!Unlimited) left[(int)Active] += increment;
            Active = next;
        }

        public int BotBudget(int requestedMs, int reserveMs)
        {
            if (Unlimited) return Math.Max(1, requestedMs);
            int remaining = (int)Math.Min(int.MaxValue, Remaining(Active) * 1000);
            int available = Math.Max(1, remaining - Math.Max(0, reserveMs));
            return Math.Max(1, Math.Min(requestedMs, Math.Min(available, remaining / 3)));
        }
    }
}
