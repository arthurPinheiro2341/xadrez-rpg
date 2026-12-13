using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using XadrezRpg.Board;
using XadrezRpg.Combat;
using XadrezRpg.Pieces;

namespace XadrezRpg.Tests.PlayMode
{
    // A player's saved "Sem limite" setting must not disable the timed regression cases.
    public abstract class ClockPreferenceFixture
    {
        protected const string UnlimitedKey = "hall.clock.unlimited";
        private readonly Dictionary<string,int?> saved = new();

        [SetUp]
        public void UseTimedDefaults()
        {
            foreach (string key in new[] { UnlimitedKey, "hall.clock.minutes", "hall.clock.increment" })
            {
                saved[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key) : null;
                PlayerPrefs.DeleteKey(key);
            }
        }

        [TearDown]
        public void RestoreClockPreferences()
        {
            foreach (var pair in saved)
                if (pair.Value.HasValue) PlayerPrefs.SetInt(pair.Key,pair.Value.Value);
                else PlayerPrefs.DeleteKey(pair.Key);
            PlayerPrefs.Save();
        }
    }

    public sealed class BoardInterfaceTests : ClockPreferenceFixture
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private HallMenu hall;
        private RpgController controller;
        private RpgMatch match;
        private BoardView board;
        private static BoardCoordinate At(int x, int y) => new(x,y);
        private static object Call(object obj, string name, params object[] args) =>
            obj.GetType().GetMethod(name, Private).Invoke(obj, args);
        private void Page(string page)
        {
            var type = typeof(HallMenu).GetMethod("SetPage", Private).GetParameters()[0].ParameterType;
            Call(hall, "SetPage", System.Enum.Parse(type, page));
        }

        private static T Field<T>(object obj, string key) =>
            (T)obj.GetType().GetField(key,Private).GetValue(obj);

        private IEnumerator LoadMenu()
        {
            yield return SceneManager.LoadSceneAsync("Board");
            yield return Wait(() => (hall = Object.FindAnyObjectByType<HallMenu>()) && hall.Art);
        }

