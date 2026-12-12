using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using XadrezRpg.Board;
using XadrezRpg.Pieces;
using XadrezRpg.Turns;

namespace XadrezRpg.Combat
{
    public enum RpgEvolution { None, Standard, ShieldBearer, Lancer, Necromancer, Wall, Skeleton, Medusa }

    public sealed class RpgUnit
    {
        public PieceType Type;
        public PieceColor Color;
        public int Health;
        public int UsesLeft { get; internal set; }
        public int PetrifiedTurns { get; internal set; }
        public BoardCoordinate ReturnSquare { get; internal set; }
        public int Shield { get; internal set; }
        public RpgEvolution Evolution { get; internal set; }
        public bool Evolved
        {
            get => Evolution != RpgEvolution.None;
            set => Evolution = value ? RpgEvolution.Standard : RpgEvolution.None;
        }
    }

    public readonly struct RpgPurchase
    {
        public readonly BoardCoordinate At;
        public readonly RpgEvolution Evolution;
        public RpgPurchase(BoardCoordinate at, RpgEvolution evolution) { At = at; Evolution = evolution; }
    }

    public readonly struct RpgImpact
    {
        public readonly BoardCoordinate At;
        public readonly int HealthBefore, HealthAfter, MaxHealth, ShieldBefore, ShieldAfter, MaxShield;
        public bool ShieldBroken => ShieldBefore > 0 && ShieldAfter == 0;
        public RpgImpact(BoardCoordinate at, int healthBefore, int healthAfter, int maxHealth, int shieldBefore, int shieldAfter, int maxShield)
        {
            At = at;
            HealthBefore = healthBefore;
            HealthAfter = healthAfter;
            MaxHealth = maxHealth;
            ShieldBefore = shieldBefore;
            ShieldAfter = shieldAfter;
            MaxShield = maxShield;
        }
    }

    public readonly struct RpgAction
    {
        public readonly BoardCoordinate From, To;
        public readonly bool Skill;
        public RpgAction(BoardCoordinate from, BoardCoordinate to, bool skill = false)
        { From = from; To = to; Skill = skill; }
    }

    public enum ResolutionEvent { Revived, Summoned, Returned, Petrified, Released, ExtraAction }

    public sealed class RpgMatch
    {
        public readonly Dictionary<BoardCoordinate, RpgUnit> Units = new Dictionary<BoardCoordinate, RpgUnit>();
        public readonly int[] Coins = new int[2];
        public PieceColor Turn { get; private set; }
        public PieceColor? Winner { get; private set; }
        public int TurnNumber { get; private set; }
        public bool Purchased { get; private set; }
        public string LastAction { get; private set; } = "";
        private int bonusMoves;
        private BoardCoordinate? bonusPiece;
        private bool resolving;
        public bool IsResolving => resolving;
        private bool extraAction;
        private readonly List<(ResolutionEvent kind, BoardCoordinate at)> events = new();
        public IReadOnlyList<(ResolutionEvent kind, BoardCoordinate at)> Events => events;
        private readonly RpgBalance balance;
        private static readonly string[] NormalNames = { "Peão", "Torre", "Cavalo", "Bispo", "Rainha", "Rei" };
        private static readonly string[] StandardNames = { "Cavaleiro", "Muralha com Catapulta", "Cavalo de Troia", "Curandeiro", "Valkíria", "Rei" };
        private static readonly RpgEvolution[] PawnOptions = { RpgEvolution.Standard, RpgEvolution.ShieldBearer, RpgEvolution.Lancer };
        private static readonly RpgEvolution[] BishopOptions = { RpgEvolution.Standard, RpgEvolution.Necromancer };
        private static readonly RpgEvolution[] RookOptions = { RpgEvolution.Standard, RpgEvolution.Wall };
        private static readonly RpgEvolution[] KnightOptions = { RpgEvolution.Standard, RpgEvolution.Skeleton };
        private static readonly RpgEvolution[] QueenOptions = { RpgEvolution.Standard, RpgEvolution.Medusa };
        private readonly List<PieceType>[] fallen = { new List<PieceType>(), new List<PieceType>() };
        public PieceType? ReviveTarget => fallen[(int)Turn].Count == 0 ? null : fallen[(int)Turn][^1];

