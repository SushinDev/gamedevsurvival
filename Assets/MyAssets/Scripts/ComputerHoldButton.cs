using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>
    /// A button for the computer screen that does something for as long as it is held down, like "Create Foundation".
    /// Something else reads IsHeld every frame. Moving the cursor off the button lets go of it.
    /// </summary>
    public class ComputerHoldButton : Selectable
    {
        /// <summary>True while the cursor is pressing this button.</summary>
        public bool IsHeld { get; private set; }

        /// <summary>True stops the hold loop while this is held, like when holding it does nothing any more.</summary>
        public bool Silenced { get; set; }

        public override void OnPointerDown(PointerEventData eventData)
        {
            base.OnPointerDown(eventData);
            if (IsInteractable()) IsHeld = true;
        }

        public override void OnPointerUp(PointerEventData eventData)
        {
            base.OnPointerUp(eventData);
            IsHeld = false;
        }

        public override void OnPointerExit(PointerEventData eventData)
        {
            base.OnPointerExit(eventData);
            IsHeld = false;
        }

        protected override void OnDisable()
        {
            IsHeld = false;
            base.OnDisable();
        }

        private void Update()
        {
            if (IsHeld && !IsInteractable()) IsHeld = false;
        }
    }
}
