using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using XadrezRpg.Board;
using XadrezRpg.Combat;
using XadrezRpg.Pieces;

namespace XadrezRpg.Tests.PlayMode
{
    public sealed class RpgPresentationTests
    {
        private GameObject root;
        private GameObject eventSystemObject;
        private BoardView board;
        private RpgController controller;
        private RpgBalance balance;
        private RpgMatch match;
        private Sprite stone;
        private Texture2D texture;
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private static BoardCoordinate At(int file, int rank) => new BoardCoordinate(file, rank);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            root = new GameObject("Canvas de teste", typeof(Canvas), typeof(GraphicRaycaster));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            eventSystemObject = new GameObject("Eventos de teste", typeof(EventSystem));
            var boardObject = new GameObject("Tabuleiro", typeof(RectTransform));
            boardObject.transform.SetParent(root.transform, false);
            var rect = (RectTransform)boardObject.transform;
            rect.sizeDelta = new Vector2(320, 320);
            board = boardObject.AddComponent<BoardView>();
            board.SetTileLayout(new Vector2(39, 39), Vector2.one);
            board.GenerateBoard();
            yield return null;

            var status = new GameObject("Estado", typeof(Text)).GetComponent<Text>();
            status.transform.SetParent(root.transform, false);
            status.raycastTarget = false;
            for (int side = 0; side < 2; side++)
                for (int type = 0; type < 6; type++)
                {
                    var at = At(type, side == 0 ? 0 : 7);
                    board.TryGetTile(at, out var tile);
                    PieceView.Create(tile, (PieceType)type, (PieceColor)side, at, null);
                }

