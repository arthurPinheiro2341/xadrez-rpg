using UnityEngine;
using XadrezRpg.Board;

namespace XadrezRpg.Combat
{
    public sealed partial class RpgController
    {
        private readonly struct FanCard
        {
            public readonly Rect rect;
            public readonly float angle;
            public FanCard(Rect bounds, float tilt) { rect = bounds; angle = tilt; }

            public bool Contains(Vector2 mouse, float diameter)
            {
                Vector2 local = Rotation(-angle, rect.center).MultiplyPoint3x4(mouse);
                var coin = rect.position + Vector2.one * (.107f * rect.width);
                if (rect.Contains(local) || Vector2.Distance(local, coin) <= rect.width * diameter / 2) return true;
                // The attribute badges project below the frame.
                float x = Mathf.Abs(local.x - rect.center.x) / rect.width;
                return local.y >= rect.yMax && local.y <= rect.yMax + rect.width * .16f && x >= .09f && x <= .46f;
            }
        }

        private readonly FanCard[] fan = new FanCard[3];
        private int front = -1;
        private int ignoreDropThroughFrame = -1;

        private void ResetFan()
        {
            front = -1;
            System.Array.Clear(lift,0,lift.Length);
        }

        // Reserve space up to the bottom of the last clickable rank, independently of the frame art.
        private float HandWidth(float height, float scale)
        {
            board.TryGetTile(new BoardCoordinate(0,0), out var tile);
            var r = (RectTransform)tile.transform;
            float clearance = r.TransformPoint(r.rect.min).y / scale;
            float available = Mathf.Min(height * .38f, clearance) - 56 - hall.Art.hoverLift;
            return Mathf.Min(hall.Art.cardWidth, available / (1.56f * hall.Art.hoverZoom));
        }

        private FanCard Pose(float middle, float height, float width, int count, int i, float progress, float hover, float spread = 0)
        {
            var art = hall.Art;
            float slot = i - (count - 1) * .5f;
            float w = width * Mathf.Lerp(1, art.hoverZoom, hover);
            float bottom = height - 49 + (1 - progress) * (width*1.6f+48)
                + Mathf.Abs(slot) * 7 * (1-hover) - art.hoverLift*hover;
            // Open the fan enough to keep the neighbouring gold medals visible.
            float step = Mathf.Lerp(1 - art.overlap, (1 + art.hoverZoom) * .5f + .07f, spread);
            float x = middle + slot * width * step;
            return new FanCard(new Rect(x - w/2, bottom - w*1.5f, w, w*1.5f), slot*art.fanAngle*(1-hover));
        }

        private float ArrangeFan(float middle, float height, float width, int count, float progress)
        {
            float spread = 0;
            for (int i = 0; i < count; i++) spread = Mathf.Max(spread, lift[i]);
            for (int i = 0; i < count; i++)
                fan[i] = Pose(middle,height,width,count,i,progress,lift[i],spread);
            return spread;
        }

        private int CardUnderPointer(int count, Vector2 mouse)
        {
            if (front >= 0 && front < count && fan[front].Contains(mouse,hall.Art.coinDiameter)) return front;
            for (int i = count - 1; i >= 0; --i)
                if (fan[i].Contains(mouse,hall.Art.coinDiameter)) return i;
            return -1;
        }

        private void DrawHand(BoardCoordinate at, RpgUnit unit, float middle, float height, Vector2 pointer, float scale)
        {
            var options = RpgMatch.EvolutionOptions(unit.Type);
            int count = options.Count;
            if (count == 0) return;
            var input = Event.current;
            Vector2 mouse = pointer / scale;
            float progress = Mathf.SmoothStep(0,1,(Time.time-openedAt)/Mathf.Max(.05f,hall.Art.handDuration));
            float width = HandWidth(height, scale);
            if (width <= 0) return;
            float spread = ArrangeFan(middle,height,width,count,progress);
            int over = CardUnderPointer(count,mouse);
            // Keep the original footprint interactive as the hovered card lifts.
            if (over < 0 && front >= 0 && front < count &&
                (Pose(middle,height,width,count,front,progress,0).Contains(mouse,hall.Art.coinDiameter) ||
                 Pose(middle,height,width,count,front,progress,0,spread).Contains(mouse,hall.Art.coinDiameter)))
                over = front;

            board.TryGetTile(at, out var tile);
            var target = (RectTransform)tile.transform;
            var screen = new Vector2(pointer.x, Screen.height-pointer.y);
            bool onTarget = RectTransformUtility.RectangleContainsScreenPoint(target,screen);
            if (input.isMouse && HandleCardPointer(input.type,input.button,mouse,at,over,onTarget))
                input.Use();
            if (input.type != EventType.Repaint) return;
            front = dragging ? -1 : over;
            if (front < 0 && pending.HasValue && !dragging)
                for (int i=0;i<count;i++) if (pending.Value.Evolution == options[i]) front=i;

            // Paint from back to front, using the same poses for input and drawing.
            for (int order = 0; order <= count; order++)
            {
                int i = order == count ? front : order;
                if (i < 0 || (i == front && order != count)) continue;
                bool focus = i == front;
                lift[i] = Mathf.MoveTowards(lift[i], focus ? 1 : 0, Time.unscaledDeltaTime * 8);
                var purchase = new RpgPurchase(at,options[i]);
                if (dragging && pending?.Evolution == options[i]) continue;
                var matrix = GUI.matrix;
                GUI.matrix *= Rotation(fan[i].angle, fan[i].rect.center);
                DrawCard(fan[i].rect,unit,purchase,match.CanEvolve(purchase),focus);
                GUI.matrix = matrix;
            }
            float side = width * (.5f * hall.Art.hoverZoom + (count-1) * .5f * (hall.Art.hoverZoom + .04f) + .1f);
            if (front >= 0 && !dragging)
            {
                if (options[front] == RpgEvolution.Necromancer)
                    DrawRevivePreview(unit.Color, balance.reviveUses);
                var info = new Rect(middle + side,height-196,274,112);
                Frame(info,Pine,Gold);
                Label(Inset(info,10), $"Ataque comum: {match.AttackDamage(unit.Type,options[front])}\nVida após evoluir: {unit.Health}/{balance.Health(unit.Type)} PV\nA evolução não cura.",18,Ivory,true);
            }
            if (!pending.HasValue) return;
            var size = target.rect.size * target.lossyScale.x / scale;
            var pos = target.TransformPoint(target.rect.center);
            Vector2 center = new Vector2(pos.x, Screen.height-pos.y) / scale;
            GUI.DrawTexture(new Rect(center-size/2,size),Texture2D.whiteTexture,ScaleMode.StretchToFill,
                true,0,onTarget ? Color.green : Gold,5,5);
            if (dragging)
            {
                float x = mouse.x < center.x ? mouse.x-width-28 : mouse.x+28;
                var ghost = new Rect(Mathf.Clamp(x,14,2*middle-width-14),
                    Mathf.Clamp(mouse.y-width*.75f,16,height-width*1.5f-44),width,width*1.5f);
                DrawCard(ghost, unit, pending.Value, true, true);
            }
            var prompt = new Rect(middle - side - 252,height-180,252,80);
            Frame(prompt,Pine,Gold);
            Label(Inset(prompt,8),onTarget ? (dragging ? "Solte para evoluir" : "Clique para evoluir") :
                $"Destino: {at}   •   Esc cancela",18,Paper,true);
        }