        public RpgMatch Copy()
        {
            var copy = new RpgMatch(balance, false)
            {
                Turn = Turn, Winner = Winner, TurnNumber = TurnNumber,
                Purchased = Purchased, LastAction = LastAction,
                bonusMoves = bonusMoves, bonusPiece = bonusPiece, resolving = resolving, extraAction = extraAction
            };
            Array.Copy(Coins, copy.Coins, Coins.Length);
            for (int i = 0; i < fallen.Length; i++) copy.fallen[i].AddRange(fallen[i]);
            foreach (var entry in Units)
                copy.Units.Add(entry.Key, new RpgUnit { Type = entry.Value.Type, Color = entry.Value.Color,
                    UsesLeft = entry.Value.UsesLeft, PetrifiedTurns = entry.Value.PetrifiedTurns, ReturnSquare = entry.Value.ReturnSquare,
                    Health = entry.Value.Health, Evolution = entry.Value.Evolution, Shield = entry.Value.Shield });
            return copy;
        }

        private RpgMatch(RpgBalance settings, bool initialize)
        { balance = settings; }

        public int UnitDamage(RpgUnit unit) => AttackDamage(unit.Type, unit.Evolution);

        public int AttackDamage(PieceType type, RpgEvolution evolution) =>
            evolution == RpgEvolution.Standard && type == PieceType.Queen
                ? balance.valkyrieDamage : balance.Damage(type);

        public static string BaseName(PieceType type) => NormalNames[(int)type];
        public static string UnitName(RpgUnit unit) => EvolutionName(unit.Type, unit.Evolution);
        public static string EvolutionName(PieceType type, RpgEvolution evolution) => evolution switch
        {
            RpgEvolution.Standard => StandardNames[(int)type],
            RpgEvolution.ShieldBearer => "Escudeiro",
            RpgEvolution.Lancer => "Lanceiro",
            RpgEvolution.Necromancer => "Necromante",
            RpgEvolution.Wall => "Muralha",
            RpgEvolution.Skeleton => "Cavalo Esqueleto",
            RpgEvolution.Medusa => "Medusa",
            _ => BaseName(type)
        };

        public string Describe(PieceType type, RpgEvolution evolution) => (type, evolution) switch
        {
            (_, RpgEvolution.None) => "Sem habilidade de classe.",
            (_, RpgEvolution.ShieldBearer) => $"Absorve {ShieldCapacity} de dano. Volta a Peão ao quebrar o escudo.",
            (_, RpgEvolution.Lancer) => $"{balance.lancerDamage} de dano frontal até {LancerRange} casas. A primeira peça bloqueia.",
            (_, RpgEvolution.Necromancer) => $"Revive 1 aliado por turno com {balance.reviveHealth} PV a até {balance.reviveRange} casas. Usos: {balance.reviveUses}.",
            (_, RpgEvolution.Wall) => $"Absorve {balance.wallShield} de dano. Ao quebrar, o escudo não se renova.",
            (_, RpgEvolution.Skeleton) => $"Volta com {balance.returnHealth} PV onde evoluiu ou em vizinha livre. Retornos: {balance.returnUses}.",
            (_, RpgEvolution.Medusa) => $"Petrifica inimigo até {balance.petrifyRange} casas, exceto Rei. Turnos: {balance.petrifyTurns}. Usos: {balance.petrifyUses}.",
            (PieceType.Pawn, _) => $"Causa {balance.Damage(type)} de dano a cada inimigo nas três casas à frente.",
            (PieceType.Bishop, _) => $"Cura {balance.healAmount} PV de um aliado a até {balance.healRange} casas.",
            (PieceType.Rook, _) => $"Atira sem se mover. Dano: {balance.catapultDamage}. Alcance: {balance.catapultRange} casas.",
            (PieceType.Knight, _) => "Ao morrer, invoca um Peão Cavaleiro em casa vizinha livre.",
            (PieceType.Queen, _) => $"Salta bloqueios. Dano: {balance.valkyrieDamage}. Ações extras por abate no turno: até {balance.valkyrieBonusMoves}.",
            _ => "Sem habilidade de classe."
        };
        public int ShieldLimit(RpgUnit unit) => unit.Evolution == RpgEvolution.Wall ? balance.wallShield : ShieldCapacity;
        public int ShieldCapacity => Math.Max(1, balance.shieldCapacity);
        private int LancerRange => Math.Clamp(balance.lancerRange, 1, 2);
        public static bool HasTargetedSkill(RpgUnit unit) => unit.Evolution == RpgEvolution.Lancer ||
            (unit.UsesLeft > 0 && (unit.Evolution == RpgEvolution.Medusa || unit.Evolution == RpgEvolution.Necromancer)) ||
            (unit.Evolution == RpgEvolution.Standard &&
                (unit.Type == PieceType.Pawn || unit.Type == PieceType.Bishop || unit.Type == PieceType.Rook));
        public RpgMatch(RpgBalance settings)
        {
            balance = settings;
            foreach (var entry in new ChessGame().GetPieces())
                Units.Add(entry.Coordinate, new RpgUnit { Type = entry.Piece.Type, Color = entry.Piece.Color, Health = settings.Health(entry.Piece.Type) });
            Turn = PieceColor.Light;
            BeginTurn();
        }