            // In-memory fixture exercises Sprite rendering without introducing production artwork.
            texture = new Texture2D(2, 2);
            stone = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one * 0.5f);
            balance = ScriptableObject.CreateInstance<RpgBalance>();
            balance.actionPreviewDuration = 0;
            balance.actionResultDuration = 0;
            balance.jumpDuration = 0.24f;
            balance.projectileDuration = 0.20f;
            balance.healthTransitionDuration = 0.20f;
            balance.healthHoldDuration = 0.15f;
            balance.catapultProjectileSprite = stone;
            controller = root.AddComponent<RpgController>();
            controller.Initialize(board, status, balance, false);
            match = (RpgMatch)typeof(RpgController).GetField("match", Private).GetValue(controller);
            match.Units.Clear();
            SetUnit(At(0, 0), PieceType.King, PieceColor.Light);
            SetUnit(At(7, 7), PieceType.King, PieceColor.Dark);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(root);
            Object.Destroy(eventSystemObject);
            Object.Destroy(balance);
            Object.Destroy(stone);
            Object.Destroy(texture);
            yield return null;
        }

        private RpgUnit SetUnit(BoardCoordinate at, PieceType type, PieceColor color, bool evolved = false)
        {
            var unit = new RpgUnit { Type = type, Color = color, Health = balance.Health(type), Evolved = evolved };
            match.Units[at] = unit;
            return unit;
        }

        private Dictionary<BoardCoordinate, PieceView> Views =>
            (Dictionary<BoardCoordinate, PieceView>)typeof(RpgController).GetField("views", Private).GetValue(controller);
        private Transform Overlay => root.transform.Find("Apresentação do combate");
        private void Render() => typeof(RpgController).GetMethod("Render", Private).Invoke(controller, null);
        private void Resolve(RpgAction action) => controller.StartCoroutine(
            (IEnumerator)typeof(RpgController).GetMethod("Resolve", Private).Invoke(controller, new object[] { action }));

        private static IEnumerator Until(System.Func<bool> condition)
        {
            float timeout = Time.realtimeSinceStartup + 4;
            while (!condition() && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.That(condition(), Is.True, "O estado esperado não foi atingido.");
        }

        [UnityTest]
        public IEnumerator PauseDuringFlightDoesNotRepeatImpactOrFinishEarly()
        {
            var from = At(2,2);
            var to = At(2,4);
            SetUnit(from, PieceType.Rook, PieceColor.Light);
            var victim = SetUnit(to, PieceType.Rook, PieceColor.Dark);
            Render();
            Resolve(new RpgAction(from,to));
            yield return null;
            Time.timeScale = 0;
            try
            {
                var frozen = Views[from].transform.position;
                yield return new WaitForSecondsRealtime(.4f);
                Assert.That(Views[from].transform.position, Is.EqualTo(frozen));
                Assert.That(victim.Health, Is.EqualTo(7));
                Assert.That(match.TurnNumber, Is.EqualTo(1));
            }
            finally { Time.timeScale = 1; }
            yield return Until(() => match.IsResolving);
            Assert.That(victim.Health, Is.EqualTo(3));
            Assert.That(match.TryResolveImpact(new RpgAction(from,to), out _), Is.False);
            yield return Until(() => match.Turn == PieceColor.Dark);
            Assert.That(victim.Health, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator CatapultHitsAfterStoneFlightAndFinishesTurnAfterHealthBar()
        {
            var from = At(3, 2);
            var to = At(3, 4);
            SetUnit(from, PieceType.Rook, PieceColor.Light, true);
            var defender = SetUnit(to, PieceType.Pawn, PieceColor.Dark);
            Render();
            var source = Views[from];
            var start = source.transform.position;
            Resolve(new RpgAction(from, to, true));
            yield return Until(() => Overlay.Find("Pedra da catapulta") != null);
            Assert.That(defender.Health, Is.EqualTo(3));
            Assert.That(match.Turn, Is.EqualTo(PieceColor.Light));
            Assert.That(source.transform.position, Is.EqualTo(start));
            Assert.That(Overlay.Find("Impacto em " + to), Is.Null);

            yield return Until(() => match.IsResolving);
            var impact = Overlay.Find("Impacto em " + to);
            Assert.That(impact, Is.Not.Null);
            var stoneView = Overlay.Find("Pedra da catapulta");
            Assert.That(stoneView == null || !stoneView.gameObject.activeSelf, Is.True);
            var fill = (RectTransform)impact.Find("Vida/Preenchimento");
            Assert.That(fill.sizeDelta.x, Is.GreaterThan(64f * 2 / 3).And.LessThanOrEqualTo(64f));
            Assert.That(defender.Health, Is.Zero);
            yield return Until(() => fill.sizeDelta.x < 63f);
            Assert.That(match.Turn, Is.EqualTo(PieceColor.Light));
            yield return Until(() => match.Turn == PieceColor.Dark);
            Assert.That(defender.Health, Is.Zero);
            Assert.That(Views[from].transform.position, Is.EqualTo(start));
        }

        [UnityTest]
        public IEnumerator NormalAttackReturnsOrOccupiesAfterShowingTheResult()
        {
            var from = At(3, 2);
            var to = At(3, 4);
            var attacker = SetUnit(from, PieceType.Rook, PieceColor.Light);
            var defender = SetUnit(to, PieceType.Rook, PieceColor.Dark);
            Render();
            var start = Views[from].transform.position;
            var action = new RpgAction(from, to);
            Resolve(action);
            var moving = Views[from];
            yield return Until(() => moving.transform.position != start);
            Assert.That(defender.Health, Is.EqualTo(7));
            yield return Until(() => match.IsResolving);
            Assert.That(defender.Health, Is.EqualTo(3));
            board.TrySelect(from);
            board.TrySelect(to);
            yield return Until(() => match.Turn == PieceColor.Dark);
            Assert.That(Views[from].transform.position, Is.EqualTo(start));
            Assert.That(defender.Health, Is.EqualTo(3));

            Assert.That(match.Execute(new RpgAction(At(7, 7), At(7, 6))), Is.True);
            Render();
            var defeatedView = Views[to];
            Resolve(action);
            yield return Until(() => match.IsResolving);
            var bar = (RectTransform)Overlay.Find("Impacto em " + to + "/Vida/Preenchimento");
            yield return Until(() => bar.sizeDelta.x == 0);
            Assert.That(defeatedView.gameObject.activeInHierarchy, Is.True);
            Assert.That(match.Turn, Is.EqualTo(PieceColor.Light));
            yield return Until(() => match.Turn == PieceColor.Dark);
            Assert.That(match.Units[to], Is.SameAs(attacker));
            board.TryGetTile(to, out var tile);
            Assert.That(Vector3.Distance(Views[to].transform.position, PieceView.LandingPoint(tile)), Is.LessThan(0.01f));
            Assert.That(defeatedView == null || !defeatedView.gameObject.activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator HoverReadsLiveEnemyStateAndGraphicsLeaveTileClickable()
        {
            var at = At(3, 4);
            var enemy = SetUnit(at, PieceType.Pawn, PieceColor.Dark);
            Render();
            yield return null;
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)Views[at].transform;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            var pointer = new Vector2(screen.x, Screen.height - screen.y);
            var hovered = typeof(RpgController).GetMethod("HoveredUnit", Private);
            var details = typeof(RpgController).GetMethod("PieceDetails", Private);
            Assert.That(hovered.Invoke(controller, new object[] { pointer }), Is.SameAs(enemy));
            enemy.Health = 1;
            Assert.That(details.Invoke(controller, new object[] { enemy }), Does.Contain("Vida: 1/3"));
            Assert.That(hovered.Invoke(controller, new object[] { new Vector2(-10, -10) }), Is.Null);

            var eventData = new PointerEventData(EventSystem.current)
                { position = screen, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(eventData, hits);
            board.TryGetTile(at, out var tile);
            Assert.That(hits, Is.Not.Empty);
            Assert.That(hits[0].gameObject, Is.SameAs(tile.gameObject));
            BoardCoordinate? clicked = null;
            board.SelectionChanged += coordinate => clicked = coordinate;
            ExecuteEvents.Execute(hits[0].gameObject, eventData, ExecuteEvents.pointerClickHandler);
            Assert.That(clicked, Is.EqualTo(at));
        }
        [UnityTest]
        public IEnumerator PassantBarAppearsOnVictimAndAttackerReturns()
        {
            var origin = At(4,4);
            var victim = At(3,4);
            var attacker = SetUnit(origin,PieceType.Pawn,PieceColor.Light);
            SetUnit(At(3,6),PieceType.Pawn,PieceColor.Dark);
            Assert.That(match.Execute(new RpgAction(At(0,0),At(0,1))), Is.True);
            Assert.That(match.Execute(new RpgAction(At(3,6),victim)), Is.True);
            Render();
            Resolve(new RpgAction(origin,At(3,5)));
            yield return Until(() => match.IsResolving);
            Assert.That(Overlay.Find("Impacto em " + victim), Is.Not.Null);
            Assert.That(Overlay.Find("Impacto em d6"), Is.Null);
            yield return Until(() => match.Turn == PieceColor.Dark);
            Assert.That(match.Units[origin], Is.SameAs(attacker));
            Assert.That(match.Units[victim].Health, Is.EqualTo(1));
            Assert.That(Views[origin].Coordinate, Is.EqualTo(origin));
        }
    }
}
