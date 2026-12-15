using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace AnimalHomes.EditorTools
{
    /// <summary>Measures the built UI against the layout tokens and writes AnimalHomesArt/layout_audit.txt.
    /// Checks: vertical gaps on the 8-pt scale, header clearance / bottom padding, column alignment,
    /// horizontal centring, touch targets >= 132, text fits its box.</summary>
    public static class LayoutAudit
    {
        const float HeaderClear = 192, BottomPad = 64, Col = 768, Touch = 132;
        static readonly HashSet<string> Frame = new HashSet<string> { "Face", "Header", "Title", "Close" };

        public static void Run()
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            var sb = new StringBuilder(); int fails = 0;
            void Bad(string m) { sb.AppendLine("  FAIL " + m); fails++; }
            void Ok(string m) => sb.AppendLine("  ok   " + m);
            var all = Resources.FindObjectsOfTypeAll<RectTransform>().Where(r => r.gameObject.scene.IsValid()).ToList();

            foreach (var card in all.Where(r => r.name == "Card" && r.parent && r.parent.name.EndsWith("Panel")))
            {
                sb.AppendLine($"[{card.parent.name}] {card.sizeDelta.x} x {card.sizeDelta.y}");
                float top = card.sizeDelta.y / 2f;
                var blocks = new List<(string n, float t, float b, float l, float r)>();
                foreach (RectTransform c in card)
                {
                    if (Frame.Contains(c.name) || !c.gameObject.activeSelf) continue;
                    var p = c.anchoredPosition; var s = c.sizeDelta;
                    blocks.Add((c.name, p.y + s.y / 2f, p.y - s.y / 2f, p.x - s.x / 2f, p.x + s.x / 2f));
                }
                // blocks drawn inside another block (tiles inside their card) belong to that block
                blocks = blocks.Where(b => !blocks.Any(o => o.n != b.n && o.t >= b.t && o.b <= b.b && o.l <= b.l && o.r >= b.r && (o.t - o.b) > (b.t - b.b))).ToList();
                // rows: blocks sharing the same vertical span
                var rows = blocks.GroupBy(b => (Mathf.Round(b.t), Mathf.Round(b.b))).OrderByDescending(g => g.Key.Item1).ToList();
                float first = rows.First().Key.Item1, last = rows.Last().Key.Item2;
                if (Mathf.Abs(top - first - HeaderClear) < 0.6f) Ok($"header clearance {top - first}"); else Bad($"header clearance {top - first} (want {HeaderClear})");
                if (Mathf.Abs(last + top - BottomPad) < 0.6f) Ok($"bottom padding {last + top}"); else Bad($"bottom padding {last + top} (want {BottomPad})");
                for (int i = 0; i < rows.Count; i++)
                {
                    var g = rows[i]; var names = string.Join("+", g.Select(b => b.n));
                    float l = g.Min(b => b.l), r = g.Max(b => b.r);
                    // row must span the column (or be a centred narrower block); centred within 0.5
                    if (Mathf.Abs(l + r) > 0.6f) Bad($"{names} not centred (l {l} r {r})");
                    else if (Mathf.Abs(r - l - Col) > 0.6f && g.Count() > 1) Bad($"{names} width {r - l} != column {Col}");
                    else Ok($"{names} y {g.Key.Item1}..{g.Key.Item2} x {l}..{r}");
                    if (i > 0)
                    {
                        float gap = rows[i - 1].Key.Item2 - g.Key.Item1;
                        if (gap < 0 || gap % 8 > 0.01f) Bad($"gap above {names} = {gap} (not on 8-pt scale)"); else Ok($"gap above {names} = {gap}");
                    }
                }
            }

            sb.AppendLine("[Touch targets]");
            foreach (var b in all.Select(r => r.GetComponent<Selectable>()).Where(x => x))
            {
                var s = ((RectTransform)b.transform).sizeDelta;
                if (s.x > 0 && s.y > 0 && (s.x < Touch || s.y < Touch)) Bad($"{Path(b.transform)} {s.x}x{s.y} < {Touch}");
            }
            sb.AppendLine("[Text fit]");
            foreach (var t in all.Select(r => r.GetComponent<TMP_Text>()).Where(x => x && !string.IsNullOrEmpty(x.text) && x.fontSize > 2))
            {
                if (t.enableAutoSizing) continue;
                var box = t.rectTransform.sizeDelta; if (box.x <= 0 || box.y <= 0) continue;
                var pref = t.GetPreferredValues(t.text, box.x, 0);
                var one = t.GetPreferredValues(t.text);
                bool wraps = t.textWrappingMode != TextWrappingModes.NoWrap;
                if ((!wraps && one.x > box.x + 1) || pref.y > box.y + 2) Bad($"{Path(t.transform)} '{t.text.Replace("\n", " / ")}' needs {one.x:0}x{pref.y:0}, box {box.x}x{box.y}");
            }
            sb.Insert(0, fails == 0 ? "LAYOUT AUDIT PASSED\n" : $"LAYOUT AUDIT: {fails} FAIL(S)\n");
            System.IO.File.WriteAllText("../AnimalHomesArt/layout_audit.txt", sb.ToString());
            Debug.Log("[LayoutAudit] " + (fails == 0 ? "passed" : fails + " fails"));
        }

        static string Path(Transform t) { var s = t.name; while (t.parent && !t.parent.name.StartsWith("Safe")) { t = t.parent; s = t.name + "/" + s; } return s; }
    }
}
