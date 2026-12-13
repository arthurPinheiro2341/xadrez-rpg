using UnityEngine;
using UnityEngine.UI;

namespace XadrezRpg.Board
{
    [System.Flags]
    public enum TileHint
    {
        None = 0, Selected = 1, Move = 2, Attack = 4, Support = 8,
        Range = 16, Effect = 32, Previous = 64
    }

    // A single non-interactive mesh behind the piece. All dimensions are fractions of a cell.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BoardIndicator : MaskableGraphic
    {
        private TileHint hints;
        private bool focus;
        private float cell;
        private static readonly Color32 Ink = new(52, 26, 14, 230);
        private static readonly Color32 Gold = new(255, 209, 90, 255);
        private static readonly Color32 Attack = new(255, 103, 47, 255);
        private static readonly Color32 Support = new(99, 246, 202, 255);
        private static readonly Color32 Bright = new(255, 247, 193, 255);

        public void Set(TileHint flags, bool hovered)
        {
            if (hints == flags && hovered == focus) return;
            hints = flags;
            focus = hovered;
            enabled = hints != TileHint.None;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            cell = Mathf.Min(r.width, r.height);
            bool Has(TileHint h) => (hints & h) != 0;
            if (Has(TileHint.Range | TileHint.Previous))
            {
                bool last = Has(TileHint.Previous);
                Corners(mesh, r, last ? .24f : .16f, .057f, new Color32(55, 27, 12, 162));
                Corners(mesh, r, last ? .24f : .16f, .027f, new Color32(255, 222, 134, last ? (byte)230 : (byte)180));
            }
            if (Has(TileHint.Selected | TileHint.Effect))
            {
                bool effect = Has(TileHint.Effect);
                float gap = effect ? .07f : .025f;
                Border(mesh, r, gap, .069f, Ink);
                Border(mesh, r, gap, .035f, effect ? Bright : Gold);
            }
            float zoom = focus ? 1.15f : 1;
            if (Has(TileHint.Support | TileHint.Attack))
            {
                var center = r.center + Vector2.down * (r.height * .32f);
                var radius = new Vector2(.413f, .13f) * (cell * (focus ? 1.07f : 1));
                Color32 accent = Has(TileHint.Support) ? Support : Attack;
                Ring(mesh, center, radius, focus ? Color32.Lerp(accent,Bright,.4f) : accent);
                if (Has(TileHint.Support))
                {
                    var plus = r.center + new Vector2(.315f, .295f) * cell;
                    Oval(mesh, plus, Vector2.one * (cell * .142f * zoom), 0, Ink);
                    Box(mesh, plus, new Vector2(.185f, .055f) * (cell * zoom), Support);
                    Box(mesh, plus, new Vector2(.055f, .185f) * (cell * zoom), Support);
                }
            }
            else if (Has(TileHint.Move))
            {
                var radius = Vector2.one * (.128f * zoom * cell);
                Oval(mesh, r.center, radius, 0, new Color32(59, 30, 12, 207));
                Oval(mesh, r.center, radius * .76f, 0, focus ? Bright : new Color32(255, 213, 108, 210));
            }
        }

        private void Border(VertexHelper m, Rect r, float inset, float stroke, Color32 tint)
        {
            var size = r.size - Vector2.one * (2 * inset * cell);
            float t = stroke * cell;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Box(m, r.center + Vector2.right * (size.x * .5f * sign), new Vector2(t, size.y + t), tint);
                Box(m, r.center + Vector2.up * (size.y * .5f * sign), new Vector2(size.x - t, t), tint);
            }
        }

        private void Corners(VertexHelper m, Rect r, float length, float thickness, Color32 tint)
        {
            float l = length * cell, t = thickness * cell;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                {
                    var corner = r.center + new Vector2(x * (r.width / 2 - .052f * cell), y * (r.height / 2 - .052f * cell));
                    Box(m, corner - Vector2.right * (x * l / 2), new Vector2(l + t, t), tint);
                    Box(m, corner - Vector2.up * (y * l / 2), new Vector2(t, l + t), tint);
                }
        }

        private static void Box(VertexHelper m, Vector2 center, Vector2 size, Color32 tint)
        {
            var min = center - size / 2;
            var max = center + size / 2;
            Quad(m, min, new Vector2(min.x, max.y), max, new Vector2(max.x, min.y), tint);
        }

        // Use the same pixel stroke on all measured cells. Feather the two edges so a
        // half-pixel shift on another file doesn't turn a two-pixel line into a single pixel.
        private void Ring(VertexHelper m, Vector2 center, Vector2 radius, Color32 tint)
        {
            float pixel = 1 / Mathf.Max(.001f, transform.lossyScale.x);
            float half = Mathf.Max(.87f * pixel, Mathf.Round(cell / 10) * .28f);
            float feather = .45f * pixel;
            float edge = Mathf.Max(.9f * pixel, half * .79f);
            Color32 dark = new(58, 25, 15, 255);
            Color32 clear = new(58, 25, 15, 0);
            Band(-half-edge-feather, -half-edge+feather, clear, dark);
            Band(-half-edge+feather, -half-feather, dark, dark);
            Band(-half-feather, -half+feather, dark, tint);
            Band(-half+feather, half-feather, tint, tint);
            Band(half-feather, half+feather, tint, dark);
            Band(half+feather, half+edge-feather, dark, dark);
            Band(half+edge-feather, half+edge+feather, dark, clear);

            void Band(float min, float max, Color32 inside, Color32 outside)
            {
                if (min >= max) return;
                int start = m.currentVertCount;
                for (int i = 0; i <= 40; i++)
                {
                    float a = i * Mathf.PI / 20;
                    Vector2 direction = new(Mathf.Cos(a), Mathf.Sin(a));
                    Vector2 point = center + direction * radius;
                    Vector2 normal = new Vector2(direction.x * radius.y, direction.y * radius.x).normalized;
                    m.AddVert(point + normal * min, inside, Vector2.zero);
                    m.AddVert(point + normal * max, outside, Vector2.zero);
                    if (i == 0) continue;
                    int j = start + (i - 1) * 2;
                    m.AddTriangle(j, j+2, j+3);
                    m.AddTriangle(j, j+3, j+1);
                }
            }
        }

        private void Oval(VertexHelper m, Vector2 center, Vector2 radius, float stroke, Color32 tint)
        {
            Vector2 half = Vector2.one * (stroke * cell / 2);
            Vector2 outer = radius + half, inner = stroke == 0 ? Vector2.zero : radius - half;
            Vector2 prev = Vector2.right;
            for (int i = 1; i <= 40; i++)
            {
                float a = i * Mathf.PI / 20;
                var next = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Quad(m, center + prev * inner, center + next * inner, center + next * outer, center + prev * outer, tint);
                prev = next;
            }
        }

        private static void Quad(VertexHelper m, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
        {
            int i = m.currentVertCount;
            m.AddVert(a, tint, Vector2.zero);
            m.AddVert(b, tint, Vector2.zero);
            m.AddVert(c, tint, Vector2.zero);
            m.AddVert(d, tint, Vector2.zero);
            m.AddTriangle(i, i + 1, i + 2);
            m.AddTriangle(i + 2, i + 3, i);
        }
    }
}
