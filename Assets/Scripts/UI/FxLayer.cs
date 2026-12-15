using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace AnimalHomes
{
    /// <summary>Pre-placed pools of FX images (flying bracelets, coins, confetti, sparkles). Nothing is instantiated.</summary>
    public class FxLayer : MonoBehaviour
    {
        public RectTransform rect;
        public Image[] flyers;
        public Image[] coins;
        public Image[] confetti;
        public Image[] sparkles;
        public GameArt art;

        static Image Take(Image[] pool)
        {
            foreach (var i in pool) if (!i.gameObject.activeSelf) return i;
            return pool[0];
        }

        Vector2 Local(Vector3 world) => rect.InverseTransformPoint(world);

        /// <summary>
        /// A filled home leaves its rope for the goal shelf (reference video): lifts and grows to ~2x (0.3 s),
        /// then glides to the shelf slot shrinking to its size (0.7 s).
        /// </summary>
        public IEnumerator FlySet(Sprite sprite, Vector3 fromWorld, float startSize, Vector3 toWorld, float endSize, Sprite face = null)
        {
            var img = Take(flyers);
            img.sprite = sprite; img.preserveAspect = true;
            img.gameObject.SetActive(true);
            var faceImg = img.transform.childCount > 0 ? img.transform.GetChild(0).GetComponent<Image>() : null;
            if (faceImg) { faceImg.sprite = face; faceImg.gameObject.SetActive(face); }
            var rt = img.rectTransform;
            Vector2 a = Local(fromWorld), b = Local(toWorld);
            rt.anchoredPosition = a; rt.sizeDelta = new Vector2(startSize, startSize);
            rt.localScale = Vector3.one; rt.localRotation = Quaternion.identity;
            Vector2 lifted = a + Vector2.up * startSize * 0.6f;
            yield return Tween.Run(0.3f, t =>
            {
                rt.anchoredPosition = Vector2.LerpUnclamped(a, lifted, t);
                float s = Mathf.LerpUnclamped(startSize, startSize * 2f, t);
                rt.sizeDelta = new Vector2(s, s);
            }, Ease.OutBack);
            Sparkle(fromWorld, 2);
            yield return Tween.Run(0.7f, t =>
            {
                rt.anchoredPosition = Vector2.Lerp(lifted, b, t);
                float s = Mathf.Lerp(startSize * 2f, endSize, t);
                rt.sizeDelta = new Vector2(s, s);
            }, Ease.InOutCubic);
            img.gameObject.SetActive(false);
        }

        /// <summary>User 2026-12-15: the filled home ITSELF leaves the rope (not a copy). Same path and timing as FlySet,
        /// moving the real RectTransform through this layer; the caller puts it back on its rope afterwards.</summary>
        public IEnumerator FlyRect(RectTransform rt, Vector3 toWorld, float endSize)
        {
            float startSize = rt.rect.width * rt.lossyScale.x / rect.lossyScale.x;
            rt.SetParent(rect, true);
            rt.SetAsLastSibling();
            rt.localScale = Vector3.one; rt.localRotation = Quaternion.identity;
            Vector2 a = rt.anchoredPosition = Local(rt.position), b = Local(toWorld);
            rt.sizeDelta = new Vector2(startSize, startSize);
            Vector2 lifted = a + Vector2.up * startSize * 0.6f;
            yield return Tween.Run(0.3f, t =>
            {
                rt.anchoredPosition = Vector2.LerpUnclamped(a, lifted, t);
                float s = Mathf.LerpUnclamped(startSize, startSize * 2f, t);
                rt.sizeDelta = new Vector2(s, s);
            }, Ease.OutBack);
            Sparkle(rt.position, 2);
            yield return Tween.Run(0.7f, t =>
            {
                rt.anchoredPosition = Vector2.Lerp(lifted, b, t);
                float s = Mathf.Lerp(startSize * 2f, endSize, t);
                rt.sizeDelta = new Vector2(s, s);
            }, Ease.InOutCubic);
        }

        public void CoinBurst(Vector3 fromWorld, Vector3 toWorld, int count = 8, Action onArrive = null)
            => StartCoroutine(CoinRoutine(fromWorld, toWorld, count, onArrive));

        IEnumerator CoinRoutine(Vector3 fromWorld, Vector3 toWorld, int count, Action onArrive)
        {
            Vector2 a = Local(fromWorld), b = Local(toWorld);
            for (int i = 0; i < count; i++)
            {
                var img = Take(coins);
                StartCoroutine(OneCoin(img, a, b, i * 0.05f, i == count - 1 ? onArrive : null));
            }
            yield break;
        }

        IEnumerator OneCoin(Image img, Vector2 a, Vector2 b, float delay, Action onArrive)
        {
            img.gameObject.SetActive(true);
            var rt = img.rectTransform;
            rt.anchoredPosition = a; rt.localScale = Vector3.zero;
            var burst = a + UnityEngine.Random.insideUnitCircle * 120f + Vector2.up * 60f;
            yield return new WaitForSeconds(delay);
            yield return Tween.Run(0.25f, t => { rt.anchoredPosition = Vector2.Lerp(a, burst, t); rt.localScale = Vector3.one * t; });
            yield return Tween.Run(0.45f, t => rt.anchoredPosition = Vector2.Lerp(burst, b, t), Ease.InOutCubic);
            img.gameObject.SetActive(false);
            AudioService.I.Play(AudioService.I.art.tap, 1.6f, 0.4f);
            onArrive?.Invoke();
        }

        public void Sparkle(Vector3 world, int count)
        {
            if (GameController.ReducedMotion) return;
            var p = Local(world);
            for (int i = 0; i < count; i++) StartCoroutine(OneSparkle(Take(sparkles), p + UnityEngine.Random.insideUnitCircle * 50f, i * 0.06f));
        }

        IEnumerator OneSparkle(Image img, Vector2 p, float delay)
        {
            yield return new WaitForSeconds(delay);
            img.gameObject.SetActive(true);
            var rt = img.rectTransform; rt.anchoredPosition = p;
            yield return Tween.Run(0.5f, t => { rt.localScale = Vector3.one * Mathf.Sin(t * Mathf.PI) * 1.1f; rt.localRotation = Quaternion.Euler(0, 0, t * 90f); }, Ease.Linear);
            img.gameObject.SetActive(false);
        }

        public void Confetti()
        {
            if (GameController.ReducedMotion) return;
            float w = rect.rect.width, h = rect.rect.height;
            foreach (var img in confetti) StartCoroutine(OneConfetti(img, w, h));
        }

        IEnumerator OneConfetti(Image img, float w, float h)
        {
            yield return new WaitForSeconds(UnityEngine.Random.Range(0f, 0.4f));
            img.gameObject.SetActive(true);
            var pick = new[] { art.heart, art.sparkle, art.W(new[] { art.leaf, art.bubble, art.sparkle }) };
            img.sprite = pick[UnityEngine.Random.Range(0, pick.Length)];
            img.color = Color.white;
            var rt = img.rectTransform;
            var start = new Vector2(UnityEngine.Random.Range(-w * 0.5f, w * 0.5f), h * 0.5f + 40f);
            var vel = new Vector2(UnityEngine.Random.Range(-80f, 80f), UnityEngine.Random.Range(-500f, -300f));
            float spin = UnityEngine.Random.Range(-360f, 360f);
            float t = 0;
            rt.anchoredPosition = start;
            while (t < 2.2f && rt.anchoredPosition.y > -h * 0.5f - 40f)
            {
                t += Time.deltaTime;
                rt.anchoredPosition += (vel + new Vector2(Mathf.Sin(t * 4f + start.x) * 60f, 0)) * Time.deltaTime;
                rt.localRotation = Quaternion.Euler(0, 0, spin * t);
                yield return null;
            }
            img.gameObject.SetActive(false);
        }

        public void ClearAll()
        {
            StopAllCoroutines();
            foreach (var a in new[] { flyers, coins, confetti, sparkles }) foreach (var i in a) i.gameObject.SetActive(false);
        }
    }
}
