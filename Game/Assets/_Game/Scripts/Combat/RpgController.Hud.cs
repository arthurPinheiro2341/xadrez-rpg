using System.Linq;
using UnityEngine;
using XadrezRpg.Board;
using XadrezRpg.Pieces;

namespace XadrezRpg.Combat
{
    public sealed partial class RpgController
    {
        private RpgPurchase? pending;
        private RpgUnit pendingUnit;
        private int pendingTurn;
        private bool pressing, dragging, showHistory;
        private float openedAt, noticeUntil;
        private Vector2 pressPoint, historyScroll;
        private string notice;
        private readonly float[] lift = new float[3];
        private static readonly Color Gold = new Color32(232, 181, 88, 255);
        private static readonly Color Ink = new Color32(50, 31, 25, 255);
        private static readonly Color Pine = new Color32(23, 57, 55, 248);
        private static readonly Color Paper = new Color32(255, 232, 183, 255);

        private void Notify(string message)
        {
            notice = message;
            noticeUntil = Time.time + (hall ? hall.Art.messageSeconds : 3);
        }

        internal bool CancelCard()
        {
            bool active = pending.HasValue;
            pending = null;
            pendingUnit = null;
            pressing = dragging = false;
            return active;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) CancelCard();
        }

        private bool CanTarget(RpgPurchase purchase) =>
            HumanTurn && (!hall || hall.Playing) && selected == purchase.At &&
            match.TurnNumber == pendingTurn && match.Units.TryGetValue(purchase.At, out var unit) &&
            ReferenceEquals(unit, pendingUnit) && match.CanEvolve(purchase);

        private void PickCard(RpgPurchase purchase, Vector2 pointer)
        {
            if (!HumanTurn || (hall && !hall.Playing) || selected != purchase.At || !match.CanEvolve(purchase)) return;
            pending = purchase;
            pendingUnit = match.Units[purchase.At];
            pendingTurn = match.TurnNumber;
            pressPoint = pointer;
            pressing = true;
            dragging = false;
            hall?.Sound(hall.Art.click);
        }

        private void FinishCard(BoardCoordinate? destination)
        {
            if (!pending.HasValue) return;
            var purchase = pending.Value;
            bool valid = destination == purchase.At && CanTarget(purchase);
            CancelCard();
            if (!valid || !match.Evolve(purchase))
            {
                Notify("Solte sobre a peça selecionada.");
                Hints();
                return;
            }
            skill = false;
            Record(purchase.At + " · " + RpgMatch.UnitName(match.Units[purchase.At]));
            hall?.Sound(hall.Art.evolution);
            Render();
        }

        private static void Fill(Rect rect, Color color)
        {
            var original = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = original;
        }

        private static void Frame(Rect rect, Color background, Color border)
        {
            Fill(new Rect(rect.x + 2, rect.y + 4, rect.width, rect.height), new Color(0.1f,0.04f,0,0.38f));
            Fill(rect, Ink);
            Fill(Inset(rect, 2), border);
            Fill(Inset(rect, 4), background);
        }

        private static Rect Inset(Rect r, float amount) =>
            new Rect(r.x + amount, r.y + amount, r.width - amount * 2, r.height - amount * 2);

