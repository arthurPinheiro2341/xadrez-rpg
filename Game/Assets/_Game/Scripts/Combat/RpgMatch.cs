using System;
using System.Collections.Generic;
using System.Linq;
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
        public bool CastleEligible { get; internal set; }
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
        public readonly int HealthBefore, HealthAfter, MaxHealth, ShieldBefore, ShieldAfter, MaxShield, MaxHealthAfter, LifeDamage;
        public bool ShieldBroken => ShieldBefore > 0 && ShieldAfter == 0;
        public RpgImpact(BoardCoordinate at, int healthBefore, int healthAfter, int maxHealth, int shieldBefore, int shieldAfter, int maxShield, int maxAfter = 0, int lifeDamage = -1)
        {
            At = at;
            HealthBefore = healthBefore;
            HealthAfter = healthAfter;
            MaxHealth = maxHealth;
            MaxHealthAfter = maxAfter > 0 ? maxAfter : maxHealth;
            LifeDamage = lifeDamage >= 0 ? lifeDamage : Math.Max(0, healthBefore - healthAfter);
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

    public sealed partial class RpgMatch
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
        private readonly List<(BoardCoordinate at, PieceColor color)> deadTrojan = new();
        private readonly List<RpgUnit> returning = new();
        private readonly List<BoardCoordinate> targets = new(3);
        private readonly List<(ResolutionEvent kind, BoardCoordinate at)> events = new();
        public IReadOnlyList<(ResolutionEvent kind, BoardCoordinate at)> Events => events;
        private readonly IRpgRules balance;
        private static readonly string[] NormalNames = { "Peão", "Torre", "Cavalo", "Bispo", "Rainha", "Rei" };
        private static readonly string[] StandardNames = { "Cavaleiro", "Muralha com Catapulta", "Cavalo de Troia", "Curandeiro", "Valkíria", "Rei" };
        private static readonly RpgEvolution[] PawnOptions = { RpgEvolution.Standard, RpgEvolution.ShieldBearer, RpgEvolution.Lancer };
        private static readonly RpgEvolution[] BishopOptions = { RpgEvolution.Standard, RpgEvolution.Necromancer };
        private static readonly RpgEvolution[] RookOptions = { RpgEvolution.Standard, RpgEvolution.Wall };
        private static readonly RpgEvolution[] KnightOptions = { RpgEvolution.Standard, RpgEvolution.Skeleton };
        private static readonly RpgEvolution[] QueenOptions = { RpgEvolution.Standard, RpgEvolution.Medusa };
        private readonly List<PieceType>[] fallen = { new List<PieceType>(), new List<PieceType>() };
        public PieceType? ReviveTarget => LastFallen(Turn);

        public int UnitDamage(RpgUnit unit) => AttackDamage(unit.Type, unit.Evolution);

        public int AttackDamage(PieceType type, RpgEvolution evolution) =>
            balance.Damage(type, evolution);
        public int MaxHealth(RpgUnit unit) => balance.Health(unit.Type, unit.Evolution);
        public int EvolvedHealth(RpgUnit unit, RpgEvolution evolution) =>
            Math.Max(1, balance.Health(unit.Type, evolution) - Math.Max(0, MaxHealth(unit) - unit.Health));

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
            (PieceType.Pawn, _) => $"Corte: {balance.slashDamage} de dano nas 3 casas à frente. Na diagonal, também corta os vizinhos.",
            (PieceType.Bishop, _) => $"Cura {balance.healAmount} PV de um aliado a até {balance.healRange} casas.",
            (PieceType.Rook, _) => $"Atira sem se mover. Dano: {balance.catapultDamage}. Alcance: {balance.catapultRange} casas.",
            (PieceType.Knight, _) => $"Ao morrer, invoca até {balance.trojanCount} Peões Cavaleiros em casas vizinhas livres.",
            (PieceType.Queen, _) => $"Salta peças, exceto torres. Abate dá ação extra (até {balance.valkyrieBonusMoves} por turno).",
            _ => "Sem habilidade de classe."
        };
        public int ShieldLimit(RpgUnit unit) => unit.Evolution == RpgEvolution.Wall ? balance.wallShield : ShieldCapacity;
        public int ShieldCapacity => Math.Max(1, balance.shieldCapacity);
        private int LancerRange => Math.Clamp(balance.lancerRange, 1, 2);
        public static bool HasTargetedSkill(RpgUnit unit) => unit.Evolution == RpgEvolution.Lancer ||
            unit.Evolution == RpgEvolution.Medusa || unit.Evolution == RpgEvolution.Necromancer ||
            (unit.Evolution == RpgEvolution.Standard &&
                (unit.Type == PieceType.Pawn || unit.Type == PieceType.Bishop || unit.Type == PieceType.Rook));
        public RpgMatch(RpgBalance settings)
        {
            balance = settings;
            foreach (var entry in new ChessGame().GetPieces())
                Units.Add(entry.Coordinate, new RpgUnit { Type = entry.Piece.Type, Color = entry.Piece.Color,
                    CastleEligible = entry.Piece.Type == PieceType.King || entry.Piece.Type == PieceType.Rook, Health = settings.Health(entry.Piece.Type) });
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
            unit.Health = EvolvedHealth(unit, purchase.Evolution);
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
            PrepareGeometry();
            Collect(from, result, Turn);
            return result;
        }

        internal void Collect(BoardCoordinate from, List<RpgAction> result, PieceColor side, bool includeCastle = true)
        {
            if (resolving || Winner.HasValue || !Units.TryGetValue(from, out var unit) || unit.Color != side || unit.PetrifiedTurns > 0) return;
            if (side == Turn && bonusPiece.HasValue && from != bonusPiece.Value) return;
            // A Valkyrie jumps straight over obstacles. Its rays already include all normal moves.
            if (unit.Type != PieceType.Queen || unit.Evolution != RpgEvolution.Standard)
            {
                destinations.Clear();
                geometry.CollectMoves(from, destinations, false);
                foreach (var move in destinations)
                    if (!move.IsCastle && !move.IsEnPassant && (!move.Promotion.HasValue || move.Promotion == PieceType.Queen))
                        result.Add(new RpgAction(from, move.To));
            }
            if (unit.Type == PieceType.King && unit.CastleEligible && includeCastle)
                CollectCastles(from, unit, result);
            if (unit.Type == PieceType.Pawn && side == Turn && EnPassantTarget is BoardCoordinate ep &&
                Math.Abs(ep.File - from.File) == 1 && ep.Rank == from.Rank + (side == PieceColor.Light ? 1 : -1) &&
                !Units.ContainsKey(ep) && Units.TryGetValue(new BoardCoordinate(ep.File, from.Rank), out var passed) &&
                ReferenceEquals(passed, vulnerable) && passed.Type == PieceType.Pawn && passed.Color != side)
                result.Add(new RpgAction(from, ep));
            if (!unit.Evolved) return;
            if (HasTargetedSkill(unit))
            {
                CollectSkill(from, unit, result, null);
                return;
            }
            if (unit.Evolution != RpgEvolution.Standard) return;
            if (unit.Type == PieceType.Queen)
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        for (int step = 1; step < 8; step++)
                        {
                            if (!TrySquare(from.File + dx * step, from.Rank + dy * step, out var target)) break;
                            if (!Units.TryGetValue(target, out var occupant) || occupant.Color != side)
                                result.Add(new RpgAction(from, target));
                            if (occupant?.Type == PieceType.Rook) break;
                        }
                    }
        }

        public int ActionDamage(RpgAction action)
        {
            if (!Units.TryGetValue(action.From, out var unit)) return 0;
            if (action.Skill && (unit.Evolution == RpgEvolution.Medusa || unit.Type == PieceType.Bishop)) return 0;
            if (action.Skill && unit.Type == PieceType.Pawn && unit.Evolution == RpgEvolution.Standard)
                return balance.slashDamage;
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
            ResolveGenerated(action, impacts);
            return true;
        }

        // Only called after public validation or with a move from this exact position's generator.
        internal void ResolveGenerated(RpgAction action, List<RpgImpact> impacts = null)
        {
            resolving = true;
            events.Clear();
            var unit = Units[action.From];
            int damage = ActionDamage(action);
            string side = Turn == PieceColor.Light ? "Claras" : "Escuras";
            bool rangedShot = action.Skill && unit.Type == PieceType.Rook;
            var victimAt = TargetSquare(action);
            bool enPassant = victimAt != action.To;
            EnPassantTarget = null;
            vulnerable = null;
            bool attack = Units.TryGetValue(victimAt, out var defender) && defender.Color != Turn;
            if (!simulation) LastAction = enPassant
                ? $"{side}: en passant {action.From} → {action.To}, alvo em {victimAt}."
                : rangedShot
                ? $"{side}: catapulta {action.From} → {action.To}, {damage} de dano."
                : action.Skill && unit.Type == PieceType.Pawn
                    ? $"{side}: {UnitName(unit)} usou {(unit.Evolution == RpgEvolution.Lancer ? "estocada" : "corte")} {action.From} → {action.To}."
                : attack
                    ? $"{side}: {UnitName(unit)} atacou {action.From} → {action.To}."
                    : $"{side}: {UnitName(unit)} moveu {action.From} → {action.To}.";
            bool killed = false;
            deadTrojan.Clear();
            returning.Clear();
            if (IsCastle(action))
            {
                var (corner, crossing) = CastleRook(action.From, action.To);
                var rook = Units[corner];
                Units.Remove(action.From);
                Units.Remove(corner);
                Units.Add(action.To, unit);
                Units.Add(crossing, rook);
                unit.CastleEligible = rook.CastleEligible = false;
                if (!simulation) LastAction = $"{side}: roque {(action.To.File == 6 ? "pequeno" : "grande")} ({action.From} → {action.To}, {corner} → {crossing}).";
            }
            else if (action.Skill && unit.Evolution == RpgEvolution.Necromancer)
            {
                var grave = fallen[(int)Turn];
                var type = grave[^1];
                grave.RemoveAt(grave.Count - 1);
                Units.Add(action.To, new RpgUnit { Type = type, Color = Turn,
                    Health = Math.Min(balance.reviveHealth, balance.Health(type)) });
                events.Add((ResolutionEvent.Revived, action.To));
                unit.UsesLeft--;
                if (!simulation) LastAction = $"{side}: Necromante reviveu {BaseName(type)} em {action.To}.";
            }
            else if (action.Skill && unit.Evolution == RpgEvolution.Medusa)
            {
                defender.PetrifiedTurns = balance.petrifyTurns;
                if (defender.PetrifiedTurns > 0) events.Add((ResolutionEvent.Petrified, action.To));
                unit.UsesLeft--;
                if (!simulation) LastAction = $"{side}: Medusa petrificou {UnitName(defender)} em {action.To}.";
            }
            else if (action.Skill && unit.Type == PieceType.Bishop)
            {
                var ally = Units[action.To];
                int before = ally.Health;
                ally.Health = Math.Min(MaxHealth(ally), ally.Health + balance.healAmount);
                if (ally.Health > before)
                    impacts?.Add(new RpgImpact(action.To, before, ally.Health, MaxHealth(ally),
                        ally.Shield, ally.Shield, ShieldLimit(ally)));
                if (!simulation) LastAction = $"{side}: Curandeiro em {action.From} curou {UnitName(ally)} em {action.To}: +{ally.Health - before} de vida ({ally.Health}).";
            }
            else
            {
                ImpactSquares(action, unit, victimAt, attack, targets);
                foreach (var target in targets)
                    if (Units.TryGetValue(target, out var enemy) && enemy.Color != Turn)
                    {
                        string enemyName = UnitName(enemy);
                        int oldHealth = enemy.Health;
                        int oldShield = enemy.Shield;
                        int amount = target == victimAt ? damage : balance.slashDamage;
                        int absorbed = Math.Min(Math.Max(0, amount), oldShield);
                        enemy.Shield -= absorbed;
                        enemy.Health = Math.Max(0, oldHealth - Math.Max(0, amount - absorbed));
                        int oldMax = MaxHealth(enemy);
                        int shieldLimit = ShieldLimit(enemy);
                        int lostLife = oldHealth - enemy.Health;
                        if (!simulation && absorbed > 0) LastAction += $" {enemyName} em {target}: escudo absorveu {absorbed}.";
                        if (oldShield > 0 && enemy.Shield == 0 && enemy.Evolution == RpgEvolution.ShieldBearer)
                        {
                            enemy.Evolution = RpgEvolution.None;
                            enemy.Health = Math.Min(enemy.Health, MaxHealth(enemy));
                            if (!simulation) LastAction += " Escudo quebrou. Escudeiro voltou a ser Peão.";
                        }
                        impacts?.Add(new RpgImpact(target, oldHealth, enemy.Health, oldMax,
                            oldShield, enemy.Shield, shieldLimit, MaxHealth(enemy), lostLife));
                        if (!simulation) LastAction += $" {enemyName} em {target}: -{lostLife} de vida ({enemy.Health} restante).";
                        if (enemy.Health > 0) continue;
                        if (!simulation) LastAction += $" {enemyName} eliminado.";
                        Units.Remove(target);
                        if (target == victimAt) killed = true;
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
                // A committed jump spends the original king/rook right even if the defender survives.
                if (!stationary) unit.CastleEligible = false;
                if (!stationary && !Units.ContainsKey(victimAt))
                {
                    Units.Remove(action.From);
                    Units[action.To] = unit;
                    if (!action.Skill && unit.Type == PieceType.Pawn && Math.Abs(action.From.Rank - action.To.Rank) == 2)
                    {
                        EnPassantTarget = new BoardCoordinate(action.From.File, (action.From.Rank + action.To.Rank) / 2);
                        vulnerable = unit;
                    }
                    if (unit.Type == PieceType.Pawn && (action.To.Rank == 0 || action.To.Rank == 7))
                    {
                        int lost = MaxHealth(unit) - unit.Health;
                        if (!simulation) LastAction += $" Promoção a Rainha em {action.To}.";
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
                        int spawned = 0;
                        for (int dy = -1; dy <= 1 && spawned < balance.trojanCount; dy++)
                            for (int dx = -1; dx <= 1 && spawned < balance.trojanCount; dx++)
                                if (TrySquare(dead.at.File + dx, dead.at.Rank + dy, out var spawn)
                                    && spawn != dead.at && !Units.ContainsKey(spawn))
                                {
                                    Units[spawn] = new RpgUnit { Type = PieceType.Pawn, Color = dead.color, Health = balance.Health(PieceType.Pawn, RpgEvolution.Standard), Evolved = true };
                                    spawned++;
                                    events.Add((ResolutionEvent.Summoned, spawn));
                                    if (!simulation) LastAction += $" Troia invocou Cavaleiro em {spawn}.";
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
                if (!simulation) LastAction += " Valkíria ganhou uma ação extra.";
            }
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
                if (!simulation) LastAction += " Sem casa livre para retornar.";
                return;
            }
            knight.UsesLeft--;
            knight.Health = Math.Min(balance.returnHealth, MaxHealth(knight));
            knight.PetrifiedTurns = 0;
            Units.Add(destination.Value, knight);
            events.Add((ResolutionEvent.Returned, destination.Value));
            if (!simulation) LastAction += $" Cavalo Esqueleto voltou em {destination.Value}.";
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

        public List<RpgAction> AllActions()
        {
            var actions = new List<RpgAction>();
            CollectAll(actions);
            return actions;
        }

        internal void CollectAll(List<RpgAction> actions)
        {
            actions.Clear();
            PrepareGeometry();
            foreach (var pair in Units)
                if (pair.Value.Color == Turn) Collect(pair.Key, actions, Turn);
        }

        // Same pseudo-legal generator as classic chess, without serializing and reparsing
        // an entire FEN per piece. Only pawns on their initial rank have a double step.
        private readonly List<ChessMove> destinations = new(32);
        private ChessGame geometry;
        internal void PrepareGeometry()
        {
            geometry ??= ChessGame.CreateGeometry();
            geometry.ClearGeometry();
            foreach (var pair in Units)
                geometry.PlaceForGeometry(pair.Key, pair.Value.Type, pair.Value.Color);
        }

        internal void CollectUnit(BoardCoordinate from, List<RpgAction> actions)
        {
            actions.Clear();
            Collect(from, actions, Turn);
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
