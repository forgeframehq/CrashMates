using UnityEngine;
using UnityEngine.UI;

namespace CrashMates
{
    /// <summary>
    /// The two timing meters (one per leg, in that player's colour, bottom corners) and the sync /
    /// speed meter between them. The meter's shape follows the obstacle: bar, zig-zag (beam),
    /// circle (wall), pendulum (monkey bars).
    /// </summary>
    public class TimingHud
    {
        class Meter
        {
            public GameObject root;
            public Image panel, track, gap, knob, ringTrack, ringGap, needle, zig;
            public RectTransform barArea, ringArea;
            public Text label, grade;
            public CanvasGroup group;
        }

        readonly Meter left, right;
        readonly GameObject syncRoot;
        readonly Image syncFill;
        readonly Text syncText;
        readonly Font font;
        static Sprite ring, round;

        public TimingHud(RectTransform parent, Font font)
        {
            this.font = font;
            left = Build(parent, true);
            right = Build(parent, false);

            syncRoot = new GameObject("SyncMeter", typeof(RectTransform), typeof(Image));
            var srt = syncRoot.GetComponent<RectTransform>();
            srt.SetParent(parent, false);
            Stretch(srt, new Vector2(0.37f, 0.085f), new Vector2(0.63f, 0.14f));
            var sb = syncRoot.GetComponent<Image>();
            sb.color = new Color(0.06f, 0.09f, 0.16f, 0.82f);
            sb.raycastTarget = false;
            syncFill = Img(srt, "Fill", new Vector2(0.02f, 0.12f), new Vector2(0.5f, 0.42f), new Color(0.3f, 0.9f, 0.4f));
            syncText = Txt(srt, "Text", new Vector2(0.03f, 0.42f), new Vector2(0.97f, 0.98f), 30, TextAnchor.MiddleCenter);
            BuildSeq(parent);
            Show(false);
        }

        // ---- arrow sequence lane (Guitar Hero style), top centre
        GameObject seqRoot;
        Text seqTitle, seqResult;
        RectTransform lane;
        readonly Image[] noteImgs = new Image[6];
        static Sprite arrowSprite;

        void BuildSeq(RectTransform parent)
        {
            seqRoot = new GameObject("ArrowSequence", typeof(RectTransform), typeof(Image));
            var rt = seqRoot.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            Stretch(rt, new Vector2(0.27f, 0.6f), new Vector2(0.73f, 0.8f));
            var bg = seqRoot.GetComponent<Image>();
            bg.color = new Color(0.05f, 0.08f, 0.18f, 0.88f);
            bg.raycastTarget = false;
            seqRoot.AddComponent<Outline>().effectColor = new Color(1f, 0.8f, 0.1f);
            seqTitle = Txt(rt, "Title", new Vector2(0.03f, 0.68f), new Vector2(0.97f, 0.97f), 44, TextAnchor.MiddleCenter);
            seqTitle.color = new Color(1f, 0.8f, 0.1f);
            lane = Img(rt, "Lane", new Vector2(0.03f, 0.08f), new Vector2(0.97f, 0.64f), new Color(1f, 1f, 1f, 0.08f)).rectTransform;
            // Hit ring at the left end.
            var hit = Img(lane, "HitRing", new Vector2(0.06f, 0f), new Vector2(0.16f, 1f), new Color(1f, 1f, 1f, 0.9f));
            hit.sprite = RingSprite();
            hit.preserveAspect = true;
            for (int i = 0; i < noteImgs.Length; i++)
            {
                noteImgs[i] = Img(lane, "Note", new Vector2(0.5f, 0.08f), new Vector2(0.5f, 0.92f), Color.white);
                noteImgs[i].sprite = ArrowSprite();
                noteImgs[i].preserveAspect = true;
                noteImgs[i].gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            }
            seqResult = Txt(rt, "Result", new Vector2(0.03f, -0.45f), new Vector2(0.97f, 0f), 56, TextAnchor.MiddleCenter);
            seqRoot.SetActive(false);
        }

