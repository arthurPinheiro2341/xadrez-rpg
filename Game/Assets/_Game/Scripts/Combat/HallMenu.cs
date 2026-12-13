using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using XadrezRpg.Pieces;

namespace XadrezRpg.Combat
{
    public sealed partial class HallMenu : MonoBehaviour
    {
        enum Page { Home, Playing, Pause, Settings, Restart, Leave, Result, NewGame, ClockSetup, Lesson }
        Page page, previous;
        static int nextMode = -1;
        int mode;
        float master, music, effects, reveal;
        float menuFade, gameFade;
        bool leaving;
        string hoverLabel;
        AudioSource menuTrack, gameTrack, sounds;
        Canvas canvas;
        GraphicRaycaster raycaster;
        RectTransform frame;
        RectTransform title;
        Rect scenery;
        SpriteRenderer room;
        SpriteRenderer terrace;
        Sprite table;
        Light2D ambient, sun;
        Camera sceneCamera;
        Action<int> begin;
        public HallSettings Art { get; private set; }
        public bool Playing => page == Page.Playing && !leaving;
        public MatchClock Clock { get; private set; }
        private Action<PieceColor> timeout;
        private int lowSeconds;

        internal void StartClock(RpgBalance config, Action<PieceColor> onExpired)
        {
            lowSeconds = config.lowTimeSeconds;
            timeout = onExpired;
            Clock = new MatchClock(Time.realtimeSinceStartupAsDouble, matchClock.Minutes * 60, matchClock.Bonus, matchClock.Unlimited);
            Sound(HallCue.Turno_Inicio);
        }

        private void CheckTimeout()
        {
            if (Clock?.Expired is not PieceColor side || timeout == null) return;
            var callback = timeout;
            timeout = null;
            callback(side);
        }

        internal bool BeginResolution(PieceColor side)
        {
            bool accepted = Playing && Clock.TryBegin(Time.realtimeSinceStartupAsDouble, side);
            CheckTimeout();
            return accepted;
        }

        internal void EndResolution(PieceColor side, bool ended = false)
        {
            bool changed = Clock.Resolving && Clock.Active != side;
            Clock.Complete(Time.realtimeSinceStartupAsDouble, side, ended);
            if (changed && Clock.CanAct) Sound(HallCue.Turno_Inicio, gain: .62f);
        }

        private void DrawClock(PieceColor side)
        {
            if (Event.current.type != EventType.Repaint || Clock == null) return;
            bool light = side == PieceColor.Light;
            Rect slot = ScoreSlot(light ? -1 : 1);
            bool active = Clock.Active == side && !Clock.Finished;
            int seconds = (int)Math.Ceiling(Clock.Remaining(side));
            bool low = !Clock.Unlimited && seconds <= lowSeconds;
            Color ink = low ? new Color32(255, 122, 100, 255) :
                active ? new Color32(255, 220, 96, 255) : new Color32(234, 222, 207, 255);
            var style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter, padding = new RectOffset(),
                fontStyle = FontStyle.Bold, wordWrap = false
            };
            if (mode == 2)
            {
                style.fontSize = Mathf.RoundToInt(slot.height * .29f);
                style.normal.textColor = Color.white;
                GUI.Label(new Rect(slot.x, slot.y, slot.width, slot.height * .43f), light ? "Claras" : "Escuras", style);
            }
            else slot.width -= slot.height * .83f + slot.width * .025f;
            var face = new Rect(slot.x, slot.y + slot.height * .42f, slot.width, slot.height * .55f);
            style.fontSize = Mathf.RoundToInt(Mathf.Min(slot.height * .43f, face.width * (Clock.Unlimited ? .17f : .27f)));
            style.normal.textColor = ink;
            GUI.Label(face, Clock.Unlimited ? "Sem limite" : $"{seconds / 60:00}:{seconds % 60:00}", style);
            if (active)
            {
                var prior = GUI.color;
                GUI.color = ink;
                GUI.DrawTexture(new Rect(face.x + face.width * .2f, face.yMax - 1, face.width * .6f, 2), Texture2D.whiteTexture);
                GUI.color = prior;
            }
        }