        [UnityTest]
        public IEnumerator HomeShowsThreeChoicesAndSetupWaitsForStart()
        {
            yield return LoadMenu();
            var buttons = Field<List<string>>(hall, "order");
            yield return Wait(() => buttons.Count > 0);
            CollectionAssert.AreEqual(new[]{"Jogar", "Como jogar", "Configurações"}, buttons);
            Page("NewGame");
            yield return Wait(() => buttons.Contains("Iniciar partida"));
            Assert.That(buttons, Does.Contain("Difícil"));
            typeof(HallMenu).GetField("proposedMode",Private).SetValue(hall,1);
            yield return Wait(() => !buttons.Contains("Difícil"));
            Call(hall,"OpenTimeControl");
            Call(hall,"SaveTimeControl");
            yield return Wait(() => buttons.Contains("Iniciar partida"));
            Assert.That(buttons, Does.Not.Contain("Médio"));
            Assert.That(hall.Clock, Is.Null);
            Assert.That(hall.Playing, Is.False);
            Call(hall,"Choose",Field<int>(hall,"proposedMode"));
            Assert.That(hall.Playing && hall.Clock.Running, Is.True);
            Assert.That(Field<int>(hall,"mode"), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator VolumeChangesApplyWithinOneFrameIncludingPause()
        {
            yield return LoadMenu();
            var menu = Field<AudioSource>(hall,"menuTrack");
            var game = Field<AudioSource>(hall,"gameTrack");
            var ui = Field<AudioSource>(hall,"sounds");
            void Levels(float master, float music, float effects)
            {
                typeof(HallMenu).GetField("master",Private).SetValue(hall,master);
                typeof(HallMenu).GetField("music",Private).SetValue(hall,music);
                typeof(HallMenu).GetField("effects",Private).SetValue(hall,effects);
                Call(hall,"ApplyVolumes");
                Assert.That(ui.volume,Is.EqualTo(master*effects*hall.Art.effectsGain).Within(.0001f));
            }
            yield return Wait(() => Field<float>(hall,"menuFade") == 1);
            Call(hall,"Settings");
            Levels(.5f,.2f,.75f);
            Assert.That(menu.volume,Is.EqualTo(.1f*hall.Art.musicGain).Within(.0001f));
            Levels(0,1,1);
            Assert.That(menu.volume,Is.Zero);
            Levels(1,1,0);
            Assert.That(menu.volume,Is.EqualTo(hall.Art.musicGain).Within(.0001f));
            Assert.That(game.volume,Is.Zero);
            Page("Home");
            Call(hall,"StartMatch",1);
            yield return Wait(() => Field<float>(hall,"gameFade") == 1);
            Page("Pause");
            Call(hall,"Settings");
            Levels(1,0,.4f);
            Assert.That(game.volume,Is.Zero);
            Levels(.5f,.8f,1);
            Assert.That(game.volume,Is.EqualTo(.4f*hall.Art.musicGain).Within(.0001f));
            Assert.That(menu.volume,Is.Zero);
            Assert.That(hall.Clock.Paused,Is.True);
        }

        [UnityTest]
        public IEnumerator UnlimitedChoiceSurvivesRestartAndReturnsToPreviousTime()
        {
            yield return SceneManager.LoadSceneAsync("Board");
            yield return null;
            hall = Object.FindAnyObjectByType<HallMenu>();
            Call(hall,"OpenTimeControl");
            Call(hall,"SetTimeControl",5,2);
            Call(hall,"SetUnlimited",true);
            Call(hall,"SaveTimeControl");
            Assert.That(PlayerPrefs.GetInt(UnlimitedKey),Is.EqualTo(1));
            Assert.That(Field<TimeControl>(hall,"selectedClock").ToString(),Is.EqualTo("Sem limite"));
            Call(hall,"OpenTimeControl");
            Call(hall,"SetUnlimited",false);
            Page("Home"); // Cancel
            Call(hall,"StartMatch",1);
            board = Object.FindAnyObjectByType<BoardView>();
            hall.Clock.Tick(Time.realtimeSinceStartupAsDouble+86400);
            Assert.That(hall.Clock.Unlimited && hall.Clock.CanAct,Is.True);
            Play(4,1,4,3);
            yield return Wait(() => hall.Clock.CanAct);
            Assert.That(hall.Clock.Active,Is.EqualTo(PieceColor.Dark));
            Assert.That(board.DarkAtBottom,Is.True);
            PlayerPrefs.SetInt(UnlimitedKey,0);
            Call(hall,"Reload",1);
            yield return Wait(() => !hall);
            yield return null;
            hall = Object.FindAnyObjectByType<HallMenu>();
            Assert.That(hall.Clock.Unlimited,Is.True);
            Page("NewGame");
            Call(hall,"OpenTimeControl");
            Call(hall,"SetUnlimited",false);
            Call(hall,"SaveTimeControl");
            Assert.That(Field<TimeControl>(hall,"selectedClock").ToString(),Is.EqualTo("5 min + 2 s por jogada"));
            Assert.That(hall.Clock.Unlimited,Is.True);
            Assert.That(PlayerPrefs.GetInt(UnlimitedKey),Is.Zero);
        }

        [UnityTest]
        public IEnumerator UnlimitedClassicAndBotCanStillPlay()
        {
            PlayerPrefs.SetInt(UnlimitedKey,1);
            yield return StartMode(2);
            hall.Clock.Tick(Time.realtimeSinceStartupAsDouble+86400);
            Play(4,1,4,3);
            Assert.That(hall.Clock.Active,Is.EqualTo(PieceColor.Dark));
            Assert.That(hall.Clock.Unlimited && hall.Clock.CanAct,Is.True);
            yield return StartMode(0);
            Play(4,1,4,3);
            yield return Wait(() => hall.Clock.Active == PieceColor.Dark);
            hall.Clock.Tick(Time.realtimeSinceStartupAsDouble+86400);
            yield return Wait(() => hall.Clock.Active == PieceColor.Light && hall.Clock.CanAct);
            Assert.That(hall.Clock.Unlimited && hall.Playing,Is.True);
            Assert.That(hall.Clock.Expired,Is.Null);
            Assert.That(Field<bool[]>(hall,"warned"),Has.All.False);
        }

        [UnityTest]
        public IEnumerator LessonUsesRealCombatAndLeavesPausedDarkPositionUntouched()
        {
            yield return StartMode(1);
            Play(4,1,4,3);
            yield return Wait(() => hall.Clock.Running);
            Page("Pause");
            var saved = match.PositionKey();
            var history = hall.History.ToArray();
            double time = hall.Clock.Remaining(PieceColor.Dark);
            Call(hall,"OpenLesson");
            yield return null;
            var demo = Field<RpgController>(hall,"lesson");
            var grid = Field<BoardView>(demo,"board");
            var game = Field<RpgMatch>(demo,"match");
            Assert.That(grid,Is.Not.SameAs(board));
            Assert.That(game,Is.Not.SameAs(match));
            Assert.That(board.TrySelect(At(0,6)),Is.False);
            Assert.That(Time.timeScale,Is.Zero);
            var start = game.PositionKey();
            grid.TrySelect(At(4,1));
            grid.TrySelect(At(4,3));
            Assert.That(game.PositionKey(),Is.EqualTo(start));
            grid.TrySelect(At(4,2));
            yield return Wait(() => !Field<bool>(demo,"busy"));
            var pawn = game.Units[At(4,2)];
            var victim = game.Units[At(3,3)];
            int life = victim.Health;
            grid.TrySelect(At(4,2));
            grid.TrySelect(At(3,3));
            yield return Wait(() => !Field<bool>(demo,"busy"));
            Assert.That(victim.Health,Is.EqualTo(life-game.UnitDamage(pawn)).And.Positive);
            Assert.That(game.Units[At(4,2)],Is.SameAs(pawn));
            grid.TrySelect(At(4,2));
            grid.TrySelect(At(3,3));
            yield return Wait(() => !Field<bool>(demo,"busy"));
            Assert.That(victim.Health,Is.Zero);
            var pos = At(3,3);
            Assert.That(game.Units[pos],Is.SameAs(pawn));
            grid.TrySelect(pos);
            var before = game.Coins[0];
            bool Pointer(EventType e) => (bool)Call(demo,"HandleCardPointer",e,0,Vector2.zero,pos,0,false);
            Assert.That(Pointer(EventType.MouseDown) && Pointer(EventType.MouseUp),Is.True);
            grid.TrySelect(pos);
            yield return Wait(() => !Field<bool>(demo,"busy"));
            Assert.That(pawn.Evolution,Is.EqualTo(RpgEvolution.Lancer));
            Assert.That(game.Coins[0],Is.EqualTo(before - Resources.Load<RpgBalance>("RpgBalance").lancerCost));
            Call(demo,"ToggleSkill");
            var target = game.Units[At(3,5)];
            int hp = target.Health;
            grid.TrySelect(At(3,5));
            yield return Wait(() => !Field<bool>(demo,"busy"));
            Assert.That(target.Health,Is.EqualTo(hp - Resources.Load<RpgBalance>("RpgBalance").lancerDamage));
            Call(demo,"NextLessonPage");
            Call(demo,"NextLessonPage");
            Assert.That(Field<object>(demo,"lessonStage").ToString(),Is.EqualTo("Finish"));
            Call(hall,"OpenLesson");
            yield return null;
            var fresh = Field<RpgController>(hall,"lesson");
            Assert.That(Field<RpgMatch>(fresh,"match").PositionKey(),Is.EqualTo(start));
            Call(hall,"CloseLesson");
            yield return null;
            Assert.That(match.PositionKey(),Is.EqualTo(saved));
            Assert.That(board.DarkAtBottom && hall.Clock.Paused,Is.True);
            Assert.That(hall.Clock.Remaining(PieceColor.Dark),Is.EqualTo(time));
            Assert.That(hall.History,Is.EqualTo(history));
            Assert.That(hall.Playing,Is.False);
            Page("Playing");
            Assert.That(hall.Clock.Running,Is.True);
        }

        [UnityTest]
        public IEnumerator SetupRejectsInvalidTimesAndRestartKeepsBothSides()
        {
            const string minutes = "hall.clock.minutes", bonus = "hall.clock.increment";
            int m = PlayerPrefs.GetInt(minutes,-1), b = PlayerPrefs.GetInt(bonus,-1);
            try
            {
                yield return SceneManager.LoadSceneAsync("Board");
                yield return null;
                hall = Object.FindAnyObjectByType<HallMenu>();
                Call(hall,"OpenTimeControl");
                Call(hall,"SetTimeControl",4,0);
                Call(hall,"SetTimeControl",0,-1);
                Call(hall,"SaveTimeControl");
                Assert.That(PlayerPrefs.GetInt(minutes),Is.EqualTo(4));
                Assert.That(PlayerPrefs.GetInt(bonus),Is.Zero);
                Call(hall,"StartMatch",2);
                Assert.That(hall.Clock.Remaining(PieceColor.Dark),Is.EqualTo(240));
                PlayerPrefs.SetInt(minutes,11);
                Call(hall,"Reload",2);
                yield return Wait(() => !hall);
                yield return null;
                var next = Object.FindAnyObjectByType<HallMenu>();
                Assert.That(next.Clock.Remaining(PieceColor.Dark),Is.EqualTo(240));
                Assert.That(next.Clock.Remaining(PieceColor.Light),Is.InRange(238d,240d));
                board = Object.FindAnyObjectByType<BoardView>();
                var now = next.Clock.Remaining(PieceColor.Light);
                Play(4,1,4,3);
                Assert.That(next.Clock.Remaining(PieceColor.Light),Is.LessThanOrEqualTo(now));
            }
            finally
            {
                if(m < 0) PlayerPrefs.DeleteKey(minutes); else PlayerPrefs.SetInt(minutes,m);
                if(b < 0) PlayerPrefs.DeleteKey(bonus); else PlayerPrefs.SetInt(bonus,b);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator RaisedCardClearsTheRimOnBothSides()
        {
            yield return StartMode(1);
            var frame = (RectTransform)board.transform.parent;
            float Width()
            {
                float scale = Mathf.Min(Screen.height / 1080f,Screen.width / 1320f);
                float height = Screen.height / scale;
                float width = (float)Call(controller,"HandWidth",height,scale);
                var corners = new Vector3[4];
                frame.GetWorldCorners(corners);
                float bottom = height - corners.Min(p => p.y)/scale;
                foreach (bool revival in new[] { false, true })
                {
                    var preview = (Rect)Call(controller,"CardPreviewBounds",height,scale,revival);
                    Assert.That(preview.width,Is.GreaterThan(width));
                    Assert.That(preview.height,Is.EqualTo(1.5f * preview.width).Within(.01f));
                    Assert.That(preview.xMax,Is.LessThan(corners.Min(p => p.x)/scale));
                    Assert.That(preview.xMin - preview.width * .06f,Is.Positive);
                    Assert.That(preview.yMin - preview.width * .06f,Is.GreaterThan(revival ? 236 : 68));
                    Assert.That(preview.yMax + preview.width * .16f,Is.LessThan(height - 196));
                }
                var pose = Call(controller,"Pose",Screen.width/scale/2,height,width,3,1,1f,1f,1f);
                var rect = (Rect)pose.GetType().GetField("rect").GetValue(pose);
                float coinTop = rect.y + (.107f - hall.Art.coinDiameter/2)*rect.width;
                Assert.That(coinTop,Is.GreaterThan(bottom + 5));
                Assert.That(width, Is.Positive);
                return width;
            }
            float light = Width();
            Play(4,1,4,3);
            yield return Wait(() => hall.Clock.Running);
            yield return null;
            Assert.That(board.DarkAtBottom,Is.True);
            Assert.That(Width(),Is.EqualTo(light).Within(.05f));
        }

        [UnityTest]
        public IEnumerator AudioCyclesVariationsAndLimitsHoverWhilePaused()
        {
            yield return StartMode(1);
            Assert.That(Field<AudioSource>(hall,"menuTrack").loop,Is.True);
            Assert.That(Field<AudioSource>(hall,"gameTrack").loop,Is.True);
            AudioClip Next() => ((AudioTake)Call(hall,"Take",HallCue.Ataque_Comum)).clip;
            var first = Next();
            Assert.That(new[]{first,Next(),Next()}.Distinct().Count(),Is.EqualTo(3));
            Assert.That(Next(),Is.SameAs(first));
            Page("Pause");
            var ui = Field<AudioSource>(hall,"sounds");
            ui.Stop();
            Call(hall,"InterfaceSound",HallCue.UI_Hover);
            var hover = ui.clip;
            Assert.That(hover.name,Does.StartWith("UI_Hover"));
            Call(hall,"InterfaceSound",HallCue.UI_Hover);
            Assert.That(ui.clip,Is.SameAs(hover));
            Call(hall,"InterfaceSound",HallCue.UI_Click);
            Assert.That(ui.clip.name, Does.StartWith("UI_Click"));
            Assert.That(hall.Clock.Paused,Is.True);
        }

        private IEnumerator StartMode(int mode)
        {
            yield return LoadMenu();
            board = Object.FindAnyObjectByType<BoardView>();
            Call(hall, "StartMatch", mode);
            controller = hall.GetComponent<RpgController>();
            if (controller) match = (RpgMatch)typeof(RpgController).GetField("match", Private).GetValue(controller);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            Time.timeScale = 1;
            var scene = SceneManager.GetSceneByName("Board");
            if (!scene.isLoaded) yield break;
            SceneManager.SetActiveScene(SceneManager.CreateScene("Depois da interface"));
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        private static IEnumerator Wait(System.Func<bool> ready)
        {
            float deadline = Time.realtimeSinceStartup + 7;
            while (!ready() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(ready(), Is.True);
        }

        private void Play(int file, int rank, int x, int y)
        {
            Assert.That(board.TrySelect(At(file,rank)), Is.True);
            Assert.That(board.TrySelect(At(x,y)), Is.True);
        }

        private BoardTileView Tile(BoardCoordinate at)
        {
            Assert.That(board.TryGetTile(at, out var tile), Is.True);
            return tile;
        }

        private void CheckGrid(bool dark)
        {
            Assert.That(board.DarkAtBottom, Is.EqualTo(dark));
            Vector2 a = board.GetTileCenterWorldPosition(At(0,0));
            Vector2 h = board.GetTileCenterWorldPosition(At(7,7));
            Assert.That(a.x > h.x && a.y > h.y, Is.EqualTo(dark));
            var hits = new List<RaycastResult>();
            for (int i=0;i<64;i++)
            {
                var at = At(i%8,i/8);
                var tile = Tile(at);
                Vector2 point = board.GetTileCenterWorldPosition(at);
                Assert.That(board.ContainsPoint(at,point), Is.True);
                Assert.That(board.ContainsPoint(At(7-at.File,7-at.Rank),point), Is.False);
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){ position = point },hits);
                Assert.That(hits.First().gameObject, Is.EqualTo(tile.gameObject), at.ToString());
            }
        }

        [UnityTest]
        public IEnumerator RotationKeepsActorsUprightFreezesClockAndAllowsDarkDrop()
        {
            yield return StartMode(1);
            CheckGrid(false);
            Play(4,1,4,3);
            yield return Wait(() => board.IsTurning);
            var king = Tile(At(4,7)).GetComponentInChildren<PieceView>();
            double white = hall.Clock.Remaining(PieceColor.Light);
            double dark = hall.Clock.Remaining(PieceColor.Dark);
            Assert.That(board.TrySelect(At(4,6)), Is.False);
            Assert.That(hall.Clock.Resolving, Is.True);
            Page("Pause");
            var angle = board.transform.parent.rotation;
            yield return new WaitForSecondsRealtime(.12f);
            Assert.That(Quaternion.Angle(angle,board.transform.parent.rotation), Is.LessThan(.1f));
            Assert.That(hall.Clock.Remaining(PieceColor.Dark), Is.EqualTo(dark));
            Page("Playing");
            float deadline = Time.realtimeSinceStartup + 3;
            var corners = new Vector3[4];
            float top = 0;
            void Measure()
            {
                ((RectTransform)board.transform.parent).GetWorldCorners(corners);
                top = Mathf.Max(top, corners.Max(v => v.y));
            }
            Canvas.willRenderCanvases += Measure;
            try
            {
                while (board.IsTurning && Time.realtimeSinceStartup < deadline)
                {
                    Assert.That(Vector3.Dot(king.transform.up,Vector3.up), Is.GreaterThan(.999f));
                    Assert.That(hall.Clock.Remaining(PieceColor.Light), Is.EqualTo(white));
                    Assert.That(hall.Clock.Remaining(PieceColor.Dark), Is.EqualTo(dark));
                    yield return null;
                }
            }
            finally { Canvas.willRenderCanvases -= Measure; }
            Assert.That(top, Is.LessThan(Screen.height * .87f), "Frame overlapped the scoreboard");
            yield return Wait(() => hall.Clock.Running);
            CheckGrid(true);
            Assert.That(hall.Clock.Remaining(PieceColor.Light), Is.EqualTo(white+3).Within(.001));
            Assert.That(match.TurnNumber, Is.EqualTo(2));
            Assert.That(match.Coins[1], Is.EqualTo(1));
            match.Coins[1] = 10;
            var pawn = At(4,6);
            board.TrySelect(pawn);
            yield return new WaitForSeconds(.3f);
            bool Pointer(EventType e, Vector2 pos) => (bool)Call(controller,"HandleCardPointer",e,0,pos,pawn,0,board.ContainsPoint(pawn,pos));
            Vector2 drop = board.GetTileCenterWorldPosition(pawn);
            Assert.That(Pointer(EventType.MouseDown,Vector2.zero), Is.True);
            Assert.That(Pointer(EventType.MouseDrag,drop), Is.True);
            Assert.That(Pointer(EventType.MouseUp,drop), Is.True);
            Assert.That(match.Units[pawn].Evolved, Is.True);
            yield return Wait(() => GameObject.Find("Evolucao_Universal") != null);
            var glow = GameObject.Find("Evolucao_Universal").GetComponent<Image>();
            Assert.That(Vector2.Distance(glow.transform.position,drop), Is.LessThan(((RectTransform)Tile(pawn).transform).rect.height * Tile(pawn).transform.lossyScale.y));
            yield return Wait(() => hall.Clock.Running);
            Assert.That(board.DarkAtBottom, Is.True);
            Play(4,6,4,4);
            yield return Wait(() => hall.Clock.Running);
            CheckGrid(false);
            Assert.That(match.TurnNumber, Is.EqualTo(3));
            Assert.That(hall.HistoryOpen, Is.False);
            Assert.That(hall.History.Count, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator DarkProjectileFollowsInvertedBoardAndHitsBeforeTurning()
        {
            yield return StartMode(1);
            Play(4,1,4,3);
            yield return Wait(() => hall.Clock.Running);
            var from = At(6,5);
            var target = At(4,3);
            var rook = match.Units[At(7,7)];
            match.Units.Remove(At(7,7));
            match.Units.Add(from, rook);
            rook.Evolved = true;
            Call(controller,"Render");
            board.TrySelect(from);
            Call(controller,"ToggleSkill");
            Assert.That(Tile(target).Hint.HasFlag(TileHint.Attack), Is.True);
            float start = board.GetTileCenterWorldPosition(from).x;
            float end = board.GetTileCenterWorldPosition(target).x;
            Assert.That(end, Is.GreaterThan(start));
            board.TrySelect(target);
            yield return Wait(() => GameObject.Find("Pedra da catapulta"));
            Assert.That(board.TrySelect(target), Is.False);
            Assert.That(GameObject.Find("Pedra da catapulta").transform.position.x, Is.InRange(start-2,end+2));
            yield return Wait(() => GameObject.Find("Impacto em " + target));
            Assert.That(GameObject.Find("Impacto em " + target).transform.position.x, Is.EqualTo(end).Within(2));
            Assert.That(board.DarkAtBottom && !board.IsTurning, Is.True);
            yield return Wait(() => hall.Clock.Running);
            Assert.That(board.DarkAtBottom, Is.False);
            Assert.That(match.Units[from], Is.SameAs(rook));
            Assert.That(hall.History.Count, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator RangeIsVisibleWithoutTargetsAndHealingHasDistinctMarker()
        {
            yield return StartMode(1);
            var at = At(2,0);
            match.Units[at].Evolved = true;
            match.Units[at].Health = match.MaxHealth(match.Units[at]);
            Call(controller,"Render");
            board.TrySelect(at);
            Call(controller,"ToggleSkill");
            var neighbour = At(2,1);
            Assert.That(Tile(neighbour).Hint, Is.EqualTo(TileHint.Range));
            Assert.That(match.Actions(at).Any(a => a.Skill), Is.False);
            Assert.That(Tile(neighbour).GetComponentInChildren<BoardIndicator>().raycastTarget, Is.False);
            board.TrySelect(At(2,2));
            Assert.That(hall.Clock.Running && match.TurnNumber == 1, Is.True);
            match.Units[neighbour].Health--;
            board.TrySelect(at);
            Call(controller,"ToggleSkill");
            Assert.That(Tile(neighbour).Hint, Is.EqualTo(TileHint.Support));
            Tile(neighbour).OnPointerEnter(new PointerEventData(EventSystem.current));
            Assert.That(Tile(neighbour).Hint.HasFlag(TileHint.Effect), Is.True);
            Tile(neighbour).OnPointerExit(new PointerEventData(EventSystem.current));
            Assert.That(Tile(neighbour).Hint, Is.EqualTo(TileHint.Support));
        }

        [UnityTest]
        public IEnumerator BonusStaysOnSameSideAndResultBlocksBoard()
        {
            yield return StartMode(1);
            var from = At(3,0);
            match.Units[from].Evolved = true;
            match.Units[At(3,6)].Health = 1;
            match.Units[At(4,7)].Health = 1;
            Call(controller,"Render");
            Play(3,0,3,6);
            yield return Wait(() => hall.Clock.Running);
            Assert.That(board.DarkAtBottom || board.IsTurning, Is.False);
            Assert.That(match.TurnNumber, Is.EqualTo(1));
            Assert.That(hall.Clock.Remaining(PieceColor.Light), Is.LessThanOrEqualTo(Field<TimeControl>(hall,"selectedClock").Minutes * 60));
            Play(3,6,4,7);
            yield return Wait(() => hall.ShowingResult);
            Assert.That(match.Winner, Is.EqualTo(PieceColor.Light));
            Assert.That(hall.History.Count, Is.EqualTo(2));
            Assert.That(board.TrySelect(At(4,0)), Is.False);
            Assert.That(board.GetComponentInParent<GraphicRaycaster>().enabled, Is.False);
        }

        [UnityTest]
        public IEnumerator RestartRestoresLocalOrientationAndFreshClocks()
        {
            yield return StartMode(1);
            Play(4,1,4,3);
            yield return Wait(() => hall.Clock.Running);
            Assert.That(board.DarkAtBottom, Is.True);
            double initial = Field<TimeControl>(hall,"selectedClock").Minutes * 60;
            hall.Clock.Tick(Time.realtimeSinceStartupAsDouble+initial+5);
            yield return Wait(() => hall.ShowingResult);
            Call(hall, "Reload", 1);
            yield return Wait(() => !hall);
            yield return null;
            var next = Object.FindAnyObjectByType<HallMenu>();
            Assert.That(next.Playing && next.GetComponent<RpgController>(), Is.True);
            Assert.That(next.History, Is.Empty);
            Assert.That(Object.FindAnyObjectByType<BoardView>().DarkAtBottom, Is.False);
            Assert.That(next.Clock.Active, Is.EqualTo(PieceColor.Light));
            Assert.That(next.Clock.Remaining(PieceColor.Dark), Is.EqualTo(initial));
            Assert.That(next.Clock.Remaining(PieceColor.Light), Is.InRange(initial-2,initial));
        }

        [UnityTest]
        public IEnumerator ClassicHistorySurvivesResultAndNewGameChoice()
        {
            yield return StartMode(2);
            for (int i=0;i<3;i++)
            {
                Play(6,0,5,2); Play(6,7,5,5);
                Play(5,2,6,0); Play(5,5,6,7);
            }
            Assert.That(hall.HistoryOpen, Is.False);
            Assert.That(hall.History.Count, Is.EqualTo(12));
            Assert.That(hall.History[0], Does.Contain("g1"));
            Assert.That(hall.History[11], Does.Contain("f6"));
            Play(5,1,5,2); Play(4,6,4,4); Play(6,1,6,3); Play(3,7,7,3);
            Assert.That(hall.ShowingResult, Is.True);
            Assert.That(board.DarkAtBottom || board.IsTurning, Is.False);
            Assert.That(board.TrySelect(At(0,1)), Is.False);
            Assert.That(board.GetComponentInParent<Canvas>().enabled, Is.False);
            Page("NewGame");
            yield return null;
            Page("Result");
            Assert.That(hall.History.Count, Is.EqualTo(16));
            Assert.That(hall.Clock.Finished, Is.True);
        }
    }
}
