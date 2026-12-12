using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

using XadrezRpg.Board;
using XadrezRpg.Pieces;
using XadrezRpg.Turns;
using Fx = XadrezRpg.Combat.BoardEffect;

namespace XadrezRpg.Combat
{
    public sealed partial class RpgController : MonoBehaviour
    {
        private HallMenu hall;
        private BoardView board;
        private Text status;
        private RpgBalance balance;
        private RpgMatch match;
        private RpgCombatPresentation presentation;
        private BoardVfx effects;
        private bool bot, busy, skill;
        private BoardCoordinate? selected;
        private BoardCoordinate? lastFrom, lastTo;
        private bool lastWasAttack;
        private readonly Queue<string> history = new Queue<string>();
        internal static RpgDifficulty Difficulty = RpgDifficulty.Medium;
        private readonly System.Random botRandom = new System.Random();
        private readonly Dictionary<(PieceColor, PieceType), Sprite> standard = new Dictionary<(PieceColor, PieceType), Sprite>();
        private readonly Dictionary<BoardCoordinate, PieceView> views = new Dictionary<BoardCoordinate, PieceView>();
        private readonly Dictionary<BoardCoordinate, RpgUnit> displayedUnits = new Dictionary<BoardCoordinate, RpgUnit>();
        private readonly Dictionary<(PieceColor, PieceType, RpgEvolution), Sprite> classes =
            new Dictionary<(PieceColor, PieceType, RpgEvolution), Sprite>();
        private static readonly string[] ClassFiles = { "Cavaleiro", "Muralha_Catapulta", "Cavalo_de_Troia", "Curandeiro", "Valkiria", "" };
        private readonly Dictionary<(PieceColor, PieceType, RpgEvolution), Texture2D> cardFaces = new();

        private static string ClassFile(PieceType type, RpgEvolution evolution) => evolution switch
        {
            RpgEvolution.ShieldBearer => "Escudeiro",
            RpgEvolution.Lancer => "Lanceiro",
            RpgEvolution.Necromancer => "Necromante",
            RpgEvolution.Wall => "Muralha",
            RpgEvolution.Skeleton => "Cavalo_Esqueleto",
            RpgEvolution.Medusa => "Medusa",
            _ => ClassFiles[(int)type]
        };

        private void BindCardFaces()
        {
            cardFaces.Clear();
            if (!hall || hall.Art == null || hall.Art.cardFaces == null) return;
            foreach (var key in classes.Keys)
            {
                var (color, type, evolution) = key;
                string id = ClassFile(type, evolution);
                if (id == "Muralha_Catapulta") id = "Muralha_com_Catapulta";
                string side = color == PieceColor.Light ? "Clara" : "Escura";
                string name = $"Carta_{id}_{side}";
                cardFaces[key] = Array.Find(hall.Art.cardFaces, face => face && face.name == name);
            }
        }

        public void Initialize(BoardView boardView, Text statusText, RpgBalance settings, bool againstBot)
        {
            CancelSearch();
            hall = GetComponent<HallMenu>();
            board = boardView; status = statusText; bot = againstBot;
            balance = settings != null ? settings : Resources.Load<RpgBalance>("RpgBalance");
            if (balance == null) balance = ScriptableObject.CreateInstance<RpgBalance>();
            foreach (var view in board.GetComponentsInChildren<PieceView>())
                standard[(view.Color, view.Type)] = view.Sprite;
            foreach (PieceColor color in Enum.GetValues(typeof(PieceColor)))
            {
                string prefix = "Classes/" + (color == PieceColor.Light ? "Brancas_" : "Pretas_");
                foreach (PieceType type in Enum.GetValues(typeof(PieceType)))
                    foreach (var option in RpgMatch.EvolutionOptions(type))
                    {
                        if (option == RpgEvolution.ShieldBearer || option == RpgEvolution.Lancer) continue;
                        classes[(color, type, option)] = Resources.Load<Sprite>(prefix + ClassFile(type, option));
                    }
                var shieldBearer = color == PieceColor.Light ? balance.lightShieldBearerSprite : balance.darkShieldBearerSprite;
                var lancer = color == PieceColor.Light ? balance.lightLancerSprite : balance.darkLancerSprite;
                classes[(color, PieceType.Pawn, RpgEvolution.ShieldBearer)] = shieldBearer != null
                    ? shieldBearer : Resources.Load<Sprite>(prefix + "Escudeiro");
                classes[(color, PieceType.Pawn, RpgEvolution.Lancer)] = lancer != null
                    ? lancer : Resources.Load<Sprite>(prefix + "Lanceiro");
            }
            BindCardFaces();
            match = new RpgMatch(balance);
            presentation = new RpgCombatPresentation(board, balance);
            effects = new BoardVfx(board, presentation.FlightLayer);
            status.enabled = false;
            var title = board.GetComponentInParent<Canvas>().transform.Find("Title");
            if (title) title.gameObject.SetActive(false);
            board.SelectionChanged += Click;
            Render();
        }

