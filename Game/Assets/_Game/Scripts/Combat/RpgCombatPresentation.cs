using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using XadrezRpg.Board;
using XadrezRpg.Pieces;

namespace XadrezRpg.Combat
{
    internal sealed class RpgCombatPresentation
    {
        private readonly RpgBalance balance;
        private readonly RectTransform overlay;
        private readonly Canvas canvas;
        private readonly Font font;
        private readonly Sprite stone;

        public RpgCombatPresentation(BoardView board, RpgBalance balance)
        {
            this.balance = balance;
            canvas = board.GetComponentInParent<Canvas>().rootCanvas;
            overlay = NewRect("Apresentação do combate", canvas.transform, Vector2.zero);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            stone = balance.catapultProjectileSprite;
        }

        public Transform FlightLayer => overlay;
        public void Dispose()
        {
            if (overlay != null) Object.Destroy(overlay.gameObject);
        }

        public IEnumerator Arc(Transform visual, Vector3 from, Vector3 to, float duration, float height, float rotation = 0)
        {
            duration = Mathf.Max(0.01f, duration);
            float elapsed = 0;
            while (elapsed < duration)
            {
                float t = Mathf.Clamp01(elapsed / duration);
                if (visual != null)
                {
                    visual.position = Vector3.Lerp(from, to, t) + overlay.up * (4 * t * (1 - t) * height * overlay.lossyScale.y);
                    visual.localRotation = Quaternion.Euler(0, 0, rotation * t);
                }
                yield return null;
                elapsed += Time.deltaTime;
            }
            if (visual != null)
            {
                visual.position = to;
                visual.localRotation = Quaternion.Euler(0, 0, rotation);
            }
        }

        public IEnumerator CatapultShot(PieceView source, PieceView target)
        {
            RectTransform projectile = null;
            if (stone != null)
            {
                var image = Image("Pedra da catapulta", overlay, Vector2.one * balance.projectileSize, Color.white);
                image.sprite = stone;
                image.preserveAspect = true;
                projectile = image.rectTransform;
            }
            Vector3 from = PointOnPiece(source, 0.75f);
            Vector3 to = PointOnPiece(target, 0.53f);
            yield return Arc(projectile, from, to, balance.projectileDuration, balance.projectileHeight, balance.projectileRotation);
            if (projectile != null)
            {
                projectile.gameObject.SetActive(false);
                Object.Destroy(projectile.gameObject);
            }
        }

        public void ShowShield(PieceView view, int points)
        {
            var label = Label("Escudo disponível", view.transform, new Vector2(65, 19), balance.shieldColor);
            // Keep the badge over the lower edge of the piece, leaving the space above it for combat feedback.
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0);
            label.rectTransform.anchoredPosition = new Vector2(0, 8);
            label.text = $"Escudo {points}";
        }

        public IEnumerator ShowImpacts(IReadOnlyList<RpgImpact> impacts, IReadOnlyDictionary<BoardCoordinate, PieceView> views)
        {
            var feedback = new List<ImpactView>(impacts.Count);
            foreach (var impact in impacts)
                if (views.TryGetValue(impact.At, out var piece))
                {
                    var badge = piece.transform.Find("Escudo disponível");
                    if (badge != null) badge.gameObject.SetActive(false);
                    feedback.Add(new ImpactView(this, piece, impact));
                }
            if (feedback.Count == 0) yield break;

            float transition = Mathf.Max(0.01f, balance.healthTransitionDuration);
            float elapsed = 0;
            while (elapsed < transition)
            {
                float progress = Mathf.SmoothStep(0, 1, elapsed / transition);
                foreach (var view in feedback) view.Update(progress);
                yield return null;
                elapsed += Time.deltaTime;
            }
            foreach (var view in feedback) view.Update(1);
            yield return new WaitForSeconds(Mathf.Max(0.05f, balance.healthHoldDuration));
            foreach (var view in feedback)
            {
                view.Root.gameObject.SetActive(false);
                Object.Destroy(view.Root.gameObject);
            }
        }

        private sealed class ImpactView
        {
            private const float Width = 64f;
            public readonly RectTransform Root;
            private readonly RectTransform health, shield;
            private readonly RpgImpact impact;

            public ImpactView(RpgCombatPresentation ui, PieceView piece, RpgImpact impact)
            {
                this.impact = impact;
                Root = NewRect("Impacto em " + impact.At, ui.overlay, Vector2.zero);
                Root.position = PointOnPiece(piece, 1f);
                CreateBar(ui, Root, "Vida", ui.balance.healthColor, 6, out health);
                if (impact.ShieldBefore > 0)
                    CreateBar(ui, Root, "Escudo", ui.balance.shieldColor, 15, out shield);

                int loss = impact.HealthBefore - impact.HealthAfter;
                int absorbed = impact.ShieldBefore - impact.ShieldAfter;
                float textHeight = shield != null ? 27 : 18;
                if (loss < 0)
                {
                    var gain = ui.Label("Cura", Root, new Vector2(96, 19), ui.balance.healthColor);
                    gain.text = $"+{-loss} vida";
                    gain.rectTransform.anchoredPosition = new Vector2(0, textHeight);
                }
                if (loss > 0)
                {
                    var label = ui.Label("Dano à vida", Root, new Vector2(96, 19), ui.balance.damageColor);
                    label.text = $"−{loss} vida";
                    label.rectTransform.anchoredPosition = new Vector2(0, textHeight);
                    textHeight += 16;
                }
                if (absorbed > 0)
                {
                    var label = ui.Label("Dano ao escudo", Root, new Vector2(126, 19), ui.balance.shieldColor);
                    label.text = impact.ShieldBroken ? $"−{absorbed} escudo · quebrou" : $"−{absorbed} escudo";
                    label.rectTransform.anchoredPosition = new Vector2(0, textHeight);
                }
                Update(0);
            }

            private static void CreateBar(RpgCombatPresentation ui, Transform root, string name, Color color, float y,
                out RectTransform fill)
            {
                var track = Image(name, root, new Vector2(Width + 4, 8), ui.balance.barBackgroundColor);
                track.rectTransform.anchoredPosition = new Vector2(0, y);
                fill = Image("Preenchimento", track.transform, new Vector2(Width, 4), color).rectTransform;
                fill.anchorMin = fill.anchorMax = new Vector2(0, 0.5f);
                fill.pivot = new Vector2(0, 0.5f);
                fill.anchoredPosition = new Vector2(2, 0);
            }

            public void Update(float progress)
            {
                health.sizeDelta = new Vector2(Width * Mathf.Clamp01(
                    Mathf.Lerp(impact.HealthBefore, impact.HealthAfter, progress) / impact.MaxHealth), 4);
                if (shield != null)
                    shield.sizeDelta = new Vector2(Width * Mathf.Clamp01(
                        Mathf.Lerp(impact.ShieldBefore, impact.ShieldAfter, progress) / impact.MaxShield), 4);
            }
        }

        private Text Label(string name, Transform parent, Vector2 size, Color color)
        {
            var rect = NewRect(name, parent, size);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = 13;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            rect.gameObject.AddComponent<Outline>().effectDistance = new Vector2(1, -1);
            return text;
        }

        private static Image Image(string name, Transform parent, Vector2 size, Color color)
        {
            var image = NewRect(name, parent, size).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform NewRect(string name, Transform parent, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            return rect;
        }

        private static Vector3 PointOnPiece(PieceView view, float height)
        {
            var rect = (RectTransform)view.transform;
            return rect.TransformPoint(new Vector3(rect.rect.center.x, Mathf.Lerp(rect.rect.yMin, rect.rect.yMax, height)));
        }
    }
}
