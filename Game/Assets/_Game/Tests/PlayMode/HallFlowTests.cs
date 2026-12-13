using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using XadrezRpg.Board;
using XadrezRpg.Combat;
using XadrezRpg.Pieces;
using System.Collections.Generic;
using System.Linq;

namespace XadrezRpg.Tests.PlayMode
{
    public sealed class HallFlowTests : ClockPreferenceFixture
    {
        [UnityTearDown]
        public IEnumerator CloseBoard()
        {
            var board = SceneManager.GetSceneByName("Board");
            if (!board.isLoaded) yield break;
            SceneManager.SetActiveScene(SceneManager.CreateScene("Após teste do salão"));
            yield return SceneManager.UnloadSceneAsync(board);
        }

        [UnityTest]
        public IEnumerator FanUsesFrontCardAndOnlyChargesOnValidRelease()
        {
            yield return SceneManager.LoadSceneAsync("Board");
            yield return null;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var hall = Object.FindAnyObjectByType<HallMenu>();
            typeof(HallMenu).GetMethod("StartMatch", flags).Invoke(hall, new object[] { 1 });
            var ctrl = hall.GetComponent<RpgController>();
            var board = Object.FindAnyObjectByType<BoardView>();
            var pawn = new BoardCoordinate(4, 1);
            var match = (RpgMatch)typeof(RpgController).GetField("match", flags).GetValue(ctrl);
            match.Coins[0] = 10;
            match.Units[pawn].Health = 1;
            yield return null;
            board.TryGetTile(pawn, out var tile);
            var initialPosition = tile.transform.position;
            board.TrySelect(pawn);
            yield return new WaitForSeconds(hall.Art.handDuration + .2f);
            Assert.That(tile.transform.position, Is.EqualTo(initialPosition));

            var hits = new List<RaycastResult>();
            for (int i = 0; i < 64; i++)
            {
                board.TryGetTile(new BoardCoordinate(i % 8, i / 8), out var square);
                var rect = (RectTransform)square.transform;
                var point = rect.TransformPoint(rect.rect.center);
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
                Assert.That(hits.First().gameObject, Is.EqualTo(square.gameObject));
            }

            var fan = (System.Array)typeof(RpgController).GetField("fan", flags).GetValue(ctrl);
            Rect Bounds(int i) => (Rect)fan.GetValue(i).GetType().GetField("rect").GetValue(fan.GetValue(i));
            // Use the resting poses even if the real mouse is hovering over a card in the Editor.
            float scale = Mathf.Min(Screen.height / 1080f, Screen.width / 1320f);
            float width = Bounds(1).width;
            typeof(RpgController).GetMethod("ResetFan", flags).Invoke(ctrl, null);
            typeof(RpgController).GetMethod("ArrangeFan", flags)
                .Invoke(ctrl, new object[] { Screen.width / scale / 2, Screen.height / scale, width, 3, 1f });
            var left = Bounds(0);
            var middle = Bounds(1);
            Assert.That(left.width, Is.Positive);
            Assert.That(left.height, Is.EqualTo(left.width * 1.5f).Within(.01f));
            var overlap = new Vector2((left.xMax + middle.xMin) / 2, middle.center.y);
            var front = typeof(RpgController).GetField("front", flags);
            int Hit(Vector2 point) => (int)typeof(RpgController).GetMethod("CardUnderPointer", flags)
                .Invoke(ctrl, new object[] { 3, point });
            front.SetValue(ctrl, -1);
            Assert.That(Hit(overlap), Is.EqualTo(1));
            front.SetValue(ctrl, 0);
            Assert.That(Hit(overlap), Is.EqualTo(0));

            bool Pointer(EventType type, Vector2 pos, bool target) =>
                (bool)typeof(RpgController).GetMethod("HandleCardPointer", flags)
                    .Invoke(ctrl, new object[] { type, 0, pos, pawn, Hit(pos), target });
            foreach (bool valid in new[] { false, true })
            {
                Assert.That(Pointer(EventType.MouseDown, overlap, false), Is.True);
                Assert.That(Pointer(EventType.MouseDrag, Vector2.zero, false), Is.True);
                Assert.That(match.Coins[0], Is.EqualTo(10));
                Assert.That(Pointer(EventType.MouseUp, Vector2.zero, valid), Is.True);
                Assert.That(Pointer(EventType.MouseUp, Vector2.zero, true), Is.False);
                Assert.That(match.Purchased, Is.EqualTo(valid));
                if (!valid)
                {
                    board.TrySelect(new BoardCoordinate(3, 1));
                    Assert.That(board.SelectedCoordinate, Is.EqualTo(pawn));
                    board.TrySelect(new BoardCoordinate(4, 2));
                    Assert.That(match.IsResolving, Is.False);
                }
            }
            var choice = RpgMatch.EvolutionOptions(PieceType.Pawn)[0];
            Assert.That(match.Units[pawn].Evolution, Is.EqualTo(choice));
            Assert.That(match.Units[pawn].Health, Is.EqualTo(Resources.Load<RpgBalance>("RpgBalance").Health(PieceType.Pawn, choice) - 2));
            Assert.That(match.Coins[0], Is.EqualTo(10 - Resources.Load<RpgBalance>("RpgBalance").Cost(PieceType.Pawn, choice)));
        }