        /// <summary>Draw the arrow sequence (null hides it).</summary>
        public void UpdateSeq(ArrowSeq q, Color leftColor, Color rightColor)
        {
            bool on = q != null && (!q.Done || Time.time - q.doneAt < 1.1f);
            if (seqRoot.activeSelf != on) seqRoot.SetActive(on);
            if (!on) return;
            float now = Time.time;
            seqTitle.text = q.title;
            for (int i = 0; i < noteImgs.Length; i++)
            {
                var img = noteImgs[i];
                bool has = i < q.notes.Count;
                var n = has ? q.notes[i] : null;
                bool show = has && (n.result == null || now - n.resultAt < 0.35f) && n.t - now < ArrowSeq.Lead;
                img.gameObject.SetActive(show);
                if (!show) continue;
                float x = 0.11f + Mathf.Max(0f, (n.t - now) / ArrowSeq.Lead) * 0.86f;
                if (n.result != null) x = 0.11f;
                var r = img.rectTransform;
                r.anchorMin = new Vector2(x - 0.05f, 0.08f);
                r.anchorMax = new Vector2(x + 0.05f, 0.92f);
                r.localEulerAngles = new Vector3(0f, 0f, -90f * (n.dir - 1));   // 1 up, 2 right, 3 down, 4 left
                Color c = n.side < 0 ? leftColor : n.side > 0 ? rightColor : Color.white;
                if (n.result == "MISS") c = new Color(0.5f, 0.5f, 0.5f);
                else if (n.result != null) c = Color.Lerp(c, Color.white, 0.6f);
                r.localScale = Vector3.one * (n.result != null && n.result != "MISS" ? 1.3f : 1f);
                img.color = c;
            }
            if (q.Done) seqResult.text = q.AllHit ? "<color=#FFD426>PERFECT COMBO!</color>" : q.Success ? "<color=#7CFF8A>NICE!</color>" : "<color=#FF7A5C>FAILED!</color>";
            else
            {
                string last = "";
                foreach (var n in q.notes) if (n.result != null && now - n.resultAt < 0.5f) last = n.result;
                seqResult.text = last == "" ? "" : last == "MISS" ? "<color=#FF7A5C>MISS</color>" : $"<color=#7CFF8A>{last}</color>";
            }
        }

        static Sprite ArrowSprite()
        {
            if (arrowSprite != null) return arrowSprite;
            const int n = 96;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "SeqArrow", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n - 0.5f, v = (y + 0.5f) / n;
                    // Head: triangle from v 0.45 to 0.95; stem below it.
                    bool head = v >= 0.45f && v <= 0.95f && Mathf.Abs(u) <= (0.95f - v) * 0.9f;
                    bool stem = v >= 0.06f && v < 0.47f && Mathf.Abs(u) <= 0.14f;
                    px[y * n + x] = (head || stem) ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            tex.SetPixels32(px);
            tex.Apply();
            arrowSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return arrowSprite;
        }

        public void Show(bool on)
        {
            left.root.SetActive(on);
            right.root.SetActive(on);
            syncRoot.SetActive(on);
            if (!on && seqRoot.activeSelf) seqRoot.SetActive(false);
        }

        /// <summary>Call every frame during the race.</summary>
        public void Update(TimingWalk w, string leftName, Color leftColor, string rightName, Color rightColor)
        {
            float now = Time.time;
            Draw(left, w.L, w, -1, leftName, leftColor, now);
            Draw(right, w.R, w, +1, rightName, rightColor, now);

            float f = Mathf.Clamp01(w.flow);
            syncFill.rectTransform.anchorMax = new Vector2(0.02f + 0.96f * f, 0.42f);
            syncFill.color = Color.Lerp(new Color(0.95f, 0.35f, 0.25f), new Color(0.3f, 0.95f, 0.45f), f);
            string speed = $"SPEED x{w.Boost:0.0}";
            syncText.text = w.streak >= 3 ? $"<color=#7CFF8A>IN SYNC x{w.streak}</color>   {speed}"
                          : f < 0.25f ? $"<color=#FF7A5C>OFF SYNC</color>   {speed}" : speed;
        }

