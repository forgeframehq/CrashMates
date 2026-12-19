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

            // Race layer.
            racePanel = Group("Race");
            var rp = racePanel.transform;
            var timerBox = Panel(rp, new Vector2(0.01f, 0.88f), new Vector2(0.22f, 0.98f));
            timer = MakeText(timerBox.transform, "Timer", new Vector2(0.05f, 0f), new Vector2(0.95f, 1f), 64, TextAnchor.MiddleCenter);
            var cpBox = Panel(rp, new Vector2(0.74f, 0.88f), new Vector2(0.99f, 0.98f));
            checkpoint = MakeText(cpBox.transform, "Checkpoint", new Vector2(0.05f, 0f), new Vector2(0.95f, 1f), 44, TextAnchor.MiddleCenter);
            sides = MakeText(rp, "Sides", new Vector2(0.24f, 0.88f), new Vector2(0.72f, 0.98f), 44, TextAnchor.MiddleCenter);
            var hintBox = Panel(rp, new Vector2(0.12f, 0.12f), new Vector2(0.88f, 0.22f));
            hint = MakeText(hintBox.transform, "Hint", new Vector2(0.03f, 0.05f), new Vector2(0.97f, 0.95f), 44, TextAnchor.MiddleCenter);
            help = MakeText(rp, "Help", new Vector2(0.02f, 0.01f), new Vector2(0.98f, 0.11f), 30, TextAnchor.MiddleCenter);
            help.color = new Color(1f, 1f, 1f, 0.85f);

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

        public void SetHint(string text)
        {
            hint.text = text;
            hint.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    }
}