        private void BeginTurn()
        {
            TurnNumber++;
            Coins[(int)Turn] = Math.Min(balance.maxGold, Coins[(int)Turn] + balance.income);
            Purchased = false;
            bonusMoves = 0;
            bonusPiece = null;
        }

        public static IReadOnlyList<RpgEvolution> EvolutionOptions(PieceType type) => type switch
        {
            PieceType.King => Array.Empty<RpgEvolution>(),
            PieceType.Pawn => PawnOptions,
            PieceType.Bishop => BishopOptions,
            PieceType.Rook => RookOptions,
            PieceType.Knight => KnightOptions,
            PieceType.Queen => QueenOptions,
            _ => Array.Empty<RpgEvolution>()
        };

        public bool CanEvolve(BoardCoordinate at) => CanEvolve(new RpgPurchase(at, RpgEvolution.Standard));
        public bool CanEvolve(RpgPurchase purchase)
        {
            return !resolving && !Winner.HasValue && !bonusPiece.HasValue && !Purchased &&
                Units.TryGetValue(purchase.At, out var unit) && unit.Color == Turn && unit.PetrifiedTurns == 0 && !unit.Evolved &&
                EvolutionOptions(unit.Type).Contains(purchase.Evolution) &&
                Coins[(int)Turn] >= balance.Cost(unit.Type, purchase.Evolution);
        }

        public bool Evolve(BoardCoordinate at) => Evolve(new RpgPurchase(at, RpgEvolution.Standard));
        public bool Evolve(RpgPurchase purchase)
        {
            if (!CanEvolve(purchase)) return false;
            var unit = Units[purchase.At];
            Coins[(int)Turn] -= balance.Cost(unit.Type, purchase.Evolution);
            unit.Evolution = purchase.Evolution;
            if (unit.Evolution == RpgEvolution.ShieldBearer) unit.Shield = ShieldCapacity;
            if (unit.Evolution == RpgEvolution.Wall) unit.Shield = balance.wallShield;
            if (unit.Evolution == RpgEvolution.Skeleton) unit.ReturnSquare = purchase.At;
            unit.UsesLeft = unit.Evolution switch
            {
                RpgEvolution.Necromancer => balance.reviveUses,
                RpgEvolution.Skeleton => balance.returnUses,
                RpgEvolution.Medusa => balance.petrifyUses,
                _ => 0
            };
            Purchased = true;
            return true;
        }

