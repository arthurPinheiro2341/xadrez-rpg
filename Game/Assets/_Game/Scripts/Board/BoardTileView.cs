using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace XadrezRpg.Board
{
    [RequireComponent(typeof(Image))]
    public sealed class BoardTileView : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private BoardView board;
        [SerializeField] private BoardCoordinate coordinate;
        [SerializeField] private Image background;
        [SerializeField] private Text coordinateLabel;
        [SerializeField] private Color normalColor;
        [SerializeField] private Color selectedColor;
        private BoardIndicator indicator;
        private bool hovered;
        public TileHint Hint { get; private set; }

        public BoardCoordinate Coordinate => coordinate;
        public bool IsSelected => (Hint & TileHint.Selected) != 0;

        private void Awake()
        {
            if (board == null)
            {
                board = GetComponentInParent<BoardView>();
            }

            if (background == null)
            {
                background = GetComponent<Image>();
            }
        }

        public void Initialize(
            BoardView owner,
            BoardCoordinate boardCoordinate,
            Image tileBackground,
            Text label,
            Color tileColor,
            Color highlightColor)
        {
            board = owner;
            coordinate = boardCoordinate;
            background = tileBackground;
            coordinateLabel = label;
            normalColor = tileColor;
            selectedColor = highlightColor;

            if (coordinateLabel != null)
            {
                coordinateLabel.text = coordinate.ToString();
            }

            SetSelected(false);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && board &&
                board.PointerBlocked?.Invoke(eventData.position) != true) board.SelectTile(this);
        }

        public void OnPointerEnter(PointerEventData data) => Hover(true);
        public void OnPointerExit(PointerEventData data) => Hover(false);

        private void Hover(bool over)
        {
            hovered = over;
            if (indicator) indicator.Set(Hint, hovered);
            board?.Hover(coordinate, over);
        }

        public void SetSelected(bool selected) => SetHint(selected ? TileHint.Selected : TileHint.None);

        public void SetMoveHint(bool selected, bool legalMove, bool capture) =>
            SetHint(selected ? TileHint.Selected : capture ? TileHint.Attack : legalMove ? TileHint.Move : TileHint.None);

        public void SetHint(TileHint value)
        {
            Hint = value;
            if (background) background.color = normalColor;
            if (!indicator && value != TileHint.None)
            {
                var marker = new GameObject("Indicador", typeof(RectTransform), typeof(BoardIndicator));
                var rect = (RectTransform)marker.transform;
                rect.SetParent(transform, false);
                rect.SetAsFirstSibling();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                indicator = marker.GetComponent<BoardIndicator>();
                indicator.raycastTarget = false;
            }
            if (indicator) indicator.Set(value, hovered);
        }
    }
}