        public void Open(Canvas ui, RectTransform boardFrame, Action<int> start)
        {
            canvas = ui;
            frame = boardFrame;
            title = canvas.transform.Find("Title") as RectTransform;
            begin = start;
            raycaster = ui.GetComponent<GraphicRaycaster>();
            Art = Resources.Load<HallSettings>("HallSettings");
            sceneCamera = Camera.main;
            if (sceneCamera == null) sceneCamera = FindAnyObjectByType<Camera>();
            room = new GameObject("Terraço e mesa").AddComponent<SpriteRenderer>();
            room.sprite = Art.hall;
            room.sharedMaterial = Art.litMaterial;
            if (Art.terrace && Art.hall)
            {
                terrace = new GameObject("Terraço ao fundo").AddComponent<SpriteRenderer>();
                terrace.sprite = Art.terrace;
                terrace.sharedMaterial = Art.litMaterial;
                terrace.sortingOrder = room.sortingOrder - 1;
                table = TableSilhouette(Art.hall);
                room.sprite = table;
            }
            ambient = MakeLight("Ambiente", Light2D.LightType.Global);
            sun = MakeLight("Sol do terraço", Light2D.LightType.Point);
            master = PlayerPrefs.GetFloat("hall.master", 1);
            music = PlayerPrefs.GetFloat("hall.music", 0.28f);
            effects = PlayerPrefs.GetFloat("hall.effects", 0.75f);
            menuTrack = Track(Art.menuMusic);
            gameTrack = Track(Art.matchMusic);
            sounds = gameObject.AddComponent<AudioSource>();
            sounds.playOnAwake = false;
            proposed = RpgController.Difficulty;
            var grid = frame.GetComponentInChildren<XadrezRpg.Board.BoardView>();
            if (grid) grid.PointerBlocked = point => !Playing || OverHistory(new Vector2(point.x, Screen.height - point.y));
            CacheOriginalSprites(grid);
            ReadTimeControl();
            SetPage(Page.Home);
            reveal = 1;
            if (nextMode >= 0) { int requested = nextMode; nextMode = -1; StartMatch(requested); }
        }

        // Trace the carved rim in the 1536 x 864 reference, leaving both source PNGs intact.
        // Each column joins the upper edge to the foot of the table.
        static Sprite TableSilhouette(Sprite source)
        {
            Vector2[] rim = {
                new(170,80), new(179,72), new(205,47), new(320,47), new(351,30), new(375,23),
                new(485,25), new(618,31), new(620,10), new(631,21), new(653,20),
                new(709,0), new(827,0), new(883,20), new(905,21), new(916,10),
                new(918,31), new(1051,25), new(1161,23), new(1185,30), new(1216,47),
                new(1331,47), new(1357,72), new(1366,80)
            };
            var vertices = new Vector2[rim.Length * 2];
            var triangles = new ushort[(rim.Length - 1) * 6];
            var unit = new Vector2(source.rect.width / 1536, source.rect.height / 864);
            for (int i = 0; i < rim.Length; i++)
            {
                int v = 2 * i;
                vertices[v] = Vector2.Scale(new Vector2(rim[i].x, 864 - rim[i].y), unit);
                bool corner = i == 0 || i == rim.Length - 1;
                vertices[v+1] = Vector2.Scale(new Vector2(rim[i].x, corner ? 15 : 7), unit);
                if (i == rim.Length - 1) break;
                int t = i * 6;
                triangles[t] = (ushort)v;
                triangles[t+1] = (ushort)(v+2);
                triangles[t+2] = (ushort)(v+1);
                triangles[t+3] = (ushort)(v+1);
                triangles[t+4] = (ushort)(v+2);
                triangles[t+5] = (ushort)(v+3);
            }
            var sprite = Instantiate(source);
            sprite.OverrideGeometry(vertices, triangles);
            return sprite;
        }

        void OnDestroy()
        {
            if (lesson) DestroyLesson();
            Time.timeScale = 1;
            if (table) Destroy(table);
            if (terrace) Destroy(terrace.gameObject);
            if (room) Destroy(room.gameObject);
        }

        Light2D MakeLight(string label, Light2D.LightType type)
        {
            var light = new GameObject(label).AddComponent<Light2D>();
            light.transform.SetParent(room.transform, false);
            light.lightType = type;
            return light;
        }

