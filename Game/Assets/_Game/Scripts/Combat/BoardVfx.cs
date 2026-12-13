using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using XadrezRpg.Board;
using Object = UnityEngine.Object;
using Fx = XadrezRpg.Combat.BoardEffect;

namespace XadrezRpg.Combat
{
    // Read the clip keys directly because SampleAnimation can leave UI.Image.sprite unset.
    internal sealed class BoardVfx
    {
        private sealed class Playback
        {
            public Image image;
            public BoardVfxSettings.Entry entry;
            public RectTransform tile, source, follow;
            public float start, rotation;
            public Action contact;
            public bool loop;
        }

        private readonly BoardVfxSettings settings = Resources.Load<BoardVfxSettings>("BoardVfxSettings");
        private readonly BoardView board;
        private readonly Transform layer;
        private readonly List<Playback> active = new();
        private readonly Stack<Image> pool = new();
        private readonly Dictionary<BoardCoordinate, Playback> stones = new();
        public bool Pending => active.Exists(p => !p.loop);
        public Color StoneTint => settings ? settings.stoneTint : Color.gray;

        private readonly bool demo;
        private float Now => demo ? Time.unscaledTime : Time.time;

        public BoardVfx(BoardView board, Transform layer, bool demo = false)
        {
            this.demo = demo;
            this.board = board;
            this.layer = layer;
        }

        private RectTransform Tile(BoardCoordinate at) =>
            board.TryGetTile(at, out var tile) ? (RectTransform)tile.transform : null;

        public float Play(Fx effect, BoardCoordinate at, float angle = 0, BoardCoordinate? from = null,
            RectTransform follow = null, Action contact = null, float delay = 0, bool atImpact = false)
        {
            var entry = settings ? settings.Find(effect) : null;
            var tile = Tile(at);
            if (entry == null || !tile || entry.Duration <= 0)
            {
                contact?.Invoke();
                return 0;
            }
            var image = pool.Count > 0 ? pool.Pop() :
                new GameObject("VFX", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(layer, false);
            image.transform.SetAsLastSibling();
            image.name = effect.ToString();
            image.raycastTarget = false;
            image.color = new Color(1, 1, 1, entry.opacity);
            image.gameObject.SetActive(true);
            float lead = atImpact ? entry.Contact : 0;
            var p = new Playback {
                image = image, tile = tile, entry = entry, follow = follow, rotation = angle,
                source = from.HasValue ? Tile(from.Value) : null, start = Now + delay - lead,
                loop = effect == Fx.Medusa_Petrificada_Loop, contact = contact
            };
            if (p.loop) stones.Add(at, p);
            active.Add(p);
            Sample(p, lead);
            return entry.Contact + delay;
        }

        public void Stone(BoardCoordinate at, bool enabled)
        {
            if (stones.TryGetValue(at, out var p))
            {
                if (enabled) return;
                stones.Remove(at);
                active.Remove(p);
                Recycle(p);
            }
            else if (enabled) Play(Fx.Medusa_Petrificada_Loop, at);
        }

        public void Tick()
        {
            for (int i = active.Count - 1; i >= 0; --i)
            {
                var p = active[i];
                float elapsed = Now - p.start;
                if (elapsed < 0) continue;
                if (p.loop) elapsed %= p.entry.Duration;
                Sample(p, Mathf.Min(elapsed, p.entry.Duration));
                if (p.contact != null && elapsed >= p.entry.Contact && (demo || Time.timeScale > 0))
                {
                    var callback = p.contact;
                    p.contact = null;
                    callback();
                }
                if (elapsed < p.entry.Duration || p.loop || p.contact != null) continue;
                active.RemoveAt(i);
                Recycle(p);
            }
        }

        private void Sample(Playback p, float elapsed)
        {
            var e = p.entry;
            p.image.sprite = e.FrameAt(elapsed);
            p.image.enabled = p.image.sprite != null;
            var rect = p.image.rectTransform;
            float cell = p.tile.rect.width * p.tile.lossyScale.x / layer.lossyScale.x;
            var anchor = p.follow ? p.follow : p.tile;
            Vector2 center = layer.InverseTransformPoint(anchor.TransformPoint(anchor.rect.center));
            float angle = p.rotation + e.rotation;
            Vector2 size = Vector2.one * (cell * e.scale);
            if (p.source)
            {
                Vector2 origin = layer.InverseTransformPoint(p.source.TransformPoint(p.source.rect.center));
                Vector2 path = center - origin;
                center = (center + origin) * .5f;
                angle += Mathf.Atan2(path.y, path.x) * Mathf.Rad2Deg;
                // The axial art occupies only the central portion of the transparent frame.
                size.x = path.magnitude * e.scale;
            }
            rect.sizeDelta = size;
            rect.localPosition = center + cell * e.offset;
            rect.localRotation = Quaternion.Euler(0, 0, angle);
        }

        private void Recycle(Playback p)
        {
            p.image.gameObject.SetActive(false);
            p.image.sprite = null;
            pool.Push(p.image);
        }

        public void Dispose()
        {
            foreach (var p in active) if (p.image) Object.Destroy(p.image.gameObject);
            foreach (var image in pool) if (image) Object.Destroy(image.gameObject);
            active.Clear();
            stones.Clear();
            pool.Clear();
        }
    }
}