        [UnityTest]
        public IEnumerator LocalHandCancelsAndChargesOnlyTheSelectedPawn()
        {
            yield return SceneManager.LoadSceneAsync("Board");
            yield return null;
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var hall = Object.FindAnyObjectByType<HallMenu>();
            typeof(HallMenu).GetMethod("StartMatch", flags).Invoke(hall, new object[] { 1 });
            yield return null;
            var controller = hall.GetComponent<RpgController>();
            var match = (RpgMatch)typeof(RpgController).GetField("match", flags).GetValue(controller);
            var board = Object.FindAnyObjectByType<BoardView>();
            var pawn = new BoardCoordinate(0, 1);
            var other = new BoardCoordinate(1, 1);
            board.TrySelect(pawn);
            var purchase = new RpgPurchase(pawn, RpgEvolution.Lancer);
            void Pick() => typeof(RpgController).GetMethod("PickCard", flags).Invoke(controller, new object[] { purchase, Vector2.zero });
            void Drop(BoardCoordinate? at) => typeof(RpgController).GetMethod("FinishCard", flags).Invoke(controller, new object[] { at });
            match.Coins[0] = 0;
            Pick();
            Drop(pawn);
            Assert.That(match.Units[pawn].Evolved, Is.False);
            match.Coins[0] = 10;
            Pick();
            Drop(null);
            Pick();
            Drop(other);
            Pick();
            var navigate = typeof(HallMenu).GetMethod("SetPage", flags);
            var page = navigate.GetParameters()[0].ParameterType;
            navigate.Invoke(hall, new[] { System.Enum.Parse(page, "Pause") });
            navigate.Invoke(hall, new[] { System.Enum.Parse(page, "Playing") });
            Drop(pawn);
            Assert.That(match.Coins[0], Is.EqualTo(10));
            Assert.That(match.Units[other].Evolved, Is.False);
            Pick();
            typeof(RpgController).GetField("pressing", flags).SetValue(controller, false);
            board.TrySelect(pawn);
            Drop(pawn);
            Assert.That(match.Units[pawn].Evolution, Is.EqualTo(RpgEvolution.Lancer));
            var balance = (RpgBalance)typeof(RpgController).GetField("balance", flags).GetValue(controller);
            Assert.That(match.Coins[0], Is.EqualTo(10 - balance.lancerCost));
            Assert.That(match.Purchased, Is.True);
            var vfx = GameObject.Find("Evolucao_Universal").GetComponent<Image>();
            Assert.That(vfx.raycastTarget, Is.False);
            navigate.Invoke(hall, new[] { System.Enum.Parse(page, "Pause") });
            var frozen = vfx.sprite;
            try
            {
                yield return new WaitForSecondsRealtime(.6f);
                Assert.That(vfx.sprite, Is.SameAs(frozen));
                Assert.That(match.TurnNumber, Is.EqualTo(1));
            }
            finally { navigate.Invoke(hall, new[] { System.Enum.Parse(page, "Playing") }); }
            board.TrySelect(new BoardCoordinate(0,2));
            yield return new WaitForSeconds(1.1f);
            Assert.That(match.Units.ContainsKey(pawn), Is.True);
            Assert.That(match.Coins[0], Is.EqualTo(10 - balance.lancerCost));
            Assert.That(vfx.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void CanvasClipsAreBoundToTheExpectedFrames()
        {
            var settings = Resources.Load<BoardVfxSettings>("BoardVfxSettings");
            foreach (BoardEffect id in System.Enum.GetValues(typeof(BoardEffect)))
            {
                var entry = settings.Find(id);
                Assert.That(entry, Is.Not.Null, id.ToString());
                Assert.That(entry.frames.Length, Is.EqualTo(16));
                Assert.That(entry.Duration, Is.GreaterThan(0));
                for (int i = 0; i < 16; i++)
                {
                    var sprite = entry.FrameAt((i + .25f) / (entry.clip.frameRate * entry.speed));
                    Assert.That(sprite, Is.Not.Null, id.ToString());
                    Assert.That(sprite.name, Is.EqualTo($"{id}_{i+1:00}"));
                    Assert.That(sprite.rect, Is.EqualTo(new Rect(i%4*256, (3-i/4)*256, 256, 256)));
                }
            }
        }

        [UnityTest]
        public IEnumerator EveryCardBindsItsOwnPieceAndColor()
        {
            yield return SceneManager.LoadSceneAsync("Board");
            yield return null;
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var hall = Object.FindAnyObjectByType<HallMenu>();
            typeof(HallMenu).GetMethod("StartMatch", flags).Invoke(hall, new object[] { 1 });
            var controller = hall.GetComponent<RpgController>();
            var board = Object.FindAnyObjectByType<BoardView>();
            var balance = (RpgBalance)typeof(RpgController).GetField("balance", flags).GetValue(controller);
            var faces = (Dictionary<(PieceColor, PieceType, RpgEvolution), Texture2D>)
                typeof(RpgController).GetField("cardFaces", flags).GetValue(controller);
            Assert.That(faces.Count, Is.EqualTo(22));
            Assert.That(RpgMatch.EvolutionOptions(PieceType.King), Is.Empty);
            var names = new HashSet<string>();
            foreach (var entry in faces)
            {
                var (side, type, option) = entry.Key;
                var match = new RpgMatch(balance);
                if (hall.Clock.Active != side)
                {
                    var now = Time.realtimeSinceStartupAsDouble;
                    Assert.That(hall.Clock.TryBegin(now, hall.Clock.Active), Is.True);
                    hall.Clock.Complete(now, side);
                }
                if (side == PieceColor.Dark)
                    Assert.That(match.Execute(new RpgAction(new BoardCoordinate(0,1), new BoardCoordinate(0,2))), Is.True);
                match.Coins[(int)side] = 10;
                var at = match.Units.First(pair => pair.Value.Type == type && pair.Value.Color == side).Key;
                typeof(RpgController).GetField("match", flags).SetValue(controller, match);
                typeof(RpgController).GetMethod("Render", flags).Invoke(controller, null);
                board.TrySelect(at);
                yield return null;
                var purchase = new RpgPurchase(at, option);
                var face = entry.Value;
                Assert.That(face, Is.Not.Null);
                Assert.That(names.Add(face.name), Is.True);
                string suffix = side == PieceColor.Light ? "_Clara" : "_Escura";
                string id = RpgMatch.EvolutionName(type, option).Replace(" ", "_").Replace("í", "i");
                Assert.That(face.name, Is.EqualTo("Carta_" + id + suffix));
                Assert.That(face.width * 3, Is.EqualTo(face.height * 2));
                typeof(RpgController).GetMethod("PickCard", flags).Invoke(controller, new object[] { purchase, Vector2.zero });
                board.TryGetTile(at, out var tile);
                var original = tile.GetComponentInChildren<PieceView>().Sprite;
                typeof(RpgController).GetMethod("FinishCard", flags).Invoke(controller, new object[] { at });
                Assert.That(tile.GetComponentInChildren<PieceView>().Sprite, Is.SameAs(original));
                var busy = typeof(RpgController).GetField("busy", flags);
                Assert.That((bool)busy.GetValue(controller), Is.True);
                float timeout = Time.realtimeSinceStartup + 4;
                while ((bool)busy.GetValue(controller) && Time.realtimeSinceStartup < timeout) yield return null;
                Assert.That((bool)busy.GetValue(controller), Is.False);
                Assert.That(match.Coins[(int)side], Is.EqualTo(10 - balance.Cost(type, option)));
                Assert.That(match.Units[at].Evolution, Is.EqualTo(option));
                Assert.That(match.UnitDamage(match.Units[at]), Is.EqualTo(match.AttackDamage(type, option)));
                var piece = tile.GetComponentInChildren<PieceView>();
                string prefix = side == PieceColor.Light ? "Brancas_" : "Pretas_";
                Assert.That(piece.Sprite.texture.name, Is.EqualTo(prefix + id.Replace("Muralha_com_Catapulta", "Muralha_Catapulta")));
                Assert.That(((RectTransform)piece.transform).anchoredPosition.x, Is.Zero);
            }
        }

        [UnityTest]
        public IEnumerator ClassicModeHasNoRpgHand()
        {
            yield return SceneManager.LoadSceneAsync("Board");
            yield return null;
            var hall = Object.FindAnyObjectByType<HallMenu>();
            typeof(HallMenu).GetMethod("StartMatch", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(hall, new object[] { 2 });
            yield return null;
            Assert.That(hall.GetComponent<RpgController>(), Is.Null);
            var board = Object.FindAnyObjectByType<BoardView>();
            Assert.That(board.TrySelect(new BoardCoordinate(4, 1)), Is.True);
            Assert.That(board.TrySelect(new BoardCoordinate(4, 3)), Is.True);
        }
    
        [UnityTest]
        public IEnumerator BotBuysOnceAndWaitsForRevealBeforeActing()
        {
            yield return SceneManager.LoadSceneAsync("Board");
            yield return null;
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var hall = Object.FindAnyObjectByType<HallMenu>();
            typeof(HallMenu).GetMethod("StartMatch", flags).Invoke(hall, new object[]{0});
            var ctrl = hall.GetComponent<RpgController>();
            var match = (RpgMatch)typeof(RpgController).GetField("match",flags).GetValue(ctrl);
            match.Coins[1] = 9;
            var board = Object.FindAnyObjectByType<BoardView>();
            board.TrySelect(new BoardCoordinate(4,1));
            board.TrySelect(new BoardCoordinate(4,2));
            float timeout = Time.realtimeSinceStartup + 6;
            while (!match.Purchased && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.That(match.Purchased, Is.True);
            var unit = match.Units.Single(p => p.Value.Evolved);
            var balance = Resources.Load<RpgBalance>("RpgBalance");
            int remaining = 10 - balance.Cost(unit.Value.Type, unit.Value.Evolution);
            Assert.That(match.Coins[1], Is.EqualTo(remaining));
            board.TryGetTile(unit.Key, out var tile);
            var before = tile.GetComponentInChildren<PieceView>().Sprite;
            var glow = GameObject.Find("Evolucao_Universal").GetComponent<Image>();
            Assert.That(glow.sprite, Is.Not.Null);
            yield return new WaitForSeconds(.55f);
            Assert.That(tile.GetComponentInChildren<PieceView>().Sprite, Is.Not.SameAs(before));
            Assert.That(match.IsResolving, Is.False);
            Assert.That(match.Turn, Is.EqualTo(PieceColor.Dark));
            Assert.That(match.Coins[1], Is.EqualTo(remaining));
            // Scene unload during the reveal must cancel the pending bot action.
            yield return SceneManager.LoadSceneAsync("Board");
            yield return null;
            Assert.That(glow == null, Is.True);
            Assert.That(Object.FindAnyObjectByType<RpgController>(), Is.Null);
        }

        [UnityTest]
        public IEnumerator BotDiscardsChangedBoardWhilePausedAndCancelsOnUnload()
        {
            yield return SceneManager.LoadSceneAsync("Board");
            yield return null;
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var hall = Object.FindAnyObjectByType<HallMenu>();
            typeof(HallMenu).GetMethod("StartMatch", flags).Invoke(hall, new object[] { 0 });
            var ctrl = hall.GetComponent<RpgController>();
            var match = (RpgMatch)typeof(RpgController).GetField("match", flags).GetValue(ctrl);
            var board = Object.FindAnyObjectByType<BoardView>();
            board.TrySelect(new BoardCoordinate(4,1));
            board.TrySelect(new BoardCoordinate(4,2));
            var searchField = typeof(RpgController).GetField("search", flags);
            float end = Time.realtimeSinceStartup + 6;
            while (searchField.GetValue(ctrl) == null && Time.realtimeSinceStartup < end) yield return null;
            var source = (System.Threading.CancellationTokenSource)searchField.GetValue(ctrl);
            Assert.That(source, Is.Not.Null);
            var navigate = typeof(HallMenu).GetMethod("SetPage",flags);
            var page = navigate.GetParameters()[0].ParameterType;
            navigate.Invoke(hall,new[]{System.Enum.Parse(page,"Pause")});
            match.Coins[1] = 2; // same controller and turn, different search key
            var expected = match.PositionKey();
            try
            {
                yield return new WaitForSecondsRealtime(.8f);
                Assert.That(ctrl.LastSearch, Is.Null);
                Assert.That(match.PositionKey(), Is.EqualTo(expected));
            }
            finally { navigate.Invoke(hall,new[]{System.Enum.Parse(page,"Playing")}); }
            end = Time.realtimeSinceStartup + 6;
            while (ctrl.LastSearch == null && Time.realtimeSinceStartup < end) yield return null;
            Assert.That(ctrl.LastSearch, Is.Not.Null);
            Assert.That(ctrl.LastSearch.Key, Is.EqualTo(expected));
            Assert.That(match.TurnNumber, Is.EqualTo(2));
            yield return SceneManager.LoadSceneAsync("Board");
            yield return null;
            Assert.That(Object.FindAnyObjectByType<RpgController>(), Is.Null);
        }

        [UnityTest]
        public IEnumerator UnloadingDuringSearchCancelsTheTicket()
        {
            yield return SceneManager.LoadSceneAsync("Board");
            yield return null;
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var hall = Object.FindAnyObjectByType<HallMenu>();
            typeof(HallMenu).GetMethod("StartMatch",flags).Invoke(hall,new object[]{0});
            var ctrl = hall.GetComponent<RpgController>();
            var match = (RpgMatch)typeof(RpgController).GetField("match",flags).GetValue(ctrl);
            var board = Object.FindAnyObjectByType<BoardView>();
            board.TrySelect(new BoardCoordinate(4,1));
            board.TrySelect(new BoardCoordinate(4,2));
            var field = typeof(RpgController).GetField("search",flags);
            float end = Time.realtimeSinceStartup + 6;
            while (field.GetValue(ctrl) == null && Time.realtimeSinceStartup < end) yield return null;
            var token = ((System.Threading.CancellationTokenSource)field.GetValue(ctrl)).Token;
            var key = match.PositionKey();
            Time.timeScale = 0;
            try { yield return SceneManager.LoadSceneAsync("Board"); }
            finally { Time.timeScale = 1; }
            Assert.That(token.IsCancellationRequested, Is.True);
            Assert.That(match.PositionKey(), Is.EqualTo(key));
        }

        [UnityTest]
        public IEnumerator MenuStartsOneMatchAndFreezesBotUntilResume()
        {
            yield return SceneManager.LoadSceneAsync("Board");
            yield return null;
            var hall = Object.FindAnyObjectByType<HallMenu>();
            Assert.That(hall, Is.Not.Null);
            Assert.That(hall.Playing, Is.False);
            Assert.That(Object.FindAnyObjectByType<RpgController>(), Is.Null);
            Assert.That(hall.Art.hall && hall.Art.menuMusic && hall.Art.matchMusic, Is.True);
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            typeof(HallMenu).GetMethod("StartMatch", flags).Invoke(hall, new object[]{0});
            var controller = hall.GetComponent<RpgController>();
            var match = (RpgMatch)typeof(RpgController).GetField("match",flags).GetValue(controller);
            var board = Object.FindAnyObjectByType<BoardView>();
            Assert.That(board.TileCount, Is.EqualTo(64));
            board.TrySelect(new BoardCoordinate(4,1));
            board.TrySelect(new BoardCoordinate(4,2));
            float deadline = Time.realtimeSinceStartup + 6;
            while (match.Turn == XadrezRpg.Pieces.PieceColor.Light && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(match.Turn, Is.EqualTo(XadrezRpg.Pieces.PieceColor.Dark));
            var navigate = typeof(HallMenu).GetMethod("SetPage",flags);
            var page = navigate.GetParameters()[0].ParameterType;
            navigate.Invoke(hall,new[]{System.Enum.Parse(page,"Pause")});
            try
            {
                Assert.That(board.GetComponentInParent<GraphicRaycaster>().enabled, Is.False);
                yield return new WaitForSecondsRealtime(1);
                Assert.That(match.Turn, Is.EqualTo(XadrezRpg.Pieces.PieceColor.Dark));
            }
            finally { navigate.Invoke(hall,new[]{System.Enum.Parse(page,"Playing")}); }
            deadline = Time.realtimeSinceStartup + 8;
            while (match.Turn == XadrezRpg.Pieces.PieceColor.Dark && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(match.Turn, Is.EqualTo(XadrezRpg.Pieces.PieceColor.Light));
            Assert.That(hall.GetComponents<AudioSource>().Length, Is.EqualTo(3));
        }
        [UnityTest]
        public IEnumerator TimeoutWhileSearchingCancelsAndRejectsLateCommands()
        {
            yield return SceneManager.LoadSceneAsync("Board");
            yield return null;
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var hall = Object.FindAnyObjectByType<HallMenu>();
            Assert.That(hall.Clock, Is.Null);
            typeof(HallMenu).GetMethod("StartMatch", flags).Invoke(hall, new object[] {0});
            var controller = hall.GetComponent<RpgController>();
            var match = (RpgMatch)typeof(RpgController).GetField("match", flags).GetValue(controller);
            var search = typeof(RpgController).GetField("search",flags);
            var board = Object.FindAnyObjectByType<BoardView>();
            board.TrySelect(new BoardCoordinate(4,1));
            board.TrySelect(new BoardCoordinate(4,3));
            float end = Time.realtimeSinceStartup + 6;
            while (search.GetValue(controller) == null && Time.realtimeSinceStartup < end) yield return null;
            var source = (System.Threading.CancellationTokenSource)search.GetValue(controller);
            Assert.That(source, Is.Not.Null);
            Assert.That(hall.Clock.Active, Is.EqualTo(PieceColor.Dark));
            hall.Clock.Tick(Time.realtimeSinceStartupAsDouble + TimeControl.MaxMinutes * 60 + 1);
            yield return null;
            Assert.That(source.IsCancellationRequested, Is.True);
            Assert.That(match.TimedOut, Is.True);
            Assert.That(match.Winner, Is.EqualTo(PieceColor.Light));
            ulong key = match.PositionKey();
            board.TrySelect(new BoardCoordinate(0,6));
            board.TrySelect(new BoardCoordinate(0,4));
            yield return new WaitForSecondsRealtime(1);
            Assert.That(controller.LastSearch, Is.Null);
            Assert.That(match.PositionKey(), Is.EqualTo(key));
        }

        [UnityTest]
        public IEnumerator ClassicCastleCoordinatesBothViewsAndCreditsOneIncrement()
        {
            yield return SceneManager.LoadSceneAsync("Board");
            yield return null;
            var hall = Object.FindAnyObjectByType<HallMenu>();
            typeof(HallMenu).GetMethod("StartMatch", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(hall, new object[] {2});
            yield return null;
            var board = Object.FindAnyObjectByType<BoardView>();
            void Play(int x, int y, int file, int rank)
            {
                board.TrySelect(new BoardCoordinate(x,y));
                board.TrySelect(new BoardCoordinate(file,rank));
            }
            Play(4,1,4,3); Play(0,6,0,5);
            Play(6,0,5,2); Play(0,5,0,4);
            Play(5,0,4,1); Play(1,6,1,5);
            Play(4,0,6,0);
            Assert.That(hall.Clock.Resolving, Is.True);
            double before = hall.Clock.Remaining(PieceColor.Light);
            Play(2,6,2,5);
            float end = Time.realtimeSinceStartup + 4;
            while (hall.Clock.Resolving && Time.realtimeSinceStartup < end) yield return null;
            Assert.That(hall.Clock.Active, Is.EqualTo(PieceColor.Dark));
            Assert.That(hall.Clock.Remaining(PieceColor.Light), Is.EqualTo(before+3).Within(.001));
            board.TryGetTile(new BoardCoordinate(6,0), out var king);
            board.TryGetTile(new BoardCoordinate(5,0), out var rook);
            Assert.That(king.GetComponentInChildren<PieceView>().Type, Is.EqualTo(PieceType.King));
            Assert.That(rook.GetComponentInChildren<PieceView>().Type, Is.EqualTo(PieceType.Rook));
            hall.Clock.Tick(Time.realtimeSinceStartupAsDouble + TimeControl.MaxMinutes * 60 + 1);
            yield return null;
            var game = hall.GetComponent<XadrezRpg.Turns.ChessGameController>().Game;
            Assert.That(game.Status, Is.EqualTo(XadrezRpg.Turns.ChessGameStatus.Timeout));
        }

        [UnityTest]
        public IEnumerator LocalRpgCastleSuspendsClockAndUsesBothLandingSquares()
        {
            yield return SceneManager.LoadSceneAsync("Board");
            yield return null;
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var hall = Object.FindAnyObjectByType<HallMenu>();
            typeof(HallMenu).GetMethod("StartMatch", flags).Invoke(hall, new object[] {1});
            var controller = hall.GetComponent<RpgController>();
            var match = (RpgMatch)typeof(RpgController).GetField("match",flags).GetValue(controller);
            match.Units.Remove(new BoardCoordinate(5,0));
            match.Units.Remove(new BoardCoordinate(6,0));
            typeof(RpgController).GetMethod("Render",flags).Invoke(controller,null);
            yield return null;
            var board = Object.FindAnyObjectByType<BoardView>();
            board.TrySelect(new BoardCoordinate(4,0));
            board.TrySelect(new BoardCoordinate(6,0));
            Assert.That(hall.Clock.Resolving, Is.True);
            double before = hall.Clock.Remaining(PieceColor.Light);
            yield return null;
            Assert.That(hall.Clock.Remaining(PieceColor.Light), Is.EqualTo(before));
            float end = Time.realtimeSinceStartup + 4;
            while (hall.Clock.Resolving && Time.realtimeSinceStartup < end) yield return null;
            Assert.That(match.TurnNumber, Is.EqualTo(2));
            Assert.That(hall.Clock.Remaining(PieceColor.Light), Is.EqualTo(before+3).Within(.001));
            board.TryGetTile(new BoardCoordinate(6,0), out var king);
            board.TryGetTile(new BoardCoordinate(5,0), out var rook);
            Assert.That(king.GetComponentInChildren<PieceView>().Type, Is.EqualTo(PieceType.King));
            Assert.That(rook.GetComponentInChildren<PieceView>().Type, Is.EqualTo(PieceType.Rook));
        }
    }
}
