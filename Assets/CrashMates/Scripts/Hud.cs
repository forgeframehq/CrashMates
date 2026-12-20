using UnityEngine;
using UnityEngine.UI;

namespace CrashMates
{
    /// <summary>
    /// All on-screen text, built with uGUI in code. The canvas scales with "Expand" so the whole
    /// 1920x1080 layout always fits, and everything sits inside the screen's safe area (notches,
    /// rounded corners). Text shrinks to fit its box instead of being clipped.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        RectTransform safe;
        Rect lastSafe;
        Vector2Int lastSize;
        Font font;

        public Text title, center, sub, timer, checkpoint, hint, help, slotA, slotB, sides;
        GameObject joinPanel, racePanel;
        Image slotABox, slotBBox;
        /// <summary>Game name on the menu logo (Sudhi 2026-12-20: "Two Brains, One Dummy"; repo stays CrashMates).</summary>
        public const string Logo = "<color=#FFFFFF>TWO BRAINS</color>\n<color=#FFC81A>ONE DUMMY</color>";
        static readonly Color PillColor = new Color(0.06f, 0.09f, 0.16f, 0.82f);
        GameObject leftPill, rightPill;
        Image leftTag, rightTag, barBack, barFill;
        Text leftTagText, rightTagText, markerLText, markerRText;
        RectTransform markerL, markerR;
        readonly System.Collections.Generic.List<Image> dots = new System.Collections.Generic.List<Image>();
        int dotsReached = -1;