        private void LateUpdate()
        {
            if (presentation != null)
                presentation.FlightLayer.localScale = board.transform.parent.localScale;
            effects?.Tick();
        }

        private void OnDestroy()
        {
            CancelSearch();
            if (board != null) board.SelectionChanged -= Click;
            effects?.Dispose();
            presentation?.Dispose();
        }
        private bool HumanTurn => !busy && !match.Winner.HasValue && (!bot || match.Turn == PieceColor.Light);
        private void Click(BoardCoordinate at)
        {
            if (hall && !hall.Playing) return;
            if (pressing || Time.frameCount <= ignoreDropThroughFrame) { Hints(); return; }
            if (!HumanTurn || match.IsResolving) { Hints(); return; }
            if (pending.HasValue)
            {
                FinishCard(at);
                return;
            }
            CancelCard();
            if (selected.HasValue)
            {
                var candidate = match.Actions(selected.Value).Where(a => a.To == at && a.Skill == skill).ToArray();
                if (candidate.Length > 0) { StartCoroutine(Resolve(candidate[0])); return; }
            }
            if (selected != at)
            {
                skill = false;
                openedAt = Time.time;
                ResetFan();
            }
            selected = match.Units.TryGetValue(at, out var unit) && unit.Color == match.Turn ? at : (BoardCoordinate?)null;
            if (selected.HasValue) hall?.Sound(hall.Art.selection);
            Hints();
        }


        private void Hints()
        {
            if (!selected.HasValue && lastFrom.HasValue && lastTo.HasValue)
            {
                board.ShowMoveHints(lastFrom, new[] { lastTo.Value },
                    lastWasAttack ? new[] { lastTo.Value } : Array.Empty<BoardCoordinate>());
                return;
            }
            var actions = selected.HasValue ? match.Actions(selected.Value).Where(a => a.Skill == skill).ToArray() : Array.Empty<RpgAction>();
            board.ShowMoveHints(selected, actions.Select(a => a.To), actions.Where(a => match.Units.TryGetValue(a.To, out var unit) && unit.Color != match.Turn).Select(a => a.To));
        }

        private IEnumerator RevealEvolution(BoardCoordinate at)
        {
            busy = true;
            board.ClearMoveHints();
            effects.Play(Fx.Evolucao_Universal, at, contact: () =>
            {
                hall?.Sound(hall.Art.evolution);
                Render();
            });
            while (effects.Pending || Time.timeScale == 0) yield return null;
            busy = false;
        }

        private void ShowHit(RpgImpact hit, Fx attack, float angle)
        {
            if (hit.HealthAfter > hit.HealthBefore)
            {
                effects.Play(Fx.Curandeiro_Cura, hit.At, atImpact: true);
                return;
            }
            effects.Play(attack, hit.At, angle, atImpact: true);
            if (hit.ShieldAfter < hit.ShieldBefore)
            {
                bool wall = displayedUnits[hit.At].Evolution == RpgEvolution.Wall;
                effects.Play(wall ? Fx.Muralha_Bloqueio : Fx.Escudo_Bloqueio, hit.At, atImpact: true);
                if (hit.ShieldBroken)
                    effects.Play(wall ? Fx.Muralha_Escudo_Quebra : Fx.Escudo_Quebra, hit.At, delay: .14f);
            }
            if (hit.HealthAfter == 0)
            {
                effects.Stone(hit.At, false);
                effects.Play(Fx.Peca_Derrota, hit.At, delay: balance.healthTransitionDuration);
            }
        }

