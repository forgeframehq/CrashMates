using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CrashMates
{
    public enum GameMode { Adventure, Chaos, TimeTrial }

    /// <summary>
    /// Front-end screens, following Sudhi's menu structure and mockups:
    /// Main (PLAY / JOIN WITH CODE / CUSTOMISE) -> Choose a Mode (Adventure, Chaos, Time Trial cards)
    /// -> Play Together (Quick Match, Private Room, Local Co-op) -> Team Lobby (in GameFlow/Hud).
    /// Online entries say "coming soon" until online play exists. Works with mouse, keyboard and
    /// any controller (uGUI + Input System UI module); B / Esc goes back.
    /// </summary>
    public class Menu : MonoBehaviour
    {
        public Action<GameMode> OnLocalCoop;
        /// <summary>Main menu "HOW TO PLAY": a guided first race.</summary>
        public Action OnTutorial;
        public Action<Color> OnBodyColour;
        public GameMode Mode { get; private set; } = GameMode.Adventure;

        static readonly Color Navy = new Color(0.04f, 0.09f, 0.22f, 0.95f);
        static readonly Color Cyan = new Color(0.10f, 0.78f, 0.95f);
        static readonly Color Orange = new Color(1f, 0.5f, 0.1f);
        static readonly Color Yellow = new Color(1f, 0.80f, 0.10f);
        static readonly Color Ink = new Color(0.05f, 0.07f, 0.15f);

        Font font;
        RectTransform root;
        GameObject main, modes, multi, custom, settings;
        GameObject current;
        Text toast; float toastUntil;
        readonly Stack<GameObject> history = new Stack<GameObject>();
        readonly Dictionary<GameObject, Selectable> firstOf = new Dictionary<GameObject, Selectable>();

        public static readonly (string name, Color colour)[] BodyColours =
        {
            ("Classic yellow", new Color(1f, 0.85f, 0.10f)),
            ("Fire red", new Color(0.92f, 0.20f, 0.18f)),
            ("Lime green", new Color(0.45f, 0.85f, 0.25f)),
            ("Grape purple", new Color(0.55f, 0.30f, 0.85f)),
            ("Snow white", new Color(0.94f, 0.94f, 0.92f)),
        };

        public static Menu Create()
        {
            var go = new GameObject("Menu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            var m = go.AddComponent<Menu>();
            m.Build();
            Look.StyleText(m.transform);
            return m;
        }

        // ---------------------------------------------------------------- build

        void Build()
        {
            font = Look.UiFont;
            var safeGo = new GameObject("SafeArea", typeof(RectTransform));
            root = safeGo.GetComponent<RectTransform>();
            root.SetParent(transform, false);
            Stretch(root, Vector2.zero, Vector2.one);
            Rect sa = Screen.safeArea;
            if (Screen.width > 0 && Screen.height > 0)
            {
                root.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
                root.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            }

            BuildMain();
            BuildModes();
            BuildMulti();
            BuildCustomise();
            BuildSettings();

            // Toast: a navy pill near the top, clear of every page's buttons.
            toastBox = Box(root, new Vector2(0.42f, 0.775f), new Vector2(0.92f, 0.86f), Navy);
            toastBox.gameObject.AddComponent<Outline>().effectColor = Orange;
            toast = Label(toastBox.transform, new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.92f), 40, TextAnchor.MiddleCenter);
            toast.fontStyle = Look.Style(FontStyle.BoldAndItalic);
            toast.text = "";
            toastBox.gameObject.SetActive(false);
            Show(main, false);
        }

        void BuildMain()
        {
            main = Page("Main");
            var t = main.transform;
            var slab = Box(t, new Vector2(-0.25f, -0.25f), new Vector2(0.40f, 1.25f), Navy);
            slab.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -7f);
            var edge = Box(t, new Vector2(0.40f, -0.25f), new Vector2(0.407f, 1.25f), Cyan);
            edge.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -7f);
            Logo(t, new Vector2(0.03f, 0.64f), new Vector2(0.38f, 0.96f), 150);
            var play = Button(t, "PLAY", ">", new Vector2(0.03f, 0.46f), new Vector2(0.36f, 0.57f), true, () => Go(modes));
            Soon(Button(t, "JOIN WITH CODE", "+", new Vector2(0.03f, 0.32f), new Vector2(0.35f, 0.42f), false, () => Toast("Online play is coming soon")));
            Button(t, "CUSTOMISE", "*", new Vector2(0.03f, 0.18f), new Vector2(0.35f, 0.28f), false, () => Go(custom));
            Button(t, "HOW TO PLAY", "?", new Vector2(0.03f, 0.04f), new Vector2(0.35f, 0.14f), false, () => OnTutorial?.Invoke());
            NameChip(t);
            // Settings cog sits left of the name chip: the far top-right corner is where Windows
            // shows its snap-layout popup over a borderless full-screen window.
            var cog = Button(t, "", "*", new Vector2(0.69f, 0.89f), new Vector2(0.74f, 0.975f), false, () => Go(settings));
            // Nothing sits beside the cog, so automatic navigation would trap a pad or keyboard on it.
            cog.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = play, selectOnDown = play };
            firstOf[main] = play;
        }

        void BuildModes()
        {
            modes = Page("Modes");
            var t = modes.transform;
            Header(t, "CHOOSE A MODE");
            NameChip(t);
            var a = Card(t, 0, "ADVENTURE", "Handcrafted courses", new Color(0.15f, 0.62f, 0.85f), "SEASIDE  SPRINT", GameMode.Adventure);
            Card(t, 1, "CHAOS", "A new course every run", new Color(0.55f, 0.28f, 0.80f), "SEASIDE  SHUFFLE", GameMode.Chaos);
            Card(t, 2, "TIME TRIAL", "Beat your best time", new Color(0.98f, 0.52f, 0.28f), "SEASIDE  AGAINST THE CLOCK", GameMode.TimeTrial);
            var chip = Box(t, new Vector2(0.02f, 0.04f), new Vector2(0.26f, 0.13f), Navy);
            chip.gameObject.AddComponent<Outline>().effectColor = Cyan;
            var l = Label(chip.transform, new Vector2(0.06f, 0f), new Vector2(0.94f, 1f), 44, TextAnchor.MiddleCenter);
            l.text = "1-2 PLAYERS";
            l.fontStyle = Look.Style(FontStyle.BoldAndItalic);
            Button(t, "CONTINUE  >", null, new Vector2(0.68f, 0.03f), new Vector2(0.98f, 0.15f), true, () => Go(multi));
            firstOf[modes] = a;
        }

        void BuildMulti()
        {
            multi = Page("Multi");
            var t = multi.transform;
            Header(t, "PLAY TOGETHER");
            NameChip(t);
            Soon(Button(t, "QUICK MATCH", ">>", new Vector2(0.3f, 0.60f), new Vector2(0.7f, 0.72f), false, () => Toast("Online matchmaking is coming soon")));
            Soon(Button(t, "PRIVATE ROOM", "#", new Vector2(0.3f, 0.44f), new Vector2(0.7f, 0.56f), false, () => Toast("Private rooms are coming soon")));
            var local = Button(t, "LOCAL CO-OP", "=", new Vector2(0.3f, 0.26f), new Vector2(0.7f, 0.40f), true, () => OnLocalCoop?.Invoke(Mode));
            var sub = Label(t, new Vector2(0.2f, 0.12f), new Vector2(0.8f, 0.2f), 32, TextAnchor.MiddleCenter);
            sub.text = "Local co-op: two controllers, or a controller + the keyboard. On your own? An AI buddy plays the other side.";
            firstOf[multi] = local;
        }

        void BuildCustomise()
        {
            custom = Page("Customise");
            var t = custom.transform;
            Header(t, "CUSTOMISE");
            NameChip(t);
            var panel = Box(t, new Vector2(0.02f, 0.18f), new Vector2(0.34f, 0.84f), Navy);
            panel.gameObject.AddComponent<Outline>().effectColor = Cyan;
            var title = Label(panel.transform, new Vector2(0.06f, 0.86f), new Vector2(0.94f, 0.97f), 40, TextAnchor.MiddleLeft);
            title.text = "DUMMY COLOUR";
            title.fontStyle = Look.Style(FontStyle.BoldAndItalic);
            Selectable first = null;
            for (int i = 0; i < BodyColours.Length; i++)
            {
                var (name, colour) = BodyColours[i];
                float y1 = 0.83f - i * 0.16f, y0 = y1 - 0.13f;
                var b = Button(panel.transform, name.ToUpperInvariant(), null, new Vector2(0.06f, y0), new Vector2(0.94f, y1), false, () =>
                {
                    PlayerPrefs.SetInt("body", Array.FindIndex(BodyColours, c => c.name == name));
                    PlayerPrefs.Save();
                    OnBodyColour?.Invoke(colour);
                    Toast(name + " it is!");
                });
                var lab = b.GetComponentInChildren<Text>();
                if (lab != null) { lab.rectTransform.anchorMin = new Vector2(0.04f, lab.rectTransform.anchorMin.y); lab.rectTransform.anchorMax = new Vector2(0.81f, lab.rectTransform.anchorMax.y); lab.alignment = TextAnchor.MiddleLeft; }
                var sw = Box(b.transform, new Vector2(0.84f, 0.18f), new Vector2(0.96f, 0.82f), colour);
                sw.raycastTarget = false;
                if (first == null) first = b;
            }
            var note = Label(t, new Vector2(0.36f, 0.04f), new Vector2(0.98f, 0.12f), 30, TextAnchor.MiddleCenter);
            note.text = "Limbs stay blue (left) and orange (right) so each player always knows their side.";
            firstOf[custom] = first;
        }

        Text soundLabel, screenLabel;
        Image toastBox;

        void BuildSettings()
        {
            settings = Page("Settings");
            var t = settings.transform;
            Header(t, "SETTINGS");
            NameChip(t);
            AudioListener.volume = PlayerPrefs.GetInt("sound", 1) == 1 ? 1f : 0f;
            var snd = Button(t, "SOUND", null, new Vector2(0.3f, 0.56f), new Vector2(0.7f, 0.70f), false, () =>
            {
                bool on = AudioListener.volume < 0.5f;
                AudioListener.volume = on ? 1f : 0f;
                PlayerPrefs.SetInt("sound", on ? 1 : 0);
                PlayerPrefs.Save();
                RefreshSettings();
            });
            soundLabel = snd.GetComponentInChildren<Text>();
            var scr = Button(t, "FULL SCREEN", null, new Vector2(0.3f, 0.38f), new Vector2(0.7f, 0.52f), false, () =>
            {
                if (Screen.fullScreenMode == FullScreenMode.Windowed)
                    Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
                else
                    Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
                Invoke(nameof(RefreshSettings), 0.2f);
            });
            screenLabel = scr.GetComponentInChildren<Text>();
            var note = Label(t, new Vector2(0.2f, 0.2f), new Vector2(0.8f, 0.3f), 32, TextAnchor.MiddleCenter);
            note.text = "Alt + Enter also switches full screen.";
            firstOf[settings] = snd;
            RefreshSettings();
        }

        void RefreshSettings()
        {
            if (soundLabel != null) soundLabel.text = AudioListener.volume > 0.5f ? "SOUND:  ON" : "SOUND:  OFF";
            if (screenLabel != null) screenLabel.text = Screen.fullScreenMode == FullScreenMode.Windowed ? "WINDOW:  1280 x 720" : "FULL SCREEN:  ON";
        }

        /// <summary>Dims an online-only button and pins a SOON tag on it.</summary>
        void Soon(Button b)
        {
            foreach (var tx in b.GetComponentsInChildren<Text>()) tx.color = new Color(1f, 1f, 1f, 0.55f);
            var tag = Box(b.transform, new Vector2(0.80f, 0.62f), new Vector2(0.99f, 1.12f), Orange);
            tag.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 6f);
            var l = Label(tag.transform, new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f), 30, TextAnchor.MiddleCenter);
            l.text = "SOON";
            l.fontStyle = Look.Style(FontStyle.BoldAndItalic);
            l.color = Color.white;
        }

        // ---------------------------------------------------------------- navigation

        public void ShowMain()
        {
            gameObject.SetActive(true);
            history.Clear();
            Show(main, false);
        }

        public void ShowMulti()
        {
            gameObject.SetActive(true);
            history.Clear();
            history.Push(main);
            history.Push(modes);
            Show(multi, false);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        void Go(GameObject screen)
        {
            if (current != null) history.Push(current);
            Show(screen, true);
        }

        void Back()
        {
            if (history.Count > 0) Show(history.Pop(), true);
        }

        void Show(GameObject screen, bool _)
        {
            foreach (var s in new[] { main, modes, multi, custom, settings }) s.SetActive(s == screen);
            if (screen == settings) RefreshSettings();
            current = screen;
            if (EventSystem.current != null && firstOf.TryGetValue(screen, out var first))
                EventSystem.current.SetSelectedGameObject(first.gameObject);
        }

        void Toast(string text)
        {
            toast.text = text;
            toastBox.gameObject.SetActive(true);
            toastUntil = Time.unscaledTime + 2f;
        }

        void Update()
        {
            if (toastUntil > 0f && Time.unscaledTime > toastUntil) { toast.text = ""; toastBox.gameObject.SetActive(false); toastUntil = 0f; }
            bool back = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            foreach (var pad in Gamepad.all) back |= pad.buttonEast.wasPressedThisFrame;
            if (back) Back();
            // Keep something selected so a controller can always navigate (a mouse click on empty space clears it).
            var es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject == null && firstOf.TryGetValue(current, out var f))
            {
                bool padMoved = false;
                foreach (var pad in Gamepad.all) padMoved |= pad.dpad.ReadValue().sqrMagnitude > 0.1f || pad.leftStick.ReadValue().sqrMagnitude > 0.25f;
                var kb = Keyboard.current;
                if (padMoved || (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)))
                    es.SetSelectedGameObject(f.gameObject);
            }
        }

        // ---------------------------------------------------------------- widgets

        GameObject Page(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(root, false);
            Stretch(rt, Vector2.zero, Vector2.one);
            return go;
        }

        void Logo(Transform t, Vector2 min, Vector2 max, int size)
        {
            var title = Label(t, min, max, size, TextAnchor.MiddleLeft);
            title.text = Hud.Logo;
            title.supportRichText = true;
            title.fontStyle = Look.Style(FontStyle.BoldAndItalic);
            title.lineSpacing = 0.85f;
            title.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 4f);
            title.GetComponent<Outline>().effectDistance = new Vector2(5f, -5f);
            var sh = title.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.9f);
            sh.effectDistance = new Vector2(8f, -8f);
        }

        void Header(Transform t, string text)
        {
            var bar = Box(t, new Vector2(0.01f, 0.885f), new Vector2(0.44f, 0.98f), Navy);
            bar.gameObject.AddComponent<Outline>().effectColor = Cyan;
            var back = Button(bar.transform, "<", null, new Vector2(0.02f, 0.1f), new Vector2(0.14f, 0.9f), false, Back);
            back.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
            var l = Label(bar.transform, new Vector2(0.17f, 0.05f), new Vector2(0.98f, 0.95f), 64, TextAnchor.MiddleLeft);
            l.text = text;
            l.fontStyle = Look.Style(FontStyle.BoldAndItalic);
        }

        void NameChip(Transform t)
        {
            var chip = Box(t, new Vector2(0.75f, 0.89f), new Vector2(0.925f, 0.975f), Navy);
            chip.gameObject.AddComponent<Outline>().effectColor = Orange;
            var dot = Box(chip.transform, new Vector2(0.05f, 0.18f), new Vector2(0.2f, 0.82f), Yellow);
            dot.raycastTarget = false;
            var l = Label(chip.transform, new Vector2(0.25f, 0f), new Vector2(0.96f, 1f), 40, TextAnchor.MiddleLeft);
            l.text = "PLAYER 1";
            l.fontStyle = Look.Style(FontStyle.BoldAndItalic);
        }

        Selectable Card(Transform t, int i, string title, string sub, Color art, string world, GameMode mode)
        {
            float x0 = 0.035f + i * 0.315f, x1 = x0 + 0.295f;
            var b = Button(t, null, null, new Vector2(x0, 0.2f), new Vector2(x1, 0.85f), false, () => { Mode = mode; Go(multi); });
            var artBox = Box(b.transform, new Vector2(0.03f, 0.27f), new Vector2(0.97f, 0.97f), art);
            artBox.raycastTarget = false;
            // Simple stylised scene: sky band, hazard deck, a dummy silhouette.
            Box(artBox.transform, new Vector2(0f, 0f), new Vector2(1f, 0.3f), art * 0.7f).raycastTarget = false;
            Box(artBox.transform, new Vector2(0.1f, 0.22f), new Vector2(0.9f, 0.3f), Yellow).raycastTarget = false;
            Box(artBox.transform, new Vector2(0.45f, 0.36f), new Vector2(0.55f, 0.62f), Yellow).raycastTarget = false;
            Box(artBox.transform, new Vector2(0.465f, 0.64f), new Vector2(0.535f, 0.74f), Yellow).raycastTarget = false;
            Box(artBox.transform, new Vector2(0.30f, 0.52f), new Vector2(0.45f, 0.56f), Cyan).raycastTarget = false;
            Box(artBox.transform, new Vector2(0.55f, 0.52f), new Vector2(0.70f, 0.56f), Orange).raycastTarget = false;
            Box(artBox.transform, new Vector2(0.43f, 0.30f), new Vector2(0.48f, 0.38f), Cyan).raycastTarget = false;
            Box(artBox.transform, new Vector2(0.52f, 0.30f), new Vector2(0.57f, 0.38f), Orange).raycastTarget = false;
            var w = Label(artBox.transform, new Vector2(0.05f, 0.78f), new Vector2(0.95f, 0.96f), 30, TextAnchor.MiddleCenter);
            w.text = world;
            var tl = Label(b.transform, new Vector2(0.05f, 0.11f), new Vector2(0.95f, 0.25f), 72, TextAnchor.MiddleCenter);
            tl.text = title;
            tl.fontStyle = Look.Style(FontStyle.BoldAndItalic);
            var sl = Label(b.transform, new Vector2(0.05f, 0.02f), new Vector2(0.95f, 0.11f), 34, TextAnchor.MiddleCenter);
            sl.text = sub;
            sl.fontStyle = FontStyle.Italic;
            b.gameObject.AddComponent<OnSelect>().action = () => Mode = mode;
            return b;
        }

        /// <summary>Angled-look button: navy with a cyan outline, or the yellow primary. Turns yellow when selected.</summary>
        Button Button(Transform parent, string text, string icon, Vector2 min, Vector2 max, bool primary, Action onClick)
        {
            var img = Box(parent, min, max, Color.white);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            var cb = b.colors;
            // Exactly one yellow button: the selected one. The mouse selects what it hovers, so
            // hover and keyboard/pad selection never light up two buttons at once.
            cb.normalColor = Navy;
            cb.highlightedColor = Navy;
            cb.selectedColor = Yellow;
            cb.pressedColor = new Color(1f, 0.7f, 0.05f);
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.06f;
            b.colors = cb;
            b.onClick.AddListener(() => onClick());
            img.gameObject.AddComponent<Outline>().effectColor = Cyan;
            Text label = null;
            if (string.IsNullOrEmpty(text) && !string.IsNullOrEmpty(icon))
            {
                var ic = Label(img.transform, new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f), 90, TextAnchor.MiddleCenter);
                ic.text = icon;
            }
            else if (!string.IsNullOrEmpty(text))
            {
                bool hasIcon = !string.IsNullOrEmpty(icon);
                if (hasIcon)
                {
                    var ic = Label(img.transform, new Vector2(0.03f, 0.1f), new Vector2(0.17f, 0.9f), 60, TextAnchor.MiddleCenter);
                    ic.text = icon;
                    ic.color = Color.white;
                }
                label = Label(img.transform, new Vector2(hasIcon ? 0.2f : 0.05f, 0.08f), new Vector2(0.95f, 0.92f), 60, hasIcon ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
                label.text = text;
                label.fontStyle = Look.Style(FontStyle.BoldAndItalic);
                label.color = Color.white;
            }
            var tint = img.gameObject.AddComponent<SelectTint>();
            tint.primary = primary;
            return b;
        }

        Image Box(Transform parent, Vector2 min, Vector2 max, Color c)
        {
            var go = new GameObject("Box", typeof(RectTransform), typeof(Image));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            Stretch(rt, min, max);
            var img = go.GetComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        Text Label(Transform parent, Vector2 min, Vector2 max, int size, TextAnchor anchor)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(Outline));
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
            o.effectColor = new Color(0f, 0f, 0f, 0.7f);
            o.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        static void Stretch(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        /// <summary>Text on a navy button turns dark when the button goes yellow (selected or hovered).</summary>
        class SelectTint : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler
        {
            public bool primary;
            bool selected, hovered;
            void Apply()
            {
                bool on = selected;
                foreach (var t in GetComponentsInChildren<Text>())
                {
                    if (t.transform.parent != transform) continue;
                    t.color = on ? Ink : Color.white;
                    var o = t.GetComponent<Outline>();
                    if (o != null) o.enabled = !on;
                }
                transform.localScale = on ? Vector3.one * 1.03f : Vector3.one;
            }
            public void OnSelect(BaseEventData e) { selected = true; Apply(); }
            public void OnDeselect(BaseEventData e) { selected = false; Apply(); }
            public void OnPointerEnter(PointerEventData e)
            {
                hovered = true;
                if (EventSystem.current != null && GetComponent<Selectable>() != null) EventSystem.current.SetSelectedGameObject(gameObject);
                Apply();
            }
            void Start() => Apply();
            public void OnPointerExit(PointerEventData e) { hovered = false; Apply(); }
        }

        class OnSelect : MonoBehaviour, ISelectHandler
        {
            public Action action;
            void ISelectHandler.OnSelect(BaseEventData e) => action?.Invoke();
        }
    }
}
