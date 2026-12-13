using System.Collections.Generic;
using UnityEngine;
using XadrezRpg.Pieces;

namespace XadrezRpg.Combat
{
    public sealed partial class HallMenu
    {
        private readonly List<string> history = new();
        public IReadOnlyList<string> History => history;
        public bool HistoryOpen { get; private set; }
        public bool ShowingResult => page == Page.Result;
        private string verdict, reason;
        private bool defeat;
        private Vector2 historyScroll, resultScroll;
        private RpgDifficulty proposed;
        private int proposedMode;
        private readonly List<string> order = new();
        private readonly Dictionary<string, float> highlights = new();
        private string focused;
        private int pressed;

        private static readonly Color32 Chestnut = new(48, 25, 18, 255);
        private static readonly Color32 Bronze = new(159, 104, 50, 255);
        private static readonly Color32 Trim = new(231, 179, 92, 255);
        private static readonly Color32 Cream = new(255, 237, 192, 255);
        private static readonly Color32 Forest = new(20, 51, 49, 255);
        private static readonly Color32 Deep = new(14, 35, 35, 252);
        private static readonly Color32 Glow = new(255, 226, 139, 255);

        internal void Record(string message)
        {
            if (string.IsNullOrEmpty(message) || !Playing) return;
            history.Add(message);
        }

        internal void Finish(PieceColor? winner, string cause)
        {
            if (ShowingResult || leaving) return;
            string side = winner == PieceColor.Light ? "Claras" : "Escuras";
            defeat = mode == 0 && winner == PieceColor.Dark;
            verdict = !winner.HasValue ? "Empate" : mode == 0 ?
                (winner == PieceColor.Light ? "Vitória" : "Derrota") : side + " venceram";
            reason = mode == 0 && winner.HasValue ? $"{side} venceram   •   {cause}" : cause;
            HistoryOpen = false;
            resultScroll = Vector2.zero;
            SetPage(Page.Result);
        }

        private void ResetButtons()
        {
            if (pressed != 0 && GUIUtility.hotControl == pressed) GUIUtility.hotControl = 0;
            pressed = 0;
            focused = hoverLabel = null;
            highlights.Clear();
            order.Clear();
        }

        private void Navigate(Event e)
        {
            if (e.type != EventType.KeyDown) return;
            if (e.keyCode == KeyCode.Escape)
            {
                if (page == Page.Lesson)
                {
                    if (!lesson.CancelCard()) CloseLesson();
                }
                else if (page == Page.ClockSetup) SetPage(clockReturn);
                else if (Playing)
                {
                    if (GetComponent<RpgController>()?.CancelCard() != true)
                    {
                        if (HistoryOpen) HistoryOpen = false;
                        else SetPage(Page.Pause);
                    }
                }
                else if (page == Page.Pause) SetPage(Page.Playing);
                else if (page == Page.Settings) SetPage(previous);
                else if (page == Page.Restart || page == Page.Leave) SetPage(Page.Pause);
                else if (page == Page.NewGame) SetPage(Clock == null ? Page.Home : Page.Result);
                e.Use();
                return;
            }
            bool back = e.keyCode == KeyCode.UpArrow || e.keyCode == KeyCode.LeftArrow || (e.keyCode == KeyCode.Tab && e.shift);
            if (order.Count == 0 || (!back && e.keyCode != KeyCode.Tab && e.keyCode != KeyCode.DownArrow && e.keyCode != KeyCode.RightArrow)) return;
            int current = order.IndexOf(focused);
            if (current < 0 && back) current = 0;
            focused = order[(current + (back ? -1 : 1) + order.Count) % order.Count];
            InterfaceSound(HallCue.UI_Hover);
            e.Use();
        }

        private static Rect Pad(Rect r, float p) => new(r.x + p, r.y + p, r.width - 2*p, r.height - 2*p);
        private static void Paint(Rect rect, Color tint, float radius = 0)
        {
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, tint, 0, radius);
        }