        private IEnumerator Resolve(RpgAction action)
        {
            busy = true;
            CancelCard();
            board.ClearMoveHints();
            var mover = match.Units[action.From];
            bool botAction = bot && mover.Color == PieceColor.Dark;
            lastFrom = action.From; lastTo = action.To;
            lastWasAttack = match.Units.TryGetValue(action.To, out var target) && target.Color != mover.Color;
            board.ShowMoveHints(action.From, new[] { action.To }, lastWasAttack ? new[] { action.To } : Array.Empty<BoardCoordinate>());
            status.text = (botAction ? "Bot: " : "") + RpgMatch.UnitName(mover) + " " + action.From + " → " + action.To;
            if (botAction || action.Skill) yield return new WaitForSeconds(balance.actionPreviewDuration);
            bool stationary = RpgMatch.IsStationary(action, mover);
            var view = views[action.From];
            var start = view.transform.position;
            board.TryGetTile(action.From, out var origin);
            board.TryGetTile(action.To, out var destination);
            Vector3 end = PieceView.LandingPoint(destination);
            bool valkyrie = mover.Type == PieceType.Queen && mover.Evolution == RpgEvolution.Standard;
            bool slash = mover.Type == PieceType.Pawn && mover.Evolution == RpgEvolution.Standard;
            bool thrust = action.Skill && mover.Evolution == RpgEvolution.Lancer;
            bool shot = action.Skill && mover.Type == PieceType.Rook;
            float direction = mover.Color == PieceColor.Light ? 90 : -90;
            float travel = Mathf.Atan2(end.y - start.y, end.x - start.x) * Mathf.Rad2Deg;
            float windup = 0;
            if (thrust) windup = effects.Play(Fx.Lanceiro_Estocada, action.To, from: action.From);
            if (action.Skill && mover.Evolution == RpgEvolution.Medusa)
                windup = effects.Play(Fx.Medusa_Raio, action.To, from: action.From);
            if (action.Skill && mover.Evolution == RpgEvolution.Necromancer)
                windup = effects.Play(Fx.Necromante_Conjuracao, action.From);
            if (shot) windup = effects.Play(Fx.Catapulta_Disparo, action.From, travel);

            if (!stationary)
            {
                view.transform.SetParent(presentation.FlightLayer, true);
                if (valkyrie) effects.Play(Fx.Valkiria_Rastro, action.To, travel, follow: (RectTransform)view.transform);
                yield return presentation.Arc(view.transform, start, end, windup > 0 ? windup : balance.jumpDuration, balance.jumpHeight);
            }
            else
            {
                if (windup > 0 || (lastWasAttack && !shot))
                    yield return new WaitForSeconds(windup > 0 ? windup : balance.jumpDuration);
                if (shot)
                {
                    hall?.Sound(hall.Art.launch);
                    yield return presentation.CatapultShot(view, views[action.To]);
                }
            }
            while (Time.timeScale == 0) yield return null;

            if (!match.TryResolveImpact(action, out var impacts))
            {
                view.PlaceOn(origin);
                busy = false;
                Hints();
                yield break;
            }
            if (hall)
            {
                var audio = hall.Art;
                if (action.Skill && mover.Type == PieceType.Rook && audio.stoneImpact) hall.Sound(audio.stoneImpact);
                else if (lastWasAttack && impacts.Count > 0) hall.Sound(audio.attack);
                else if (!stationary) hall.Sound(audio.landing);
                if (impacts.Any(i => i.HealthAfter < i.HealthBefore)) hall.Sound(audio.damage);
                if (impacts.Any(i => i.HealthAfter > i.HealthBefore)) hall.Sound(audio.healing);
                if (impacts.Any(i => i.ShieldAfter < i.ShieldBefore)) hall.Sound(audio.shield);
                if (impacts.Any(i => i.HealthAfter == 0)) hall.Sound(audio.fall);
            }
            var attack = shot ? Fx.Catapulta_Impacto : thrust ? Fx.Lanceiro_Impacto :
                slash ? Fx.Cavaleiro_Corte : valkyrie ? Fx.Valkiria_Impacto : Fx.Impacto_Fisico;
            foreach (var hit in impacts)
                ShowHit(hit, attack, slash ? direction - 90 : thrust ? direction : valkyrie ? travel - 45 : 0);
            foreach (var evt in match.Events)
                if (evt.kind == ResolutionEvent.Petrified)
                {
                    effects.Play(Fx.Medusa_Petrificar, evt.at, atImpact: true);
                    views[evt.at].GetComponent<Image>().color = effects.StoneTint;
                    effects.Stone(evt.at, true);
                }
            Record(match.LastAction);
            if (action.Skill && (mover.Evolution == RpgEvolution.Medusa || mover.Evolution == RpgEvolution.Necromancer))
                Notify(match.LastAction);
            else if (botAction) Notify($"Bot • {RpgMatch.UnitName(mover)} {action.From} → {action.To}");
            float resultUntil = Time.time + ((botAction || action.Skill) ? balance.actionResultDuration : 0);
            Coroutine feedback = impacts.Count > 0 ? StartCoroutine(presentation.ShowImpacts(impacts, views)) : null;
            bool returned = !stationary && match.Units.TryGetValue(action.From, out var stillHere) && ReferenceEquals(stillHere, mover);
            if (returned)
            {
                if (valkyrie) effects.Play(Fx.Valkiria_Rastro, action.From, travel + 180, follow: (RectTransform)view.transform);
                yield return presentation.Arc(view.transform, end, start, balance.jumpDuration, balance.jumpHeight);
                hall?.Sound(hall.Art.landing);
            }
            if (!stationary) effects.Play(Fx.Pouso_Poeira, returned ? action.From : action.To, atImpact: true);
            if (feedback != null) yield return feedback;
            if (Time.time < resultUntil)
                yield return new WaitForSeconds(resultUntil - Time.time);
            while (effects.Pending || Time.timeScale == 0) yield return null;
            if (!stationary) view.PlaceOn(returned ? origin : destination);
            selected = null; skill = false;
            // Retire defeated views before showing a new occupant at the same coordinate.
            if (match.Events.Any(e => e.kind != ResolutionEvent.Petrified))
            {
                Render();
                foreach (var evt in match.Events)
                    switch (evt.kind)
                    {
                        case ResolutionEvent.Revived: effects.Play(Fx.Necromante_Ressurreicao, evt.at); break;
                        case ResolutionEvent.Returned: effects.Play(Fx.Esqueleto_Retorno, evt.at); break;
                        case ResolutionEvent.Summoned: effects.Play(Fx.Troia_Invocacao, evt.at); break;
                        case ResolutionEvent.ExtraAction: effects.Play(Fx.Valkiria_Acao_Extra, evt.at); break;
                    }
                while (effects.Pending || Time.timeScale == 0) yield return null;
            }
            match.CompleteResolution();
            foreach (var evt in match.Events)
                if (evt.kind == ResolutionEvent.Released)
                {
                    effects.Stone(evt.at, false);
                    effects.Play(Fx.Medusa_Libertar, evt.at, atImpact: true);
                }
            if (match.Winner.HasValue) hall?.Sound(bot && match.Winner == PieceColor.Dark ? hall.Art.defeat : hall.Art.victory);
            Render();
            while (effects.Pending || Time.timeScale == 0) yield return null;
            busy = false;
            if (bot && match.Turn == PieceColor.Dark && !match.Winner.HasValue) StartCoroutine(BotTurn());
        }

