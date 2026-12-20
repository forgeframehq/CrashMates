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

            // Join screen.
            joinPanel = Group("Join");
            var jp = joinPanel.transform;
            title = MakeText(jp, "Title", new Vector2(0.05f, 0.74f), new Vector2(0.95f, 0.96f), 170, TextAnchor.MiddleCenter);
            title.text = "CRASH MATES";
            title.color = Look.DummyBody;
            var tagline = MakeText(jp, "Tagline", new Vector2(0.1f, 0.67f), new Vector2(0.9f, 0.75f), 44, TextAnchor.MiddleCenter);
            tagline.text = "Two players. One body. Each of you gets one arm and one leg.";
            slotABox = Panel(jp, new Vector2(0.08f, 0.30f), new Vector2(0.48f, 0.62f));
            slotA = MakeText(slotABox.transform, "SlotA", new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f), 46, TextAnchor.MiddleCenter);
            slotBBox = Panel(jp, new Vector2(0.52f, 0.30f), new Vector2(0.92f, 0.62f));
            slotB = MakeText(slotBBox.transform, "SlotB", new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f), 46, TextAnchor.MiddleCenter);
            var joinHelp = MakeText(jp, "JoinHelp", new Vector2(0.05f, 0.03f), new Vector2(0.95f, 0.27f), 34, TextAnchor.MiddleCenter);
            joinHelp.text =
                "Join: press A on a controller, SPACE (keyboard left half) or ENTER (keyboard right half).\n" +
                "Then press it again to start. One player alone controls both sides.  B / Esc: leave.";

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
            sides = MakeText(rp, "Sides", new Vector2(0.24f, 0.78f), new Vector2(0.76f, 0.82f), 30, TextAnchor.MiddleCenter);
            var hintBox = Panel(rp, new Vector2(0.12f, 0.12f), new Vector2(0.88f, 0.22f));
            hintBox.color = PillColor;
            hint = MakeText(hintBox.transform, "Hint", new Vector2(0.03f, 0.05f), new Vector2(0.97f, 0.95f), 44, TextAnchor.MiddleCenter);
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

        public void SetHint(string text)
        {
            hint.text = text;
            hint.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    }
}