        public static Hud Create()
        {
            var go = new GameObject("HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var hud = go.AddComponent<Hud>();
            hud.Layout();
            return hud;
        }

        void Layout()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var safeGo = new GameObject("SafeArea", typeof(RectTransform));
            safe = safeGo.GetComponent<RectTransform>();
            safe.SetParent(transform, false);
            Stretch(safe, Vector2.zero, Vector2.one);
            ApplySafeArea();

            // Always-on layer.
            center = MakeText(safe, "Center", new Vector2(0.1f, 0.42f), new Vector2(0.9f, 0.68f), 150, TextAnchor.MiddleCenter);
            sub = MakeText(safe, "Sub", new Vector2(0.1f, 0.30f), new Vector2(0.9f, 0.42f), 46, TextAnchor.MiddleCenter);

            // Join screen / main menu (look from Sudhi's menu mockup): an angled dark-blue panel on
            // the left with the chunky logo and a yellow primary button; the live course shows behind.
            joinPanel = Group("Join");
            var jp = joinPanel.transform;
            var slab = Panel(jp, new Vector2(-0.25f, -0.25f), new Vector2(0.43f, 1.25f));
            slab.color = new Color(0.05f, 0.11f, 0.28f, 0.93f);
            slab.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -7f);
            var edge = Panel(jp, new Vector2(0.43f, -0.25f), new Vector2(0.437f, 1.25f));
            edge.color = new Color(0.10f, 0.78f, 0.95f, 0.9f);
            edge.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            edge.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -7f);
            title = MakeText(jp, "Title", new Vector2(0.03f, 0.66f), new Vector2(0.40f, 0.97f), 150, TextAnchor.MiddleLeft);
            title.text = Logo;
            title.supportRichText = true;
            title.fontStyle = FontStyle.BoldAndItalic;
            title.lineSpacing = 0.85f;
            title.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 4f);
            var shadow = title.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            shadow.effectDistance = new Vector2(8f, -8f);
            title.GetComponent<Outline>().effectDistance = new Vector2(5f, -5f);
            var tagline = MakeText(jp, "Tagline", new Vector2(0.03f, 0.60f), new Vector2(0.40f, 0.66f), 34, TextAnchor.MiddleLeft);
            tagline.text = "Two players. One body. One arm and one leg each.";
            tagline.fontStyle = FontStyle.Italic;
            var play = Panel(jp, new Vector2(0.03f, 0.47f), new Vector2(0.38f, 0.57f));
            play.color = new Color(1f, 0.80f, 0.10f);
            play.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 0.95f, 0.6f, 0.9f);
            var playText = MakeText(play.transform, "Play", new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.92f), 58, TextAnchor.MiddleLeft);
            playText.text = "LOCAL CO-OP";
            playText.fontStyle = FontStyle.BoldAndItalic;
            playText.color = new Color(0.06f, 0.08f, 0.16f);
            playText.GetComponent<Outline>().enabled = false;
            slotABox = Panel(jp, new Vector2(0.03f, 0.33f), new Vector2(0.38f, 0.44f));
            slotA = MakeText(slotABox.transform, "SlotA", new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.95f), 34, TextAnchor.MiddleLeft);
            slotBBox = Panel(jp, new Vector2(0.03f, 0.20f), new Vector2(0.38f, 0.31f));
            slotB = MakeText(slotBBox.transform, "SlotB", new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.95f), 34, TextAnchor.MiddleLeft);
            var joinHelp = MakeText(jp, "JoinHelp", new Vector2(0.03f, 0.03f), new Vector2(0.40f, 0.18f), 26, TextAnchor.MiddleLeft);
            joinHelp.text =
                "Join: A on a controller, SPACE (keyboard left) or ENTER (keyboard right).\n" +
                "Press again to start. Alone? You control both sides.  B / Esc: leave.";

            // Race layer (look follows Sudhi's mockups: side pills in the corners, timer and
            // checkpoint progress bar top centre, P1/P2 tags floating over the hands).
            racePanel = Group("Race");
            var rp = racePanel.transform;
            leftPill = Pill(rp, new Vector2(0.01f, 0.905f), new Vector2(0.21f, 0.975f), true, "LEFT SIDE", out leftTag, out leftTagText);
            rightPill = Pill(rp, new Vector2(0.79f, 0.905f), new Vector2(0.99f, 0.975f), false, "RIGHT SIDE", out rightTag, out rightTagText);
            var timerBox = Panel(rp, new Vector2(0.4f, 0.905f), new Vector2(0.6f, 0.98f));
            timerBox.color = PillColor;
            timer = MakeText(timerBox.transform, "Timer", new Vector2(0.05f, 0.02f), new Vector2(0.95f, 0.98f), 64, TextAnchor.MiddleCenter);
            barBack = Panel(rp, new Vector2(0.37f, 0.872f), new Vector2(0.61f, 0.886f));
            barBack.color = new Color(0.08f, 0.12f, 0.2f, 0.85f);
            barFill = Panel(barBack.transform, new Vector2(0f, 0.2f), new Vector2(0f, 0.8f));
            barFill.color = Look.PlayerOne;
            // Checkered finish flag at the end of the bar.
            var flag = Panel(rp, new Vector2(0.615f, 0.862f), new Vector2(0.632f, 0.896f));
            flag.color = Color.white;
            for (int y = 0; y < 3; y++)
                for (int x = 0; x < 3; x++)
                    if ((x + y) % 2 == 0)
                        Panel(flag.transform, new Vector2(x / 3f, y / 3f), new Vector2((x + 1) / 3f, (y + 1) / 3f)).color = Look.DummyDark;
            checkpoint = MakeText(rp, "Checkpoint", new Vector2(0.4f, 0.825f), new Vector2(0.6f, 0.865f), 30, TextAnchor.MiddleCenter);
            // Hints sit up top (never over the dummy) and fade after a few seconds.
            var hintBox = Panel(rp, new Vector2(0.2f, 0.745f), new Vector2(0.8f, 0.815f));
            hintBox.color = PillColor;
            hint = MakeText(hintBox.transform, "Hint", new Vector2(0.03f, 0.05f), new Vector2(0.97f, 0.95f), 36, TextAnchor.MiddleCenter);
            sides = MakeText(rp, "Sides", new Vector2(0.25f, 0.68f), new Vector2(0.75f, 0.735f), 40, TextAnchor.MiddleCenter);
            help = MakeText(rp, "Help", new Vector2(0.02f, 0.01f), new Vector2(0.98f, 0.11f), 30, TextAnchor.MiddleCenter);
            help.color = new Color(1f, 1f, 1f, 0.85f);

            // Hand tags live on the full canvas (not the safe area) so they follow the hands exactly.
            markerL = Marker("TagL", out markerLText);
            markerR = Marker("TagR", out markerRText);
            ShowMarkers(false);

            ShowJoin(true);
        }

        GameObject Group(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(safe, false);
            Stretch(rt, Vector2.zero, Vector2.one);
            return go;
        }

        Image Panel(Transform parent, Vector2 min, Vector2 max)
        {
            var go = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            Stretch(rt, min, max);
            var img = go.GetComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.45f);
            img.raycastTarget = false;
            return img;
        }

        Text MakeText(Transform parent, string name, Vector2 min, Vector2 max, int size, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            Stretch(rt, min, max);
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.alignment = anchor;
            t.color = Color.white;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 12;
            t.resizeTextMaxSize = size;
            t.raycastTarget = false;
            var o = go.GetComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.8f);
            o.effectDistance = new Vector2(3f, -3f);
            return t;
        }

        static void Stretch(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        void ApplySafeArea()
        {
            Rect sa = Screen.safeArea;
            var size = new Vector2Int(Screen.width, Screen.height);
            if (sa == lastSafe && size == lastSize) return;
            lastSafe = sa;
            lastSize = size;
            if (size.x <= 0 || size.y <= 0) return;
            safe.anchorMin = new Vector2(sa.xMin / size.x, sa.yMin / size.y);
            safe.anchorMax = new Vector2(sa.xMax / size.x, sa.yMax / size.y);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
        }

        void Update() => ApplySafeArea();

        public void ShowJoin(bool on)
        {
            joinPanel.SetActive(on);
            racePanel.SetActive(!on);
        }

        public void SetSlot(int i, string text, Color? color)
        {
            var t = i == 0 ? slotA : slotB;
            var box = i == 0 ? slotABox : slotBBox;
            t.text = text;
            box.color = color.HasValue ? new Color(color.Value.r * 0.5f, color.Value.g * 0.5f, color.Value.b * 0.5f, 0.75f)
                                       : new Color(0f, 0f, 0f, 0.45f);
        }

        /// <summary>Dark rounded-look pill with a coloured player tag at its outer end.</summary>
        GameObject Pill(Transform parent, Vector2 min, Vector2 max, bool tagOnLeft, string label, out Image tag, out Text tagText)
        {
            var box = Panel(parent, min, max);
            box.color = PillColor;
            tag = Panel(box.transform, tagOnLeft ? new Vector2(0.02f, 0.1f) : new Vector2(0.72f, 0.1f),
                                       tagOnLeft ? new Vector2(0.28f, 0.9f) : new Vector2(0.98f, 0.9f));
            tagText = MakeText(tag.transform, "Tag", new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f), 44, TextAnchor.MiddleCenter);
            var t = MakeText(box.transform, "Label", tagOnLeft ? new Vector2(0.31f, 0.05f) : new Vector2(0.03f, 0.05f),
                                                     tagOnLeft ? new Vector2(0.97f, 0.95f) : new Vector2(0.69f, 0.95f), 44,
                                                     tagOnLeft ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
            t.text = label;
            t.fontStyle = FontStyle.BoldAndItalic;
            return box.gameObject;
        }

        RectTransform Marker(string name, out Text text)
        {
            var img = Panel(transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            img.name = name;
            var rt = img.rectTransform;
            rt.sizeDelta = new Vector2(78f, 50f);
            rt.pivot = new Vector2(0.5f, 0f);
            text = MakeText(rt, "Text", Vector2.zero, Vector2.one, 34, TextAnchor.MiddleCenter);
            // Little pointer under the tag.
            var tip = Panel(rt, new Vector2(0.4f, -0.22f), new Vector2(0.6f, 0f));
            tip.name = "Tip";
            return rt;
        }

        /// <summary>Corner pills: who has which side this round (sides are random every round).</summary>
        public void SetSides(string leftLabel, Color leftColor, string rightLabel, Color rightColor)
        {
            leftTagText.text = leftLabel;
            leftTag.color = leftColor;
            rightTagText.text = rightLabel;
            rightTag.color = rightColor;
            markerLText.text = leftLabel;
            markerRText.text = rightLabel;
            Tint(markerL, leftColor);
            Tint(markerR, rightColor);
            barFill.color = leftColor;
        }

        static void Tint(RectTransform marker, Color c)
        {
            marker.GetComponent<Image>().color = c;
            marker.Find("Tip").GetComponent<Image>().color = c;
        }

        /// <summary>Checkpoint dots along the progress bar, as fractions of the course (0..1).</summary>
        public void SetProgressMarks(float[] fractions)
        {
            foreach (var d in dots) Destroy(d.gameObject);
            dots.Clear();
            dotsReached = -1;
            foreach (float f in fractions)
            {
                var d = Panel(barBack.transform, new Vector2(f, 0.5f), new Vector2(f, 0.5f));
                d.rectTransform.sizeDelta = new Vector2(22f, 22f);
                dots.Add(d);
            }
        }

        public void SetProgress(float fraction, int checkpointsReached)
        {
            fraction = Mathf.Clamp01(fraction);
            barFill.rectTransform.anchorMax = new Vector2(fraction, 0.8f);
            if (checkpointsReached == dotsReached) return;
            dotsReached = checkpointsReached;
            for (int i = 0; i < dots.Count; i++)
                dots[i].color = i < checkpointsReached ? barFill.color : Color.white;
        }

        public void ShowMarkers(bool on)
        {
            markerL.gameObject.SetActive(on);
            markerR.gameObject.SetActive(on);
        }

        /// <summary>Float the P1/P2 tags just above each hand.</summary>
        public void PlaceMarkers(Camera cam, Vector3 leftHand, Vector3 rightHand)
        {
            if (cam == null) { ShowMarkers(false); return; }
            Place(markerL, cam, leftHand);
            Place(markerR, cam, rightHand);
        }

        void Place(RectTransform marker, Camera cam, Vector3 world)
        {
            Vector3 sp = cam.WorldToScreenPoint(world + Vector3.up * 0.3f);
            bool visible = sp.z > 0f;
            marker.gameObject.SetActive(visible);
            if (!visible) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, sp, null, out Vector2 local);
            marker.anchoredPosition = local;
        }

        float hintShownAt;

        public void SetHint(string text)
        {
            text ??= "";
            if (text != hint.text) { hint.text = text; hintShownAt = Time.time; }
            bool show = text.Length > 0 && Time.time - hintShownAt < 6f;
            var box = hint.transform.parent.gameObject;
            if (box.activeSelf != show) box.SetActive(show);
        }

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    }
}
