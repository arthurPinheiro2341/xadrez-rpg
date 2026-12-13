using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using XadrezRpg.Board;
using XadrezRpg.Pieces;

namespace XadrezRpg.Combat
{
    public sealed partial class HallMenu
    {
        private readonly Dictionary<(PieceColor,PieceType),Sprite> originals = new();
        private RpgController lesson;
        private RectTransform lessonFrame;
        private Page lessonReturn;
        internal bool IsLesson(RpgController candidate) => page == Page.Lesson && candidate == lesson;

        private void CacheOriginalSprites(BoardView grid)
        {
            foreach (var piece in grid.GetComponentsInChildren<PieceView>(true))
                originals[(piece.Color,piece.Type)] = piece.Sprite;
        }

        private void OpenLesson()
        {
            if (page != Page.Home && page != Page.Pause && page != Page.Lesson) return;
            if (page == Page.Lesson) DestroyLesson();
            else lessonReturn = page;
            SetPage(Page.Lesson);
            // Only the frame is copied. The original Canvas and paused coroutines stay in place.
            var root = new GameObject("Treino", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            lessonFrame = Instantiate(frame, root.transform,false);
            lessonFrame.localRotation = Quaternion.identity;
            var grid = lessonFrame.GetComponentInChildren<BoardView>();
            foreach (var tile in grid.GetComponentsInChildren<BoardTileView>())
                tile.transform.localRotation = Quaternion.identity;
            void Retire(Component old)
            {
                old.gameObject.SetActive(false);
                Destroy(old.gameObject);
            }
            foreach (var piece in grid.GetComponentsInChildren<PieceView>(true)) Retire(piece);
            foreach (var marker in grid.GetComponentsInChildren<BoardIndicator>(true)) Retire(marker);
            var label = new GameObject("Estado do treino", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(root.transform,false);
            lesson = root.AddComponent<RpgController>();
            lesson.InitializeLesson(this,grid,label,Resources.Load<RpgBalance>("RpgBalance"),originals);
        }

        private void DestroyLesson()
        {
            StopDemoSound();
            if (!lesson) return;
            lesson.gameObject.SetActive(false);
            Destroy(lesson.gameObject);
            lesson = null;
            lessonFrame = null;
        }

        private void CloseLesson()
        {
            DestroyLesson();
            SetPage(lessonReturn);
        }

        private void DrawLesson(float width, float height)
        {
            if (!lesson) return;
            bool paused = lessonReturn == Page.Pause;
            if (DrawButton(new Rect(18,14,240,55), "Sair do tutorial"))
            {
                CloseLesson();
                return;
            }
            if (DrawButton(new Rect(width-238,14,220,55), "Recomeçar"))
            {
                OpenLesson();
                return;
            }

            bool last = lesson.LessonStage == RpgController.Stage.Finish;
            bool reading = lesson.LessonStage >= RpgController.Stage.Goal;
            float space = (width - lessonFrame.rect.width * lessonFrame.lossyScale.x / HudScale) / 2;
            float w = Mathf.Clamp(space - 34, 288, 410);
            float x = Mathf.Max(8,(space-w)/2);
            // Keep the left side free throughout the card exercise.
            if (lesson.LessonStage == RpgController.Stage.Evolve) x = width - x - w;
            float y = height * .263f;
            float h = last ? 462 : 358;
            Panel(new Rect(x,y,w,h), Art.pausePanel);
            Text(new Rect(x+19,y+32,w-38,48),lesson.LessonTitle,24,Glow);
            Paint(new Rect(x+36,y+88,w-72,2), Bronze);
            Text(new Rect(x+28,y+100,w-56,last ? 112 : 162), lesson.LessonText(selectedClock), 21, Cream,false);
            if (last)
            {
                if (DrawButton(new Rect(x+25,y+222,w-50,54), paused ? "Voltar à pausa" : "Jogar",true))
                {
                    CloseLesson();
                    if (!paused) SetPage(Page.NewGame);
                }
                else if (DrawButton(new Rect(x+25,y+287,w-50,54), "Repetir tutorial")) OpenLesson();
                else if (DrawButton(new Rect(x+25,y+352,w-50,54), "Voltar ao menu"))
                {
                    CloseLesson();
                    if (paused) SetPage(Page.Leave);
                }
                return;
            }
            if (reading)
            {
                if (DrawButton(new Rect(x+36,y+274,w-72,51),"Continuar",true)) lesson.NextLessonPage();
            }
            else
            {
                Text(new Rect(x+25,y+266,w-50,60),lesson.Retrying ? "Siga a indicação da etapa." : "Treino sem relógio",18,Trim);
                lesson.DrawSkillButton(width/2,height);
            }
        }
    }
}
