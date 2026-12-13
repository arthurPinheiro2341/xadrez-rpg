using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using XadrezRpg.Board;
using XadrezRpg.Combat;
using XadrezRpg.Pieces;

namespace XadrezRpg.Turns
{
    public sealed class ChessGameController : MonoBehaviour
    {
        public static int RequestedMode;
        private XadrezRpg.Combat.HallMenu menu;
        [SerializeField] private XadrezRpg.Combat.RpgBalance rpgBalance;
        [SerializeField] private BoardView boardView;
        [SerializeField] private Text statusText;
        [SerializeField] private GameObject promotionPanel;
        [SerializeField] private Button queenPromotionButton;
        [SerializeField] private Button rookPromotionButton;
        [SerializeField] private Button bishopPromotionButton;
        [SerializeField] private Button knightPromotionButton;
        [SerializeField] private Button restartButton;

        private ChessGame game;
        private readonly Dictionary<BoardCoordinate, PieceView> pieceViews = new Dictionary<BoardCoordinate, PieceView>();
        private readonly Dictionary<(PieceColor Color, PieceType Type), Sprite> sprites =
            new Dictionary<(PieceColor Color, PieceType Type), Sprite>();

        private BoardCoordinate? selectedCoordinate;
        private IReadOnlyList<ChessMove> selectedMoves = Array.Empty<ChessMove>();
        private BoardCoordinate? pendingPromotionFrom;
        private BoardCoordinate? pendingPromotionTo;

        public ChessGame Game => game;

        public void Configure(
            BoardView board,
            Text status,
            GameObject promotion,
            Button queenButton,
            Button rookButton,
            Button bishopButton,
            Button knightButton,
            Button restart)
        {
            boardView = board;
            statusText = status;
            promotionPanel = promotion;
            queenPromotionButton = queenButton;
            rookPromotionButton = rookButton;
            bishopPromotionButton = bishopButton;
            knightPromotionButton = knightButton;
            restartButton = restart;
        }

        private void Start()
        {
            RectTransform statusRect = statusText.rectTransform;
            statusRect.anchorMin = statusRect.anchorMax = new Vector2(0.5f, 0);
            statusRect.anchoredPosition = new Vector2(0, 42);
            var title = boardView.GetComponentInParent<Canvas>().transform.Find("Title") as RectTransform;
            if (title)
            {
                title.anchorMin = title.anchorMax = new Vector2(0.5f, 1);
                title.anchoredPosition = new Vector2(0, -50);
            }
            menu = gameObject.AddComponent<XadrezRpg.Combat.HallMenu>();
            menu.Open(boardView.GetComponentInParent<Canvas>(), (RectTransform)boardView.transform.parent, BeginMatch);
        }

        private BoardVfx classicEffects;
        private RpgCombatPresentation presentation;
        private bool castling;

        private void LateUpdate()
        {
            if (presentation != null) presentation.FlightLayer.localScale = boardView.transform.parent.localScale;
            classicEffects?.Tick();
        }

        private void OnTimeout(PieceColor loser)
        {
            if (!game.LoseOnTime(loser)) return;
            pendingPromotionFrom = pendingPromotionTo = null;
            promotionPanel.SetActive(false);
            ClearSelection();
            UpdateStatus();
            menu.Sound(HallCue.Vitoria);
            menu.Record(statusText.text);
            menu.Finish(game.Winner, "Tempo esgotado");
        }

        private void BeginMatch(int mode)
        {
            RequestedMode = mode;
            if (mode != 2)
            {
                promotionPanel.SetActive(false);
                restartButton.gameObject.SetActive(false);
                var rpg = gameObject.AddComponent<XadrezRpg.Combat.RpgController>();
                rpg.Initialize(boardView, statusText, rpgBalance, RequestedMode == 0);
                return;
            }
            game = new ChessGame();
            if (!rpgBalance) rpgBalance = Resources.Load<RpgBalance>("RpgBalance");
            presentation = new RpgCombatPresentation(boardView, rpgBalance);
            menu.StartClock(rpgBalance, OnTimeout);
            classicEffects = new BoardVfx(boardView, boardView.transform.parent);
            RectTransform promotionRect = (RectTransform)promotionPanel.transform;
            promotionRect.anchorMin = promotionRect.anchorMax = new Vector2(0.5f, 0.5f);
            promotionRect.anchoredPosition = Vector2.zero;
            CacheInitialPieceViews();
            boardView.CanSelect = () => menu.Playing && game.Status == ChessGameStatus.Active && !castling && !pendingPromotionFrom.HasValue;
            boardView.SelectionChanged += OnBoardSelectionChanged;
            foreach (var button in new[] {queenPromotionButton,rookPromotionButton,bishopPromotionButton,knightPromotionButton})
            {
                button.gameObject.AddComponent<PromotionSound>().Bind(menu,button);
            }
            queenPromotionButton.onClick.AddListener(() => CompletePromotion(PieceType.Queen));
            rookPromotionButton.onClick.AddListener(() => CompletePromotion(PieceType.Rook));
            bishopPromotionButton.onClick.AddListener(() => CompletePromotion(PieceType.Bishop));
            knightPromotionButton.onClick.AddListener(() => CompletePromotion(PieceType.Knight));
            restartButton.gameObject.SetActive(false);
            promotionPanel.SetActive(false);
            ClearSelection();
            UpdateStatus();
        }

