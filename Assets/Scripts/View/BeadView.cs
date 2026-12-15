using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AnimalHomes
{
    /// <summary>One pooled animal in the scene (pre-placed by SceneBuilder; only shown/hidden at runtime).</summary>
    public class BeadView : MonoBehaviour
    {
        public RectTransform rt;
        public Image body;
        public Image shadow;
        public Image link;       // short cord drawn up to the previous bead while dragging
        public Image lockIcon;  // tangle overlay (vines / seaweed / cable)
        public TMP_Text lockText;
        public GameObject mysteryMark;  // soft "?" over the sleeping cover

        [System.NonSerialized] public Bead bead;
        [System.NonSerialized] public Vector2 pos, prev; // verlet (board space)

        public void Show(Bead b, GameArt art, Board board, float size)
        {
            bead = b;
            gameObject.SetActive(true);
            rt.sizeDelta = new Vector2(size, size);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            Refresh(art, board);
            // the short rope drawn between dragged animals: same plain rope as the world's ropes, same width
            float w = StringView.RopeWidth(size);
            link.sprite = art.W(art.ropes);
            link.pixelsPerUnitMultiplier = link.sprite ? link.sprite.rect.width / w : 1f;
            link.rectTransform.sizeDelta = new Vector2(w, link.rectTransform.sizeDelta.y);
            SetLink(false, Vector2.zero);
        }

        public void Refresh(GameArt art, Board board)
        {
            body.sprite = bead.hidden ? art.W(art.sleepCover) : art.Animal(bead.color);
            lockIcon.sprite = art.W(art.tangle);
            if (mysteryMark) mysteryMark.SetActive(bead.hidden);
            bool locked = board != null && board.IsLocked(bead);
            lockIcon.gameObject.SetActive(locked);
            lockText.gameObject.SetActive(locked);
            if (locked) lockText.text = (bead.lockNeed - board.setsMade).ToString();
            body.color = locked ? new Color(.86f, .84f, .82f) : Color.white;
        }

        /// <summary>Points the link cord from this bead up to <paramref name="toLocal"/> (in this bead's parent space).</summary>
        public void SetLink(bool on, Vector2 toLocal)
        {
            link.gameObject.SetActive(on);
            if (!on) return;
            var d = toLocal - rt.anchoredPosition;
            var lr = link.rectTransform;
            lr.sizeDelta = new Vector2(lr.sizeDelta.x, d.magnitude);
            lr.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
