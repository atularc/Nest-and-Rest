using System;
using System.Collections;
using UnityEngine;

namespace AnimalHomes
{
    public static class Ease
    {
        public static float OutCubic(float t) => 1 - Mathf.Pow(1 - t, 3);
        public static float InOutCubic(float t) => t < .5f ? 4 * t * t * t : 1 - Mathf.Pow(-2 * t + 2, 3) / 2;
        public static float OutBack(float t) { const float c1 = 1.70158f, c3 = c1 + 1; return 1 + c3 * Mathf.Pow(t - 1, 3) + c1 * Mathf.Pow(t - 1, 2); }
        public static float InBack(float t) { const float c1 = 1.70158f, c3 = c1 + 1; return c3 * t * t * t - c1 * t * t; }
        public static float Linear(float t) => t;
    }

    /// <summary>Tiny coroutine tweens; no package needed.</summary>
    public static class Tween
    {
        public static IEnumerator Run(float duration, Action<float> step, Func<float, float> ease = null, float delay = 0f)
        {
            if (delay > 0) yield return new WaitForSeconds(delay);
            ease ??= Ease.OutCubic;
            float t = 0;
            while (t < duration)
            {
                step(ease(t / duration));
                t += Time.deltaTime;
                yield return null;
            }
            step(1f);
        }

        public static IEnumerator Move(RectTransform rt, Vector2 to, float duration, Func<float, float> ease = null, float delay = 0f)
        {
            if (delay > 0) yield return new WaitForSeconds(delay);
            var from = rt.anchoredPosition;
            yield return Run(duration, k => rt.anchoredPosition = Vector2.LerpUnclamped(from, to, k), ease);
        }

        public static IEnumerator Scale(Transform tr, Vector3 to, float duration, Func<float, float> ease = null, float delay = 0f)
        {
            if (delay > 0) yield return new WaitForSeconds(delay);
            var from = tr.localScale;
            yield return Run(duration, k => tr.localScale = Vector3.LerpUnclamped(from, to, k), ease);
        }

        public static IEnumerator Pulse(Transform tr, float amount, float duration)
        {
            var baseS = tr.localScale;
            yield return Run(duration, k => tr.localScale = baseS * (1 + Mathf.Sin(k * Mathf.PI) * amount), Ease.Linear);
            tr.localScale = baseS;
        }

        public static IEnumerator Fade(CanvasGroup g, float to, float duration)
        {
            float from = g.alpha;
            yield return Run(duration, k => g.alpha = Mathf.Lerp(from, to, k));
        }
    }
}