        private static GUIStyle Type(int size, Color ink, bool bold = true, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var style = new GUIStyle(GUI.skin.label) {
                fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                alignment = align, padding = new RectOffset(), wordWrap = true
            };
            style.normal.textColor = style.hover.textColor = ink;
            return style;
        }

        private static void Text(Rect rect, string label, int size, Color ink, bool bold = true)
        {
            GUI.Label(rect, label, Type(size, ink, bold));
        }

        private static void Gem(float x, float y, float radius, Color tint)
        {
            var matrix = GUI.matrix;
            // Apply the transform in local GUI units so the decorative pins scale with their panel.
            GUI.matrix = matrix * Matrix4x4.TRS(new Vector3(x, y, 0), Quaternion.Euler(0, 0, 45), Vector3.one);
            Paint(new Rect(-radius, -radius, 2*radius, 2*radius), tint);
            GUI.matrix = matrix;
        }

        // Nine-slice in GUI units. Borders come from the sprites' import settings.
        internal static void Slice(Rect r, Sprite sprite)
        {
            if (Event.current.type != EventType.Repaint) return;
            var b = sprite.border;
            var tex = sprite.texture;
            Rect source = sprite.rect;
            float k = Mathf.Min(1f, Mathf.Min(r.width/source.width, r.height/source.height));
            Vector4 sx = new(source.x, source.x + b.x, source.xMax - b.z, source.xMax);
            Vector4 sy = new(source.yMax, source.yMax - b.w, source.y + b.y, source.y);
            Vector4 dx = new(r.x, r.x + k*b.x, r.xMax - k*b.z, r.xMax);
            Vector4 dy = new(r.y, r.y + k*b.w, r.yMax - k*b.y, r.yMax);
            // Snap shared edges once, otherwise fractional IMGUI scales leave hairline gaps.
            var matrix = GUI.matrix;
            for (int n = 0; n < 4; n++)
            {
                dx[n] = Mathf.Round(dx[n] * matrix.m00 + matrix.m03);
                dy[n] = Mathf.Round(dy[n] * matrix.m11 + matrix.m13);
            }
            GUI.matrix = Matrix4x4.identity;
            for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
            {
                if (sx[i+1] <= sx[i] || sy[j+1] >= sy[j]) continue;
                GUI.DrawTextureWithTexCoords(Rect.MinMaxRect(dx[i],dy[j],dx[i+1],dy[j+1]), tex,
                    Rect.MinMaxRect(sx[i]/tex.width,sy[j+1]/tex.height,sx[i+1]/tex.width,sy[j]/tex.height));
            }
            GUI.matrix = matrix;
        }

