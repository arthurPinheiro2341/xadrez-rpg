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
        private bool pressing, dragging;
        private float openedAt, noticeUntil;
        private Vector2 pressPoint;
        private string notice;
        private readonly float[] lift = new float[3];
        private static readonly Color Gold = new Color32(232, 181, 88, 255);
        private static readonly Color Ink = new Color32(50, 31, 25, 255);
        private static readonly Color Pine = new Color32(23, 57, 55, 248);
        private static readonly Color Paper = new Color32(255, 232, 183, 255);

        private void Notify(string message)
        {
            notice = message;
            noticeUntil = Now + (hall ? hall.Art.messageSeconds : 3);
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
            HumanTurn && CanInteract && selected == purchase.At &&
            match.TurnNumber == pendingTurn && match.Units.TryGetValue(purchase.At, out var unit) &&
            ReferenceEquals(unit, pendingUnit) && match.CanEvolve(purchase);

        private void PickCard(RpgPurchase purchase, Vector2 pointer)
        {
            if (!HumanTurn || !CanInteract || selected != purchase.At) return;
            if (!match.CanEvolve(purchase) || (Demo && (!CanOfferCards || purchase.Evolution != RpgEvolution.Lancer)))
            {
                hall?.InterfaceSound(HallCue.UI_Indisponivel);
                return;
            }
            pending = purchase;
            pendingUnit = match.Units[purchase.At];
            pendingTurn = match.TurnNumber;
            pressPoint = pointer;
            pressing = true;
            dragging = false;
            hall?.InterfaceSound(HallCue.Carta_Pegar);
        }

        private void FinishCard(BoardCoordinate? destination)
        {
            if (!pending.HasValue) return;
            var purchase = pending.Value;
            bool valid = destination == purchase.At && CanTarget(purchase);
            CancelCard();
            if (!valid)
            {
                hall?.InterfaceSound(HallCue.Carta_Devolver);
                if (Demo) retryUntil = Now + 1.5f;
                Notify("Solte sobre a peça selecionada.");
                Hints();
                return;
            }
            if (!Demo && hall && !hall.BeginResolution(match.Turn)) return;
            if (!match.Evolve(purchase)) { if (!Demo) hall?.EndResolution(match.Turn); return; }
            hall?.InterfaceSound(HallCue.Carta_Aplicar);
            skill = false;
            Record($"{(match.Turn == PieceColor.Light ? "Claras" : "Escuras")} evoluíram {purchase.At} para {RpgMatch.UnitName(match.Units[purchase.At])}.");
            StartCoroutine(RevealEvolution(purchase.At));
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

        private static readonly Color Edge = new Color32(44, 21, 11, 255);
        private static readonly Color Ivory = new Color32(255, 252, 225, 255);

        private static void Round(Rect rect, Color color, float radius)
        {
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius);
        }

        private static Matrix4x4 Rotation(float degrees, Vector2 center) =>
            Matrix4x4.Translate(center) * Matrix4x4.Rotate(Quaternion.Euler(0, 0, degrees)) *
            Matrix4x4.Translate(-center);

        private static void Number(Rect rect, int value, float size)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold,
                padding = new RectOffset(), fontSize = Mathf.RoundToInt(size * (value >= 10 ? .82f : 1)),
                wordWrap = false, clipping = TextClipping.Overflow
            };
            var content = new GUIContent(value.ToString());
            float stroke = Mathf.Max(1.6f, size * .077f);
            style.normal.textColor = new Color(0,0,0,.58f);
            GUI.Label(new Rect(rect.position + Vector2.up * stroke * 1.65f, rect.size), content, style);
            style.normal.textColor = Edge;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4;
                var delta = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * stroke;
                GUI.Label(new Rect(rect.position + delta, rect.size), content, style);
            }
            style.normal.textColor = Ivory;
            GUI.Label(rect, content, style);
        }

        private static void Medal(Vector2 center, float d, int gold)
        {
            var r = new Rect(center - Vector2.one * (d / 2), Vector2.one * d);
            float rim = d * .055f;
            Round(new Rect(r.x+1,r.y+3,d,d), new Color(0,0,0,.45f),d/2);
            Round(r, Edge, d/2);
            Round(Inset(r, rim), new Color32(255,240,126,255), d/2);
            Round(Inset(r, 2*rim), new Color32(177,87,8,255), d/2);
            Round(Inset(r, 2.65f*rim), new Color32(255,191,9,255), d/2);
            Number(r, gold, d * .65f);
        }

        private static void AttackBadge(Vector2 center, float d, int attack)
        {
            var r = new Rect(center.x-d*.62f,center.y-d*.45f,1.24f*d,.9f*d);
            Round(r, Edge, d*.16f);
            Round(Inset(r,d*.047f),Gold,d*.13f);
            Round(Inset(r,d*.094f),new Color32(206,99,9,255),d*.08f);
            var matrix = GUI.matrix;
            var hilt = center + new Vector2(-.4f*d,.16f*d);
            GUI.matrix *= Rotation(28,hilt);
            void Bar(float x, float y, float w, float h, Color color)
            {
                var blade = new Rect(hilt.x+x*d,hilt.y+y*d,w*d,h*d);
                Fill(Inset(blade,-.03f*d),Edge);
                Fill(blade,color);
            }
            Bar(-.04f,0,.08f,.24f,Gold);
            Bar(-.077f,-.65f,.154f,.63f,Ivory);
            Bar(-.18f,-.045f,.36f,.075f,Gold);
            GUI.matrix = matrix;
            r.x += .18f*d;
            Number(r,attack,d*.64f);
        }

        private static void LifeBadge(Vector2 center, float d, int life)
        {
            var matrix = GUI.matrix;
            void Heart(float s, Color color)
            {
                float a = s*.56f;
                Round(new Rect(center.x-a,center.y-a*.78f,a,a),color,a/2);
                Round(new Rect(center.x,center.y-a*.78f,a,a),color,a/2);
                GUI.matrix = matrix * Rotation(45,center);
                Round(new Rect(center.x-a*.65f,center.y-a*.65f,a*1.3f,a*1.3f),color,s*.08f);
                GUI.matrix = matrix;
            }
            Heart(d*1.12f,Edge);
            Heart(d, new Color32(255,132,95,255));
            Heart(d*.89f,new Color32(193,27,36,255));
            Number(new Rect(center.x-d/2,center.y-d*.54f,d,d),life,d*.62f);
        }

        private void Wallet(PieceColor side)
        {
            bool light = side == PieceColor.Light;
            Rect slot = hall.ScoreSlot(light ? -1 : 1);
            float d = slot.height * .83f;
            Medal(new Vector2(slot.xMax - d / 2, slot.center.y), d, match.Coins[(int)side]);
            slot.width -= d + slot.width * .025f;
            slot.height *= .43f;
            CardText(slot, light ? "Claras" : "Escuras", Mathf.RoundToInt(slot.height * .67f), Ivory, true);
        }

        private void DrawScore()
        {
            if (Event.current.type != EventType.Repaint) return;
            Wallet(PieceColor.Light);
            Wallet(PieceColor.Dark);
            Rect slot = hall.ScoreSlot(0);
            string player = match.Turn == PieceColor.Light ? "Claras" : bot ? "Bot · Escuras" : "Escuras";
            string turn = Demo ? "Como jogar   •   Treino" : match.Winner.HasValue ? status.text : $"Turno {match.TurnNumber}   •   {player}";
            CardText(slot, turn, Mathf.RoundToInt(slot.height * .42f), Paper, true);
        }

        private void PieceTooltip(Vector2 mouse, float width, float height, RpgUnit unit)
        {
            var text = PieceDetails(unit);
            var style = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true,
                alignment = TextAnchor.MiddleLeft, padding = new RectOffset() };
            style.normal.textColor = Ivory;
            const float w = 296;
            var h = style.CalcHeight(new GUIContent(text), w-28) + 24;
            var rim = (RectTransform)board.transform.parent;
            float half = rim.rect.width * rim.lossyScale.x * height / Screen.height * .5f;
            float center = rim.position.x * width / Screen.width;
            float x = !Demo && (mouse.x < center || hall.HistoryOpen) ? center-half-w-12 : center+half+12;
            var tip = new Rect(Mathf.Clamp(x,8,width-w-8), Mathf.Clamp(mouse.y-h*.5f,8,height-h-8), w, h);
            if (hall.Art.tooltipFrame) HallMenu.Slice(tip, hall.Art.tooltipFrame);
            else Frame(tip, Pine, Gold);
            GUI.Label(Inset(tip,12), text, style);
        }

        private void OnGUI()
        {
            if (match == null || !hall || !CanInteract) return;
            if (pending.HasValue && !CanTarget(pending.Value)) CancelCard();
            float scale = Mathf.Min(Screen.height / 1080f, Screen.width / 1320f);
            if (scale <= 0) return;
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            var pointer = Event.current.mousePosition;
            DrawScore();
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float middle = width / 2;

            if (!Demo && !hall.HistoryOpen && Now < noticeUntil)
            {
                var toast = new Rect(width - 318, 82, 298, 76);
                Frame(toast, Pine, Gold);
                CardText(Inset(toast, 9), notice, 18, Paper, true);
            }
            if (HumanTurn && selected.HasValue && match.Units.TryGetValue(selected.Value, out var unit))
            {
                if (unit.Evolution == RpgEvolution.Necromancer)
                    DrawRevivePreview(unit.Color, unit.UsesLeft);
                if (CanOfferCards && !unit.Evolved) DrawHand(selected.Value, unit, middle, height, pointer, scale);
            }
            if (!busy && !skill && !pending.HasValue && (Demo || !hall.OverHistory(pointer)) && HoveredUnit(pointer) is RpgUnit hovered)
                PieceTooltip(pointer/scale,width,height,hovered);
            GUI.matrix = matrix;
        }

        internal void DrawSkillButton(float middle, float height)
        {
            if ((Demo && lessonStage != Stage.Skill) || !HumanTurn || !selected.HasValue || !match.Units.TryGetValue(selected.Value, out var unit) ||
                !RpgMatch.HasTargetedSkill(unit)) return;
            if (hall.DrawButton(new Rect(middle - 150, height - 88, 300, 60),
                skill ? "Cancelar habilidade" : "Usar habilidade", skill)) ToggleSkill();
            if (skill && (Now >= noticeUntil || hall.HistoryOpen) && (unit.PetrifiedTurns > 0 || match.HasBonus ||
                (unit.Evolution == RpgEvolution.Medusa || unit.Evolution == RpgEvolution.Necromancer) && unit.UsesLeft <= 0))
                Label(new Rect(middle - 220, height - 132, 440, 38), match.SkillUnavailable(selected.Value), 21, Ink, true);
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

    }
}
