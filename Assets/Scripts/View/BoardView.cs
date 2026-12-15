using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AnimalHomes
{
    /// <summary>
    /// Shows the Board using pre-placed racks, string slots and a pooled set of beads (all authored in the scene).
    /// Handles drag (with Verlet rope), tap fallback and all move animations.
    /// </summary>
    public class BoardView : MonoBehaviour
    {
        public RectTransform boardRect;
        public RectTransform[] racks = new RectTransform[2];
        public StringView[] strings = new StringView[10];
        public BeadView[] pool = new BeadView[60];
        public RectTransform dragLayer;
        public Image hand;                // tutorial hand (fingertip = pivot), drawn over everything on the board
        public GameArt art;
        public GameController game;

        // physics constants from the design doc (per 60 fps frame)
        const float GravityPerSize = 0.045f, Damping = 0.90f, FollowEase = 0.55f, MaxSwing = 55f;
        const float DragThreshold = 8f;

        public float BeadSize { get; private set; }
        Board board;
        readonly List<BeadView>[] grid = new List<BeadView>[10];
        int rows, perRow;
        float spacing, rowH;

        // input state
        bool pointerDown, dragging;
        Vector2 downPos;
        int grabS = -1, grabK = -1;
        int selS = -1, selK = -1;        // tap-selected group
        int hoverT = -1;
        readonly List<BeadView> group = new List<BeadView>();
        Coroutine hintRoutine;
        /// <summary>Guided tutorial step: only this move is allowed until it is made (Move.None = free play).</summary>
        [System.NonSerialized] public Move guide = Move.None;
        /// <summary>Time of the player's last touch (tutorial idle hint).</summary>
        [System.NonSerialized] public float lastInput;
        public bool HintShowing => hintRoutine != null;
        bool locked;                      // during animations

        public bool Busy => locked || dragging;

        /// <summary>Families in this level (goal shelf total). The bottom row shows one home per family still to come.</summary>
        [System.NonSerialized] public int families;
        readonly List<Image> homes = new List<Image>();     // homes on the ground, left to right
        float homeSizeMax, homeRowY;

        void Awake() { for (int i = 0; i < grid.Length; i++) grid[i] = new List<BeadView>(); }

        // ------------------------------------------------------------------ build / layout
        public void Build(Board b)
        {
            board = b;
            StopHint();
            ClearSelection();
            foreach (var bv in pool) { bv.transform.SetParent(dragLayer, false); bv.Hide(); }
            foreach (var g in grid) g.Clear();
            Layout();
            int p = 0;
            for (int s = 0; s < b.Count; s++)
                for (int i = 0; i < b.strings[s].Count; i++)
                {
                    var bv = pool[p++];
                    bv.transform.SetParent(strings[s].pivot, false);
                    bv.Show(b.strings[s][i], art, b, BeadSize);
                    bv.rt.anchoredPosition = strings[s].SlotLocal(i);
                    grid[s].Add(bv);
                }
        }

        /// <summary>
        /// Sort Streak proportions (doc "Screen layout"): one row; side margin 7%, rope spacing 15%,
        /// item 10.5% (never below 8%), vertical step 8% of screen height, home row above the rack.
        /// boardRect spans 25%..74% of the screen height: homes 25-30%, rack 30-32%, ropes 32-74%.
        /// </summary>
        // plain AI poles (wood / driftwood / metal pipe): body centre and thickness as fractions of the sprite height, top = 0
        // (AnimalHomesArt/tools/rope_tie_from_ai.py prints them)
        static readonly float[] BarCentre = { 0.494f, 0.516f, 0.496f };
        static readonly float[] BarThick = { 0.922f, 0.766f, 0.770f };

        public void Layout()
        {
            int n = board.Count;
            float W = boardRect.rect.width, H = boardRect.rect.height;
            float screenH = H * 1920f / 1330f;                                 // play area is 1330 of 1920 px
            spacing = Mathf.Min(W * 0.15f, W * 0.86f / n);
            BeadSize = Mathf.Floor(Mathf.Clamp(spacing * 0.92f, W * 0.08f, W * 0.135f));
            // reference layout: rack bar across the top, ropes hang down, homes stand on the ground at the bottom
            float rackY = H * 0.5f - screenH * 0.04f;
            float homeSize = Mathf.Min(W * 0.2f, spacing * 0.98f);
            float homeCentre = -H * 0.5f + homeSize * 0.55f + 10f;
            int cap = board.capacity;
            float avail = (rackY - 20f) - (homeCentre + homeSize * 0.5f) - 30f;
            float step = Mathf.Min(screenH * 0.08f, avail / (cap + 0.2f));

            racks[0].gameObject.SetActive(true);
            racks[0].GetComponent<Image>().sprite = art.W(art.racks);
            float rackW = Mathf.Min(W, n * spacing + BeadSize * 0.9f);
            var rs = art.W(art.racks);
            // pole as thick as in the AI tie render: 2.91 rope widths, so the knot wraps it exactly
            int wi0 = Mathf.Clamp(art.world, 0, 2);
            float rackH = StringView.RopeWidth(BeadSize) * StringView.TiePoleThick / BarThick[wi0];
            racks[0].sizeDelta = new Vector2(rackW, rackH);
            var rackImg = racks[0].GetComponent<Image>();
            if (rs) rackImg.pixelsPerUnitMultiplier = rs.rect.height / rackH;   // sliced: ends scale with the pole's height
            racks[0].anchoredPosition = new Vector2(0, rackY);
            if (racks.Length > 1 && racks[1]) racks[1].gameObject.SetActive(false);
            // ropes hang from the middle of the bar itself (measured on each rack sprite), wrapped round it
            int wi = Mathf.Clamp(art.world, 0, 2);
            float barY = rackY + rackH * (0.5f - BarCentre[wi]);
            float barThick = rackH * BarThick[wi];
            homeSizeMax = homeSize; homeRowY = homeCentre;
            LayoutHomes(false);
            rows = 1; perRow = n; rowH = H;

            for (int i = 0; i < strings.Length; i++)
            {
                var sv = strings[i];
                bool on = i < n;
                sv.gameObject.SetActive(on);
                if (!on) continue;
                sv.index = i;
                sv.Configure(cap, BeadSize, step, homeSize, 0f, barThick, art);
                ((RectTransform)sv.transform).anchoredPosition = new Vector2((i - (n - 1) * 0.5f) * spacing, barY);
                if (grid[i] != null)
                    for (int k = 0; k < grid[i].Count; k++)
                    {
                        grid[i][k].rt.sizeDelta = new Vector2(BeadSize, BeadSize);
                        grid[i][k].rt.anchoredPosition = sv.SlotLocal(k);
                    }
            }
        }

        // ------------------------------------------------------------------ homes row
        // User 2026-12-15: a filled home flies up to the goal shelf and NO new home appears; the homes left slide
        // together so the row stays evenly spaced. Homes = the strings' home images, re-parented to the board.
        void LayoutHomes(bool animate)
        {
            int left = Mathf.Clamp(families - board.setsMade, 0, strings.Length);
            if (!animate)
            {
                homes.Clear();
                for (int i = 0; i < strings.Length; i++)
                {
                    var h = strings[i].home; var rt = h.rectTransform;
                    if (rt.parent != boardRect) rt.SetParent(boardRect, false);
                    rt.SetSiblingIndex(1);                       // behind the ropes and animals, over the pole
                    rt.localRotation = Quaternion.identity; rt.localScale = Vector3.one;
                    h.sprite = art.W(art.homes);
                    strings[i].resident.gameObject.SetActive(false);
                    bool on = i < left;
                    h.gameObject.SetActive(on);
                    if (on) homes.Add(h);
                }
            }
            float W = boardRect.rect.width;
            int n = homes.Count; if (n == 0) return;
            float step = Mathf.Min(spacing, W * 0.94f / n);
            float size = Mathf.Min(homeSizeMax, step * 0.98f);
            for (int i = 0; i < n; i++)
            {
                var rt = homes[i].rectTransform;
                var to = new Vector2((i - (n - 1) * 0.5f) * step, homeRowY);
                if (animate) StartCoroutine(SlideHome(rt, to, size));
                else { rt.anchoredPosition = to; rt.sizeDelta = new Vector2(size, size); }
            }
        }

        IEnumerator SlideHome(RectTransform rt, Vector2 to, float size)
        {
            Vector2 from = rt.anchoredPosition, s0 = rt.sizeDelta;
            yield return Tween.Run(0.35f, t =>
            {
                rt.anchoredPosition = Vector2.LerpUnclamped(from, to, t);
                rt.sizeDelta = Vector2.LerpUnclamped(s0, new Vector2(size, size), t);
            }, Ease.OutBack);
        }

        /// <summary>The empty home nearest to rope <paramref name="t"/> (families walk into the closest one).</summary>
        Image NearestHome(int t)
        {
            float x = ((RectTransform)strings[t].transform).anchoredPosition.x;
            Image best = null; float bd = float.MaxValue;
            foreach (var h in homes) { float d = Mathf.Abs(h.rectTransform.anchoredPosition.x - x); if (d < bd) { bd = d; best = h; } }
            return best;
        }

        public void RefreshAll()
        {
            foreach (var g in grid) foreach (var bv in g) bv.Refresh(art, board);
        }

        // ------------------------------------------------------------------ helpers
        Vector2 BoardPoint(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(boardRect, screen, null, out var p);
            return p;
        }

        Vector2 ToBoard(RectTransform t) => (Vector2)boardRect.InverseTransformPoint(t.position);
        Vector2 SlotBoard(int s, int i) => (Vector2)boardRect.InverseTransformPoint(strings[s].pivot.TransformPoint(strings[s].SlotLocal(i)));

        bool HitBead(Vector2 p, out int s, out int k)
        {
            float r = Mathf.Max(BeadSize * 0.62f, 60f);
            s = k = -1; float best = r * r;
            for (int i = 0; i < board.Count; i++)
                for (int j = 0; j < grid[i].Count; j++)
                {
                    float d = (ToBoard(grid[i][j].rt) - p).sqrMagnitude;
                    if (d < best) { best = d; s = i; k = j; }
                }
            return s >= 0;
        }

        int StringAt(Vector2 p)
        {
            int best = -1; float bestD = float.MaxValue;
            for (int i = 0; i < board.Count; i++)
            {
                var top = ToBoard((RectTransform)strings[i].transform);
                float len = strings[i].top + board.capacity * (BeadSize + 8f) + BeadSize;
                if (p.y > top.y + 60f || p.y < top.y - len - 60f) continue;
                float dx = Mathf.Abs(p.x - top.x);
                if (dx < spacing * 0.5f && dx < bestD) { bestD = dx; best = i; }
            }
            return best;
        }

        // ------------------------------------------------------------------ input
        void Update()
        {
            if (board == null || !game.InputEnabled || locked) { if (!dragging) pointerDown = false; return; }

            bool down = Input.GetMouseButtonDown(0), held = Input.GetMouseButton(0), up = Input.GetMouseButtonUp(0);
            Vector2 mp = Input.mousePosition;

            if (down && game.PointerOverBoard(mp))
            {
                pointerDown = true; downPos = mp; lastInput = Time.time;
                var p = BoardPoint(mp);
                if (HitBead(p, out int s, out int k) && board.CanGrab(s, k) && s != selS) { grabS = s; grabK = k; }
                else if (HitBead(p, out s, out k) && s == selS && board.CanGrab(s, k)) { grabS = s; grabK = k; }
                else grabS = grabK = -1;
                if (guide.Valid)
                {   // guided step: whichever animal of the shown group is touched, the whole shown group is picked up
                    if (grabS == guide.from) grabK = guide.index; else grabS = grabK = -1;
                }
            }

            if (pointerDown && held && !dragging && grabS >= 0 && (mp - downPos).magnitude > DragThreshold)
                BeginDrag(grabS, grabK, BoardPoint(mp));

            if (dragging && held) DragUpdate(BoardPoint(mp));

            if (up && pointerDown)
            {
                pointerDown = false;
                var p = BoardPoint(mp);
                if (dragging) EndDrag(StringAt(p));
                else OnTap(p);
            }
        }

        void OnTap(Vector2 p)
        {
            StopHint();
            if (guide.Valid)
            {   // guided step: tap the shown group, then the shown rope; anything else just keeps the hand going
                int t0 = StringAt(p);
                if (selS == guide.from && t0 == guide.to) { ClearSelection(); CollectGroup(guide.from, guide.index); StartCoroutine(DropRoutine(guide.from, guide.index, guide.to)); return; }
                ClearSelection();
                if (HitBead(p, out int gs, out _) && gs == guide.from) Select(guide.from, guide.index);
                else ShowHint(guide, true);
                return;
            }
            if (selS >= 0)
            {
                int t = StringAt(p);
                bool onOwnGroup = HitBead(p, out int hs, out int hk) && hs == selS;
                if (t >= 0 && t != selS && !onOwnGroup)
                {
                    int s = selS, k = selK;
                    ClearSelection();
                    if (board.CanDrop(s, k, t)) { CollectGroup(s, k); StartCoroutine(DropRoutine(s, k, t)); }
                    else { Invalid(); }
                    return;
                }
                ClearSelection();
                if (onOwnGroup) return;
            }
            if (HitBead(p, out int bs, out int bk))
            {
                if (board.CanGrab(bs, bk)) Select(bs, bk);
                else Refuse(bs, bk);
            }
        }

        void Select(int s, int k)
        {
            selS = s; selK = k;
            for (int i = k; i < grid[s].Count; i++) grid[s][i].rt.anchoredPosition = strings[s].SlotLocal(i) + Vector2.up * 6f;
            strings[s].Kick(2f);
            AudioService.I.Play(art.grab, 1f, 0.8f);
            Haptics.Play(10);
            for (int t = 0; t < board.Count; t++) strings[t].SetGlow(board.CanDrop(s, k, t));
        }

        void ClearSelection()
        {
            if (selS >= 0 && selS < board.Count)
                for (int i = selK; i < grid[selS].Count; i++) grid[selS][i].rt.anchoredPosition = strings[selS].SlotLocal(i);
            selS = selK = -1;
            if (board != null) for (int t = 0; t < strings.Length; t++) strings[t].SetGlow(false);
        }

        void Refuse(int s, int k)
        {
            var bv = grid[s][k];
            StartCoroutine(Shake(bv.rt, strings[s].SlotLocal(k)));
            AudioService.I.Play(art.thud, 1f, 0.6f);
        }

        IEnumerator Shake(RectTransform rt, Vector2 home)
        {
            yield return Tween.Run(0.25f, t => rt.anchoredPosition = home + Vector2.right * Mathf.Sin(t * Mathf.PI * 6) * 6f * (1 - t), Ease.Linear);
            rt.anchoredPosition = home;
        }

        // ------------------------------------------------------------------ drag (verlet rope)
        void CollectGroup(int s, int k)
        {
            group.Clear();
            for (int i = k; i < grid[s].Count; i++) group.Add(grid[s][i]);
        }

        void BeginDrag(int s, int k, Vector2 finger)
        {
            StopHint();
            ClearSelection();
            dragging = true;
            CollectGroup(s, k);
            foreach (var bv in group)
            {
                bv.transform.SetParent(dragLayer, true);
                bv.pos = bv.prev = (Vector2)bv.rt.localPosition + Vector2.up * 6f;
                bv.rt.localPosition = bv.pos;
            }
            // draw the upper animals last: each animal's rope up to the one above then runs BEHIND that animal,
            // never across its face (user 2026-12-15)
            for (int i = group.Count - 1; i >= 0; i--) group[i].transform.SetAsLastSibling();
            strings[s].Kick(3.5f);
            AudioService.I.Play(art.grab);
            Haptics.Play(10);
            hoverT = -1;
        }

        Vector2 lastFinger;
        void DragUpdate(Vector2 finger)
        {
            float steps = Mathf.Clamp(Time.deltaTime * 60f, 0.5f, 3f);
            var target = finger + Vector2.up * (BeadSize * 0.9f);    // group sits just above the finger
            float link = BeadSize + (grabS >= 0 ? strings[grabS].gap : 8f);   // same spacing as on the rope

            // Reference video: the chain hangs under the finger, trails with lag and swings, but never
            // folds or flips. Follow-the-leader rope: each animal only ever pulled by the one above it,
            // fixed link length, and each link kept within MaxSwing degrees of straight down.
            group[0].pos += (target - group[0].pos) * (1 - Mathf.Pow(1 - FollowEase, steps));
            float g = BeadSize * GravityPerSize;                     // gravity in UI pixels (scale-free)
            float damp = Mathf.Pow(Damping, steps);
            float maxV = BeadSize * 0.6f * steps;
            for (int i = 1; i < group.Count; i++)
            {
                var bv = group[i];
                var v = Vector2.ClampMagnitude((bv.pos - bv.prev) * damp, maxV);
                bv.prev = bv.pos;
                bv.pos += v + Vector2.down * g * steps * steps;
            }
            float maxRad = MaxSwing * Mathf.Deg2Rad;
            for (int i = 1; i < group.Count; i++)
            {
                var a = group[i - 1]; var b = group[i];
                var d = b.pos - a.pos;
                if (d.sqrMagnitude < 0.01f) d = Vector2.down;
                float ang = Mathf.Atan2(d.x, -d.y);                    // 0 = straight down
                float lim = maxRad * (1f - 0.12f * (i - 1));            // lower links a little stiffer
                ang = Mathf.Clamp(ang, -lim, lim);
                var dir = new Vector2(Mathf.Sin(ang), -Mathf.Cos(ang));
                var np = a.pos + dir * link;
                // remove velocity the constraint cancelled, so clamped links do not bounce back
                b.prev += (np - b.pos) * 0.6f;
                b.pos = np;
            }
            for (int i = 0; i < group.Count; i++)
            {
                group[i].rt.localPosition = group[i].pos;
                if (i == 0) group[i].SetLink(false, Vector2.zero);     // no cord above the grabbed bead
                else group[i].SetLink(true, group[i - 1].pos);
            }

            if (!GameController.ReducedMotion && (finger - lastFinger).magnitude > 40f && UnityEngine.Random.value < 0.15f)
                AudioService.I.Play(art.rattle, UnityEngine.Random.Range(0.9f, 1.1f), 0.35f);
            lastFinger = finger;

            int t = StringAt(finger);
            if (t != hoverT)
            {
                if (hoverT >= 0) strings[hoverT].SetGlow(false);
                hoverT = t;
                if (t >= 0 && board.CanDrop(grabS, grabK, t)) strings[t].SetGlow(true);
            }
        }

        void EndDrag(int target)
        {
            dragging = false;
            if (hoverT >= 0) strings[hoverT].SetGlow(false);
            foreach (var bv in group) bv.SetLink(false, Vector2.zero);
            if (guide.Valid && target != guide.to) target = -1;    // guided step: only the shown rope
            if (target >= 0 && board.CanDrop(grabS, grabK, target)) StartCoroutine(DropRoutine(grabS, grabK, target));
            else StartCoroutine(SwingBack(grabS, grabK));
        }

        IEnumerator SwingBack(int s, int k)
        {
            locked = true;
            if (group.Count > 0 && group[0].transform.parent == dragLayer) Invalid();
            var routines = new List<Coroutine>();
            for (int i = 0; i < group.Count; i++)
            {
                var bv = group[i];
                bv.transform.SetParent(strings[s].pivot, true);
                routines.Add(StartCoroutine(Tween.Move(bv.rt, strings[s].SlotLocal(k + i), 0.32f, Ease.OutBack)));
            }
            foreach (var r in routines) yield return r;
            strings[s].Kick(2f);
            group.Clear();
            locked = false;
        }

        void Invalid()
        {
            AudioService.I.Play(art.swingBack ? art.swingBack : art.thud, 1f, 0.8f);
            Haptics.Play(30);
        }

        // ------------------------------------------------------------------ committed move
        IEnumerator DropRoutine(int s, int k, int t)
        {
            locked = true;
            var m = new Move(s, k, t);
            int startCount = grid[t].Count;
            var res = game.CommitMove(m);         // model changes here

            // keep views in step with the model
            grid[s].RemoveRange(k, group.Count);
            grid[t].AddRange(group);

            // animals land one after another (20 ms stagger, 0.15 s each)
            var moving = new List<BeadView>(group);
            group.Clear();
            Coroutine last = null;
            for (int i = 0; i < moving.Count; i++)
            {
                var bv = moving[i];
                bv.transform.SetParent(strings[t].pivot, true);
                last = StartCoroutine(LandBead(bv, strings[t].SlotLocal(startCount + i), i));
            }
            strings[s].Kick(-2.5f);
            yield return last;
            strings[t].Kick(3f);
            Haptics.Play(10);

            // mystery reveal on the source string
            if (res.revealedString >= 0)
            {
                var bv = grid[s][grid[s].Count - 1];
                bv.bead.hidden = false;
                yield return RevealRoutine(bv);
            }

            if (res.completedString >= 0)
                yield return CompleteRoutine(t, res.completedColor, res.refilled);

            RefreshAll();
            locked = false;
            game.AfterMove(res);
        }

        IEnumerator LandBead(BeadView bv, Vector2 slot, int i)
        {
            // reference video: the whole chain lands in ~6 frames at 30 fps (0.2 s), top first, small settle
            yield return new WaitForSeconds(i * 0.02f);
            yield return Tween.Move(bv.rt, slot, 0.15f, Ease.OutBack);
            AudioService.I.Play(art.clack, 0.94f + i * 0.03f, 0.9f);   // gentle rise, never shrill
        }

        IEnumerator RevealRoutine(BeadView bv)
        {
            AudioService.I.Play(art.reveal);
            yield return Tween.Scale(bv.rt, new Vector3(1.15f, 0.85f, 1), 0.12f);
            bv.Refresh(art, board);
            game.fx.Sparkle(bv.rt.position, 3);
            yield return Tween.Scale(bv.rt, Vector3.one, 0.3f, Ease.OutBack);
        }

        /// <summary>
        /// Group complete, timed from the reference video (30 fps):
        /// 0.00-0.50 s animals rise one after another (top first) into the home above the rope;
        /// 0.60 s the filled home lifts, grows to ~2x and glides to the next goal-shelf slot (lands ~1.6 s, counter +1);
        /// ~0.9 s a new home pops in above the rope; then a queued chain (if any) slides down onto the rope.
        /// </summary>
        IEnumerator CompleteRoutine(int t, int color, bool refilled)
        {
            var beads = new List<BeadView>(grid[t]);
            grid[t].Clear();
            var sv = strings[t];
            AudioService.I.Play(art.cheer ? art.cheer : art.chime);
            Haptics.Play(20, 40, 20);
            foreach (var bv in beads) bv.body.sprite = art.Happy(color);
            sv.Kick(3f);

            var home = NearestHome(t);
            if (home == null) { foreach (var bv in beads) { bv.Hide(); bv.transform.SetParent(dragLayer, false); } yield break; }
            homes.Remove(home);                                    // taken: the others can slide while this one fills
            var homeRT = home.rectTransform;
            var resident = homeRT.childCount > 0 ? homeRT.GetChild(0).GetComponent<Image>() : null;
            Vector2 homeLocal = (Vector2)sv.pivot.InverseTransformPoint(homeRT.position);
            Coroutine last = null;
            for (int i = 0; i < beads.Count; i++)
                last = StartCoroutine(ClimbHome(beads[i], homeLocal, (beads.Count - 1 - i) * 0.05f));
            yield return last;
            AudioService.I.Play(art.homeIn ? art.homeIn : art.ding);
            if (resident) { resident.sprite = art.Happy(color); resident.gameObject.SetActive(true); }
            yield return Tween.Pulse(homeRT, 0.12f, 0.1f);

            // user 2026-12-15: the filled home itself flies to the goal shelf; once it lands, an empty home pops in
            // on this rope for the next family (a queued chain, if any, slides down meanwhile)
            var flight = StartCoroutine(game.OnFamilyHome(color, homeRT));   // the home itself flies up
            yield return new WaitForSeconds(0.3f);
            LayoutHomes(true);                                                 // the others close the gap
            Coroutine refill = refilled ? StartCoroutine(RefillRoutine(t)) : null;
            yield return flight;
            homeRT.SetParent(boardRect, false); home.gameObject.SetActive(false);   // landed on the shelf: done
            if (resident) resident.gameObject.SetActive(false);
            if (refill != null) yield return refill;
        }

        IEnumerator ClimbHome(BeadView bv, Vector2 homeLocal, float delay)
        {
            if (delay > 0) yield return new WaitForSeconds(delay);
            var from = bv.rt.anchoredPosition;
            yield return Tween.Run(0.3f, e =>
            {
                bv.rt.anchoredPosition = Vector2.LerpUnclamped(from, homeLocal, e);
                bv.rt.localScale = Vector3.one * Mathf.Lerp(1f, 0.4f, e * e);
            }, Ease.InOutCubic);
            bv.Hide(); bv.transform.SetParent(dragLayer, false);
        }

        /// <summary>The next queued chain slides down from above the rack onto the emptied rope.</summary>
        IEnumerator RefillRoutine(int t)
        {
            var sv = strings[t];
            var free = new List<BeadView>();
            foreach (var p in pool) if (!p.gameObject.activeSelf) free.Add(p);
            Coroutine last = null;
            int n = board.strings[t].Count;
            for (int i = 0; i < n && i < free.Count; i++)
            {
                var bv = free[i];
                bv.transform.SetParent(sv.pivot, false);
                bv.Show(board.strings[t][i], art, board, BeadSize);
                var slot = sv.SlotLocal(i);
                bv.rt.anchoredPosition = sv.SlotLocal(0) + Vector2.up * BeadSize * 1.2f;
                bv.rt.localScale = Vector3.zero;
                grid[t].Add(bv);
                last = StartCoroutine(SlideIn(bv, slot, (n - 1 - i) * 0.06f));
            }
            if (last != null) yield return last;
            sv.Kick(2f);
        }

        IEnumerator SlideIn(BeadView bv, Vector2 slot, float delay)
        {
            if (delay > 0) yield return new WaitForSeconds(delay);
            var from = bv.rt.anchoredPosition;
            yield return Tween.Run(0.4f, e =>
            {
                bv.rt.anchoredPosition = Vector2.LerpUnclamped(from, slot, e);
                bv.rt.localScale = Vector3.one * Mathf.Clamp01(e * 3f);
            }, Ease.OutBack);
            AudioService.I.Play(art.clack, 1f, 0.5f);
        }

        /// <summary>Dev/test: performs a legal move with the normal drop animation.</summary>
        public bool DebugMove(Move m)
        {
            if (Busy || !m.Valid || !board.CanDrop(m.from, m.index, m.to)) return false;
            CollectGroup(m.from, m.index);
            StartCoroutine(DropRoutine(m.from, m.index, m.to));
            return true;
        }

        // ------------------------------------------------------------------ hint
        /// <summary>Tutorial hand (as in other sort games): presses the group, drags it to the target rope, lets go,
        /// fades, repeats until the player acts. <paramref name="guided"/> = only this move is accepted until it is made.</summary>
        public void ShowHint(Move m, bool guided = false)
        {
            StopHint();
            if (guided) guide = m;
            hintRoutine = StartCoroutine(HintRoutine(m));
        }

        IEnumerator HintRoutine(Move m)
        {
            strings[m.to].SetGlow(true);
            var hrt = hand ? hand.rectTransform : null;
            if (hrt) { hrt.SetAsLastSibling(); hrt.sizeDelta = Vector2.one * BeadSize * 1.25f; }
            float t = 0, cycle = 0;
            while (true)
            {
                float dt = Time.deltaTime; t += dt;
                float s = 1f + 0.06f * Mathf.Sin(t * 7f);
                for (int i = m.index; i < grid[m.from].Count; i++) grid[m.from][i].rt.localScale = new Vector3(s, s, 1);
                if (hrt && m.index < grid[m.from].Count)
                {
                    // 0-.25 fade in on the group, .25-.45 press, .45-1.25 drag to the rope, 1.25-1.45 release, 1.45-1.75 fade, rest
                    cycle = (cycle + dt) % 2.1f;
                    Vector2 a = ToBoard(grid[m.from][m.index].rt) + new Vector2(BeadSize * 0.1f, -BeadSize * 0.1f);
                    Vector2 b = SlotBoard(m.to, Mathf.Min(grid[m.to].Count, board.capacity - 1)) + new Vector2(BeadSize * 0.1f, -BeadSize * 0.1f);
                    float move = Mathf.Clamp01((cycle - 0.45f) / 0.8f); move = move * move * (3 - 2 * move);
                    hrt.anchoredPosition = Vector2.Lerp(a, b, move);
                    float press = cycle < 0.25f ? 0 : cycle < 0.45f ? (cycle - 0.25f) / 0.2f : cycle < 1.25f ? 1 : cycle < 1.45f ? 1 - (cycle - 1.25f) / 0.2f : 0;
                    hrt.localScale = Vector3.one * (1f - 0.15f * press);
                    float alpha = cycle < 0.25f ? cycle / 0.25f : cycle < 1.45f ? 1 : cycle < 1.75f ? 1 - (cycle - 1.45f) / 0.3f : 0;
                    hand.color = new Color(1, 1, 1, alpha);
                    hand.gameObject.SetActive(true);
                }
                yield return null;
            }
        }

        public void StopHint()
        {
            if (hintRoutine == null) return;
            StopCoroutine(hintRoutine);
            hintRoutine = null;
            if (hand) hand.gameObject.SetActive(false);
            foreach (var g in grid) foreach (var bv in g) bv.rt.localScale = Vector3.one;
            foreach (var sv in strings) sv.SetGlow(false);
        }
    }
}