        private static void Panel(Rect rect, Sprite sprite)
        {
            if (sprite) { Slice(rect, sprite); return; }
            Paint(new Rect(rect.x+3,rect.y+6,rect.width,rect.height), new Color(0,0,0,.34f), 18);
            Paint(rect, Chestnut, 17);
            Paint(Pad(rect, 3), Trim, 15);
            Paint(Pad(rect, 5), Chestnut, 14);
            Paint(Pad(rect, 9), Bronze, 11);
            Paint(Pad(rect, 10), Deep, 10);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float x = rect.center.x + sign * (rect.width/2 - 15);
                Gem(x, rect.y + 15, 5, Trim);
                Gem(x, rect.yMax - 15, 5, Trim);
            }
        }

        // Only the painted face moves. Mouse capture always uses the original fixed footprint.
        public bool DrawButton(Rect rect, string label, bool chosen = false)
        {
            var e = Event.current;
            int id = GUIUtility.GetControlID(label.GetHashCode(), FocusType.Passive, rect);
            bool enabled = GUI.enabled && !leaving;
            bool over = enabled && rect.Contains(e.mousePosition);
            bool fire = false;
            if (e.type == EventType.MouseDown && e.button == 0 && over && GUIUtility.hotControl == 0)
            {
                focused = null;
                pressed = GUIUtility.hotControl = id;
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp && e.button == 0 && pressed == id)
            {
                fire = over && GUIUtility.hotControl == id;
                GUIUtility.hotControl = pressed = 0;
                e.Use();
            }
            else if (enabled && focused == label && e.type == EventType.KeyDown &&
                (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter || e.keyCode == KeyCode.Space))
            {
                fire = true;
                e.Use();
            }

            if (e.type == EventType.Repaint)
            {
                if (enabled && !order.Contains(label)) order.Add(label);
                if (over && hoverLabel != label) { InterfaceSound(HallCue.UI_Hover); hoverLabel = label; }
                if (!over && hoverLabel == label) hoverLabel = null;
                bool down = over && pressed == id;
                bool focus = enabled && focused == label;
                highlights.TryGetValue(label, out float amount);
                amount = Mathf.MoveTowards(amount, over || focus ? 1 : 0, Time.unscaledDeltaTime / Mathf.Max(.04f, Art.buttonTransition));
                highlights[label] = amount;
                rect.y += down ? 1 : -amount * Art.buttonLift;
                if (amount > 0) Paint(Pad(rect, -3), new Color(1,.75f,.26f,.11f * amount), 10);
                if (Art.buttonFace)
                {
                    var face = !enabled ? Art.buttonDisabled : down ? Art.buttonPressed :
                        chosen ? Art.buttonHover : Art.buttonFace;
                    Slice(rect, face ? face : Art.buttonFace);
                    if (enabled && !down && !chosen && Art.buttonHover && amount > 0)
                    {
                        Color original = GUI.color;
                        GUI.color = new Color(1,1,1,amount);
                        Slice(rect, Art.buttonHover);
                        GUI.color = original;
                    }
                }
                else
                {
                    Paint(rect, Chestnut, 7);
                    Paint(Pad(rect,2), enabled ? Color.Lerp(chosen ? Glow : Trim, Cream, amount) : Color.gray, 6);
                    Paint(Pad(rect,4), !enabled ? Color.gray : down ? Chestnut : chosen ? Bronze : Forest, 4);
                }
                Sprite icon = label switch
                {
                    "Pausa" => Art.pauseIcon, "Histórico" => Art.historyIcon,
                    "Configurações" => Art.settingsIcon, "Continuar" => Art.continueIcon,
                    "Reiniciar partida" => Art.restartIcon, "Voltar ao menu" or "Voltar" => Art.backIcon,
                    _ => null
                };
                if (focus) Gem(rect.x + 15, rect.center.y, 3, Glow);
                int size = Mathf.RoundToInt(Mathf.Min(21,rect.height * .41f));
                if (icon && rect.width > Type(size,Cream).CalcSize(new GUIContent(label)).x + 82)
                {
                    float side = rect.height*.52f;
                    GUI.DrawTexture(new Rect(rect.x+22,rect.center.y-side/2,side,side),icon.texture,ScaleMode.ScaleToFit);
                    rect.xMin += side;
                }
                Text(new Rect(rect.x+1,rect.y+2,rect.width,rect.height),label,size,Chestnut);
                Text(rect, label, size, enabled ? Cream : Color.gray);
            }
            if (fire) InterfaceSound(label switch
            {
                "Histórico" => HistoryOpen ? HallCue.UI_Painel_Fechar : HallCue.UI_Painel_Abrir,
                "Pausa" or "Jogar" or "Como jogar" or "Configurações" => HallCue.UI_Painel_Abrir,
                "Continuar" => HallCue.UI_Painel_Fechar,
                "Cancelar" or "Voltar" or "Sair do tutorial" or "Voltar ao menu" => HallCue.UI_Cancelar,
                _ => HallCue.UI_Click
            });
            return fire;
        }

        private static float HudScale => Mathf.Min(Screen.height / 1080f, Screen.width / 1320f);
        private static Rect LogRect => new(Screen.width / HudScale - 393, 82, 373, 516);
        internal bool OverHistory(Vector2 pointer) => HistoryOpen && HudScale > 0 && LogRect.Contains(pointer / HudScale);

        private void DrawHistory(Rect viewport, ref Vector2 scroll)
        {
            if (Art.historyFrame)
            {
                Slice(viewport, Art.historyFrame);
                viewport = Pad(viewport, 10);
            }
            else Paint(viewport, new Color(0,0,0,.18f), 5);
            if (history.Count == 0) { Text(viewport, "Nenhuma jogada registrada.", 17, Cream, false); return; }
            viewport = Pad(viewport, 7);
            var style = Type(17, Cream, false, TextAnchor.MiddleLeft);
            float width = viewport.width - 23;
            float height = 0;
            float Row(string line) => Mathf.Max(36, style.CalcHeight(new GUIContent(line), width - 49) + 16);
            foreach (var line in history) height += Row(line);
            scroll.y = Mathf.Clamp(scroll.y, 0, Mathf.Max(0, height - viewport.height));
            if (height > viewport.height && Art.historyRail && Art.historyThumb)
            {
                var track = new Rect(viewport.xMax-19, viewport.y, 18, viewport.height);
                float size = Mathf.Max(28, track.height * viewport.height / height);
                float range = height - viewport.height;
                var thumb = new GUIStyle { fixedHeight = size };
                scroll.y = GUI.VerticalSlider(track,scroll.y,0,range,GUIStyle.none,thumb);
                Slice(track, Art.historyRail);
                Slice(new Rect(track.x,track.y+(track.height-size)*scroll.y/range,track.width,size), Art.historyThumb);
                viewport.width -= 22;
                scroll = GUI.BeginScrollView(viewport, scroll, new Rect(0,0,width,height), GUIStyle.none, GUIStyle.none);
            }
            else scroll = GUI.BeginScrollView(viewport, scroll, new Rect(0,0,width,height));
            float y = 0;
            for (int i = 0; i < history.Count; i++)
            {
                float h = Row(history[i]);
                if (y+h >= scroll.y && y <= scroll.y+viewport.height)
                {
                    if (i % 2 == 0) Paint(new Rect(0,y,width,h), new Color(1,1,1,.045f));
                    Text(new Rect(0,y,38,h), (i+1).ToString(), 15, Trim);
                    GUI.Label(new Rect(42,y,width-49,h), history[i], style);
                }
                y += h;
            }
            GUI.EndScrollView();
        }

        private void OnGUI()
        {
            if (!Art || HudScale <= 0) return;
            if (leaving) { Shade(reveal); return; }
            Navigate(Event.current);
            if (Event.current.type == EventType.Repaint) order.Clear();
            var matrix = GUI.matrix;
            if (page == Page.Lesson)
            {
                GUI.matrix = Matrix4x4.Scale(Vector3.one * HudScale);
                DrawLesson(Screen.width/HudScale,Screen.height/HudScale);
                GUI.matrix = matrix;
                return;
            }
            if (Playing)
            {
                DrawClock(PieceColor.Light);
                DrawClock(PieceColor.Dark);
                GUI.matrix = Matrix4x4.Scale(Vector3.one * HudScale);
                if (DrawButton(new Rect(20,16,186,52), "Pausa")) SetPage(Page.Pause);
                else if (DrawButton(new Rect(Screen.width/HudScale - 206,16,186,52), "Histórico", HistoryOpen))
                {
                    HistoryOpen = !HistoryOpen;
                    if (HistoryOpen) historyScroll.y = float.MaxValue;
                }
                if (Playing && HistoryOpen)
                {
                    Rect area = LogRect;
                    if (!Art.historyFrame) Panel(area, null);
                    DrawHistory(Art.historyFrame ? area : Pad(area,19), ref historyScroll);
                }
                if (Playing && mode != 2) GetComponent<RpgController>()?.DrawSkillButton(Screen.width/HudScale/2, Screen.height/HudScale);
                GUI.matrix = matrix;
                if (reveal > 0) Shade(reveal * .5f);
                return;
            }

            bool setup = page == Page.NewGame;
            bool backdrop = (!InMatch || setup || page == Page.ClockSetup) && Art.mainBackground;
            if (backdrop) GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Art.mainBackground.texture,ScaleMode.ScaleAndCrop);
            Shade((backdrop && page != Page.Settings ? 0 : .46f) + .48f * reveal);
            bool result = page == Page.Result;
            bool home = page == Page.Home;
            bool confirm = page == Page.Restart || page == Page.Leave;
            bool canQuit = !Application.isEditor && !Application.isMobilePlatform && Application.platform != RuntimePlatform.WebGLPlayer;
            float w = result ? 764 : setup ? 790 : home ? 478 : 434;
            float h = result ? 600 : setup ? 446 : home ? 356 :
                confirm ? 238 : page == Page.Pause ? 446 : page == Page.ClockSetup ? 525 : 410;
            float scale = Mathf.Min(1.5f, Screen.height / (h+56), Screen.width / (w+36));
            if (home && backdrop) scale = Mathf.Min(scale, Mathf.Max(.8f, Screen.width / 1152f));
            float x = (Screen.width/scale-w)/2, y = (Screen.height/scale-h)/2;
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            if (home && backdrop) x = Mathf.Max(8, Screen.width/scale*.215f-w/2);
            else Panel(new Rect(x,y,w,h), result ? (defeat ? Art.defeatPanel : Art.victoryPanel) :
                confirm ? Art.confirmationPanel : Art.pausePanel);
            string titleText = page switch
            {
                Page.ClockSetup => "Relógio da partida", Page.Home => "Xadrez RPG", Page.NewGame => "Novo jogo", Page.Result => verdict,
                Page.Settings => "Configurações", Page.Restart => "Reiniciar partida?",
                Page.Leave => "Abandonar partida?", _ => "Partida pausada"
            };
            int titleSize = home ? 46 : result ? 36 : 29;
            Text(new Rect(x+1,y+26,w,52), titleText, titleSize, Chestnut);
            Text(new Rect(x,y+24,w,52), titleText, titleSize, Cream);
            Paint(new Rect(x+44,y+85,w-88,1), Bronze);
            Gem(x+w/2, y+85, 5, Trim);

            Rect Row(float top) => new(x+36,y+top,w-72,49);
            if (home)
            {
                if (DrawButton(Row(121), "Jogar", true)) SetPage(Page.NewGame);
                else if (DrawButton(Row(190), "Como jogar")) OpenLesson();
                else if (DrawButton(Row(259), "Configurações")) Settings();
            }
            else if (setup) DrawNewGame(x,y,w);
            else if (page == Page.ClockSetup) DrawTimeControl(x,y,w);
            else if (result)
            {
                Text(new Rect(x,y+99,w,32), reason, 21, Glow);
                Text(new Rect(x,y+140,w,28), "HISTÓRICO DA PARTIDA", 15, Trim);
                DrawHistory(new Rect(x+34,y+176,w-68,322), ref resultScroll);
                float step = (w-88)/3;
                Rect Option(int i) => new(x+50+i*step,y+510,step-12,49);
                if (DrawButton(Option(0), "Reiniciar", true)) Reload(mode);
                else if (DrawButton(Option(1), "Novo jogo"))
                {
                    proposed = RpgController.Difficulty;
                    proposedMode = mode;
                    SetPage(Page.NewGame);
                }
                else if (DrawButton(Option(2), "Voltar ao menu")) Reload(-1);
            }
            else if (page == Page.Pause)
            {
                if (DrawButton(Row(109), "Continuar", true)) SetPage(Page.Playing);
                else if (DrawButton(Row(170), "Como jogar")) OpenLesson();
                else if (DrawButton(Row(231), "Configurações")) Settings();
                else if (DrawButton(Row(292), "Reiniciar partida")) SetPage(Page.Restart);
                else if (DrawButton(Row(353), "Voltar ao menu")) SetPage(Page.Leave);
            }
            else if (page == Page.Settings)
            {
                Volume(Row(103), "Geral", "master", ref master);
                Volume(Row(172), "Música", "music", ref music);
                Volume(Row(241), "Efeitos", "effects", ref effects);
                if (canQuit && previous == Page.Home)
                {
                    if (DrawButton(new Rect(x+36,y+324,174,49), "Voltar")) SetPage(previous);
                    else if (DrawButton(new Rect(x+224,y+324,174,49), "Sair do jogo")) Application.Quit();
                }
                else if (DrawButton(Row(324), "Voltar")) SetPage(previous);
            }
            else
            {
                Text(new Rect(x,y+99,w,28), "O progresso desta partida será perdido.", 18, Cream, false);
                if (DrawButton(new Rect(x+36,y+151,174,49), "Cancelar")) SetPage(Page.Pause);
                else if (DrawButton(new Rect(x+224,y+151,174,49), "Confirmar", true)) Reload(page == Page.Restart ? mode : -1);
            }
            GUI.matrix = matrix;
        }

        private void DrawNewGame(float x, float y, float w)
        {
            float mid = x + w/2, col = w/2 - 70;
            Rect Left(float top) => new(x+46, y+top, col, 49);
            Rect Right(float top) => new(mid+24, y+top, col, 49);
            Paint(new Rect(mid,y+113,1,201), Bronze);
            Gem(mid, y+214, 4, Trim);
            Text(Left(95), "MODO DE JOGO", 16, Trim);
            for (int i = 0; i < 3; i++)
            {
                var row = Left(141+i*60);
                string name = i == 0 ? "Contra o bot" : i == 1 ? "RPG local" : "Xadrez clássico local";
                if (DrawButton(row, name, proposedMode == i)) proposedMode = i;
                if (proposedMode == i) Gem(row.x-8, row.center.y, 4, Glow);
            }

            bool bot = proposedMode == 0;
            if (bot)
            {
                Text(Right(95), "DIFICULDADE DO BOT", 16, Trim);
                float step = (col+5)/3;
                for (int i = 0; i < 3; i++)
                {
                    string label = i == 0 ? "Fácil" : i == 1 ? "Médio" : "Difícil";
                    var option = new Rect(mid+24+i*step, y+141, step-5, 46);
                    if (DrawButton(option,label,(int)proposed == i)) proposed = (RpgDifficulty)i;
                    if ((int)proposed == i) Gem(option.center.x,option.yMax+2,4,Glow);
                }
            }
            Text(Right(bot ? 204 : 147), "RELÓGIO", 16, Trim);
            if (DrawButton(Right(bot ? 250 : 193), selectedClock.ToString())) OpenTimeControl();
            Paint(new Rect(x+46,y+333,w-92,1), Bronze);
            if (DrawButton(Left(353), Clock == null ? "Voltar ao menu" : "Voltar ao resultado"))
                SetPage(Clock == null ? Page.Home : Page.Result);
            else if (DrawButton(Right(353), "Iniciar partida", true)) Choose(proposedMode);
        }

        private void Settings()
        {
            previous = page;
            SetPage(Page.Settings);
        }

        private void Choose(int choice)
        {
            RpgController.Difficulty = proposed;
            if (page == Page.NewGame && Clock != null) Reload(choice);
            else StartMatch(choice);
        }

        private void Reload(int choice)
        {
            if (leaving) return;
            nextClock = choice < 0 ? null : page == Page.NewGame ? selectedClock : matchClock;
            nextMode = choice;
            StartCoroutine(ChangeScene());
        }

        private void Volume(Rect row, string label, string key, ref float value)
        {
            Text(new Rect(row.x,row.y,row.width,25), label + "   " + Mathf.RoundToInt(value*100) + "%", 18, Cream);
            float updated = GUI.HorizontalSlider(new Rect(row.x,row.y+32,row.width,22), value, 0, 1);
            if (updated == value) return;
            value = updated;
            ApplyVolumes();
            PlayerPrefs.SetFloat("hall." + key, value);
        }
    }
}