        private void OnDestroy()
        {
            classicEffects?.Dispose();
            presentation?.Dispose();
            if (boardView != null)
            {
                boardView.SelectionChanged -= OnBoardSelectionChanged;
                boardView.CanSelect = null;
            }
        }

        private void OnBoardSelectionChanged(BoardCoordinate coordinate)
        {
            if (!menu.Playing || castling || game.Status != ChessGameStatus.Active) return;
            if (pendingPromotionFrom.HasValue || game.Status != ChessGameStatus.Active)
            {
                RestoreMoveHints();
                return;
            }

            ChessPiece clickedPiece = game.GetPiece(coordinate);
            if (!selectedCoordinate.HasValue)
            {
                if (clickedPiece != null && clickedPiece.Color == game.CurrentTurn)
                {
                    SelectPiece(coordinate);
                }
                else
                {
                    ClearSelection();
                    UpdateStatus("Selecione uma peça do jogador da vez.");
                }

                return;
            }

            if (coordinate == selectedCoordinate.Value)
            {
                ClearSelection();
                UpdateStatus();
                return;
            }

            if (clickedPiece != null && clickedPiece.Color == game.CurrentTurn)
            {
                SelectPiece(coordinate);
                return;
            }

            ChessMove[] destinationMoves = selectedMoves.Where(move => move.To == coordinate).ToArray();
            if (destinationMoves.Length == 0)
            {
                RestoreMoveHints();
                UpdateStatus("Movimento inválido.");
                return;
            }

            if (destinationMoves.Any(move => move.Promotion.HasValue))
            {
                pendingPromotionFrom = selectedCoordinate;
                pendingPromotionTo = coordinate;
                promotionPanel.SetActive(true);
                UpdateStatus("Escolha a peça da promoção.");
                return;
            }

            ExecuteMove(selectedCoordinate.Value, coordinate, PieceType.Queen);
        }

        private void SelectPiece(BoardCoordinate coordinate)
        {
            menu.Sound(HallCue.Peca_Selecionar);
            selectedCoordinate = coordinate;
            selectedMoves = game.GetLegalMovesFrom(coordinate);
            RestoreMoveHints();
            UpdateStatus(selectedMoves.Count > 0
                ? $"{PieceName(game.GetPiece(coordinate).Type)} selecionado."
                : "Esta peça não possui movimentos legais.");
        }

        private void RestoreMoveHints()
        {
            boardView.ShowMoveHints(
                selectedCoordinate,
                selectedMoves.Select(move => move.To),
                selectedMoves.Where(move => move.IsCapture).Select(move => move.To));
        }

        private void ClearSelection()
        {
            selectedCoordinate = null;
            selectedMoves = Array.Empty<ChessMove>();
            boardView.ClearMoveHints();
        }

        private void CompletePromotion(PieceType pieceType)
        {
            if (!menu.Playing || game.Status != ChessGameStatus.Active || !pendingPromotionFrom.HasValue || !pendingPromotionTo.HasValue)
            {
                return;
            }

            BoardCoordinate from = pendingPromotionFrom.Value;
            BoardCoordinate to = pendingPromotionTo.Value;
            pendingPromotionFrom = null;
            pendingPromotionTo = null;
            promotionPanel.SetActive(false);
            ExecuteMove(from, to, pieceType);
        }

        private void ExecuteMove(BoardCoordinate from, BoardCoordinate to, PieceType promotion)
        {
            if (!menu.BeginResolution(game.CurrentTurn)) return;
            if (!game.TryMove(from, to, promotion, out ChessMove executedMove))
            {
                menu.EndResolution(game.CurrentTurn);
                RestoreMoveHints();
                UpdateStatus("Movimento inválido.");
                return;
            }

            string side = pieceViews[from].Color == PieceColor.Light ? "Claras" : "Escuras";
            string action = executedMove.IsCastle ? (to.File == 6 ? "roque pequeno" : "roque grande")
                : executedMove.IsEnPassant ? "captura en passant"
                : PieceName(pieceViews[from].Type) + (executedMove.IsCapture ? " capturou" : " moveu");
            string promoted = executedMove.Promotion.HasValue ? $" (promoção a {PieceName(executedMove.Promotion.Value)})" : "";
            menu.Record($"{side}: {action} {from} → {to}{promoted}.");
            if (executedMove.IsCastle)
            {
                StartCoroutine(AnimateCastle(from, to));
                return;
            }
            PieceView movingView = pieceViews[from];
            BoardCoordinate capturedCoordinate = executedMove.IsEnPassant
                ? new BoardCoordinate(to.File, from.Rank)
                : to;
            if (pieceViews.TryGetValue(capturedCoordinate, out PieceView capturedView))
            {
                pieceViews.Remove(capturedCoordinate);
                capturedView.gameObject.SetActive(false);
                Destroy(capturedView.gameObject);
            }

            pieceViews.Remove(from);
            MoveView(movingView, to, game.GetPiece(to).Type);
            pieceViews[to] = movingView;
            menu.Sound(executedMove.IsCapture ? HallCue.Ataque_Comum : HallCue.Peca_Pouso);
            if (executedMove.IsCapture)
                classicEffects.Play(BoardEffect.Impacto_Fisico, capturedCoordinate, atImpact: true);
            classicEffects.Play(BoardEffect.Pouso_Poeira, to, atImpact: true);


            ClearSelection();
            UpdateStatus();
            EndMove();
        }

