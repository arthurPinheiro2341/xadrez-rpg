using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace XadrezRpg.Combat
{
    public sealed class PromotionSound : MonoBehaviour, IPointerEnterHandler, ISelectHandler
    {
        private HallMenu hall;
        private Button button;
        internal void Bind(HallMenu owner, Button control)
        {
            hall = owner;
            button = control;
            button.onClick.AddListener(() => { if (hall.Playing) hall.InterfaceSound(HallCue.UI_Click); });
        }
        private void Highlight()
        {
            if (hall && hall.Playing && button.IsInteractable()) hall.InterfaceSound(HallCue.UI_Hover);
        }
        public void OnPointerEnter(PointerEventData e) => Highlight();
        public void OnSelect(BaseEventData e) => Highlight();
    }
}