        void Draw(Meter m, TimingWalk.Bar b, TimingWalk w, int side, string name, Color c, float now)
        {
            bool live = b.active || b.jump;
            // Your turn: the whole meter lights up in YOUR colour and pulses. Waiting: grey and dim
            // (Sudhi: "the bar should have the selected player's colour, so the player knows when to wait").
            m.group.alpha = live ? 1f : 0.45f;
            m.label.text = b.jump ? $"{name}  JUMP NOW!" : b.active ? $"{name}  YOUR TURN!" : $"{name}  wait...";
            m.label.color = Color.white;
            m.panel.color = live ? new Color(c.r, c.g, c.b, 0.92f) : new Color(0.32f, 0.34f, 0.38f, 0.8f);
            m.track.color = live ? new Color(0f, 0f, 0f, 0.35f) : new Color(1f, 1f, 1f, 0.12f);
            m.ringTrack.color = m.track.color;
            float pulse = live ? 1f + 0.04f * Mathf.Sin(now * 12f) : 0.94f;
            m.root.transform.localScale = new Vector3(pulse, pulse, 1f);

            float age = now - b.gradeAt;
            m.grade.text = age < 0.7f ? b.grade : "";
            m.grade.color = GradeColor(b.grade, 1f - Mathf.Clamp01((age - 0.4f) / 0.3f));
            m.grade.rectTransform.localScale = Vector3.one * (1f + 0.25f * Mathf.Clamp01(1f - age * 4f));

            var shape = b.jump ? MeterShape.Bar : b.shape;
            float gh = b.jump ? w.gapHalf : (shape == MeterShape.Zigzag ? w.gapHalf * 0.7f : shape == MeterShape.Circle ? w.gapHalf * 0.8f : w.gapHalf);
            float pos = live ? b.Pos(now) : (shape == MeterShape.Pendulum ? 0.5f : 0f);
            bool round = shape == MeterShape.Circle || shape == MeterShape.Pendulum;
            m.barArea.gameObject.SetActive(!round);
            m.ringArea.gameObject.SetActive(round);
            Color gapColor = live ? new Color(0.55f, 1f, 0.35f, 1f) : new Color(0.7f, 0.75f, 0.7f, 0.6f);

            if (!round)
            {
                m.zig.gameObject.SetActive(shape == MeterShape.Zigzag);
                m.gap.rectTransform.anchorMin = new Vector2(Mathf.Clamp01(b.gap - gh), 0f);
                m.gap.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(b.gap + gh), 1f);
                m.gap.color = gapColor;
                m.knob.rectTransform.anchorMin = new Vector2(pos - 0.015f, -0.25f);
                m.knob.rectTransform.anchorMax = new Vector2(pos + 0.015f, 1.25f);
                m.knob.color = live ? Color.white : new Color(1f, 1f, 1f, 0.5f);
            }
            else if (shape == MeterShape.Circle)
            {
                m.ringTrack.fillAmount = 1f;
                m.ringTrack.rectTransform.localEulerAngles = Vector3.zero;
                m.ringGap.fillAmount = 2f * gh;
                m.ringGap.rectTransform.localEulerAngles = new Vector3(0f, 0f, -360f * (b.gap - gh));
                m.ringGap.color = gapColor;
                m.needle.rectTransform.localEulerAngles = new Vector3(0f, 0f, -360f * pos);
            }
            else
            {
                // Pendulum: a 120-degree arc at the bottom; the needle hangs from the centre and swings.
                const float span = 120f;
                m.ringTrack.fillAmount = span / 360f;
                m.ringTrack.rectTransform.localEulerAngles = new Vector3(0f, 0f, -(180f - span / 2f));
                m.ringGap.fillAmount = 2f * gh * span / 360f;
                m.ringGap.rectTransform.localEulerAngles = new Vector3(0f, 0f, -(180f + (b.gap - gh - 0.5f) * span));
                m.ringGap.color = gapColor;
                m.needle.rectTransform.localEulerAngles = new Vector3(0f, 0f, -(180f + (pos - 0.5f) * span));
            }
            m.needle.color = live ? Color.white : new Color(1f, 1f, 1f, 0.5f);
        }

        static Color GradeColor(string g, float a)
        {
            Color c = g == "PERFECT" ? new Color(1f, 0.85f, 0.15f)
                    : g == "GOOD" ? new Color(0.4f, 1f, 0.5f)
                    : g == "JUMP!" ? new Color(0.5f, 0.85f, 1f)
                    : new Color(1f, 0.45f, 0.35f);
            c.a = a;
            return c;
        }

