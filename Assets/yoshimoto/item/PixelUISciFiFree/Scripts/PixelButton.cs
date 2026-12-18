using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HeyHeyThere.PixelUISciFiFree
{
    /// <summary>
    /// A Button as the kit's theme draws one: Sprite Swap for its frame, and per state the label's and
    /// icon's colours and the content's padding (a pressed button's content sits lower). A selected
    /// button shows its focus frame, if its style has one, and the focus colours: a menu line's pointer. <see cref="on"/> holds the pressed look: a toggle button.
    /// </summary>
    public class PixelButton : Button
    {
        public TMP_Text label;
        public Image icon;
        public Graphic focus;
        public Color textNormal = Color.white, textHover = Color.white, textFocus = Color.white, textPressed = Color.white, textDisabled = Color.gray;
        public Color iconNormal = Color.white, iconHover = Color.white, iconFocus = Color.white, iconPressed = Color.white, iconDisabled = Color.gray;
        public RectOffset padding = new RectOffset(), pressedPadding = new RectOffset();
        [SerializeField] bool isOn;

        /// <summary>The label's text; an empty one hides the label, for an icon alone.</summary>
        public string text
        {
            get => label.text;
            set
            {
                label.text = value;
                label.gameObject.SetActive(!string.IsNullOrEmpty(value));
            }
        }

        public bool on
        {
            get => isOn;
            set
            {
                isOn = value;
                Refresh();
            }
        }

        /// <summary>Shows the icon, or hides it for null.</summary>
        public void SetIcon(Sprite sprite)
        {
            icon.sprite = sprite;
            icon.gameObject.SetActive(sprite != null);
        }

        /// <summary>Draws the current state again, after its colours or sprites changed.</summary>
        public void Refresh() => DoStateTransition(currentSelectionState, true);

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            if (isOn && state != SelectionState.Disabled)
                state = SelectionState.Pressed;
            base.DoStateTransition(state, instant);
            if (targetGraphic is Image frame && frame.sprite == null)  // an empty normal style: a frame only where the state has one
                frame.color = frame.overrideSprite != null ? Color.white : Color.clear;
            bool pressed = state == SelectionState.Pressed, hover = state == SelectionState.Highlighted, off = state == SelectionState.Disabled;
            bool focused = state == SelectionState.Selected;
            if (label != null)
                label.color = off ? textDisabled : pressed ? textPressed : hover ? textHover : focused ? textFocus : textNormal;
            if (icon != null)
                icon.color = off ? iconDisabled : pressed ? iconPressed : hover ? iconHover : focused ? iconFocus : iconNormal;
            if (focus != null)  // an empty focus style has no frame: an Image without a sprite would fill white
                focus.enabled = currentSelectionState == SelectionState.Selected && !(focus is Image f && f.sprite == null);
            if (TryGetComponent(out HorizontalLayoutGroup layout))
            {
                var want = pressed ? pressedPadding : padding;
                var now = layout.padding;
                if (now.left != want.left || now.top != want.top || now.right != want.right || now.bottom != want.bottom)
                    layout.padding = new RectOffset(want.left, want.right, want.top, want.bottom);
            }
        }
    }
}