        private CancellationTokenSource search;
        private int generation;
        public BotResult LastSearch { get; private set; }

        internal void CancelSearch()
        {
            generation++;
            search?.Cancel();
            search?.Dispose();
            search = null;
        }

        private void OnDisable() => CancelSearch();

        private bool SameTurn(RpgMatch game, int ticket) =>
            ticket == generation && ReferenceEquals(match, game) && bot &&
            game.Turn == PieceColor.Dark && !game.IsResolving && !game.Winner.HasValue;

        private IEnumerator BotTurn()
        {
            CancelSearch();
            busy = true;
            status.text = "Bot pensando…";
            var game = match;
            int ticket = generation;
            var snapshot = game.Copy();
            var limits = balance.Profile(Difficulty).Snapshot();
            var seed = botRandom.Next();
            search = new CancellationTokenSource();
            var token = search.Token;
            var task = Task.Run(() => RpgBot.Search(snapshot, limits, seed, token), token);
            yield return new WaitForSeconds(balance.botDelay);
            while (SameTurn(game, ticket) && (!task.IsCompleted || Time.timeScale == 0 || (hall && !hall.Playing)))
                yield return null;

            if (ticket != generation) yield break;
            search.Dispose();
            search = null;
            if (!SameTurn(game, ticket) || task.IsCanceled) { busy = false; yield break; }
            if (task.IsFaulted)
            {
                Debug.LogException(task.Exception);
                busy = false;
                yield break;
            }
            var result = task.Result;
            if (result.Key != game.PositionKey())
            {
                // Discard stale decisions. A fresh dark position needs its own search.
                StartCoroutine(BotTurn());
                yield break;
            }
            LastSearch = result;
            if (!result.Plan.HasValue)
            {
                status.text = "Sem ações disponíveis. Reinicie a partida.";
                busy = false;
                yield break;
            }
            var plan = result.Plan.Value;
            if (!plan.Legal(game)) { busy = false; yield break; }
            if (plan.Purchase.HasValue)
            {
                var purchase = plan.Purchase.Value;
                if (!game.Evolve(purchase)) { busy = false; yield break; }
                var expected = game.PositionKey();
                yield return RevealEvolution(purchase.At);
                busy = true;
                while (ticket == generation && (Time.timeScale == 0 || (hall && !hall.Playing))) yield return null;
                if (ticket != generation) yield break;
                if (!SameTurn(game, ticket) || game.PositionKey() != expected)
                {
                    busy = false;
                    if (SameTurn(game, ticket)) StartCoroutine(BotTurn());
                    yield break;
                }
                string message = "Bot evoluiu " + purchase.At + " para " + RpgMatch.UnitName(game.Units[purchase.At]) + ".";
                Record(message);
                Notify(message);
            }
            if (!new BotPlan(null, plan.Action).Legal(game)) { busy = false; yield break; }
            yield return Resolve(plan.Action);
        }