        Meter Build(RectTransform parent, bool onLeft)
        {
            var m = new Meter();
            m.root = new GameObject(onLeft ? "MeterL" : "MeterR", typeof(RectTransform), typeof(CanvasGroup));
            var rt = m.root.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            Stretch(rt, onLeft ? new Vector2(0.015f, 0.075f) : new Vector2(0.685f, 0.075f),
                        onLeft ? new Vector2(0.315f, 0.255f) : new Vector2(0.985f, 0.255f));
            m.group = m.root.GetComponent<CanvasGroup>();
            m.group.blocksRaycasts = false;
            m.panel = Img(rt, "Panel", Vector2.zero, Vector2.one, Color.black);
            m.label = Txt(rt, "Label", new Vector2(0.05f, 0.7f), new Vector2(0.95f, 0.97f), 34, onLeft ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
            m.grade = Txt(rt, "Grade", new Vector2(0f, 1.02f), new Vector2(1f, 1.45f), 56, TextAnchor.MiddleCenter);

            // Bar / zig-zag.
            var ba = new GameObject("BarArea", typeof(RectTransform)).GetComponent<RectTransform>();
            ba.SetParent(rt, false);
            Stretch(ba, new Vector2(0.06f, 0.2f), new Vector2(0.94f, 0.5f));
            m.barArea = ba;
            m.track = Img(ba, "Track", Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0.18f));
            m.zig = Img(ba, "Zigzag", Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0.12f));
            for (int i = 0; i < 8; i++)
            {
                var z = Img(m.zig.rectTransform, "Z", new Vector2(i / 8f + 0.03f, 0.1f), new Vector2(i / 8f + 0.05f, 0.9f), new Color(1f, 1f, 1f, 0.35f));
                z.rectTransform.localEulerAngles = new Vector3(0f, 0f, i % 2 == 0 ? 30f : -30f);
            }
            m.gap = Img(ba, "Gap", Vector2.zero, Vector2.one, Color.green);
            m.knob = Img(ba, "Knob", Vector2.zero, Vector2.one, Color.white);
            m.knob.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);

            // Circle / pendulum.
            var ra = new GameObject("RingArea", typeof(RectTransform), typeof(AspectRatioFitter)).GetComponent<RectTransform>();
            ra.SetParent(rt, false);
            Stretch(ra, new Vector2(0.1f, 0.04f), new Vector2(0.9f, 0.68f));
            var fit = ra.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1f;
            m.ringArea = ra;
            m.ringTrack = Ring(ra, "RingTrack", new Color(1f, 1f, 1f, 0.22f));
            m.ringGap = Ring(ra, "RingGap", Color.green);
            m.needle = Img(ra, "Needle", new Vector2(0.485f, 0.5f), new Vector2(0.515f, 1f), Color.white);
            m.needle.rectTransform.pivot = new Vector2(0.5f, 0f);
            m.needle.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            var hub = Img(ra, "Hub", new Vector2(0.44f, 0.44f), new Vector2(0.56f, 0.56f), Color.white);
            hub.sprite = Round();
            ra.gameObject.SetActive(false);
            return m;
        }

        Image Ring(RectTransform parent, string name, Color c)
        {
            var img = Img(parent, name, Vector2.zero, Vector2.one, c);
            img.sprite = RingSprite();
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Top;
            img.fillClockwise = true;
            return img;
        }

        static Sprite RingSprite()
        {
            if (ring != null) return ring;
            ring = Circle(0.34f, 0.5f, "TimingRing");
            return ring;
        }

        static Sprite Round()
        {
            if (round != null) return round;
            round = Circle(0f, 0.5f, "TimingDot");
            return round;
        }

        static Sprite Circle(float inner, float outer, string name)
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((outer - r) * n) * Mathf.Clamp01((r - inner) * n + (inner <= 0f ? 1f : 0f));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        Image Img(RectTransform parent, string name, Vector2 min, Vector2 max, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            Stretch(rt, min, max);
            var img = go.GetComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        Text Txt(RectTransform parent, string name, Vector2 min, Vector2 max, int size, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            Stretch(rt, min, max);
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.fontStyle = Look.Style(FontStyle.Bold);
            t.alignment = anchor;
            t.color = Color.white;
            t.supportRichText = true;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 12;
            t.resizeTextMaxSize = size;
            t.raycastTarget = false;
            go.GetComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            return t;
        }

        static void Stretch(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
