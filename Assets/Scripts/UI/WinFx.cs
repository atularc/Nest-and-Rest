using UnityEngine;
using UnityEngine.UI;

namespace AnimalHomes
{
    /// <summary>Win screen life: rotating rays + pulsing glow behind the coin pile (Grill Sort WinPopup "Bubble"),
    /// twinkling sparkles around the coins and confetti falling over the whole screen while the popup is open.</summary>
    public class WinFx : MonoBehaviour
    {
        public RectTransform rays, glow;
        public Image[] sparkles;
        public Image[] confetti;
        public RectTransform area;       // full-screen rect the confetti falls through

        static readonly Color[] Party = {
            new Color32(0xFF, 0x5A, 0x6E, 255), new Color32(0xFF, 0xC8, 0x3D, 255), new Color32(0x3C, 0xC8, 0x73, 255),
            new Color32(0x4A, 0x90, 0xF7, 255), new Color32(0xB0, 0x6B, 0xF2, 255), new Color32(0xFF, 0x8A, 0x3D, 255) };

        Vector2[] vel; float[] spin, sparkT, sparkDur;

        void OnEnable()
        {
            if (confetti == null) return;
            vel = new Vector2[confetti.Length]; spin = new float[confetti.Length];
            for (int i = 0; i < confetti.Length; i++) Respawn(i, true);
            sparkT = new float[sparkles.Length]; sparkDur = new float[sparkles.Length];
            for (int i = 0; i < sparkles.Length; i++) NewSpark(i, Random.value);
        }

        void Respawn(int i, bool anywhere)
        {
            var r = confetti[i].rectTransform;
            float w = area.rect.width, h = area.rect.height;
            r.anchoredPosition = new Vector2(Random.Range(-w / 2f, w / 2f), anywhere ? Random.Range(-h / 2f, h / 2f + 200f) : h / 2f + Random.Range(40f, 300f));
            r.sizeDelta = Random.value < 0.5f ? new Vector2(18, 30) : new Vector2(22, 22);
            r.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
            confetti[i].color = Party[Random.Range(0, Party.Length)];
            vel[i] = new Vector2(Random.Range(-60f, 60f), -Random.Range(260f, 460f));
            spin[i] = Random.Range(-240f, 240f);
        }

        void NewSpark(int i, float t0)
        {
            var r = sparkles[i].rectTransform;
            float a = Random.Range(0f, Mathf.PI * 2f), d = Random.Range(150f, 330f);
            r.anchoredPosition = new Vector2(Mathf.Cos(a) * d, Mathf.Sin(a) * d * 0.75f);
            sparkDur[i] = Random.Range(0.7f, 1.3f); sparkT[i] = t0 * sparkDur[i];
            float s = Random.Range(40f, 76f); r.sizeDelta = new Vector2(s, s);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f);   // scaled: freezes while YouTube has the game paused
            bool calm = GameController.ReducedMotion;
            if (rays && !calm) rays.Rotate(0, 0, -18f * dt);
            if (glow) glow.localScale = Vector3.one * (1f + (calm ? 0f : Mathf.Sin(Time.time * 2.4f) * 0.06f));

            if (sparkles != null && sparkT != null)
                for (int i = 0; i < sparkles.Length; i++)
                {
                    sparkT[i] += dt;
                    float k = sparkT[i] / sparkDur[i];
                    if (k >= 1f) { NewSpark(i, 0f); k = 0f; }
                    float a = Mathf.Sin(k * Mathf.PI);
                    sparkles[i].color = new Color(1f, 0.95f, 0.7f, a);
                    sparkles[i].rectTransform.localScale = Vector3.one * (0.4f + 0.6f * a);
                    if (!calm) sparkles[i].rectTransform.Rotate(0, 0, 90f * dt);
                }

            if (confetti != null && vel != null && !calm)
            {
                float bottom = -area.rect.height / 2f - 60f;
                for (int i = 0; i < confetti.Length; i++)
                {
                    var r = confetti[i].rectTransform;
                    float sway = Mathf.Sin(Time.time * 3f + i) * 40f;
                    r.anchoredPosition += new Vector2(vel[i].x + sway, vel[i].y) * dt;
                    r.Rotate(0, 0, spin[i] * dt);
                    // flutter: squash the width like a turning paper strip
                    float f = Mathf.Abs(Mathf.Sin(Time.time * 5f + i * 0.7f));
                    r.localScale = new Vector3(0.35f + 0.65f * f, 1f, 1f);
                    if (r.anchoredPosition.y < bottom) Respawn(i, false);
                }
            }
        }
    }
}
