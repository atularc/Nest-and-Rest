using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AnimalHomes
{
    /// <summary>On/off toggle row in Settings.</summary>
    public class ToggleRow : MonoBehaviour
    {
        public Button button;
        public Image pill;
        public RectTransform knob;
        public TMP_Text state;
        public Sprite onSprite, offSprite;     // Grill Sort style tiles (mint on / grey off)

        public void Set(bool on)
        {
            if (onSprite) { pill.sprite = on ? onSprite : offSprite; pill.color = Color.white; }
            else pill.color = on ? Palette.Valid : Palette.Disabled;
            if (knob) knob.anchoredPosition = new Vector2(on ? 30f : -30f, 0);
            state.text = Loc.T(on ? "on" : "off");
        }
    }
}
