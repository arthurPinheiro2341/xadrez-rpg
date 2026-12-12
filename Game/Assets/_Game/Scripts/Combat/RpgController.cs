using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

using XadrezRpg.Board;
using XadrezRpg.Pieces;
using XadrezRpg.Turns;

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
        private bool bot, busy, skill;
        private BoardCoordinate? inspected;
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
        }

        private void OnDestroy()
        {
            if (board != null) board.SelectionChanged -= Click;
            presentation?.Dispose();
        }
        private bool HumanTurn => !busy && !match.Winner.HasValue && (!bot || match.Turn == PieceColor.Light);
        private void Click(BoardCoordinate at)
        {
            if (hall && !hall.Playing) return;
            if (pressing) { Hints(); return; }
            if (!HumanTurn || match.IsResolving) { Hints(); return; }
            if (pending.HasValue)
            {
                FinishCard(at);
                return;
            }
            CancelCard();
            inspected = null;
            if (selected.HasValue)
            {
                var candidate = match.Actions(selected.Value).Where(a => a.To == at && a.Skill == skill).ToArray();
                if (candidate.Length > 0) { StartCoroutine(Resolve(candidate[0])); return; }
            }
            if (selected != at)
            {
                skill = false;
                openedAt = Time.unscaledTime;
            }
            if (match.Units.ContainsKey(at)) inspected = at;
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

        private IEnumerator Resolve(RpgAction action)
        {
            busy = true;
            CancelCard();
            inspected = null;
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
            if (!stationary)
            {
                view.transform.SetParent(presentation.FlightLayer, true);
                yield return presentation.Arc(view.transform, start, end, balance.jumpDuration, balance.jumpHeight);
            }
            else if (action.Skill && mover.Type == PieceType.Rook)
                {
                hall?.Sound(hall.Art.launch);
                yield return presentation.CatapultShot(view, views[action.To]);
            }
            else if (lastWasAttack)
                yield return new WaitForSeconds(balance.jumpDuration);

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
            Record(match.LastAction);
            if (action.Skill && (mover.Evolution == RpgEvolution.Medusa || mover.Evolution == RpgEvolution.Necromancer))
                Notify(match.LastAction);
            else if (botAction) Notify($"Bot • {RpgMatch.UnitName(mover)} {action.From} → {action.To}");
            float resultUntil = Time.time + ((botAction || action.Skill) ? balance.actionResultDuration : 0);
            Coroutine feedback = impacts.Count > 0 ? StartCoroutine(presentation.ShowImpacts(impacts, views)) : null;
            bool returned = !stationary && match.Units.TryGetValue(action.From, out var stillHere) && ReferenceEquals(stillHere, mover);
            if (returned)
            {
                yield return presentation.Arc(view.transform, end, start, balance.jumpDuration, balance.jumpHeight);
                hall?.Sound(hall.Art.landing);
            }
            if (feedback != null) yield return feedback;
            if (Time.time < resultUntil)
                yield return new WaitForSeconds(resultUntil - Time.time);
            if (!stationary) view.PlaceOn(returned ? origin : destination);
            match.CompleteResolution();
            if (match.Winner.HasValue) hall?.Sound(bot && match.Winner == PieceColor.Dark ? hall.Art.defeat : hall.Art.victory);
            selected = null; skill = false;
            Render();
            busy = false;
            if (bot && match.Turn == PieceColor.Dark && !match.Winner.HasValue) StartCoroutine(BotTurn());
        }

        private IEnumerator BotTurn()
        {
            busy = true;
            status.text = "Bot pensando…";
            yield return new WaitForSeconds(balance.botDelay);
            var purchase = RpgBot.ChooseEvolution(match, balance, Difficulty, botRandom);
            if (purchase.HasValue && match.Evolve(purchase.Value))
            {
                hall?.Sound(hall.Art.evolution);
                var at = purchase.Value.At;
                string purchaseMessage = "Bot evoluiu " + at + " para " + RpgMatch.UnitName(match.Units[at]) + ".";
                Record(purchaseMessage);
                Notify(purchaseMessage);
            }
            Render();
            var action = RpgBot.ChooseAction(match, balance, Difficulty, botRandom);
            if (!action.HasValue)
            {
                status.text = "Sem ações disponíveis. Reinicie a partida.";
                busy = false; yield break;
            }
            yield return Resolve(action.Value);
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
                    view.GetComponent<Image>().color = new Color(0.52f, 0.65f, 0.78f);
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