        public List<RpgAction> Actions(BoardCoordinate from)
        {
            var result = new List<RpgAction>();
            if (resolving || Winner.HasValue || !Units.TryGetValue(from, out var unit) || unit.Color != Turn || unit.PetrifiedTurns > 0) return result;
            if (bonusPiece.HasValue && from != bonusPiece.Value) return result;
            // Reuse the existing chess movement generator with the current RPG occupancy.
            var geometry = new ChessGame();
            geometry.LoadFen(Fen(), false);
            foreach (var move in geometry.GeneratePseudoLegalMoves(from))
                if (!move.IsCastle && !move.IsEnPassant && (!move.Promotion.HasValue || move.Promotion == PieceType.Queen))
                    result.Add(new RpgAction(from, move.To));
            if (!unit.Evolved) return result;
            if (unit.Evolution == RpgEvolution.Necromancer && unit.UsesLeft > 0 && ReviveTarget.HasValue)
            {
                for (int rank = 0; rank < 8; rank++)
                    for (int file = 0; file < 8; file++)
                    {
                        var square = new BoardCoordinate(file, rank);
                        if (Distance(from, square) <= balance.reviveRange && !Units.ContainsKey(square))
                            result.Add(new RpgAction(from, square, true));
                    }
            }
            if (unit.Evolution == RpgEvolution.Medusa && unit.UsesLeft > 0)
                foreach (var entry in Units)
                    if (entry.Value.Color != Turn && entry.Value.Type != PieceType.King &&
                        entry.Value.PetrifiedTurns == 0 && Distance(from, entry.Key) <= balance.petrifyRange)
                        result.Add(new RpgAction(from, entry.Key, true));
            if (unit.Evolution != RpgEvolution.Standard && unit.Evolution != RpgEvolution.Lancer) return result;
            int direction = unit.Color == PieceColor.Light ? 1 : -1;
            if (unit.Evolution == RpgEvolution.Lancer)
            {
                for (int step = 1; step <= LancerRange; step++)
                {
                    if (!TrySquare(from.File, from.Rank + direction * step, out var target)) break;
                    if (!Units.TryGetValue(target, out var occupant)) continue;
                    if (occupant.Color != Turn) result.Add(new RpgAction(from, target, true));
                    break;
                }
            }
            if (unit.Type == PieceType.Pawn && unit.Evolution == RpgEvolution.Standard)
            {
                for (int dx = -1; dx <= 1; dx++)
                    if (TrySquare(from.File + dx, from.Rank + direction, out var target)
                        && Units.TryGetValue(target, out var enemy) && enemy.Color != Turn)
                        result.Add(new RpgAction(from, target, true));
            }
            if (unit.Type == PieceType.Bishop)
                foreach (var entry in Units)
                    if (entry.Value.Color == Turn && entry.Value.Health < balance.Health(entry.Value.Type)
                        && Distance(from, entry.Key) <= balance.healRange)
                        result.Add(new RpgAction(from, entry.Key, true));
            if (unit.Type == PieceType.Rook)
                foreach (var entry in Units)
                    if (entry.Value.Color != Turn && Distance(from, entry.Key) <= balance.catapultRange)
                        result.Add(new RpgAction(from, entry.Key, true));
            if (unit.Type == PieceType.Queen)
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        for (int step = 1; step < 8; step++)
                            if (TrySquare(from.File + dx * step, from.Rank + dy * step, out var target)
                                && (!Units.TryGetValue(target, out var occupant) || occupant.Color != Turn))
                                result.Add(new RpgAction(from, target));
                    }
            return result.GroupBy(a => (a.To, a.Skill)).Select(g => g.First()).ToList();
        }

        public int ActionDamage(RpgAction action)
        {
            if (!Units.TryGetValue(action.From, out var unit)) return 0;
            if (action.Skill && (unit.Evolution == RpgEvolution.Medusa || unit.Evolution == RpgEvolution.Necromancer)) return 0;
            if (action.Skill && unit.Type == PieceType.Rook) return balance.catapultDamage;
            if (action.Skill && unit.Evolution == RpgEvolution.Lancer) return balance.lancerDamage;
            return UnitDamage(unit);
        }

        public static bool IsStationary(RpgAction action, RpgUnit unit) => action.Skill &&
            (unit.Type == PieceType.Rook || unit.Type == PieceType.Bishop || unit.Evolution == RpgEvolution.Medusa ||
                (unit.Evolution == RpgEvolution.Lancer && Distance(action.From, action.To) > 1));

        public bool Execute(RpgAction action)
        {
            if (!TryResolveImpact(action, out _)) return false;
            CompleteResolution();
            return true;
        }

