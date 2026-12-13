using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using XadrezRpg.Board;
using XadrezRpg.Pieces;

namespace XadrezRpg.Combat
{
    public sealed partial class RpgController
    {
        internal enum Stage { Move, Hit, Capture, Evolve, Skill, Goal, Time, Finish }
        private HallMenu lessonHost;
        private Stage lessonStage;
        private float retryUntil;
        private static readonly RpgEvolution[] TrainingHand = { RpgEvolution.Lancer };
        private static readonly BoardCoordinate StartPawn = new(4,1), Advance = new(4,2), Enemy = new(3,3);
        private BoardCoordinate SpearTarget => new(Enemy.File, Enemy.Rank + Mathf.Clamp(balance.lancerRange,1,2));
        private bool Demo => lessonHost != null;
        private bool Frozen => !Demo && Time.timeScale == 0;
        private bool CanInteract => !hall || (Demo ? hall.IsLesson(this) : hall.Playing);
        private bool CanOfferCards => !Demo || lessonStage == Stage.Evolve;
        private float Now => Demo ? Time.unscaledTime : Time.time;
        private object WaitSeconds(float seconds) => Demo ? new WaitForSecondsRealtime(seconds) : new WaitForSeconds(seconds);
        private IReadOnlyList<RpgEvolution> HandOptions(PieceType type) => Demo ? TrainingHand : RpgMatch.EvolutionOptions(type);
        private void Cue(HallCue id, float contact = 0, float gain = 1) => hall?.Sound(id, contact, gain, Demo);

        internal void InitializeLesson(HallMenu host, BoardView grid, Text label, RpgBalance config,
            Dictionary<(PieceColor,PieceType),Sprite> sprites)
        {
            lessonHost = host;
            foreach (var entry in sprites) standard[entry.Key] = entry.Value;
            Initialize(grid,label,config,false);
        }

        private void PrepareLesson()
        {
            // A real miniature position, with a scripted legal reply between exercises.
            var pawn = match.Units[StartPawn];
            var king = match.Units[new BoardCoordinate(4,0)];
            var otherKing = match.Units[new BoardCoordinate(4,7)];
            var defender = match.Units[new BoardCoordinate(3,6)];
            var dummy = match.Units[new BoardCoordinate(4,6)];
            match.Units.Clear();
            match.Units.Add(StartPawn,pawn);
            match.Units.Add(new BoardCoordinate(0,0),king);
            match.Units.Add(new BoardCoordinate(7,7),otherKing);
            king.CastleEligible = otherKing.CastleEligible = false;
            match.Units.Add(Enemy,defender);
            match.Units.Add(SpearTarget,dummy);
        }

        private BoardCoordinate Actor => lessonStage switch
        {
            Stage.Move => StartPawn,
            Stage.Hit or Stage.Capture => Advance,
            _ => Enemy
        };

        private BoardCoordinate Destination => lessonStage switch
        {
            Stage.Move => Advance, Stage.Skill => SpearTarget, _ => Enemy
        };

        private bool LessonAccepts(RpgAction action) => lessonStage <= Stage.Skill && lessonStage != Stage.Evolve &&
            action.From == Actor && action.To == Destination && action.Skill == (lessonStage == Stage.Skill);

        private void MarkLessonStart(Dictionary<BoardCoordinate,TileHint> marks)
        {
            marks.Clear();
            if (lessonStage <= Stage.Skill) marks[Actor] = TileHint.Selected;
        }

        private bool AllowLessonClick(BoardCoordinate at)
        {
            if (lessonStage <= Stage.Skill && (at == Actor ||
                (selected == Actor && at == Destination && aimed.ContainsKey(at)))) return true;
            if (pending.HasValue) CancelCard();
            retryUntil = Now + 1.5f;
            hall.InterfaceSound(HallCue.UI_Indisponivel);
            return false;
        }

        private void AdvanceLesson()
        {
            retryUntil = 0;
            if (match.Turn == PieceColor.Dark && lessonStage != Stage.Skill)
            {
                var corner = new BoardCoordinate(7,7);
                var next = new BoardCoordinate(6,7);
                bool right = match.Units.ContainsKey(corner);
                if (!match.Execute(new RpgAction(right ? corner : next, right ? next : corner)))
                    throw new System.InvalidOperationException("Resposta do tutorial indisponível.");
            }
            lessonStage++;
            if (lessonStage == Stage.Evolve)
                match.Coins[0] = Mathf.Max(match.Coins[0], balance.Cost(PieceType.Pawn,RpgEvolution.Lancer));
            Render();
        }

        internal Stage LessonStage => lessonStage;
        internal bool Retrying => Now < retryUntil;
        internal void NextLessonPage()
        {
            if (lessonStage == Stage.Goal || lessonStage == Stage.Time) lessonStage++;
        }

        internal string LessonTitle => lessonStage switch
        {
            Stage.Move => "1 / 5    Movimento", Stage.Hit or Stage.Capture => "2 / 5    Combate",
            Stage.Evolve => "3 / 5    Evolução", Stage.Skill => "4 / 5    Habilidade",
            Stage.Goal => "5 / 5    Objetivo", Stage.Time => "5 / 5    Relógio", _ => "Treino concluído"
        };

        internal string LessonText(TimeControl time)
        {
            int cost = balance.Cost(PieceType.Pawn,RpgEvolution.Lancer);
            return lessonStage switch
            {
                Stage.Move => !selected.HasValue ? "Clique no Peão claro com borda dourada. Os pontos indicam movimentos e os anéis indicam ataques." :
                    "Clique no ponto à frente do Peão. Neste treino, o Rei escuro responde sozinho.",
                Stage.Hit => "Selecione o Peão e ataque o inimigo com anel na diagonal. Observe a barra de vida e o retorno do atacante.",
                Stage.Capture => "O inimigo sobreviveu ao primeiro golpe. Ataque de novo para zerar a vida dele e ocupar a casa.",
                Stage.Evolve when !selected.HasValue => $"Cada lado recebe {balance.income} ouro no início do próprio turno, até {balance.maxGold}. Selecione seu Peão para ver a carta.",
                Stage.Evolve => $"Arraste o Lanceiro até o Peão ou clique na carta e depois nele. Por {cost} de ouro, a classe muda os atributos e libera uma habilidade.",
                Stage.Skill when !skill => "Passe o mouse no Lanceiro para consultar vida e descrição. Clique em Usar habilidade para ver o alcance.",
                Stage.Skill => "Os cantos marcam o alcance, mesmo sem inimigos. Clique no alvo com anel para usar a estocada.",
                Stage.Goal => "No RPG, elimine o Rei adversário para vencer. Algumas habilidades são automáticas, consulte as cartas e passe o mouse nas peças para ver os detalhes.",
                Stage.Time when time.Unlimited => "Você escolheu jogar sem limite de tempo. Para usar o relógio, escolha Com tempo antes de iniciar a partida.",
                Stage.Time => $"Na partida, cada lado tem {time.Minutes} min e perde se o próprio tempo acabar. Só o relógio de quem joga corre e cada turno concluído rende {time.Bonus} s.",
                _ => "Você já sabe mover, lutar e evoluir. Escolha como continuar."
            };
        }
    }
}
