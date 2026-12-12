using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace XadrezRpg.Combat
{
    public sealed class HallMenu : MonoBehaviour
    {
        enum Page { Home, Playing, Pause, Settings, Restart, Leave }
        Page page, previous;
        static int nextMode = -1;
        int mode;
        float master, music, effects, reveal;
        bool leaving;
        string hoverLabel;
        AudioSource menuTrack, gameTrack, sounds;
        Canvas canvas;
        GraphicRaycaster raycaster;
        RectTransform frame;
        SpriteRenderer room;
        Light2D ambient, sun;
        Camera sceneCamera;
        Action<int> begin;
        public HallSettings Art { get; private set; }
        public bool Playing => page == Page.Playing;

        public void Open(Canvas ui, RectTransform boardFrame, Action<int> start)
        {
            canvas = ui;
            frame = boardFrame;
            begin = start;
            raycaster = ui.GetComponent<GraphicRaycaster>();
            Art = Resources.Load<HallSettings>("HallSettings");
            sceneCamera = Camera.main;
            if (sceneCamera == null) sceneCamera = FindAnyObjectByType<Camera>();
            room = new GameObject("Terraço e mesa").AddComponent<SpriteRenderer>();
            room.sprite = Art.hall;
            room.sharedMaterial = Art.litMaterial;
            ambient = MakeLight("Ambiente", Light2D.LightType.Global);
            sun = MakeLight("Sol do terraço", Light2D.LightType.Point);
            master = PlayerPrefs.GetFloat("hall.master", 1);
            music = PlayerPrefs.GetFloat("hall.music", 0.28f);
            effects = PlayerPrefs.GetFloat("hall.effects", 0.75f);
            menuTrack = Track(Art.menuMusic);
            gameTrack = Track(Art.matchMusic);
            sounds = gameObject.AddComponent<AudioSource>();
            sounds.playOnAwake = false;
            SetPage(Page.Home);
            reveal = 1;
            if (nextMode >= 0) { int requested = nextMode; nextMode = -1; StartMatch(requested); }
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
            if (value != Page.Playing) GetComponent<RpgController>()?.CancelCard();
            page = value;
            hoverLabel = null;
            canvas.enabled = Playing || InMatch;
            raycaster.enabled = Playing;
            var events = UnityEngine.EventSystems.EventSystem.current;
            if (events) { events.SetSelectedGameObject(null); events.sendNavigationEvents = Playing; }
            Time.timeScale = InMatch && !Playing ? 0 : 1;
        }

        bool InMatch => page != Page.Home && !(page == Page.Settings && previous == Page.Home);

        void StartMatch(int choice)
        {
            mode = choice;
            SetPage(Page.Playing);
            begin(choice);
            reveal = 1;
        }

        void Update()
        {
            if (!Art) return;
            Fade(menuTrack, !leaving && !InMatch);
            Fade(gameTrack, !leaving && InMatch);
            sounds.volume = master * effects;
            reveal = Mathf.MoveTowards(reveal, leaving ? 1 : 0, Time.unscaledDeltaTime * 5);
        }

        void LateUpdate()
        {
            if (!room || !room.sprite || !sceneCamera) return;
            Vector2 image = room.sprite.rect.size;
            float pixels = Mathf.Min(Screen.height, Screen.width * image.y / image.x);
            float worldPerPixel = 2 * sceneCamera.orthographicSize / Screen.height;
            float scale = pixels * worldPerPixel / room.sprite.bounds.size.y;
            room.transform.localScale = Vector3.one * scale;
            Vector3 center = sceneCamera.ViewportToWorldPoint(new Vector3(0.5f,0.5f,10));
            room.transform.position = center;
            ambient.color = Art.ambient;
            ambient.intensity = Art.ambientIntensity;
            sun.color = Art.sunlight;
            sun.intensity = Art.sunlightIntensity;
            sun.pointLightOuterRadius = Mathf.Max(0.1f, Art.sunRadius * scale);
            sun.transform.localPosition = Vector2.Scale(Art.window,room.sprite.bounds.size);
            float size = pixels * Art.boardHeight / canvas.scaleFactor;
            frame.localScale = Vector3.one * (size / frame.rect.width);
            frame.anchoredPosition = Art.boardOffset * (pixels / canvas.scaleFactor);
        }

        void Fade(AudioSource source, bool active)
        {
            if (!source.clip) return;
            float target = active ? master * music : 0;
            if (target > 0 && !source.isPlaying) source.Play();
            source.volume = Mathf.MoveTowards(source.volume,target,Time.unscaledDeltaTime * 1.8f);
            if (target == 0 && source.volume == 0 && source.isPlaying) source.Stop();
        }

        public void Sound(AudioClip clip) { if (clip) sounds.PlayOneShot(clip); }
        public void Sound(AudioClip[] clips)
        {
            if (clips != null && clips.Length > 0) Sound(clips[UnityEngine.Random.Range(0,clips.Length)]);
        }

        public bool Button(string label)
        {
            Rect rect = GUILayoutUtility.GetRect(new GUIContent(label),GUI.skin.button,GUILayout.Height(35));
            return DrawButton(rect,label);
        }

        public bool DrawButton(Rect rect,string label)
        {
            if (Event.current.type == EventType.Repaint)
            {
                if (GUI.enabled && rect.Contains(Event.current.mousePosition))
                {
                    if (hoverLabel != label) Sound(Art.hover);
                    hoverLabel = label;
                }
                else if (hoverLabel == label) hoverLabel = null;
            }
            if (!GUI.Button(rect,label)) return false;
            Sound(Art.click);
            return true;
        }

        void OnGUI()
        {
            if (!Art) return;
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                if (Playing)
                {
                    if (GetComponent<RpgController>()?.CancelCard() != true) SetPage(Page.Pause);
                }
                else if (page == Page.Pause) SetPage(Page.Playing);
                else if (page == Page.Settings) SetPage(previous);
                else if (page == Page.Restart || page == Page.Leave) SetPage(Page.Pause);
                Event.current.Use();
            }
            if (leaving) { Shade(reveal); return; }
            if (Playing)
            {
                if (DrawButton(new Rect(10,10,66,28),"Pausa")) SetPage(Page.Pause);
                if (reveal > 0) Shade(reveal * 0.5f);
                return;
            }
            Shade(0.58f + 0.4f * reveal);
            float scale = Mathf.Min(1.3f, Screen.height / 450f, Screen.width / 410f);
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            GUILayout.BeginArea(new Rect((Screen.width/scale-360)/2,(Screen.height/scale-360)/2,360,360),GUI.skin.window);
            GUILayout.Label(page == Page.Home ? "Xadrez RPG" : page == Page.Settings ? "Configurações" : "Partida pausada",
                new GUIStyle(GUI.skin.label) { fontSize = 25, alignment = TextAnchor.MiddleCenter });
            if (page == Page.Home)
            {
                GUILayout.Label("Dificuldade do bot");
                var chosen = (RpgDifficulty)GUILayout.Toolbar((int)RpgController.Difficulty,new[]{"Fácil","Médio","Difícil"});
                if (chosen != RpgController.Difficulty) Sound(Art.click);
                RpgController.Difficulty = chosen;
                if (Button("Jogar contra o bot")) StartMatch(0);
                if (Button("RPG local")) StartMatch(1);
                if (Button("Xadrez clássico local")) StartMatch(2);
                SettingsButton();
                if (!Application.isEditor && !Application.isMobilePlatform && Application.platform != RuntimePlatform.WebGLPlayer && Button("Sair")) Application.Quit();
            }
            else if (page == Page.Pause)
            {
                if (Button("Continuar")) SetPage(Page.Playing);
                SettingsButton();
                if (Button("Reiniciar partida")) SetPage(Page.Restart);
                if (Button("Voltar ao menu")) SetPage(Page.Leave);
            }
            else if (page == Page.Settings)
            {
                Volume("Geral","master",ref master);
                Volume("Música","music",ref music);
                Volume("Efeitos","effects",ref effects);
                if (Button("Voltar")) SetPage(previous);
            }
            else
            {
                GUILayout.Label(page == Page.Restart ? "Reiniciar esta partida?" : "Abandonar esta partida?");
                if (Button("Cancelar")) SetPage(Page.Pause);
                if (Button("Confirmar"))
                {
                    nextMode = page == Page.Restart ? mode : -1;
                    StartCoroutine(ChangeScene());
                }
            }
            GUILayout.EndArea();
            GUI.matrix = matrix;
        }

        System.Collections.IEnumerator ChangeScene()
        {
            leaving = true;
            yield return new WaitUntil(() => reveal >= 1 && menuTrack.volume == 0 && gameTrack.volume == 0);
            SceneManager.LoadScene(gameObject.scene.name);
        }

        void SettingsButton()
        {
            if (!Button("Configurações")) return;
            previous = page;
            SetPage(Page.Settings);
        }

        static void Shade(float opacity)
        {
            Color original = GUI.color;
            GUI.color = new Color(0.08f,0.055f,0.035f,opacity);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
            GUI.color = original;
        }

        static void Volume(string label,string key,ref float value)
        {
            GUILayout.Label(label + "   " + Mathf.RoundToInt(value * 100) + "%");
            float updated = GUILayout.HorizontalSlider(value,0,1);
            if (updated == value) return;
            value = updated;
            PlayerPrefs.SetFloat("hall." + key,value);
            PlayerPrefs.Save();
        }

        void OnDestroy() { Time.timeScale = 1; }
    }
}