        private void EndMove()
        {
            menu.EndResolution(game.CurrentTurn, game.Status != ChessGameStatus.Active);
            if (game.Status == ChessGameStatus.Active) return;
            if (game.Status == ChessGameStatus.Checkmate) menu.Sound(HallCue.Vitoria);
            menu.Finish(game.Winner, game.Status == ChessGameStatus.Stalemate ? "Afogamento" : "Xeque-mate");
        }

        private IEnumerator AnimateCastle(BoardCoordinate from, BoardCoordinate to)
        {
            castling = true;
            ClearSelection();
            var (corner, crossing) = RpgMatch.CastleRook(from, to);
            var king = pieceViews[from];
            var rook = pieceViews[corner];
            yield return presentation.Castle(boardView, king, rook, to, crossing);
            pieceViews.Remove(from);
            pieceViews.Remove(corner);
            pieceViews[to] = king;
            pieceViews[crossing] = rook;
            classicEffects.Play(BoardEffect.Pouso_Poeira, to, atImpact: true);
            classicEffects.Play(BoardEffect.Pouso_Poeira, crossing, atImpact: true);
            menu.Sound(HallCue.Peca_Pouso);
            castling = false;
            UpdateStatus();
            EndMove();
        }

        private void MoveView(PieceView view, BoardCoordinate destination, PieceType type)
        {
            if (!boardView.TryGetTile(destination, out BoardTileView tile))
            {
                throw new InvalidOperationException($"Missing board tile {destination}.");
            }

            PieceColor color = view.Color;
            view.Initialize(type, color, destination, sprites[(color, type)]);
            view.PlaceOn(tile);
        }

        private void RestartGame()
        {
            pendingPromotionFrom = null;
            pendingPromotionTo = null;
            promotionPanel.SetActive(false);
            game.Reset();

            foreach (PieceView view in pieceViews.Values)
            {
                if (view != null)
                {
                    view.gameObject.SetActive(false);
                    Destroy(view.gameObject);
                }
            }

            pieceViews.Clear();
            foreach ((BoardCoordinate coordinate, ChessPiece piece) in game.GetPieces())
            {
                if (!boardView.TryGetTile(coordinate, out BoardTileView tile))
                {
                    continue;
                }

                PieceView view = PieceView.Create(tile, piece.Type, piece.Color, coordinate, sprites[(piece.Color, piece.Type)]);
                pieceViews.Add(coordinate, view);
            }

            ClearSelection();
            UpdateStatus();
        }

        private void CacheInitialPieceViews()
        {
            pieceViews.Clear();
            PieceView[] views = boardView.GetComponentsInChildren<PieceView>(true);
            foreach (PieceView view in views)
            {
                pieceViews[view.Coordinate] = view;
                sprites[(view.Color, view.Type)] = view.Sprite;
            }

            if (sprites.Count != 12)
            {
                Debug.LogError($"Expected 12 standard piece sprites, found {sprites.Count}.");
            }
        }

        private void UpdateStatus(string temporaryMessage = null)
        {
            if (statusText == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(temporaryMessage))
            {
                statusText.text = temporaryMessage;
                return;
            }

            switch (game.Status)
            {
                case ChessGameStatus.Timeout:
                    statusText.text = $"Tempo esgotado! As {ColorName(game.Winner.Value)} venceram.";
                    break;
                case ChessGameStatus.Checkmate:
                    statusText.text = $"Xeque-mate! {ColorName(game.Winner.Value)} venceram.";
                    break;
                case ChessGameStatus.Stalemate:
                    statusText.text = "Empate por afogamento.";
                    break;
                default:
                    string check = game.IsInCheck(game.CurrentTurn) ? " — xeque!" : string.Empty;
                    statusText.text = $"Vez das {ColorName(game.CurrentTurn)}{check}";
                    break;
            }
        }

        private static string ColorName(PieceColor color)
        {
            return color == PieceColor.Light ? "peças claras" : "peças escuras";
        }

        private static string PieceName(PieceType type)
        {
            switch (type)
            {
                case PieceType.Pawn: return "Peão";
                case PieceType.Rook: return "Torre";
                case PieceType.Knight: return "Cavalo";
                case PieceType.Bishop: return "Bispo";
                case PieceType.Queen: return "Rainha";
                case PieceType.King: return "Rei";
                default: return type.ToString();
            }
        }
    }
}
