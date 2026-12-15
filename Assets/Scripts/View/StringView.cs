using UnityEngine;
using UnityEngine.UI;

namespace AnimalHomes
{
    /// <summary>
    /// One pre-placed string slot: a pivot at the rack, a cotton cord, a knot at capacity, a green glow.
    /// Sway is a damped spring on the pivot rotation.
    /// </summary>
    public class StringView : MonoBehaviour
    {
        public RectTransform pivot;     // rotates for sway; beads at rest are its children
        public RectTransform cord;
        public RectTransform knot;
        public Image glow;
        public Image hitArea;           // transparent, for tap targeting
        public Image wrap;              // rope coils wound round the bar (does not sway)
        public Image home;              // the family home above this rope (hut / shell / UFO pod)
        public Image resident;          // happy family member shown in the doorway once the family is home

        [System.NonSerialized] public int index;
        [System.NonSerialized] public float beadSize, gap = 8f, top = 26f;
        float angle, vel;
        float glowT;
        bool glowOn;

        public Vector2 SlotLocal(int i) => new Vector2(0, -(top + i * (beadSize + gap) + beadSize * 0.5f));

        public void Configure(int capacity, float size, float step, float homeSize, float homeY, float barThick, GameArt art)
        {
            beadSize = size;
            gap = Mathf.Max(4f, step - size);
            float ropeW = RopeWidth(size);
            var cordImg = cord.GetComponent<Image>();
            cordImg.sprite = art.W(art.ropes);
            cordImg.pixelsPerUnitMultiplier = cordImg.sprite ? cordImg.sprite.rect.width / ropeW : 1f;   // one tile = rope width
            var k = knot.GetComponent<Image>(); k.sprite = art.W(art.knots);
            wrap.sprite = art.W(art.wraps);
            // AI clove hitch (rope only): rope = 27.09% of its width, pole centre 37.26% from its top
            float tw = ropeW / TieRopeFrac, th = wrap.sprite ? tw * wrap.sprite.rect.height / wrap.sprite.rect.width : tw;
            wrap.rectTransform.sizeDelta = new Vector2(tw, th);
            wrap.rectTransform.anchoredPosition = new Vector2(0, -(0.5f - TiePoleCentre) * th);   // knot centred on the pole
            top = (1f - TiePoleCentre) * th * 0.9f;                                              // first animal under the knot
            // homes are laid out by BoardView as one row (one per family still to come), not per rope
            float len = top + capacity * (size + gap);
            var w = size + 32f;
            ((RectTransform)transform).sizeDelta = new Vector2(w, 0);   // zero height: children hang from the top
            cord.sizeDelta = new Vector2(ropeW, len);
            cord.anchoredPosition = Vector2.zero;
            // AI knot: rope stub 54% of its width at the top, then the knot and a frayed tail (128 x 239)
            var ks = k.sprite; float kw = ropeW / 0.54f, kh = ks ? kw * ks.rect.height / ks.rect.width : kw;
            knot.sizeDelta = new Vector2(kw, kh);
            knot.anchoredPosition = new Vector2(0, -len - kh * 0.5f + ropeW * 0.8f);   // stub overlaps the rope end
            glow.rectTransform.sizeDelta = new Vector2(w + 10, len + 30);
            glow.rectTransform.anchoredPosition = new Vector2(0, -(len + 30) * 0.5f + 12);
            hitArea.rectTransform.sizeDelta = new Vector2(w + 24, len + 70);
            hitArea.rectTransform.anchoredPosition = new Vector2(0, -(len + 70) * 0.5f + 20);
            angle = vel = 0; pivot.localRotation = Quaternion.identity;
            SetGlow(false);
        }

        public const float TieRopeFrac = 0.2709f, TiePoleCentre = 0.3726f, TiePoleThick = 2.9136f;

        public static float RopeWidth(float beadSize) => Mathf.Max(10f, Mathf.Round(beadSize * 0.12f));   // thin cord, as the Color Streak reference

        public void Kick(float degrees) => vel += degrees * 10f;

        public void SetGlow(bool on) { glowOn = on; }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            // critically-under-damped spring: settles in ~0.8 s
            float k = 60f, c = 5.5f;
            vel += (-k * angle - c * vel) * dt;
            angle += vel * dt;
            if (GameController.ReducedMotion) angle = 0;
            pivot.localRotation = Quaternion.Euler(0, 0, angle);

            glowT = Mathf.MoveTowards(glowT, glowOn ? 1 : 0, dt * 10f);
            var c2 = glow.color; c2.a = glowT * 0.5f;   // steady pale column, as in the reference
            glow.color = c2;
            glow.enabled = glowT > 0.01f;
        }
    }
}