        public bool TryResolveImpact(RpgAction action, out List<RpgImpact> impacts)
        {
            impacts = new List<RpgImpact>();
            if (!Actions(action.From).Any(a => a.To == action.To && a.Skill == action.Skill)) return false;
            resolving = true;
            events.Clear();
            var unit = Units[action.From];
            int damage = ActionDamage(action);
            string side = Turn == PieceColor.Light ? "Claras" : "Escuras";
            bool rangedShot = action.Skill && unit.Type == PieceType.Rook;
            bool attack = Units.TryGetValue(action.To, out var defender) && defender.Color != Turn;
            LastAction = rangedShot
                ? $"{side}: catapulta {action.From} → {action.To}, {damage} de dano."
                : attack
                    ? $"{side}: {UnitName(unit)} atacou {action.From} → {action.To}."
                    : $"{side}: {UnitName(unit)} moveu {action.From} → {action.To}.";
            bool killed = false;
            var deadTrojan = new List<(BoardCoordinate at, PieceColor color)>();
            var returning = new List<RpgUnit>();
            if (action.Skill && unit.Evolution == RpgEvolution.Necromancer)
            {
                var grave = fallen[(int)Turn];
                var type = grave[^1];
                grave.RemoveAt(grave.Count - 1);
                Units.Add(action.To, new RpgUnit { Type = type, Color = Turn,
                    Health = Math.Min(balance.reviveHealth, balance.Health(type)) });
                events.Add((ResolutionEvent.Revived, action.To));
                unit.UsesLeft--;
                LastAction = $"{side}: Necromante reviveu {BaseName(type)} em {action.To}.";
            }
            else if (action.Skill && unit.Evolution == RpgEvolution.Medusa)
            {
                defender.PetrifiedTurns = balance.petrifyTurns;
                if (defender.PetrifiedTurns > 0) events.Add((ResolutionEvent.Petrified, action.To));
                unit.UsesLeft--;
                LastAction = $"{side}: Medusa petrificou {UnitName(defender)} em {action.To}.";
            }
            else if (action.Skill && unit.Type == PieceType.Bishop)
            {
                var ally = Units[action.To];
                int before = ally.Health;
                ally.Health = Math.Min(balance.Health(ally.Type), ally.Health + balance.healAmount);
                if (ally.Health > before)
                    impacts.Add(new RpgImpact(action.To, before, ally.Health, balance.Health(ally.Type),
                        ally.Shield, ally.Shield, ShieldLimit(ally)));
                LastAction = $"{side}: Curandeiro em {action.From} curou {UnitName(ally)} em {action.To}: +{ally.Health - before} de vida ({ally.Health}).";
            }
            else
            {
                var targets = new List<BoardCoordinate> { action.To };
                if (unit.Evolution == RpgEvolution.Standard && unit.Type == PieceType.Pawn && attack)
                {
                    targets.Clear();
                    int forward = Turn == PieceColor.Light ? 1 : -1;
                    for (int dx = -1; dx <= 1; dx++)
                        if (TrySquare(action.From.File + dx, action.From.Rank + forward, out var at)) targets.Add(at);
                }
                foreach (var target in targets)
                    if (Units.TryGetValue(target, out var enemy) && enemy.Color != Turn)
                    {
                        string enemyName = UnitName(enemy);
                        int oldHealth = enemy.Health;
                        int oldShield = enemy.Shield;
                        int absorbed = Math.Min(Math.Max(0, damage), oldShield);
                        enemy.Shield -= absorbed;
                        enemy.Health = Math.Max(0, oldHealth - Math.Max(0, damage - absorbed));
                        var impact = new RpgImpact(target, oldHealth, enemy.Health, balance.Health(enemy.Type),
                            oldShield, enemy.Shield, ShieldLimit(enemy));
                        impacts.Add(impact);
                        if (absorbed > 0) LastAction += $" {enemyName} em {target}: escudo absorveu {absorbed}.";
                        if (impact.ShieldBroken && enemy.Evolution == RpgEvolution.ShieldBearer)
                        {
                            enemy.Evolution = RpgEvolution.None;
                            LastAction += " Escudo quebrou; Escudeiro voltou a ser Peão.";
                        }
                        LastAction += $" {enemyName} em {target}: -{oldHealth - enemy.Health} de vida ({enemy.Health} restante).";
                        if (enemy.Health > 0) continue;
                        LastAction += $" {enemyName} eliminado.";
                        Units.Remove(target);
                        if (target == action.To) killed = true;
                        if (enemy.Type == PieceType.King) Winner = Turn;
                        else if (enemy.Evolution == RpgEvolution.Skeleton && enemy.UsesLeft > 0)
                            returning.Add(enemy);
                        else
                        {
                            fallen[(int)enemy.Color].Add(enemy.Type);
                            if (enemy.Type == PieceType.Knight && enemy.Evolution == RpgEvolution.Standard)
                                deadTrojan.Add((target, enemy.Color));
                        }
                    }
                bool stationary = IsStationary(action, unit);
                if (!stationary && !Units.ContainsKey(action.To))
                {
                    Units.Remove(action.From);
                    Units[action.To] = unit;
                    if (unit.Type == PieceType.Pawn && (action.To.Rank == 0 || action.To.Rank == 7))
                    {
                        int lost = balance.Health(unit.Type) - unit.Health;
                        unit.Type = PieceType.Queen;
                        unit.Evolved = false;
                        unit.Shield = 0;
                        unit.Health = Math.Max(1, balance.Health(unit.Type) - lost);
                    }
                }
                // Resolve occupation before searching for a free return square.
                if (!Winner.HasValue)
                    foreach (var knight in returning) ReturnKnight(knight);
                if (!Winner.HasValue)
                    foreach (var dead in deadTrojan)
                    {
                        bool spawned = false;
                        for (int dy = -1; dy <= 1 && !spawned; dy++)
                            for (int dx = -1; dx <= 1 && !spawned; dx++)
                                if (TrySquare(dead.at.File + dx, dead.at.Rank + dy, out var spawn)
                                    && spawn != dead.at && !Units.ContainsKey(spawn))
                                {
                                    Units[spawn] = new RpgUnit { Type = PieceType.Pawn, Color = dead.color, Health = balance.Health(PieceType.Pawn), Evolved = true };
                                    spawned = true;
                                    events.Add((ResolutionEvent.Summoned, spawn));
                                    LastAction += $" Troia invocou Cavaleiro em {spawn}.";
                                }
                    }
            }
            extraAction = !Winner.HasValue && unit.Type == PieceType.Queen && unit.Evolution == RpgEvolution.Standard && killed &&
                bonusMoves < balance.valkyrieBonusMoves;
            if (extraAction)
            {
                bonusMoves++;
                bonusPiece = action.To;
                events.Add((ResolutionEvent.ExtraAction, action.To));
                LastAction += " Valkíria ganhou uma ação extra.";
            }
            return true;
        }

