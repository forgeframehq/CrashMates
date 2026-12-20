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
        enum State { Join, Countdown, Race, Finished }

        State state;
        readonly List<Seat> seats = new List<Seat>();
        float joinedAt;
        Course course;
        Dummy dummy;
        CameraRig rig;
        Hud hud;
        Seat leftSeat, rightSeat;        // who drives which side this round (duo)
        float stateTime, raceTime;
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
            course.OnGateOpened += () => Flash("Gate open!");
            rig = CameraRig.Create();
            Scenery.SetupCamera(rig.Cam);
            hud = Hud.Create();

            dummy = Dummy.Create(course.StartSpawn, Look.PlayerOne, Look.PlayerTwo);
            dummy.controlsEnabled = false;
            rig.target = dummy.pelvis.transform;
            rig.Snap();
            dummy.OnStepSide += OnStep;
            dummy.OnJumpResult += OnJumpResult;

            best = PlayerPrefs.GetFloat("best", 0f);
            EnterJoin();

            if (Bot.Wanted()) gameObject.AddComponent<Bot>().Init(this, dummy, course);
        }

        // ---------------------------------------------------------------- states

        void EnterJoin()
        {
            state = State.Join;
            stateTime = 0f;
            hud.ShowJoin(true);
            hud.center.text = "";
            hud.sub.text = best > 0f ? "Best time: " + FormatTime(best) : "";
            dummy.controlsEnabled = false;
            RefreshSlots();
        }

        void EnterCountdown()
        {
            state = State.Countdown;
            stateTime = 0f;
            hud.ShowJoin(false);
            course.ResetCourse();
            checkpointIndex = 0;
            raceTime = 0f;
            dummy.Respawn(course.StartSpawn, Vector3.forward);
            dummy.controlsEnabled = false;
            rig.Snap();
            hud.SetProgressMarks(ProgressMarks());

            if (seats.Count >= 2)
            {
                // Random sides every round.
                bool swap = Random.value < 0.5f;
                leftSeat = swap ? seats[1] : seats[0];
                rightSeat = swap ? seats[0] : seats[1];
                // Colours belong to the SIDE, not the player: left limbs are always blue, right always orange.
                leftSeat.color = Look.PlayerOne;
                rightSeat.color = Look.PlayerTwo;
                dummy.SetColors(leftSeat.color, rightSeat.color);
                hud.SetSides(leftSeat.label, leftSeat.color, rightSeat.label, rightSeat.color);
                hud.sides.text = "";
                hud.sub.text = $"<color=#{Hud.Hex(leftSeat.color)}>{leftSeat.label} has the LEFT arm + leg</color>\n<color=#{Hud.Hex(rightSeat.color)}>{rightSeat.label} has the RIGHT arm + leg</color>";
                hud.help.text = HelpDuo();
            }
            else
            {
                leftSeat = rightSeat = seats[0];
                dummy.SetColors(Look.PlayerOne, Look.PlayerTwo);
                hud.SetSides("P1", Look.PlayerOne, "P1", Look.PlayerTwo);
                hud.sides.text = "Solo: you have both sides";
                hud.sub.text = "Solo run: you control both sides";
                hud.help.text = HelpSolo(seats[0]);
            }
        }

        void EnterRace()
        {
            state = State.Race;
            stateTime = 0f;
            dummy.controlsEnabled = true;
            hud.center.text = "";
            hud.sub.text = "";
            Flash("GO!");
        }

        void EnterFinished()
        {
            state = State.Finished;
            stateTime = 0f;
            dummy.controlsEnabled = false;
            bool record = best <= 0f || raceTime < best;
            if (record) { best = raceTime; PlayerPrefs.SetFloat("best", best); PlayerPrefs.Save(); }
            hud.center.text = FormatTime(raceTime);
            hud.sub.text = (record ? "New best time!\n" : "Best: " + FormatTime(best) + "\n") +
                           "A / Space / Enter: race again (sides reshuffle)    B / Esc: back";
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
                case State.Join: UpdateJoin(); break;
                case State.Countdown: UpdateCountdown(); break;
                case State.Race: UpdateRace(); break;
                case State.Finished: UpdateFinished(); break;
            }
            if (state != State.Join && state != State.Finished)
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
            if (seats.Count > 0 && Time.time - joinedAt > 0.25f)
                foreach (var s in seats)
                    if (s.ConfirmPressed()) { EnterCountdown(); return; }

            // Let the dummy idle-wobble in the background.
            dummy.SetInput(default, default);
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
        }

        void RefreshSlots()
        {
            for (int i = 0; i < 2; i++)
            {
                if (i < seats.Count)
                    hud.SetSlot(i, $"{seats[i].label}  READY\n{seats[i].DeviceName}", seats[i].color);
                else
                    hud.SetSlot(i, $"P{i + 1}  Press A, Space or Enter to join", null);
            }
            if (seats.Count == 0) hud.sub.text = best > 0f ? "Best time: " + FormatTime(best) : "";
            else hud.sub.text = seats.Count == 1 ? "Press again to start a SOLO run, or wait for a mate" : "Press again to start!";
        }

        void UpdateCountdown()
        {
            PushInput();
            int n = 3 - Mathf.FloorToInt(stateTime / 0.9f);
            hud.center.text = n > 0 ? n.ToString() : "";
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
                }
            }

            // Fell off?
            if (p.y < course.killY) RespawnAtCheckpoint();

            // Finished?
            if (p.z > course.finishZ && p.y > course.finishMinY) { EnterFinished(); return; }

            hud.timer.text = FormatTime(raceTime);
            hud.checkpoint.text = checkpointIndex == 0 ? "Start" : course.checkpoints[checkpointIndex].name;
            hud.SetHint(course.HintAt(p.z));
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
            SideInput l, r;
            if (seats.Count >= 2)
            {
                l = leftSeat.ReadSide();
                r = rightSeat.ReadSide();
            }
            else seats[0].ReadSolo(out l, out r);

            if (state == State.Race && (l.respawn || r.respawn)) RespawnAtCheckpoint();
            dummy.inputForward = Vector3.forward;
            dummy.inputRight = Vector3.right;
            dummy.SetInput(l, r);
        }

        void RespawnAtCheckpoint()
        {
            var cp = course.checkpoints[checkpointIndex];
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
                    if (seats.Count >= 2) Flash("Jump TOGETHER!");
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
            "Controller: L-stick = your leg (flick, let go = step) · R-stick = your arm · Trigger = grab · A = jump (together!) · B = get up · Y = respawn\n" +
            "Keyboard left: WASD leg · TFGH arm · Shift/E grab · Space jump · Q get up · Z respawn     Keyboard right: Arrows leg · IJKL arm · RShift grab · Enter jump · RCtrl get up";

        static string HelpSolo(Seat s) => s.kind == DeviceKind.Gamepad
            ? "Solo: L-stick = left leg · R-stick = right leg · LT / RT = grab with that hand (pull that stick down to climb) · A = jump · Y = respawn"
            : "Solo: WASD = left leg · Arrows = right leg · L-Shift / R-Shift = grab (hold S / Down to climb) · Space = jump · Z = respawn";
    }
}
