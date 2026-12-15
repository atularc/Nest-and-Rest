using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AnimalHomes
{
    /// <summary>Round tool button with a count badge or an ad badge.</summary>
    public class ToolButton : MonoBehaviour
    {
        public UIButton button;
        public GameObject badge;
        public TMP_Text badgeText;
        public GameObject adBadge;

        public void Set(bool enabled, int freeCount, bool needsAd)
        {
            button.SetEnabled(enabled);
            badge.SetActive(enabled && freeCount > 0);
            if (freeCount > 0) badgeText.text = freeCount.ToString();
            adBadge.SetActive(enabled && freeCount <= 0 && needsAd);
        }
    }
}