        private static void Label(Rect rect, string text, int size, Color color, bool bold = false)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter, wordWrap = true, clipping = TextClipping.Clip
            };
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }

        private static void Coin(float x, float y)
        {
            var rect = new Rect(x,y,22,22);
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
                new Color32(174,95,24,255), 0, 11);
            GUI.DrawTexture(Inset(rect, 2), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
                Gold, 0, 9);
            Label(rect, "◆", 12, Ink);
        }

        private void Wallet(float x, PieceColor side)
        {
            Frame(new Rect(x, 16, 160, 46), side == PieceColor.Light ? Paper : Pine, Gold);
            Coin(x + 13, 28);
            Label(new Rect(x + 38, 19, 115, 40), (side == PieceColor.Light ? "Claras  " : "Escuras  ") +
                match.Coins[(int)side], 19, side == PieceColor.Light ? Ink : Paper, true);
        }

        private void OnGUI()
        {
            if (match == null || !hall || !hall.Playing) return;
            if (pending.HasValue && !CanTarget(pending.Value)) CancelCard();
            float scale = Mathf.Min(Screen.height / 1080f, Screen.width / 1320f);
            if (scale <= 0) return;
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            var pointer = Event.current.mousePosition;
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float middle = width / 2;
            Wallet(middle - 350, PieceColor.Light);
            Wallet(middle + 190, PieceColor.Dark);
            Frame(new Rect(middle - 178, 10, 356, 58), Pine, Gold);
            string player = match.Turn == PieceColor.Light ? "Claras" : bot ? "Bot · Escuras" : "Escuras";
            string turn = match.Winner.HasValue ? status.text : $"Turno {match.TurnNumber}   •   {player}";
            Label(new Rect(middle - 173, 14, 346, 50), turn, 22, Paper, true);

            var hovered = HoveredUnit(pointer);
            if (hovered == null && inspected.HasValue) match.Units.TryGetValue(inspected.Value, out hovered);
            if (hovered != null && !dragging && !pending.HasValue)
            {
                Frame(new Rect(20, height * 0.34f, 288, 215), Pine, Gold);
                Label(new Rect(31, height * 0.34f + 9, 266, 197), PieceDetails(hovered), 17, Paper);
            }
            DrawLog(width);
            if (HumanTurn && selected.HasValue && match.Units.TryGetValue(selected.Value, out var unit))
            {
                if (unit.Evolution == RpgEvolution.Necromancer)
                    DrawRevivePreview(unit.Color, unit.UsesLeft);
                if (RpgMatch.HasTargetedSkill(unit) && unit.PetrifiedTurns == 0)
                {
                    var rect = new Rect(middle - 150, height - 88, 300, 60);
                    Frame(rect, skill ? Paper : Pine, Gold);
                    string actionLabel = unit.Evolution == RpgEvolution.Necromancer ? "Ressuscitar" : "Usar habilidade";
                    Label(rect, skill ? "Cancelar habilidade" : actionLabel, 21, skill ? Ink : Paper, true);
                    if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
                    {
                        if (!skill && !match.Actions(selected.Value).Any(action => action.Skill))
                        {
                            Notify(unit.Evolution == RpgEvolution.Necromancer && !match.ReviveTarget.HasValue
                                ? "Nenhum aliado caído para reviver." : "Nenhum alvo ao alcance.");
                        }
                        else
                        {
                            skill = !skill;
                            Hints();
                        }
                    }
                }
                if (!unit.Evolved) DrawHand(selected.Value, unit, middle, height, pointer, scale);
            }
            GUI.matrix = matrix;
        }

        private void DrawRevivePreview(PieceColor side, int uses)
        {
            var target = match.ReviveTarget;
            Frame(new Rect(20, 94, 288, 142), Pine, Gold);
            Label(new Rect(26, 102, 276, 28), "Próxima ressurreição", 19, Gold, true);
            if (uses <= 0 || !target.HasValue)
            {
                Label(new Rect(30, 138, 268, 76), uses <= 0 ? "Ressurreições esgotadas" :
                    $"Nenhum aliado caído\nUsos restantes: {uses}", 18, Paper);
                return;
            }

            var type = target.Value;
            if (standard.TryGetValue((side, type), out var sprite) && sprite)
            {
                var texture = sprite.texture;
                var source = sprite.textureRect;
                float factor = Mathf.Min(80 / source.width, 86 / source.height);
                var icon = new Rect(0, 0, source.width * factor, source.height * factor);
                icon.center = new Vector2(76, 179);
                Fill(new Rect(32, 133, 88, 92), side == PieceColor.Dark ? Paper : Ink);
                GUI.DrawTextureWithTexCoords(icon, texture, new Rect(source.x / texture.width,
                    source.y / texture.height, source.width / texture.width, source.height / texture.height));
            }
            int health = Mathf.Min(balance.reviveHealth, balance.Health(type));
            Label(new Rect(122, 138, 178, 32), RpgMatch.BaseName(type), 22, Paper, true);
            Label(new Rect(122, 170, 178, 56), $"{health} PV • sem classe\nUsos restantes: {uses}", 16, Paper);
        }

        private void DrawLog(float width)
        {
            float x = width - 310;
            var toggle = new Rect(width - 156, 16, 136, 44);
            Frame(toggle, Pine, Gold);
            Label(toggle, showHistory ? "Fechar" : "Histórico", 17, Paper, true);
            if (GUI.Button(toggle, GUIContent.none, GUIStyle.none))
            {
                showHistory = !showHistory;
                GUIUtility.ExitGUI();
            }
            if (showHistory)
            {
                var area = new Rect(x, 72, 290, 390);
                Frame(area, Pine, Gold);
                GUILayout.BeginArea(Inset(area, 12));
                historyScroll = GUILayout.BeginScrollView(historyScroll);
                if (history.Count == 0) GUILayout.Label("Nenhuma jogada ainda.");
                foreach (string item in history.Reverse()) GUILayout.Label(item, new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 17 });
                GUILayout.EndScrollView();
                GUILayout.EndArea();
            }
            else if (Time.time < noticeUntil || (bot && match.Turn == PieceColor.Dark && !match.Winner.HasValue))
            {
                Frame(new Rect(x, 72, 290, 148), Pine, Gold);
                Label(new Rect(x + 10, 80, 270, 132), Time.time < noticeUntil ? notice : status.text, 17, Paper);
            }
        }

        private static void CardText(Rect rect, string text, int size, Color color, bool bold = false)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(),
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                wordWrap = true,
                fontSize = size
            };
            style.normal.textColor = color;
            var content = new GUIContent(text);
            while (style.fontSize > 8 && style.CalcHeight(content, rect.width) > rect.height)
                style.fontSize--;
            GUI.Label(rect, content, style);
        }

        private void DrawHand(BoardCoordinate at, RpgUnit unit, float middle, float height, Vector2 pointer, float scale)
        {
            var options = RpgMatch.EvolutionOptions(unit.Type);
            var input = Event.current;
            Vector2 mouse = pointer / scale;
            float progress = Mathf.SmoothStep(0, 1, (Time.unscaledTime - openedAt) / hall.Art.handDuration);
            // Stack portrait cards beside the board so a selected back-rank piece remains targetable.
            float gap = hall.Art.hoverLift + 6;
            float top = showHistory ? 482 : 232;
            float width = Mathf.Min(hall.Art.cardWidth, (height - top - options.Count * gap) / (1.5f * Mathf.Max(1, options.Count)));
            float cardHeight = width * 1.5f;
            RpgPurchase? preview = null;
            for (int i = 0; i < options.Count; i++)
            {
                var purchase = new RpgPurchase(at, options[i]);
                float y = height - 12 - cardHeight - (options.Count - 1 - i) * (cardHeight + gap);
                var rect = new Rect(middle * 2 - progress * (width + 20), y, width, cardHeight);
                bool over = new Rect(rect.x, rect.y - lift[i], width, rect.height + lift[i]).Contains(mouse);
                bool enabled = match.CanEvolve(purchase);
                if (input.type == EventType.Repaint)
                    lift[i] = Mathf.MoveTowards(lift[i], over && enabled ? hall.Art.hoverLift : 0, Time.unscaledDeltaTime * 160);
                rect.y -= lift[i];
                if (over && input.type == EventType.MouseDown && input.button == 0)
                {
                    CancelCard();
                    if (enabled) PickCard(purchase, mouse);
                    input.Use();
                }
                bool chosen = pending?.Evolution == options[i];
                if (over || (chosen && !preview.HasValue)) preview = purchase;
                DrawCard(rect, unit, purchase, enabled, chosen || over);
            }
            if (preview.HasValue && !dragging)
            {
                if (preview.Value.Evolution == RpgEvolution.Necromancer)
                    DrawRevivePreview(unit.Color, balance.reviveUses);
                var large = new Rect(14, height * 0.5f - 228, 304, 456);
                DrawCard(large, unit, preview.Value, match.CanEvolve(preview.Value), true);
            }
            if (!pending.HasValue) return;
            if (input.type == EventType.MouseDown && input.button == 1)
            {
                CancelCard();
                input.Use();
                return;
            }
            if (pressing && Vector2.Distance(mouse, pressPoint) > 6) dragging = true;
            board.TryGetTile(at, out var tile);
            var target = (RectTransform)tile.transform;
            var screen = new Vector2(pointer.x, Screen.height - pointer.y);
            bool onTarget = RectTransformUtility.RectangleContainsScreenPoint(target, screen);
            if (input.type == EventType.MouseUp && input.button == 0 && pressing)
            {
                pressing = false;
                if (dragging) FinishCard(onTarget ? at : (BoardCoordinate?)null);
                input.Use();
                return;
            }
            Vector2 size = target.rect.size * target.lossyScale.x / scale;
            Vector2 center = new Vector2(target.position.x, Screen.height - target.position.y) / scale;
            var outline = new Rect(center - size / 2, size);
            GUI.DrawTexture(outline, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
                onTarget ? Color.green : Gold, 4, 5);
            if (dragging)
            {
                float x = mouse.x + 18 + width > middle * 2 ? mouse.x - width - 18 : mouse.x + 18;
                DrawCard(new Rect(x, Mathf.Clamp(mouse.y - cardHeight / 2, 0, height - cardHeight), width, cardHeight), unit, pending.Value, true, true);
            }
            var prompt = new Rect(middle - 220, height - 210, 440, 38);
            Frame(prompt, Pine, Gold);
            Label(prompt, onTarget ? "Solte ou clique para evoluir" : "Destino válido • " + at + "     Esc para cancelar", 17, Paper);
        }

        private void DrawCard(Rect rect, RpgUnit unit, RpgPurchase purchase, bool enabled, bool highlight)
        {
            var option = purchase.Evolution;
            int cost = balance.Cost(unit.Type, option);
            if (cardFaces.TryGetValue((unit.Color, unit.Type, option), out var face) && face)
            {
                var tint = GUI.color;
                if (!enabled) GUI.color = tint * new Color(0.75f, 0.75f, 0.75f);
                GUI.DrawTexture(rect, face);
                GUI.color = tint;
                if (highlight && hall.Art.cardHighlight) GUI.DrawTexture(rect, hall.Art.cardHighlight);
                Rect Field(float x, float y, float w, float h) =>
                    new Rect(rect.x + rect.width * x, rect.y + rect.height * y, rect.width * w, rect.height * h);
                int font = Mathf.RoundToInt(rect.width * 0.085f);
                CardText(Field(0.227f, 0.034f, 0.695f, 0.083f), RpgMatch.EvolutionName(unit.Type, option), font, Paper, true);
                CardText(Field(0.054f, 0.039f, 0.141f, 0.079f), cost.ToString(), font + 3, Ink, true);
                CardText(Field(0.078f, 0.728f, 0.844f, 0.209f), match.Describe(unit.Type, option), font - 1, Ink);
                if (!enabled)
                {
                    Rect reason = Field(0.045f, 0.596f, 0.91f, 0.087f);
                    Fill(reason, Pine);
                    CardText(Inset(reason, 1), DisabledReason(unit, cost), font - 2, Paper, true);
                }
                return;
            }
            Frame(rect, Paper, Gold);
            Label(Inset(rect, 8), RpgMatch.EvolutionName(unit.Type, option) + "  ·  " + cost + "\n" +
                (enabled ? match.Describe(unit.Type, option) : DisabledReason(unit, cost)), 15, Ink);
        }

        private string DisabledReason(RpgUnit unit, int cost) =>
            unit.PetrifiedTurns > 0 ? "Peça petrificada" :
            match.Purchased ? "Limite do turno atingido" :
                    match.Coins[(int)unit.Color] < cost ? "Moedas insuficientes" : "Ação extra em curso";
    }
}
