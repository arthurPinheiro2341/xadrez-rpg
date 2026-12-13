using System;
using System.Collections.Generic;
using XadrezRpg.Board;
using XadrezRpg.Pieces;

namespace XadrezRpg.Combat
{
    public sealed partial class RpgMatch
    {
        public BoardCoordinate? EnPassantTarget { get; private set; }
        private RpgUnit vulnerable;
        private RpgMatch probe;
        private readonly List<RpgAction> threats = new(32);
        public bool TimedOut { get; private set; }

        public bool LoseOnTime(PieceColor side)
        {
            if (Winner.HasValue || resolving || Turn != side) return false;
            TimedOut = true;
            Winner = side == PieceColor.Light ? PieceColor.Dark : PieceColor.Light;
            LastAction = side == PieceColor.Light ? "Tempo esgotado. Escuras venceram." : "Tempo esgotado. Claras venceram.";
            return true;
        }

        // Use the actual victim for impacts, hints and search. Validate through Actions before executing.
        public BoardCoordinate TargetSquare(RpgAction action) =>
            !action.Skill && EnPassantTarget == action.To && action.From.File != action.To.File &&
            Units.TryGetValue(action.From, out var unit) && unit.Type == PieceType.Pawn && unit.Color == Turn
                ? new BoardCoordinate(action.To.File, action.From.Rank) : action.To;

        public bool IsCastle(RpgAction action) => !action.Skill &&
            Math.Abs(action.To.File - action.From.File) == 2 &&
            Units.TryGetValue(action.From, out var unit) && unit.Type == PieceType.King;

        public static (BoardCoordinate corner, BoardCoordinate crossing) CastleRook(BoardCoordinate from, BoardCoordinate to)
        {
            bool right = to.File > from.File;
            return (new BoardCoordinate(right ? 7 : 0, from.Rank), new BoardCoordinate(right ? 5 : 3, from.Rank));
        }

        private void CollectCastles(BoardCoordinate from, RpgUnit king, List<RpgAction> result)
        {
            if (from.File != 4 || from.Rank != (king.Color == PieceColor.Light ? 0 : 7)) return;
            for (int step = -1; step <= 1; step += 2)
            {
                var to = new BoardCoordinate(4 + 2 * step, from.Rank);
                var (corner, crossing) = CastleRook(from, to);
                if (!Units.TryGetValue(corner, out var rook) || rook.Color != king.Color ||
                    rook.Type != PieceType.Rook || !rook.CastleEligible || rook.PetrifiedTurns > 0 ||
                    Units.ContainsKey(crossing) || Units.ContainsKey(to) ||
                    (step < 0 && Units.ContainsKey(new BoardCoordinate(1, from.Rank)))) continue;

                // Recompute rays on each occupancy. Never move a unit on the live board.
                probe ??= Scratch();
                probe.ResetFrom(this);
                if (probe.Threatened(from, king.Color)) return;
                var movingKing = probe.Units[from];
                probe.Units.Remove(from);
                probe.Units.Add(crossing, movingKing);
                if (probe.Threatened(crossing, king.Color)) continue;
                probe.Units.Remove(crossing);
                probe.Units.Add(to, movingKing);
                probe.Units.Add(crossing, probe.Units[corner]);
                probe.Units.Remove(corner);
                if (!probe.Threatened(to, king.Color)) result.Add(new RpgAction(from, to));
            }
        }

        // Attacks by currently available enemies, including nonlethal skills. No hypothetical purchase.
        private bool Threatened(BoardCoordinate king, PieceColor owner)
        {
            PrepareGeometry();
            foreach (var pair in Units)
            {
                if (pair.Value.Color == owner) continue;
                threats.Clear();
                Collect(pair.Key, threats, pair.Value.Color, false);
                foreach (var action in threats)
                    if (action.To == king && ActionDamage(action) > 0) return true;
            }
            return false;
        }
    }
}
