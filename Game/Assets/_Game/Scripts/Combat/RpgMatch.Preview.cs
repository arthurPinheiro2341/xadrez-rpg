using System.Collections.Generic;
using XadrezRpg.Board;
using XadrezRpg.Pieces;

namespace XadrezRpg.Combat
{
    public sealed partial class RpgMatch
    {
        // Execution and the bot ask for legal actions. Inspection asks only for geometry,
        // even when there are no charges, fallen allies or valid occupants.
        public List<BoardCoordinate> SkillRange(BoardCoordinate from)
        {
            var area = new List<BoardCoordinate>();
            if (Units.TryGetValue(from, out var unit) && HasTargetedSkill(unit))
                CollectSkill(from, unit, null, area);
            return area;
        }

        public string SkillUnavailable(BoardCoordinate from)
        {
            if (!Units.TryGetValue(from, out var unit) || !HasTargetedSkill(unit)) return "Sem habilidade ativa.";
            if (unit.PetrifiedTurns > 0) return "Peça petrificada.";
            if (bonusPiece.HasValue && bonusPiece != from) return "Ação extra exclusiva da Valkíria.";
            if (unit.Evolution == RpgEvolution.Medusa && unit.UsesLeft <= 0) return "Petrificação já usada.";
            if (unit.Evolution == RpgEvolution.Necromancer)
            {
                if (unit.UsesLeft <= 0) return "Ressurreições esgotadas.";
                if (!LastFallen(unit.Color).HasValue) return "Nenhum aliado caído para reviver.";
            }
            return Actions(from).Exists(action => action.Skill) ? null : "Nenhum alvo ao alcance.";
        }

        private void CollectSkill(BoardCoordinate from, RpgUnit unit, List<RpgAction> legal, List<BoardCoordinate> area)
        {
            var side = unit.Color;
            bool preview = area != null;
            bool revive = unit.Evolution == RpgEvolution.Necromancer;
            bool medusa = unit.Evolution == RpgEvolution.Medusa;
            if (!preview && ((revive || medusa) && unit.UsesLeft <= 0 || revive && !LastFallen(side).HasValue)) return;

            if (unit.Type == PieceType.Pawn)
            {
                var line = area ?? skillSquares;
                line.Clear();
                if (unit.Evolution == RpgEvolution.Lancer)
                {
                    int direction = side == PieceColor.Light ? 1 : -1;
                    for (int step = 1; step <= LancerRange; step++)
                    {
                        if (!TrySquare(from.File, from.Rank + direction * step, out var at)) break;
                        line.Add(at);
                        if (Units.ContainsKey(at)) break;
                    }
                }
                else Front(from, side, line);
                if (!preview)
                    foreach (var at in line)
                        if (Units.TryGetValue(at, out var enemy) && enemy.Color != side)
                            legal.Add(new RpgAction(from, at, true));
                return;
            }

            bool heal = !revive && unit.Type == PieceType.Bishop;
            int radius = revive ? balance.reviveRange : medusa ? balance.petrifyRange :
                heal ? balance.healRange : balance.catapultRange;
            if (preview || revive)
            {
                for (int rank = 0; rank < 8; rank++)
                    for (int file = 0; file < 8; file++)
                    {
                        var at = new BoardCoordinate(file, rank);
                        if (Distance(from, at) > radius || (at == from && !heal)) continue;
                        if (preview) area.Add(at);
                        else if (!Units.ContainsKey(at)) legal.Add(new RpgAction(from, at, true));
                    }
                return;
            }
            // No 64-cell scan in the hot path for abilities that target a piece.
            foreach (var pair in Units)
            {
                var target = pair.Value;
                if (heal ? target.Color != side || target.Health >= MaxHealth(target) : target.Color == side) continue;
                if (medusa && (target.Type == PieceType.King || target.PetrifiedTurns > 0)) continue;
                if (Distance(from, pair.Key) <= radius) legal.Add(new RpgAction(from, pair.Key, true));
            }
        }

        private readonly List<BoardCoordinate> skillSquares = new(3);

        private static void Front(BoardCoordinate from, PieceColor side, List<BoardCoordinate> squares)
        {
            int rank = from.Rank + (side == PieceColor.Light ? 1 : -1);
            for (int dx = -1; dx <= 1; dx++)
                if (TrySquare(from.File + dx, rank, out var at)) squares.Add(at);
        }

        public List<BoardCoordinate> PreviewImpact(RpgAction action)
        {
            var area = new List<BoardCoordinate>();
            if (!Actions(action.From).Exists(a => a.To == action.To && a.Skill == action.Skill)) return area;
            var victim = TargetSquare(action);
            bool attack = Units.TryGetValue(victim, out var defender) && defender.Color != Turn;
            if (attack || action.Skill) ImpactSquares(action, Units[action.From], victim, attack, area);
            return area;
        }

        private static void ImpactSquares(RpgAction action, RpgUnit unit, BoardCoordinate victim, bool attack,
            List<BoardCoordinate> area)
        {
            area.Clear();
            if (unit.Type == PieceType.Pawn && unit.Evolution == RpgEvolution.Standard && attack && victim == action.To)
                Front(action.From, unit.Color, area);
            else area.Add(victim);
        }
    }
}