        private void Record(string message)
        {
            history.Enqueue(message);
            while (history.Count > 8) history.Dequeue();
        }

        private void Render()
        {
            foreach (var old in board.GetComponentsInChildren<PieceView>()) { old.gameObject.SetActive(false); Destroy(old.gameObject); }
            views.Clear();
            displayedUnits.Clear();
            foreach (var entry in match.Units)
            {
                var unit = entry.Value;
                var sprite = standard[(unit.Color, unit.Type)];
                bool hasClassSprite = classes.TryGetValue((unit.Color, unit.Type, unit.Evolution), out var evolvedSprite) && evolvedSprite != null;
                if (hasClassSprite) sprite = evolvedSprite;
                board.TryGetTile(entry.Key, out var tile);
                var view = PieceView.Create(tile, unit.Type, unit.Color, entry.Key, sprite);
                // Normalize class art to its tile rather than assuming the source canvas dimensions.
                if (hasClassSprite)
                {
                    var rect = (RectTransform)view.transform;
                    var tileRect = (RectTransform)tile.transform;
                    float h = Mathf.Min(tileRect.rect.height * 0.92f, tileRect.rect.width * 0.96f * sprite.rect.height / sprite.rect.width);
                    rect.sizeDelta = new Vector2(h * sprite.rect.width / sprite.rect.height, h);
                }
                views[entry.Key] = view;
                displayedUnits[entry.Key] = unit;
                if (unit.Shield > 0) presentation.ShowShield(view, unit.Shield);
                if (unit.PetrifiedTurns > 0)
                    view.GetComponent<Image>().color = effects.StoneTint;
                effects.Stone(entry.Key, unit.PetrifiedTurns > 0);
            }
            status.text = match.Winner.HasValue
                ? (bot ? (match.Winner == PieceColor.Light ? "Vitória!" : "Derrota!") : "Vitória das " + ColorName(match.Winner.Value)) + " Rei derrotado."
                : "Vez das " + ColorName(match.Turn) + " • turno " + match.TurnNumber;
            Hints();
        }

        private static string ColorName(PieceColor color) => color == PieceColor.Light ? "claras" : "escuras";
        private string PieceDetails(RpgUnit unit)
        {
            string piece = RpgMatch.BaseName(unit.Type) + (unit.Color == PieceColor.Light ? " · Claras" : " · Escuras");
            piece += "\nClasse: " + (unit.Evolved ? RpgMatch.UnitName(unit) : "nenhuma");
            piece += $"\nVida: {unit.Health}/{balance.Health(unit.Type)}  |  Dano: {match.UnitDamage(unit)}";
            if (unit.Shield > 0) piece += $"\nEscudo: {unit.Shield}/{match.ShieldLimit(unit)}";
            if (unit.PetrifiedTurns > 0) piece += $"\nPetrificação • turnos restantes: {unit.PetrifiedTurns}";
            if (unit.Evolution == RpgEvolution.Necromancer || unit.Evolution == RpgEvolution.Medusa ||
                unit.Evolution == RpgEvolution.Skeleton) piece += $"\nUsos restantes: {unit.UsesLeft}";
            if (unit.Evolution == RpgEvolution.Skeleton) piece += $" • Retorno: {unit.ReturnSquare}";
            if (unit.Evolution == RpgEvolution.Wall && unit.Shield == 0)
                piece += "\nEscudo quebrado • evolução já usada";
            return piece + "\n" + match.Describe(unit.Type, unit.Evolution);
        }

        private RpgUnit HoveredUnit(Vector2 pointer)
        {
            var screen = new Vector2(pointer.x, Screen.height - pointer.y);
            RpgUnit hovered = null;
            foreach (var entry in views)
            {
                var rect = (RectTransform)entry.Value.transform;
                if (RectTransformUtility.RectangleContainsScreenPoint(rect, screen))
                {
                    hovered = displayedUnits[entry.Key];
                    if (rect.parent == presentation.FlightLayer) break;
                }
            }
            return hovered;
        }

    }
}