        private void ReturnKnight(RpgUnit knight)
        {
            var home = knight.ReturnSquare;
            BoardCoordinate? destination = Units.ContainsKey(home) ? null : home;
            for (int dy = -1; dy <= 1 && !destination.HasValue; dy++)
                for (int dx = -1; dx <= 1 && !destination.HasValue; dx++)
                    if (TrySquare(home.File + dx, home.Rank + dy, out var square) && !Units.ContainsKey(square))
                        destination = square;
            if (!destination.HasValue)
            {
                fallen[(int)knight.Color].Add(knight.Type);
                LastAction += " Sem casa livre para retornar.";
                return;
            }
            knight.UsesLeft--;
            knight.Health = Math.Min(balance.returnHealth, balance.Health(knight.Type));
            knight.PetrifiedTurns = 0;
            Units.Add(destination.Value, knight);
            events.Add((ResolutionEvent.Returned, destination.Value));
            LastAction += $" Cavalo Esqueleto voltou em {destination.Value}.";
        }

        public void CompleteResolution()
        {
            if (!resolving) return;
            resolving = false;
            if (Winner.HasValue || extraAction) return;
            foreach (var pair in Units)
            {
                var unit = pair.Value;
                if (unit.Color != Turn || unit.PetrifiedTurns <= 0) continue;
                unit.PetrifiedTurns--;
                if (unit.PetrifiedTurns == 0) events.Add((ResolutionEvent.Released, pair.Key));
            }
            Turn = Turn == PieceColor.Light ? PieceColor.Dark : PieceColor.Light;
            BeginTurn();
        }

        public List<RpgAction> AllActions() => Units.Where(e => e.Value.Color == Turn).SelectMany(e => Actions(e.Key)).ToList();
        private string Fen()
        {
            var text = new StringBuilder();
            const string symbols = "prnbqk";
            for (int rank = 7; rank >= 0; rank--)
            {
                int empty = 0;
                for (int file = 0; file < 8; file++)
                {
                    if (!Units.TryGetValue(new BoardCoordinate(file, rank), out var unit)) { empty++; continue; }
                    if (empty > 0) { text.Append(empty); empty = 0; }
                    char symbol = symbols[(int)unit.Type];
                    text.Append(unit.Color == PieceColor.Light ? char.ToUpperInvariant(symbol) : symbol);
                }
                if (empty > 0) text.Append(empty);
                if (rank > 0) text.Append('/');
            }
            return text + (Turn == PieceColor.Light ? " w - - 0 1" : " b - - 0 1");
        }
        private static int Distance(BoardCoordinate a, BoardCoordinate b) => Math.Max(Math.Abs(a.File - b.File), Math.Abs(a.Rank - b.Rank));
        private static bool TrySquare(int x, int y, out BoardCoordinate at)
        {
            at = default;
            if (x < 0 || x > 7 || y < 0 || y > 7) return false;
            at = new BoardCoordinate(x, y); return true;
        }
    }
}