        AudioSource Track(AudioClip clip)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.volume = 0;
            source.clip = clip;
            return source;
        }

        void SetPage(Page value)
        {
            if (page == Page.Settings && value != Page.Settings) PlayerPrefs.Save();
            if (value != Page.Playing) GetComponent<RpgController>()?.CancelCard();
            var before = page;
            Clock?.Pause(Time.realtimeSinceStartupAsDouble, value != Page.Playing);
            CheckTimeout();
            if (before != page && page == Page.Result) return; // Timeout wins over a simultaneous pause.
            page = value;
            PauseVoices(page != Page.Playing && page != Page.Result);
            ResetButtons();
            canvas.enabled = InMatch && page != Page.Result && page != Page.NewGame && page != Page.Lesson && page != Page.ClockSetup;
            raycaster.enabled = Playing;
            var events = UnityEngine.EventSystems.EventSystem.current;
            if (events) { events.SetSelectedGameObject(null); events.sendNavigationEvents = Playing; }
            Time.timeScale = (InMatch && !Playing) || page == Page.Lesson ? 0 : 1;
        }

        bool InMatch => page switch
        {
            Page.Home => false, Page.Settings => previous != Page.Home,
            Page.NewGame => Clock != null, Page.ClockSetup => clockReturn == Page.NewGame && Clock != null, Page.Lesson => lessonReturn != Page.Home,
            _ => true
        };

        void StartMatch(int choice)
        {
            history.Clear();
            HistoryOpen = false;
            historyScroll = Vector2.zero;
            matchClock = selectedClock;
            mode = choice;
            SetPage(Page.Playing);
            begin(choice);
            reveal = 1;
        }

        void Update()
        {
            if (!Art) return;
            Clock?.Tick(Time.realtimeSinceStartupAsDouble);
            CheckTimeout();
            Fade(menuTrack, !leaving && !InMatch, ref menuFade);
            Fade(gameTrack, !leaving && InMatch, ref gameFade);
            ApplyVolumes();
            CheckWarning();
            reveal = Mathf.MoveTowards(reveal, leaving ? 1 : 0, Time.unscaledDeltaTime * 5);
        }

        // Normalized locations of the three recessed panels in Arena_Terraco_Aproximada.
        // Coordinates are in screen pixels, measured from the upper left like IMGUI.
        internal Rect ScoreSlot(int side)
        {
            float x = scenery.center.x + side * Art.walletOffset * scenery.width;
            float y = scenery.y + Art.scoreCenterY * scenery.height;
            float width = scenery.width * (side == 0 ? .25f : .09f);
            float height = scenery.height * .068f;
            return new Rect(x - width / 2, y - height / 2, width, height);
        }

        void LateUpdate()
        {
            if (!room || !room.sprite || !sceneCamera || Screen.height == 0) return;
            Vector2 image = room.sprite.rect.size;
            // Give the props some room at 16:10, without zooming into the table on wide displays.
            float tableHeight = Mathf.Clamp(Screen.width / 1.9f, Screen.height * .91f, Screen.height);
            // On ultrawide displays the foreground still needs to cover the old wooden inset.
            tableHeight = Mathf.Max(tableHeight, Screen.width * .46f);
            float pixels = terrace ? tableHeight * Art.sceneryZoom :
                Mathf.Max(Screen.height, Screen.width * image.y / image.x) * Mathf.Max(1, Art.sceneryZoom);
            float overflow = Mathf.Max(0, pixels - Screen.height);
            float cropTop = Mathf.Min(overflow * Mathf.Clamp01((1 + Art.cropBias) * .5f), pixels * .045f);
            float shift = cropTop - (pixels - Screen.height) * .5f;
            float imageWidth = pixels * image.x / image.y;
            scenery = new Rect((Screen.width - imageWidth) / 2, -cropTop, imageWidth, pixels);
            float worldPerPixel = 2 * sceneCamera.orthographicSize / Screen.height;
            float scale = pixels * worldPerPixel / Art.hall.bounds.size.y;
            room.transform.localScale = Vector3.one * scale;
            Vector3 center = sceneCamera.ViewportToWorldPoint(new Vector3(0.5f,0.5f,10));
            if (terrace)
            {
                // Keep the goblets outside the new rim. Only the distant layer covers the viewport.
                var bounds = terrace.sprite.bounds.size;
                float width = Mathf.Max(Screen.width, imageWidth * 1.31f);
                float backdrop = Mathf.Max(Screen.height / bounds.y, width / bounds.x);
                terrace.transform.localScale = Vector3.one * (backdrop * worldPerPixel);
                // Hide the original terrace's lower rail behind the new rim.
                float height = bounds.y * backdrop;
                float rail = Screen.height * .5f + height * .366f;
                float lift = Mathf.Clamp(rail - scenery.yMax + pixels * .012f, 0, (height - Screen.height) * .5f);
                terrace.transform.position = center + Vector3.up * (lift * worldPerPixel);
            }
            room.transform.position = center + Vector3.up * (shift * worldPerPixel);
            ambient.color = Art.ambient;
            ambient.intensity = Art.ambientIntensity;
            sun.color = Art.sunlight;
            sun.intensity = Art.sunlightIntensity;
            sun.pointLightOuterRadius = Mathf.Max(0.1f, Art.sunRadius * scale);
            sun.transform.localPosition = Vector2.Scale(Art.window,room.sprite.bounds.size);
            // The entire frame, including the BoardView grid, scales as one square.
            bool classic = mode == 2 && page != Page.Lesson;
            float lip = scenery.y + .17f * scenery.height;
            // Always reserve space for a fully raised card. The hand never changes the layout.
            float bottom = classic ? Screen.height * .86f : Screen.height * .755f;
            float pixelsWide = Mathf.Min(Screen.width * .94f, Mathf.Min(Screen.height * Art.boardHeight, bottom - lip));
            float size = pixelsWide / canvas.scaleFactor;
            Vector2 offset = Art.boardOffset;
            if (classic)
            {
                offset.y = 0;
                if (title) title.anchoredPosition = new Vector2(0, -ScoreSlot(0).center.y / canvas.scaleFactor);
            }
            // Keep the board below the carved lip when the viewport is wider than 16:9.
            offset.y = Mathf.Clamp(offset.y, .5f - (bottom - pixelsWide/2) / Screen.height,
                .5f - (lip + pixelsWide/2) / Screen.height);
            if (lessonFrame)
            {
                lessonFrame.anchoredPosition = offset * Screen.height;
                lessonFrame.localScale = Vector3.one * (pixelsWide / lessonFrame.rect.width);
                return;
            }
            frame.anchoredPosition = offset * (Screen.height / canvas.scaleFactor);
            // Reserve room for the diagonal while turning. Hold the same scale between
            // 45 and 135 degrees, so the board does not pulse twice during one turn.
            if (mode == 1)
            {
                float angle = Mathf.Abs(Mathf.DeltaAngle(0, frame.localEulerAngles.z));
                float edge = Mathf.Min(45, Mathf.Min(angle, 180-angle)) * Mathf.Deg2Rad;
                float available = (.5f - offset.y) * Screen.height - lip;
                float fit = 2 * available / (Mathf.Sin(edge) + Mathf.Cos(edge));
                size = Mathf.Min(size, fit / canvas.scaleFactor);
            }
            frame.localScale = Vector3.one * (size / frame.rect.width);
        }

        void Fade(AudioSource source, bool active, ref float mix)
        {
            if (!source.clip) return;
            // Only a change of scene or music context fades. Muting preserves playback position.
            mix = Mathf.MoveTowards(mix, active ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(.1f, Art.fadeSeconds));
            if (active && !source.isPlaying) source.Play();
            if (!active && mix == 0 && source.isPlaying) source.Stop();
        }

        System.Collections.IEnumerator ChangeScene()
        {
            leaving = true;
            PauseVoices(true);
            Clock?.Pause(Time.realtimeSinceStartupAsDouble, true);
            GetComponent<RpgController>()?.CancelSearch();
            yield return new WaitUntil(() => reveal >= 1 && menuTrack.volume == 0 && gameTrack.volume == 0);
            SceneManager.LoadScene(gameObject.scene.name);
        }

        static void Shade(float opacity)
        {
            Color original = GUI.color;
            GUI.color = new Color(0.08f,0.055f,0.035f,opacity);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
            GUI.color = original;
        }


    }
}
