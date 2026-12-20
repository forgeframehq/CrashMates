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
        Text lobbyMode, lobbyCourse, lobbyStart, cardAName, cardBName, cardAReady, cardBReady;
        Image cardATag, cardBTag;
        Image leftTag, rightTag, barBack, barFill;
        Text leftTagText, rightTagText, markerLText, markerRText;
        RectTransform markerL, markerR;
        readonly System.Collections.Generic.List<Image> dots = new System.Collections.Generic.List<Image>();
        int dotsReached = -1;

        public static Hud Create()
        {
            var go = new GameObject("HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var hud = go.AddComponent<Hud>();
            hud.Layout();
            Look.StyleText(hud.transform);
            return hud;
        }

        void Layout()
        {
            font = Look.UiFont;

            var safeGo = new GameObject("SafeArea", typeof(RectTransform));
            safe = safeGo.GetComponent<RectTransform>();
            safe.SetParent(transform, false);
            Stretch(safe, Vector2.zero, Vector2.one);
            ApplySafeArea();

            // Always-on layer.
            center = MakeText(safe, "Center", new Vector2(0.1f, 0.42f), new Vector2(0.9f, 0.68f), 150, TextAnchor.MiddleCenter);
            sub = MakeText(safe, "Sub", new Vector2(0.1f, 0.30f), new Vector2(0.9f, 0.42f), 46, TextAnchor.MiddleCenter);

            // Team Lobby (look from Sudhi's lobby mockup): header top left, a card per side with
            // who holds it, the live dummy in the middle (players can already wobble their half),
            // course picker, swap sides and the yellow START GAME at the bottom.
            joinPanel = Group("Lobby");
            var jp = joinPanel.transform;
            var head = Panel(jp, new Vector2(0.01f, 0.885f), new Vector2(0.50f, 0.98f));
            head.color = PillColor;
            title = MakeText(head.transform, "Title", new Vector2(0.03f, 0.05f), new Vector2(0.97f, 0.95f), 60, TextAnchor.MiddleLeft);
            title.supportRichText = true;
            title.fontStyle = Look.Style(FontStyle.BoldAndItalic);
            title.text = "<color=#FFC81A>TWO BRAINS ONE DUMMY</color>  |  TEAM LOBBY";
            var modeBox = Panel(jp, new Vector2(0.72f, 0.89f), new Vector2(0.99f, 0.975f));
            modeBox.color = PillColor;
            lobbyMode = MakeText(modeBox.transform, "Mode", new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f), 44, TextAnchor.MiddleCenter);
            lobbyMode.fontStyle = Look.Style(FontStyle.BoldAndItalic);
            slotABox = Card(jp, new Vector2(0.03f, 0.36f), new Vector2(0.29f, 0.68f), "LEFT SIDE", out cardATag, out cardAName, out cardAReady);
            slotBBox = Card(jp, new Vector2(0.71f, 0.36f), new Vector2(0.97f, 0.68f), "RIGHT SIDE", out cardBTag, out cardBName, out cardBReady);
            slotA = cardAName; slotB = cardBName;
            var courseBox = Panel(jp, new Vector2(0.02f, 0.04f), new Vector2(0.34f, 0.14f));
            courseBox.color = PillColor;
            lobbyCourse = MakeText(courseBox.transform, "Course", new Vector2(0.03f, 0.05f), new Vector2(0.97f, 0.95f), 44, TextAnchor.MiddleCenter);
            lobbyCourse.fontStyle = Look.Style(FontStyle.BoldAndItalic);
            var swapBox = Panel(jp, new Vector2(0.38f, 0.05f), new Vector2(0.62f, 0.13f));
            swapBox.color = PillColor;
            var swap = MakeText(swapBox.transform, "Swap", new Vector2(0.03f, 0.05f), new Vector2(0.97f, 0.95f), 40, TextAnchor.MiddleCenter);
            swap.fontStyle = Look.Style(FontStyle.BoldAndItalic);
            swap.text = "SWAP SIDES  (X / Tab)";
            var start = Panel(jp, new Vector2(0.66f, 0.03f), new Vector2(0.98f, 0.15f));
            start.color = new Color(1f, 0.80f, 0.10f);
            Clickable(start, () => StartClicked = true);
            Clickable(swapBox, () => SwapClicked = true);
            lobbyStart = MakeText(start.transform, "Start", new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.95f), 56, TextAnchor.MiddleCenter);
            lobbyStart.fontStyle = Look.Style(FontStyle.BoldAndItalic);
            lobbyStart.color = new Color(0.05f, 0.07f, 0.15f);
            lobbyStart.GetComponent<Outline>().enabled = false;
            var joinHelp = MakeText(jp, "JoinHelp", new Vector2(0.2f, 0.16f), new Vector2(0.8f, 0.22f), 26, TextAnchor.MiddleCenter);
            joinHelp.text = "Join: press A on a controller or SPACE on the keyboard.  One player? You get an AI buddy.  B / Esc: leave";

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
            help = MakeText(rp, "Help", new Vector2(0.1f, 0.015f), new Vector2(0.9f, 0.065f), 26, TextAnchor.MiddleCenter);
            help.color = new Color(1f, 1f, 1f, 0.85f);

            // Hand tags live on the full canvas (not the safe area) so they follow the hands exactly.
            markerL = Marker("TagL", out markerLText);
            markerR = Marker("TagR", out markerRText);

            // How to Play card (right side, clear of the dummy) and the pause screen.
            tutorialPanel = Group("Tutorial");
            // Top edge stays under the hint bar (0.745) so the two never overlap.
            var tb = Panel(tutorialPanel.transform, new Vector2(0.64f, 0.28f), new Vector2(0.985f, 0.73f));
            tb.color = new Color(0.05f, 0.08f, 0.18f, 0.9f);
            tb.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 0.80f, 0.10f);
            tutTitle = MakeText(tb.transform, "TutTitle", new Vector2(0.05f, 0.83f), new Vector2(0.95f, 0.97f), 44, TextAnchor.MiddleLeft);
            tutTitle.color = new Color(1f, 0.80f, 0.10f);
            // Key caps: the actual keys / buttons for this step, drawn as buttons.
            for (int i = 0; i < 3; i++)
            {
                float x0 = 0.05f + i * 0.31f;
                var cap = KeyCap(tb.transform, new Vector2(x0, 0.66f), new Vector2(x0 + 0.29f, 0.81f), out var capText);
                var capLabel = MakeText(tb.transform, "CapLabel", new Vector2(x0, 0.58f), new Vector2(x0 + 0.29f, 0.66f), 24, TextAnchor.MiddleCenter);
                tutCaps[i] = (cap, capText, capLabel);
            }
            tutBody = MakeText(tb.transform, "TutBody", new Vector2(0.05f, 0.2f), new Vector2(0.95f, 0.56f), 34, TextAnchor.UpperLeft);
            tutFoot = MakeText(tb.transform, "TutFoot", new Vector2(0.05f, 0.04f), new Vector2(0.95f, 0.2f), 30, TextAnchor.MiddleLeft);
            tutorialPanel.SetActive(false);

            pausePanel = Group("Pause");
            var dim = Panel(pausePanel.transform, Vector2.zero, Vector2.one);
            dim.color = new Color(0.02f, 0.03f, 0.08f, 0.78f);
            var pt = MakeText(pausePanel.transform, "PauseTitle", new Vector2(0.1f, 0.82f), new Vector2(0.9f, 0.94f), 80, TextAnchor.MiddleCenter);
            pt.text = "PAUSED";
            ControlsColumn(pausePanel.transform, new Vector2(0.06f, 0.28f), new Vector2(0.48f, 0.8f), "XBOX CONTROLLER", Keymap.Pad);
            ControlsColumn(pausePanel.transform, new Vector2(0.52f, 0.28f), new Vector2(0.94f, 0.8f), "KEYBOARD", Keymap.Keyboard);
            pauseControls = MakeText(pausePanel.transform, "Controls", new Vector2(0.08f, 0.19f), new Vector2(0.92f, 0.27f), 28, TextAnchor.MiddleCenter);
            var resume = Panel(pausePanel.transform, new Vector2(0.27f, 0.08f), new Vector2(0.49f, 0.18f));
            resume.color = new Color(1f, 0.80f, 0.10f);
            var rt = MakeText(resume.transform, "Resume", new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.95f), 40, TextAnchor.MiddleCenter);
            rt.text = "RESUME  (A / Enter)";
            rt.color = new Color(0.05f, 0.07f, 0.15f);
            rt.GetComponent<Outline>().enabled = false;
            Clickable(resume, () => ResumeClicked = true);
            var quit = Panel(pausePanel.transform, new Vector2(0.51f, 0.08f), new Vector2(0.73f, 0.18f));
            quit.color = PillColor;
            var qt = MakeText(quit.transform, "Quit", new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.95f), 40, TextAnchor.MiddleCenter);
            qt.text = "QUIT RACE  (B / Esc)";
            Clickable(quit, () => QuitClicked = true);
            pausePanel.SetActive(false);
            ShowMarkers(false);
            timing = new TimingHud(safe, font);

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

        /// <summary>Lobby buttons the mouse can click too (START GAME, SWAP SIDES); GameFlow reads
        /// and clears these flags.</summary>
        public bool StartClicked, SwapClicked, ResumeClicked, QuitClicked;
        public TimingHud timing;
        GameObject tutorialPanel, pausePanel;
        Text tutTitle, tutBody, tutFoot, pauseControls;

        readonly (Image cap, Text key, Text label)[] tutCaps = new (Image, Text, Text)[3];

        /// <summary>How to Play card; null title hides it. caps = up to 3 "KEY|what it does" pairs
        /// drawn as key buttons.</summary>
        public void ShowTutorial(string title, string body, string foot, params string[] caps)
        {
            bool on = !string.IsNullOrEmpty(title);
            if (tutorialPanel.activeSelf != on) tutorialPanel.SetActive(on);
            // The "sides" line moves left while the card is up, so it never runs under the card.
            if (sides != null)
            {
                sides.rectTransform.anchorMin = new Vector2(on ? 0.12f : 0.25f, sides.rectTransform.anchorMin.y);
                sides.rectTransform.anchorMax = new Vector2(on ? 0.62f : 0.75f, sides.rectTransform.anchorMax.y);
            }
            if (!on) return;
            tutTitle.text = title; tutBody.text = body; tutFoot.text = foot;
            for (int i = 0; i < tutCaps.Length; i++)
            {
                bool has = caps != null && i < caps.Length && !string.IsNullOrEmpty(caps[i]);
                tutCaps[i].cap.gameObject.SetActive(has);
                tutCaps[i].label.gameObject.SetActive(has);
                if (!has) continue;
                var parts = caps[i].Split('|');
                tutCaps[i].key.text = parts[0];
                tutCaps[i].label.text = parts.Length > 1 ? parts[1] : "";
            }
        }

        /// <summary>A light key-cap button with dark text (keyboard key or pad button).</summary>
        Image KeyCap(Transform parent, Vector2 min, Vector2 max, out Text text)
        {
            var cap = Panel(parent, min, max);
            cap.color = new Color(0.93f, 0.94f, 0.97f);
            var sh = cap.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.6f);
            sh.effectDistance = new Vector2(0f, -5f);
            text = MakeText(cap.transform, "Key", new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.95f), 34, TextAnchor.MiddleCenter);
            text.color = new Color(0.06f, 0.08f, 0.16f);
            text.GetComponent<Outline>().enabled = false;
            return cap;
        }

        /// <summary>One column of the fixed control set: key caps on the left, what they do on the right.</summary>
        void ControlsColumn(Transform parent, Vector2 min, Vector2 max, string heading, (string key, string what)[] rows)
        {
            var col = Panel(parent, min, max);
            col.color = new Color(0.06f, 0.09f, 0.16f, 0.85f);
            var h = MakeText(col.transform, "Heading", new Vector2(0.04f, 0.88f), new Vector2(0.96f, 0.99f), 38, TextAnchor.MiddleLeft);
            h.text = heading;
            h.color = new Color(1f, 0.80f, 0.10f);
            float rowH = 0.86f / rows.Length;
            for (int i = 0; i < rows.Length; i++)
            {
                float top = 0.86f - i * rowH, bottom = top - rowH;
                KeyCap(col.transform, new Vector2(0.03f, bottom + rowH * 0.12f), new Vector2(0.33f, top - rowH * 0.12f), out var k);
                k.text = rows[i].key;
                var w = MakeText(col.transform, "What", new Vector2(0.37f, bottom), new Vector2(0.98f, top), 28, TextAnchor.MiddleLeft);
                w.text = rows[i].what;
            }
        }

        public void ShowPause(bool on, string controls)
        {
            pausePanel.SetActive(on);
            if (on) pauseControls.text = controls;
            pausePanel.transform.SetAsLastSibling();
        }

        static void Clickable(Image img, System.Action onClick)
        {
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => onClick());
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
            t.fontStyle = Look.Style(FontStyle.Bold);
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

        public void ShowNone()
        {
            joinPanel.SetActive(false);
            racePanel.SetActive(false);
            if (tutorialPanel != null) tutorialPanel.SetActive(false);
            center.text = sub.text = "";
            ShowMarkers(false);
        }

        public void ShowJoin(bool on)
        {
            joinPanel.SetActive(on);
            racePanel.SetActive(!on);
        }

        Image Card(Transform parent, Vector2 min, Vector2 max, string side, out Image tag, out Text name, out Text ready)
        {
            var box = Panel(parent, min, max);
            box.color = PillColor;
            box.gameObject.AddComponent<Outline>().effectDistance = new Vector2(4f, -4f);
            tag = Panel(box.transform, new Vector2(0.05f, 0.74f), new Vector2(0.28f, 0.94f));
            var tagText = MakeText(tag.transform, "Tag", Vector2.zero, Vector2.one, 44, TextAnchor.MiddleCenter);
            tagText.name = "TagText";
            var sideText = MakeText(box.transform, "Side", new Vector2(0.32f, 0.74f), new Vector2(0.97f, 0.94f), 44, TextAnchor.MiddleLeft);
            sideText.text = side;
            sideText.fontStyle = Look.Style(FontStyle.BoldAndItalic);
            var nameBox = Panel(box.transform, new Vector2(0.05f, 0.40f), new Vector2(0.95f, 0.68f));
            nameBox.color = new Color(1f, 1f, 1f, 0.07f);
            name = MakeText(nameBox.transform, "Name", new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f), 40, TextAnchor.MiddleCenter);
            var readyBox = Panel(box.transform, new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.32f));
            ready = MakeText(readyBox.transform, "Ready", new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f), 46, TextAnchor.MiddleCenter);
            ready.fontStyle = Look.Style(FontStyle.BoldAndItalic);
            return box;
        }

        /// <summary>One lobby card: side 0 = left, 1 = right. label null = nobody has joined for it.</summary>
        public void SetCard(int side, string label, string device, Color colour)
        {
            var box = side == 0 ? slotABox : slotBBox;
            var tag = side == 0 ? cardATag : cardBTag;
            var name = side == 0 ? cardAName : cardBName;
            var ready = side == 0 ? cardAReady : cardBReady;
            box.GetComponent<Outline>().effectColor = colour;
            tag.color = colour;
            tag.GetComponentInChildren<Text>().text = label ?? "P" + (side + 1);
            bool joined = label != null;
            name.text = joined ? device : "Press A, Space or Enter";
            ready.text = joined ? "READY" : "WAITING...";
            ready.transform.parent.GetComponent<Image>().color = joined ? new Color(0.10f, 0.55f, 0.20f) : new Color(1f, 1f, 1f, 0.1f);
        }

        public void SetLobby(string mode, string course, string start)
        {
            lobbyMode.text = mode;
            lobbyCourse.text = course;
            lobbyStart.text = start;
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
            t.fontStyle = Look.Style(FontStyle.BoldAndItalic);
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

        /// <summary>Text on one hand tag (the AI buddy's cues: "JUMP!", "YOUR STEP!").</summary>
        public void SetMarkerText(bool left, string text)
        {
            var t = left ? markerLText : markerRText;
            if (t.text == text) return;
            t.text = text;
            var rt = (left ? markerL : markerR);
            rt.sizeDelta = new Vector2(Mathf.Max(78f, 26f * text.Length + 24f), 50f);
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

        float hintShownAt, helpShownAt;
        string helpLine = "";

        /// <summary>One short control line at the bottom that fades out after a few seconds
        /// (Sudhi's photo: two lines of help cluttered the view). Call every frame.</summary>
        public void SetHelp(string text)
        {
            text ??= "";
            if (text != helpLine) { helpLine = text; help.text = text; helpShownAt = Time.time; }
            float age = Time.time - helpShownAt;
            float a = age < 7f ? 0.85f : Mathf.Clamp01(1f - (age - 7f)) * 0.85f;
            help.color = new Color(1f, 1f, 1f, a);
        }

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
