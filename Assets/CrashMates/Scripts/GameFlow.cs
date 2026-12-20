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
            walk = new TimingWalk(dummy);
            walk.OnGrade = OnGrade;
            dummy.controlsEnabled = false;
            rig.target = dummy.pelvis.transform;
            rig.Snap();
            dummy.OnStepSide += OnStep;
            dummy.OnJumpResult += OnJumpResult;

            int body = PlayerPrefs.GetInt("body", 0);
            if (body > 0 && body < Menu.BodyColours.Length) dummy.SetBody(Menu.BodyColours[body].colour);

            menu = Menu.Create();
            menu.OnLocalCoop = m =>
            {
                mode = m;
                // First ever Adventure race is the guided How to Play run.
                tutorial = m == GameMode.Adventure && PlayerPrefs.GetInt("tut_done", 0) == 0;
                menu.Hide(); EnterJoin();
            };
            menu.OnTutorial = () => { mode = GameMode.Adventure; tutorial = true; menu.Hide(); EnterJoin(); };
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

        string ModeName(GameMode m) => tutorial && !Bot.Wanted() ? "HOW TO PLAY" : ModeNameOf(m);
        static string ModeNameOf(GameMode m) => m switch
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
            tutStep = 0; tutT = 0f; tutSteps = 0; tutHold = 0f; tutJumped = false; tutGood = 0;
            hud.ShowTutorial(null, null, null);
            // The test bot drives the older stick walking, unless "bot.timing" sits next to Assets
            // (then it plays the timing bars: reads TimingWalk.Current and presses A in the gap).
            Keymap.Timing = !Bot.Wanted() || System.IO.File.Exists(System.IO.Path.Combine(Application.dataPath, "..", "bot.timing"));
            walk.Reset();
            walk.soloBoth = SoloBoth;
            walk.aiSide = WithBuddy ? (swapped ? -1 : +1) : 0;
            walk.gapHalf = tutorial ? 0.17f : 0.11f;
            seq = null; seqCooldownUntil = 0f; fallenSince = -1f;
            dummy.timingBoost = 0f;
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
            hud.ShowTutorial(null, null, null);
            if (tutorial) { tutorial = false; PlayerPrefs.SetInt("tut_done", 1); PlayerPrefs.Save(); }
            Audio.Say("vo_finish");
            Look.Fx("Confetti", dummy.Center + Vector3.up * 1.5f, 1.5f);
            state = State.Finished;
            stateTime = 0f;
            dummy.controlsEnabled = false;
            bool record = mode != GameMode.Chaos && (best <= 0f || raceTime < best);
            if (record) { best = raceTime; PlayerPrefs.SetFloat("best_seaside_v2", best); PlayerPrefs.Save(); }
            hud.center.text = FormatTime(raceTime);
            string sync = Keymap.Timing && leftSeat != null && rightSeat != null
                ? $"Perfect steps: {leftSeat.label} {walk.L.perfects}  ·  {rightSeat.label} {walk.R.perfects}  ·  best sync x{walk.bestStreak}\n" : "";
            hud.sub.text = (record ? "New best time!\n" : "Best: " + FormatTime(best) + "\n") + sync +
                           "A / Space / Enter: race again    B / Esc: back to the lobby";
        }

        // ---------------------------------------------------------------- loop

        void Update()
        {
            stateTime += Time.deltaTime;
            foreach (var s in seats) s.UpdateRumble();
            if (rhythmUntil > 0f && Time.time > rhythmUntil) { hud.sides.text = ""; rhythmUntil = 0f; }
            DropDisconnected();
            if (paused) { UpdatePause(); return; }
            if ((state == State.Race || state == State.Countdown) && PausePressed()) { SetPaused(true); return; }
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
                // One fixed keyboard set = one keyboard player (the second player uses a pad).
                bool kbJoin = kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
                if (kbJoin && !seats.Exists(s => s.kind != DeviceKind.Gamepad))
                    Join(new Seat { kind = DeviceKind.KeyboardLeft });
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

            // Character: C on the keyboard or D-pad left/right (crash test dummy by default, stick man as the other choice).
            bool charPressed = kbd != null && kbd.cKey.wasPressedThisFrame;
            foreach (var s in seats) charPressed |= s.kind == DeviceKind.Gamepad && s.pad != null && (s.pad.dpad.left.wasPressedThisFrame || s.pad.dpad.right.wasPressedThisFrame);
            if (charPressed && seats.Count > 0)
            {
                int next = (DummySkin.Character + 1) % DummySkin.Names.Length;
                if (dummy.SetCharacter(next)) RefreshSlots();
                else Flash(DummySkin.Names[next] + " isn't installed in this build");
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
            // Course on its chip, the character under the mode title (the chip overflowed with both).
            string who = DummySkin.Available(1) ? $"\n<size=24>{DummySkin.Names[DummySkin.Character]}  ({K("D-PAD", "C")}: change)</size>" : "";
            hud.SetLobby(ModeName(mode) + who, mode == GameMode.Chaos ? "Random course  (LB / RB: reroll)" : courseLabel, start);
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
            if (tutorial && !Bot.Wanted()) UpdateTutorial();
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
            UpdateTimingHud();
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
            lastL = l; lastR = r;

            if (Keymap.Timing)
            {
                walk.shape = ShapeHere();
                walk.Process(ref l, ref r, state == State.Race);
                if (state == State.Race) UpdateSequences(l.arrow, r.arrow);
            }
            else dummy.timingBoost = 0f;

            if (state == State.Race && (l.respawn || r.respawn)) RespawnAtCheckpoint();
            dummy.inputForward = Vector3.forward;
            dummy.inputRight = Vector3.right;
            dummy.SetInput(l, r);
        }

        // ---------------------------------------------------------------- timing controls

        TimingWalk walk;

        /// <summary>The meter's shape follows the obstacle under the dummy.</summary>
        MeterShape ShapeHere()
        {
            var sec = course != null ? course.SectionAt(dummy.Center.z) : null;
            if (sec == null) return MeterShape.Bar;
            switch (sec.kind)
            {
                case Course.SectionKind.Wall: return MeterShape.Circle;
                case Course.SectionKind.MonkeyBars: return MeterShape.Pendulum;
                case Course.SectionKind.Beam: return MeterShape.Zigzag;
                default: return MeterShape.Bar;
            }
        }

        // ---- arrow sequences: pull the lever, get up after a fall
        ArrowSeq seq;
        System.Action<ArrowSeq> seqDone;
        float seqCooldownUntil, fallenSince = -1f;

        void UpdateSequences(int arrowL, int arrowR)
        {
            float now = Time.time;
            if (seq != null && !seq.Done)
            {
                seq.Process(arrowL, arrowR);
                if (seq.Done)
                {
                    seqDone?.Invoke(seq);
                    if (seq.AllHit) { Flash("PERFECT COMBO!"); Audio.Say("vo_perfect"); walk.flow = Mathf.Min(1f, walk.flow + 0.2f); foreach (var s in seats) s.Rumble(0.5f, 0.8f, 0.2f); }
                    seqCooldownUntil = now + 1.5f;
                }
                return;
            }
            if (seq != null && seq.Done && now - seq.doneAt > 1.1f) seq = null;
            if (seq != null || now < seqCooldownUntil) return;

            // Lever: walk up to it and play the sequence to pull it.
            var sec = course.SectionAt(dummy.Center.z);
            if (sec != null && sec.kind == Course.SectionKind.Lever && !sec.open && Mathf.Abs(dummy.Center.z - sec.keyZ0) < 1.6f)
            {
                StartSeq("PULL THE LEVER!", 4, q =>
                {
                    if (!q.Success) { Flash("Try again!"); return; }
                    sec.open = true;
                    if (sec.lever != null) { var rb = sec.lever.GetComponent<Rigidbody>(); if (rb != null) rb.AddTorque(sec.lever.transform.TransformDirection(sec.lever.axis) * 30f, ForceMode.VelocityChange); }
                    course.OnGateOpened?.Invoke();
                });
                return;
            }
            // Lying down for a moment: play the sequence to spring back up.
            if (dummy.Fallen) { if (fallenSince < 0f) fallenSince = now; } else fallenSince = -1f;
            if (fallenSince > 0f && now - fallenSince > 0.9f)
            {
                fallenSince = -1f;
                StartSeq("GET UP!", 3, q =>
                {
                    if (!q.Success) { Flash("Still floppy!"); return; }
                    dummy.Recover();
                    dummy.Push(Vector3.up * (q.AllHit ? 3.5f : 2.6f));
                });
            }
        }

        void StartSeq(string title, int count, System.Action<ArrowSeq> done)
        {
            seq = new ArrowSeq(title, count, SoloBoth, walk.aiSide, walk.aiSkill);
            seqDone = done;
        }

        void OnGrade(int side, string word)
        {
            var seat = side < 0 ? leftSeat : rightSeat;
            if (state == State.Race && (word == "PERFECT" || word == "GOOD")) tutGood++;
            switch (word)
            {
                case "PERFECT":
                    seat?.Rumble(0.35f, 0.6f, 0.08f);
                    Audio.Blip("perfect");
                    // Combo: both players nailing it in a row.
                    if (walk.streak > 0 && walk.streak % 8 == 0) { if (seq == null || seq.Done) Flash($"PERFECT COMBO x{walk.streak}!"); Audio.Blip("combo", 0.7f); Look.Fx("Stars", dummy.Center); }
                    break;
                case "GOOD": seat?.Rumble(0.25f, 0.4f, 0.07f); Audio.Blip("good", 0.4f); break;
                case "WOBBLY": case "WAIT!": seat?.Rumble(0.6f, 0.2f, 0.14f); break;
                case "MISS": case "TOO LATE": case "MISSED": seat?.Rumble(0.8f, 0.3f, 0.2f); Audio.Blip("miss", 0.5f); break;
            }
        }

        void UpdateTimingHud()
        {
            bool show = Keymap.Timing && (state == State.Race || state == State.Countdown) && leftSeat != null && rightSeat != null;
            hud.timing.Show(show);
            if (!show) return;
            hud.timing.Update(walk, leftSeat.label, Look.PlayerOne, rightSeat.label, Look.PlayerTwo);
            hud.timing.UpdateSeq(state == State.Race ? seq : null, Look.PlayerOne, Look.PlayerTwo);
        }

        // ---------------------------------------------------------------- How to Play + pause

        bool tutorial, paused;
        int tutStep, tutSteps;
        float tutT, tutHold;
        bool tutJumped;
        SideInput lastL, lastR;

        bool PadPlayer => seats.Count > 0 && seats.TrueForAll(x => x.kind == DeviceKind.Gamepad);
        bool SoloBoth => seats.Count == 1 && !buddyOn;

        /// <summary>One thing at a time; each step waits until the player has done it.</summary>
        void UpdateTutorial()
        {
            tutT += Time.deltaTime;
            string sides = SoloBoth ? "Solo: you drive BOTH legs. STEP moves whichever leg's turn it is."
                : WithBuddy ? $"You are the {(swapped ? "RIGHT (orange)" : "LEFT (blue)")} arm + leg. The AI buddy has the other side.\nYour timing bar is {(swapped ? "bottom RIGHT" : "bottom LEFT")}."
                : $"{leftSeat.label} = LEFT arm + leg (blue bar, bottom left).\n{rightSeat.label} = RIGHT arm + leg (orange bar, bottom right).\nOne dummy, two brains!";
            switch (tutStep)
            {
                case 0:
                    hud.ShowTutorial("HOW TO PLAY  1/7", sides, "Get ready...");
                    if (tutT > 5f) Next();
                    break;
                case 1:
                    hud.ShowTutorial("HOW TO PLAY  2/7  WALK",
                        "Watch YOUR bar. When the white slider is inside the GREEN gap, press STEP.\nThen your partner's bar moves: take turns. In sync = faster and faster!",
                        $"Good steps: {Mathf.Min(tutGood, 5)} / 5",
                        K("A", "SPACE") + "|step (in the gap)", K("LEFT STICK", "A  D") + "|steer");
                    if (tutGood >= 5) Next();
                    break;
                case 2:
                    hud.ShowTutorial("HOW TO PLAY  3/7  ARMS", "Reach up and hold GRAB to catch ledges, bars and levers. Try it now.",
                        tutHold > 0f ? "Nice, keep holding..." : "Waiting for a grab...",
                        SoloBoth ? "" : K("RIGHT STICK", "W  S") + "|your arm", K("RT", "SHIFT") + "|grab (hold)");
                    bool grabbing = (lastL.grab || lastR.grab) && (SoloBoth || lastL.arm.magnitude > 0.4f || lastR.arm.magnitude > 0.4f);
                    if (grabbing) tutHold += Time.deltaTime;
                    if (tutHold > 0.6f) Next();
                    break;
                case 3:
                    hud.ShowTutorial("HOW TO PLAY  4/7  JUMP",
                        SoloBoth ? "Press JUMP: both legs jump together." :
                        "One of you presses JUMP. The partner's bar turns into a JUMP bar: hit its gap and you BOTH jump big." + (WithBuddy ? "\n(Press it and your AI buddy times the rest.)" : ""),
                        "Jump once to continue", K("X", "E") + "|jump");
                    if (tutJumped) Next();
                    break;
                case 4:
                    hud.ShowTutorial("HOW TO PLAY  5/7  SHAPES",
                        "The meter changes shape on obstacles:\nCIRCLE on the wall: hit it while holding on = heave up.\nSWING on the monkey bars: hit it = swing forward.\nZIG-ZAG on the beam: the gap is smaller!",
                        "");
                    if (tutT > 8f) Next();
                    break;
                case 5:
                    hud.ShowTutorial("HOW TO PLAY  6/7  OOPS", "Fell over? Get up. Fell in the sea? You go back to the last flag.", "",
                        K("B", "Q") + "|get up", K("Y", "R") + "|back to flag");
                    if (tutT > 6f) Next();
                    break;
                case 6:
                    hud.ShowTutorial("HOW TO PLAY  7/7  GO!", "That's everything! The tips at the top help on the wall and the monkey bars.", "Reach the finish!",
                        K("START", "ESC") + "|pause + controls");
                    if (tutT > 7f) { Next(); hud.ShowTutorial(null, null, null); PlayerPrefs.SetInt("tut_done", 1); PlayerPrefs.Save(); }
                    break;
            }
        }

        int tutGood;

        /// <summary>The key to show: the pad button, the keyboard key, or both when both are playing.</summary>
        string K(string pad, string key)
        {
            bool p = seats.Exists(x => x.kind == DeviceKind.Gamepad), k = seats.Exists(x => x.kind != DeviceKind.Gamepad);
            return p && k ? pad + " / " + key : p ? pad : key;
        }

        void Next() { tutStep++; tutT = 0f; Audio.Say("vo_checkpoint"); }

        bool PausePressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && seats.Exists(x => x.kind != DeviceKind.Gamepad)) return true;
            foreach (var s in seats)
                if (s.kind == DeviceKind.Gamepad && s.pad != null && (s.pad.startButton.wasPressedThisFrame || s.pad.selectButton.wasPressedThisFrame)) return true;
            return false;
        }

        void SetPaused(bool on)
        {
            paused = on;
            Time.timeScale = on ? 0f : 1f;
            hud.ResumeClicked = hud.QuitClicked = false;
            hud.ShowPause(on, ControlsText());
            if (on) foreach (var s in seats) s.Rumble(0f, 0f, 0.01f);
        }

        void UpdatePause()
        {
            var kb = Keyboard.current;
            bool resume = hud.ResumeClicked || (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame));
            bool quit = hud.QuitClicked || (kb != null && kb.escapeKey.wasPressedThisFrame);
            foreach (var s in seats)
            {
                if (s.kind != DeviceKind.Gamepad || s.pad == null) continue;
                resume |= s.pad.buttonSouth.wasPressedThisFrame || s.pad.startButton.wasPressedThisFrame;
                quit |= s.pad.buttonEast.wasPressedThisFrame || s.pad.selectButton.wasPressedThisFrame;
            }
            if (resume) SetPaused(false);
            else if (quit) { SetPaused(false); hud.ShowTutorial(null, null, null); EnterJoin(); }
        }

        string ControlsText() =>
            "Press STEP when your slider is in the GREEN gap, then it's your partner's turn. In sync = faster!   " +
            "One player? The AI buddy takes the other side (Y in the lobby: play both sides).";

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
            if (state == State.Race) tutSteps++;
            var seat = SeatFor(side);
            float strength = streak >= 3 ? 0.55f : 0.3f;
            if (!Keymap.Timing) seat?.Rumble(strength * 0.6f, strength, 0.07f);
            if (streak >= 3 && !Keymap.Timing)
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
            if (state == State.Race) tutJumped = true;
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

        string HelpDuo() => Keymap.Timing
            ? $"{K("A", "SPACE")} step in the gap · {K("RIGHT STICK", "W/S")} arm · {K("RT", "SHIFT")} grab · {K("X", "E")} jump · {K("START", "ESC")} pause"
            : "L-stick leg · R-stick arm · RT grab · A jump together · B get up · Y respawn";

        string HelpSolo(Seat s) => Keymap.Timing
            ? $"{K("A", "SPACE")} step in the gap · {K("RT", "SHIFT")} grab · {K("X", "E")} jump · {K("START", "ESC")} pause"
            : s.kind == DeviceKind.Gamepad ? "Solo: sticks = legs · LT / RT grab · A jump · Y respawn"
            : "Solo: WASD / Arrows = legs · Shifts grab · Space jump · R respawn";
    }
}
