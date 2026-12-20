using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CrashMates
{
    /// <summary>Starts the game in any scene, even an empty one.</summary>
    public static class Boot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start()
        {
            if (Object.FindAnyObjectByType<GameFlow>() == null)
                new GameObject("CrashMates").AddComponent<GameFlow>();
        }
    }

    /// <summary>Join screen → countdown → race → result, and the glue between input, dummy and course.</summary>
    public class GameFlow : MonoBehaviour
    {
        enum State { Menu, Join, Countdown, Race, Finished }

        State state;
        readonly List<Seat> seats = new List<Seat>();
        float joinedAt;
        Course course;
        Dummy dummy;
        CameraRig rig;
        Hud hud;
        Menu menu;
        GameMode mode = GameMode.Adventure;
        bool swapped;                    // lobby: P2 takes the left side
        /// <summary>One player: an AI buddy drives the other half (Y toggles; off = solo both sides).</summary>
        bool buddyOn = true;
        Buddy buddy;
        readonly Seat buddySeat = new Seat { kind = DeviceKind.Gamepad, pad = null, label = "AI" };
        bool WithBuddy => seats.Count == 1 && buddyOn;
        bool Duo => seats.Count >= 2 || WithBuddy;
        bool chaosFresh;                 // the current Chaos course hasn't been raced yet
        string courseLabel = "Seaside Sprint";
        Seat leftSeat, rightSeat;        // who drives which side this round (duo)
        float stateTime, raceTime;
        string helpText = "";
        int lastCount = -1;
        int checkpointIndex;
        string flash; float flashUntil;
        float best;

        // Read by the test bot.
        public string StateName => state.ToString();
        public float StateTime => stateTime;
        public float RaceTime => raceTime;
        public bool LeftSeatIsFirst => seats.Count == 0 || leftSeat == seats[0];
        public string CheckpointName => course.checkpoints[checkpointIndex].name;

        void Awake()
        {
            Application.targetFrameRate = 120;
            QualitySettings.vSyncCount = 1;
            Time.fixedDeltaTime = 1f / 60f;
            Physics.defaultSolverIterations = 12;
            Physics.defaultSolverVelocityIterations = 4;

            Scenery.Setup();
            course = Course.Build();
            Dress.Course(course.transform);
            course.OnGateOpened += () => { Flash("Gate open!"); Audio.Say("vo_gate"); };
            rig = CameraRig.Create();
            rig.course = course;
            Scenery.SetupCamera(rig.Cam);
            hud = Hud.Create();

            dummy = Dummy.Create(course.StartSpawn, Look.PlayerOne, Look.PlayerTwo);
            dummy.controlsEnabled = false;
            rig.target = dummy.pelvis.transform;
            rig.Snap();
            dummy.OnStepSide += OnStep;
            dummy.OnJumpResult += OnJumpResult;

            int body = PlayerPrefs.GetInt("body", 0);
            if (body > 0 && body < Menu.BodyColours.Length) dummy.SetBody(Menu.BodyColours[body].colour);

            menu = Menu.Create();
            menu.OnLocalCoop = m => { mode = m; menu.Hide(); EnterJoin(); };
            menu.OnBodyColour = c => dummy.SetBody(c);

            best = PlayerPrefs.GetFloat("best_seaside_v2", 0f);
            // The test bot skips the menus and goes straight to the lobby.
            if (Bot.Wanted()) { menu.Hide(); EnterJoin(); }
            else EnterMenu(true);

            if (Bot.Wanted()) gameObject.AddComponent<Bot>().Init(this, dummy, course);
        }

        // ---------------------------------------------------------------- states

        void EnterMenu(bool fromStart)
        {
            state = State.Menu;
            stateTime = 0f;
            Audio.Music("music_menu");
            seats.Clear();
            hud.ShowNone();
            rig.Override = null;
            dummy.controlsEnabled = false;
            dummy.Respawn(course.StartSpawn, Vector3.forward);
            rig.Snap();
            if (fromStart) menu.ShowMain(); else menu.ShowMulti();
        }

        static string ModeName(GameMode m) => m switch
        {
            GameMode.Chaos => "CHAOS",
            GameMode.TimeTrial => "TIME TRIAL",
            _ => "ADVENTURE",
        };

        void EnterJoin()
        {
            Audio.Music("music_menu");
            state = State.Join;
            stateTime = 0f;
            hud.ShowJoin(true);
            rig.Override = CameraRig.Lobby;
            if (mode == GameMode.Chaos) { if (!chaosFresh) NewChaosCourse(); }
            else if (courseLabel != "Seaside Sprint") { LoadCourse(Course.FirstCourse); courseLabel = "Seaside Sprint"; }
            course.ResetCourse();
            dummy.Respawn(course.StartSpawn, Vector3.forward);
            rig.Snap();
            hud.center.text = "";
            hud.sub.text = best > 0f ? "Best time: " + FormatTime(best) : "";
            dummy.controlsEnabled = false;
            RefreshSlots();
        }

        // ---------------------------------------------------------------- courses

        /// <summary>Swap in a new course built from this layout (the old one is removed).</summary>
        void LoadCourse(IList<Course.SectionKind> layout)
        {
            if (course != null) Destroy(course.gameObject);
            course = Course.Build(layout);
            Dress.Course(course.transform);
            course.OnGateOpened += () => { Flash("Gate open!"); Audio.Say("vo_gate"); };
            rig.course = course;
            checkpointIndex = 0;
            dummy.Respawn(course.StartSpawn, Vector3.forward);
            rig.Snap();
        }

        void NewChaosCourse()
        {
            var layout = Course.ChaosLayout(System.Environment.TickCount, 5);
            LoadCourse(layout);
            var names = new List<string>();
            for (int i = 1; i < layout.Count - 1; i++) names.Add(SectionName(layout[i]));
            courseLabel = "Chaos: " + string.Join(", ", names);
            chaosFresh = true;
        }

        static string SectionName(Course.SectionKind k) => k switch
        {
            Course.SectionKind.MonkeyBars => "Bars",
            Course.SectionKind.Sweeper => "Sweeper",
            _ => k.ToString(),
        };

        void EnterCountdown()
        {
            lastCount = -1;
            state = State.Countdown;
            stateTime = 0f;
            hud.ShowJoin(false);
            // Chaos: "a new course every run".
            if (mode == GameMode.Chaos) { if (!chaosFresh) NewChaosCourse(); chaosFresh = false; }
            course.ResetCourse();
            checkpointIndex = 0;
            raceTime = 0f;
            dummy.Respawn(course.StartSpawn, Vector3.forward);
            dummy.controlsEnabled = false;
            rig.Snap();
            hud.SetProgressMarks(ProgressMarks());

            rig.Override = null;
            rig.Snap();
            hud.SetHelp("");   // the control line shows again, fresh, when the race starts
            if (Duo)
            {
                AssignSides();   // sides as chosen in the lobby (Swap Sides)
                dummy.SetColors(leftSeat.color, rightSeat.color);
                hud.SetSides(leftSeat.label, leftSeat.color, rightSeat.label, rightSeat.color);
                hud.sides.text = "";
                hud.sub.text = $"<color=#{Hud.Hex(leftSeat.color)}>{leftSeat.label} has the LEFT arm + leg</color>\n<color=#{Hud.Hex(rightSeat.color)}>{rightSeat.label} has the RIGHT arm + leg</color>";
                helpText = HelpDuo();
            }
            else
            {
                leftSeat = rightSeat = seats[0];
                dummy.SetColors(Look.PlayerOne, Look.PlayerTwo);
                hud.SetSides("P1", Look.PlayerOne, "P1", Look.PlayerTwo);
                hud.sides.text = "Solo: you have both sides";
                hud.sub.text = "Solo run: you control both sides";
                helpText = HelpSolo(seats[0]);
            }
        }

        void EnterRace()
        {
            Audio.Say("vo_go");
            Audio.Music("music_race");
            state = State.Race;
            stateTime = 0f;
            dummy.controlsEnabled = true;
            hud.center.text = "";
            hud.sub.text = "";
            Flash("GO!");
        }

        void EnterFinished()
        {
            Audio.Say("vo_finish");
            Look.Fx("Confetti", dummy.Center + Vector3.up * 1.5f, 1.5f);
            state = State.Finished;
            stateTime = 0f;
            dummy.controlsEnabled = false;
            bool record = mode != GameMode.Chaos && (best <= 0f || raceTime < best);
            if (record) { best = raceTime; PlayerPrefs.SetFloat("best_seaside_v2", best); PlayerPrefs.Save(); }
            hud.center.text = FormatTime(raceTime);
            hud.sub.text = (record ? "New best time!\n" : "Best: " + FormatTime(best) + "\n") +
                           "A / Space / Enter: race again    B / Esc: back to the lobby";
        }

        // ---------------------------------------------------------------- loop

        void Update()
        {
            stateTime += Time.deltaTime;
            foreach (var s in seats) s.UpdateRumble();
            if (rhythmUntil > 0f && Time.time > rhythmUntil) { hud.sides.text = ""; rhythmUntil = 0f; }
            DropDisconnected();
            switch (state)
            {
                case State.Menu: dummy.SetInput(default, default); break;
                case State.Join: UpdateJoin(); break;
                case State.Countdown: UpdateCountdown(); break;
                case State.Race: UpdateRace(); break;
                case State.Finished: UpdateFinished(); break;
            }
            if (state != State.Join && state != State.Finished && state != State.Menu)
                hud.center.text = Time.time < flashUntil ? flash : (state == State.Countdown ? hud.center.text : "");
        }

        void UpdateJoin()
        {
            // Join new devices.
            var kb = Keyboard.current;
            foreach (var pad in Gamepad.all)
            {
                if (seats.Count >= 2) break;
                if (seats.Exists(s => s.Is(pad))) continue;
                if (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)
                    Join(new Seat { kind = DeviceKind.Gamepad, pad = pad });
            }
            if (kb != null && seats.Count < 2)
            {
                if (kb.spaceKey.wasPressedThisFrame && !seats.Exists(s => s.kind == DeviceKind.KeyboardLeft))
                    Join(new Seat { kind = DeviceKind.KeyboardLeft });
                else if ((kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) && !seats.Exists(s => s.kind == DeviceKind.KeyboardRight))
                    Join(new Seat { kind = DeviceKind.KeyboardRight });
            }

            // Leave / start.
            for (int i = seats.Count - 1; i >= 0; i--)
            {
                var s = seats[i];
                if (s.BackPressed()) { seats.RemoveAt(i); Relabel(); RefreshSlots(); return; }
            }
            if (seats.Count == 0 && stateTime > 0.3f)
            {
                bool back = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
                foreach (var pad in Gamepad.all) back |= pad.buttonEast.wasPressedThisFrame;
                if (back && !Bot.Wanted()) { EnterMenu(false); return; }
            }
            bool clickStart = hud.StartClicked, clickSwap = hud.SwapClicked;
            hud.StartClicked = hud.SwapClicked = false;
            if (seats.Count > 0 && clickStart) { EnterCountdown(); return; }
            if (seats.Count > 0 && Time.time - joinedAt > 0.25f)
                foreach (var s in seats)
                    if (s.ConfirmPressed()) { EnterCountdown(); return; }

            // Swap sides (X on a controller, Tab on the keyboard).
            var kbd = Keyboard.current;
            bool swapPressed = kbd != null && kbd.tabKey.wasPressedThisFrame;
            foreach (var s in seats) swapPressed |= s.kind == DeviceKind.Gamepad && s.pad != null && s.pad.buttonWest.wasPressedThisFrame;
            swapPressed |= clickSwap;
            if (swapPressed && Duo) { swapped = !swapped; RefreshSlots(); }

            // One player: Y (or the Y key) switches between an AI buddy and playing both sides.
            if (seats.Count == 1)
            {
                var one = seats[0];
                bool toggle = one.kind == DeviceKind.Gamepad ? one.pad != null && one.pad.buttonNorth.wasPressedThisFrame
                                                             : kbd != null && kbd.yKey.wasPressedThisFrame;
                if (toggle) { buddyOn = !buddyOn; if (!buddyOn) swapped = false; RefreshSlots(); }
            }

            // Chaos: LB / RB (or [ and ]) rolls a new random course.
            int dir = 0;
            foreach (var s in seats)
                if (s.kind == DeviceKind.Gamepad && s.pad != null)
                    dir += (s.pad.rightShoulder.wasPressedThisFrame ? 1 : 0) + (s.pad.leftShoulder.wasPressedThisFrame ? 1 : 0);
            if (kbd != null) dir += (kbd.rightBracketKey.wasPressedThisFrame ? 1 : 0) + (kbd.leftBracketKey.wasPressedThisFrame ? 1 : 0);
            if (dir != 0 && mode == GameMode.Chaos) { NewChaosCourse(); RefreshSlots(); }

            // While waiting, everyone already drives their half of the dummy (no jumping: A starts).
            if (seats.Count > 0)
            {
                AssignSides();
                dummy.controlsEnabled = true;
                SideInput l, r;
                ReadSides(out l, out r);
                l.jump = r.jump = false;
                l.respawn = r.respawn = false;
                dummy.SetInput(l, r);
                if (dummy.Center.y < course.killY || l.respawn) dummy.Respawn(course.StartSpawn, Vector3.forward);
            }
            else
            {
                dummy.controlsEnabled = false;
                dummy.SetInput(default, default);
            }
        }

        void AssignSides()
        {
            if (seats.Count >= 2)
            {
                leftSeat = swapped ? seats[1] : seats[0];
                rightSeat = swapped ? seats[0] : seats[1];
                // Colours belong to the SIDE, not the player: left limbs are always blue, right always orange.
                leftSeat.color = Look.PlayerOne;
                rightSeat.color = Look.PlayerTwo;
            }
            else if (WithBuddy)
            {
                leftSeat = swapped ? buddySeat : seats[0];
                rightSeat = swapped ? seats[0] : buddySeat;
                seats[0].label = "P1";
                leftSeat.color = Look.PlayerOne;
                rightSeat.color = Look.PlayerTwo;
            }
            else if (seats.Count == 1) leftSeat = rightSeat = seats[0];
        }

        void Join(Seat s)
        {
            seats.Add(s);
            joinedAt = Time.time;
            Relabel();
            RefreshSlots();
        }

        void Relabel()
        {
            for (int i = 0; i < seats.Count; i++)
            {
                seats[i].label = "P" + (i + 1);
                seats[i].color = i == 0 ? Look.PlayerOne : Look.PlayerTwo;
            }
            if (!Duo) swapped = false;
        }

        void RefreshSlots()
        {
            AssignSides();
            if (seats.Count >= 2)
            {
                hud.SetCard(0, leftSeat.label, leftSeat.DeviceName, Look.PlayerOne);
                hud.SetCard(1, rightSeat.label, rightSeat.DeviceName, Look.PlayerTwo);
            }
            else if (WithBuddy)
            {
                string yKey = seats[0].kind == DeviceKind.Gamepad ? "Y" : "Y key";
                hud.SetCard(swapped ? 1 : 0, "P1", seats[0].DeviceName, swapped ? Look.PlayerTwo : Look.PlayerOne);
                hud.SetCard(swapped ? 0 : 1, "AI", $"AI buddy follows your rhythm  ({yKey}: play both sides)", swapped ? Look.PlayerOne : Look.PlayerTwo);
            }
            else if (seats.Count == 1)
            {
                hud.SetCard(0, seats[0].label, seats[0].DeviceName + " (solo: both sides)", Look.PlayerOne);
                hud.SetCard(1, "AI?", seats[0].kind == DeviceKind.Gamepad ? "Press Y for an AI buddy" : "Press the Y key for an AI buddy", Look.PlayerTwo);
            }
            else
            {
                hud.SetCard(0, null, null, Look.PlayerOne);
                hud.SetCard(1, null, null, Look.PlayerTwo);
            }
            dummy.SetColors(Look.PlayerOne, Look.PlayerTwo);
            string start = seats.Count == 0 ? "JOIN TO START" : WithBuddy ? "START WITH AI  (A)" : seats.Count == 1 ? "START SOLO  (A)" : "START GAME  (A)";
            hud.SetLobby(ModeName(mode), courseLabel + (mode == GameMode.Chaos ? "   (LB / RB: reroll)" : ""), start);
            hud.sub.text = "";
        }

        void UpdateCountdown()
        {
            PushInput();
            int n = 3 - Mathf.FloorToInt(stateTime / 0.9f);
            hud.center.text = n > 0 ? n.ToString() : "";
            if (n != lastCount && n > 0) Audio.Say("vo_" + n);
            lastCount = n;
            if (stateTime >= 2.7f) EnterRace();
            if (AnyBack()) EnterJoin();
        }

        void UpdateRace()
        {
            raceTime += Time.deltaTime;
            PushInput();

            Vector3 p = dummy.Center;

            // Checkpoints.
            for (int i = checkpointIndex + 1; i < course.checkpoints.Count; i++)
            {
                var cp = course.checkpoints[i];
                if (p.z > cp.z && p.y > cp.minY)
                {
                    checkpointIndex = i;
                    course.MarkReached(cp);
                    Flash(cp.name + "!");
                    Audio.Say("vo_checkpoint");
                    Look.Fx("Hit", dummy.Center + Vector3.up);
                }
            }

            // Fell off?
            if (p.y < course.killY) RespawnAtCheckpoint();

            // Finished?
            if (p.z > course.finishZ && p.y > course.finishMinY) { EnterFinished(); return; }

            hud.timer.text = FormatTime(raceTime);
            hud.checkpoint.text = checkpointIndex == 0 ? "Start" : course.checkpoints[checkpointIndex].name;
            hud.SetHint(course.HintAt(p.z));
            hud.SetHelp(helpText);
            hud.SetProgress(Progress(p.z), checkpointIndex);
            if (AnyBack()) EnterJoin();
        }

        float Progress(float z)
        {
            float start = course.StartSpawn.z;
            return (z - start) / Mathf.Max(1f, course.finishZ - start);
        }

        float[] ProgressMarks()
        {
            var marks = new float[course.checkpoints.Count - 1];
            for (int i = 1; i < course.checkpoints.Count; i++) marks[i - 1] = Progress(course.checkpoints[i].z);
            return marks;
        }

        void LateUpdate()
        {
            if (hud == null || dummy == null || dummy.left == null) return;
            bool show = state == State.Countdown || state == State.Race;
            hud.ShowMarkers(show);
            if (show) hud.PlaceMarkers(Camera.main, dummy.HandPos(dummy.left), dummy.HandPos(dummy.right));
        }

        void UpdateFinished()
        {
            dummy.SetInput(default, default);
            if (stateTime < 0.8f) return;
            foreach (var s in seats)
            {
                if (s.ConfirmPressed()) { EnterCountdown(); return; }
                if (s.BackPressed()) { EnterJoin(); return; }
            }
        }

        void PushInput()
        {
            ReadSides(out SideInput l, out SideInput r);

            if (state == State.Race && (l.respawn || r.respawn)) RespawnAtCheckpoint();
            dummy.inputForward = Vector3.forward;
            dummy.inputRight = Vector3.right;
            dummy.SetInput(l, r);
        }

        /// <summary>This frame's input for both halves: two players, one player + AI buddy, or
        /// one player driving both sides.</summary>
        void ReadSides(out SideInput l, out SideInput r)
        {
            if (seats.Count >= 2) { l = leftSeat.ReadSide(); r = rightSeat.ReadSide(); return; }
            if (WithBuddy)
            {
                bool aiLeft = swapped;
                if (buddy == null || buddyLeft != aiLeft) { buddy?.Dispose(); buddy = new Buddy(dummy, aiLeft); buddyLeft = aiLeft; }
                var human = seats[0].ReadSide();
                var ai = buddy.Drive(human, course);
                if (aiLeft) { l = ai; r = human; } else { l = human; r = ai; }
                hud.SetMarkerText(aiLeft, buddy.Cue ?? "AI");
                return;
            }
            seats[0].ReadSolo(out l, out r);
        }
        bool buddyLeft;

        void RespawnAtCheckpoint()
        {
            var cp = course.checkpoints[checkpointIndex];
            if (dummy.Center.y < course.killY + 1f)
            {
                Audio.Play("sfx_splash");
                Look.Fx("Splash", new Vector3(dummy.Center.x, -5f, dummy.Center.z), 2f);
            }
            dummy.Respawn(cp.spawn, Vector3.forward);
            rig.Snap();
            Flash("Oops!");
        }

        bool AnyBack()
        {
            foreach (var s in seats) if (s.BackPressed(false)) return true;
            return false;
        }

        Seat SeatFor(Dummy.Side side) => side == dummy.left ? leftSeat : rightSeat;

        // ---------------------------------------------------------------- feel cues

        float rhythmUntil;

        /// <summary>Each step buzzes the pad of the player whose leg it was; a rhythm streak shows on screen.</summary>
        void OnStep(Dummy.Side side, int streak)
        {
            if (state != State.Race && state != State.Countdown) return;
            var seat = SeatFor(side);
            float strength = streak >= 3 ? 0.55f : 0.3f;
            seat?.Rumble(strength * 0.6f, strength, 0.07f);
            if (streak >= 3)
            {
                var l = leftSeat ?? seats[0];
                var r = rightSeat ?? seats[0];
                string word = side == dummy.left ? "LEFT!" : "RIGHT!";
                var c = side == dummy.left ? l.color : r.color;
                hud.sides.text = $"<color=#{Hud.Hex(c)}>{word}</color>  IN SYNC x{streak}";
                rhythmUntil = Time.time + 0.9f;
            }
        }

        void OnJumpResult(string quality, Dummy.Side hopped)
        {
            switch (quality)
            {
                case "PERFECT":
                    Flash("PERFECT JUMP!");
                    Look.Fx("Stars", dummy.Center);
                    Audio.Say("vo_perfect");
                    foreach (var s in seats) s.Rumble(0.6f, 0.9f, 0.18f);
                    break;
                case "GOOD":
                    foreach (var s in seats) s.Rumble(0.4f, 0.6f, 0.12f);
                    break;
                case "WOBBLY":
                    Flash("Wobbly jump!");
                    foreach (var s in seats) s.Rumble(0.5f, 0.3f, 0.15f);
                    break;
                case "HOP":
                    if (Duo) Flash("Jump TOGETHER!");
                    SeatFor(hopped)?.Rumble(0.3f, 0.2f, 0.1f);
                    break;
            }
        }

        void OnDisable() => InputSystem.ResetHaptics();

        void DropDisconnected()
        {
            for (int i = seats.Count - 1; i >= 0; i--)
                if (!seats[i].Connected)
                {
                    seats.RemoveAt(i);
                    Relabel();
                    if (state != State.Join) EnterJoin();
                    else RefreshSlots();
                }
        }

        void Flash(string text)
        {
            flash = text;
            flashUntil = Time.time + 1.2f;
        }

        static string FormatTime(float t)
        {
            int m = Mathf.FloorToInt(t / 60f);
            float s = t - m * 60f;
            return $"{m}:{s:00.00}";
        }

        static string HelpDuo() =>
            "L-stick leg · R-stick arm · RT grab · A jump together · B get up · Y respawn";

        static string HelpSolo(Seat s) => s.kind == DeviceKind.Gamepad
            ? "Solo: sticks = legs · LT / RT grab · A jump · Y respawn"
            : "Solo: WASD / Arrows = legs · Shifts grab · Space jump · Z respawn";
    }
}