        private bool HandleCardPointer(EventType type, int button, Vector2 mouse, BoardCoordinate at, int over, bool onTarget)
        {
            if (type == EventType.MouseDown)
            {
                if (button == 1) return CancelCard();
                if (button != 0 || over < 0) return false;
                CancelCard();
                var options = RpgMatch.EvolutionOptions(match.Units[at].Type);
                PickCard(new RpgPurchase(at,options[over]),mouse);
                return true;
            }

            if (!pressing || button != 0 || (type != EventType.MouseDrag && type != EventType.MouseUp))
                return false;
            if (Vector2.Distance(mouse,pressPoint) > 6) dragging = true;
            if (type == EventType.MouseUp)
            {
                pressing = false;
                if (dragging)
                {
                    // The Canvas EventSystem may dispatch the same release after IMGUI.
                    ignoreDropThroughFrame = Time.frameCount + 1;
                    FinishCard(onTarget ? at : (BoardCoordinate?)null);
                }
            }
            return true;
        }

        private void DrawCard(Rect rect, RpgUnit unit, RpgPurchase purchase, bool enabled, bool highlight)
        {
            var option = purchase.Evolution;
            int cost = balance.Cost(unit.Type, option);
            float w = rect.width;
            Rect Field(float x, float y, float width, float h) =>
                new Rect(rect.x+w*x,rect.y+rect.height*y,w*width,rect.height*h);

            Round(Inset(new Rect(rect.x+2,rect.y+5,w,rect.height),-3),new Color(0,0,0,.42f),12);
            if (enabled) Round(Inset(rect,highlight ? -4 : -2),highlight ? Ivory : Gold,12);
            if (cardFaces.TryGetValue((unit.Color,unit.Type,option),out var face) && face)
            {
                GUI.DrawTexture(rect,face);
                if (!enabled) Fill(Field(.047f,.146f,.906f,.54f),new Color(.32f,.32f,.32f,.46f));
                if (highlight && hall.Art.cardHighlight) GUI.DrawTexture(rect,hall.Art.cardHighlight);
            }
            else
            {
                Frame(rect,Paper,Gold);
                Fill(Field(.04f,.02f,.92f,.12f),Ink);
            }
            string title = RpgMatch.EvolutionName(unit.Type,option);
            CardText(Field(.263f,.024f,.655f,.104f),title,Mathf.RoundToInt(w*.093f),Ivory,true);
            CardText(Field(.086f,.706f,.828f,.182f),match.Describe(unit.Type,option),
                Mathf.RoundToInt(w*.076f),Ink,true);
            if (!enabled)
            {
                Rect reason = Field(.055f,.604f,.89f,.082f);
                Round(reason,Pine,4);
                CardText(Inset(reason,1),DisabledReason(unit,cost),Mathf.RoundToInt(w*.079f),Ivory,true);
            }
            Medal(rect.position + Vector2.one * (w*.107f),w*hall.Art.coinDiameter,cost);
            AttackBadge(new Vector2(rect.x+w*.23f,rect.yMax-w*.004f),w*.285f,
                match.AttackDamage(unit.Type,option));
            LifeBadge(new Vector2(rect.xMax-w*.23f,rect.yMax-w*.004f),w*.285f,balance.Health(unit.Type));
        }

        private string DisabledReason(RpgUnit unit, int cost) =>
            unit.PetrifiedTurns > 0 ? "Peça petrificada" :
            match.Purchased ? "Limite do turno atingido" :
                    match.Coins[(int)unit.Color] < cost ? "Ouro insuficiente" : "Ação extra em curso";
    }
}
