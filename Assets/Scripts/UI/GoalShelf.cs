using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AnimalHomes
{
    /// <summary>Goal shelf: counter (0/N) and up to 10 mini home icons that fill as families go home. All pre-placed.</summary>
    public class GoalShelf : MonoBehaviour
    {
        public TMP_Text counter;
        public Image[] slots = new Image[10];
        public Image[] faces = new Image[10];   // tiny happy face shown in a filled home
        static readonly Color Empty = new Color(0.55f, 0.5f, 0.46f, 0.45f);
        int total, filled;

        public void Show(int families, GameArt art)
        {
            total = Mathf.Clamp(families, 1, slots.Length); filled = 0;
            float w = ((RectTransform)transform).rect.width - 260f;
            float step = Mathf.Min(86f, w / total);
            for (int i = 0; i < slots.Length; i++)
            {
                bool on = i < total;
                slots[i].gameObject.SetActive(on);
                if (!on) continue;
                slots[i].sprite = art.W(art.homes);
                slots[i].color = Empty;
                slots[i].rectTransform.anchoredPosition = new Vector2(110f + (i - (total - 1) * 0.5f) * step, 0);
                slots[i].transform.localScale = Vector3.one;
                faces[i].gameObject.SetActive(false);
            }
            counter.text = $"0/{total}";
        }

        public RectTransform NextSlot => slots[Mathf.Min(filled, total - 1)].rectTransform;

        public IEnumerator Fill(int species, GameArt art)
        {
            if (filled >= total) yield break;
            int i = filled++;
            slots[i].color = Color.white;
            faces[i].sprite = art.Happy(species);
            faces[i].gameObject.SetActive(true);
            counter.text = $"{filled}/{total}";
            yield return Tween.Pulse(slots[i].transform, 0.25f, 0.3f);
        }
    }
}
