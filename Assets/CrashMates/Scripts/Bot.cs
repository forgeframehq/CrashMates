using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CrashMates
{
    /// <summary>
    /// Test pilot: adds TWO virtual Xbox-style gamepads and plays the course through the real
    /// input path (join with A, start, sticks, triggers), logging what the dummy does.
    ///
    /// Turn on by creating an empty file "bot.on" in the project folder (next to Assets), or by
    /// starting a build with -bot. Log: Logs/bot-run.txt in the project folder (or next to the build).
    /// It drives whichever pad got the LEFT side as the left half of the body, like two people would.
    /// </summary>
    public class Bot : MonoBehaviour
    {
        public static bool Wanted()
        {
            foreach (var a in System.Environment.GetCommandLineArgs()) if (a == "-bot") return true;
            return Application.isEditor && File.Exists(Path.Combine(Application.dataPath, "..", "bot.on"));
        }

        Gamepad padA, padB;
        GamepadState sa, sb;
        GameFlow flow;
        Dummy dummy;
        Course course;
        StringBuilder log = new StringBuilder();
        string logPath;
        float t, nextSample, phaseT;
        int stepSide;           // 0 = left leg next, 1 = right
        int runs;
        float bestZ;
        float lastProgressT;
        float lastZ;
        int hand;               // monkey bars: which hand reaches next
        float oneHandT;         // wall: time spent hanging on one hand

        public void Init(GameFlow f, Dummy d, Course c)
        {
            flow = f; dummy = d; course = c;
            padA = InputSystem.AddDevice<Gamepad>("BotPadA");
            padB = InputSystem.AddDevice<Gamepad>("BotPadB");
            string dir = Application.isEditor ? Path.Combine(Application.dataPath, "..", "Logs") : Path.Combine(Application.dataPath, "..");
            Directory.CreateDirectory(dir);
            logPath = Path.Combine(dir, "bot-run.txt");
            Log($"Bot started {System.DateTime.Now:u}. Two virtual gamepads added.");
        }

        void OnDestroy()
        {
            if (padA != null && padA.added) InputSystem.RemoveDevice(padA);
            if (padB != null && padB.added) InputSystem.RemoveDevice(padB);
            Flush();
        }

        void Log(string s)
        {
            log.AppendLine($"[{Time.time,7:F2}] {s}");
            if (log.Length > 2000) Flush();
        }

        void Flush()
        {
            if (logPath == null || log.Length == 0) return;
            File.AppendAllText(logPath, log.ToString());
            log.Clear();
        }

        void Update()
        {
            t += Time.deltaTime;
            sa = new GamepadState();
            sb = new GamepadState();

            switch (flow.StateName)
            {
                case "Join":
                    // A on pad A, then A on pad B, then A to start.
                    if (t > 1.0f && t < 1.05f) Press(ref sa);
                    if (t > 1.5f && t < 1.55f) Press(ref sb);
                    if (t > 2.2f && t < 2.25f) Press(ref sa);
                    break;
                case "Finished":
                    if (flow.StateTime > 2f && flow.StateTime < 2.05f)
                    {
                        Log($"FINISHED run {runs + 1} in {flow.RaceTime:F1}s");
                        runs++;
                        Press(ref sa);
                    }
                    break;
                case "Race":
                    Drive();
                    Sample();
                    break;
            }
            InputSystem.QueueStateEvent(padA, sa);
            InputSystem.QueueStateEvent(padB, sb);
        }

        static void Press(ref GamepadState s) => s = s.WithButton(GamepadButton.South);

        // Sets the stick/trigger state of whichever pad drives that side.
        void Side(bool leftSide, Vector2 leg, Vector2 arm, bool grab, bool jump)
        {
            bool aIsLeft = flow.LeftSeatIsFirst;
            bool usePadA = leftSide == aIsLeft;
            ref GamepadState s = ref (usePadA ? ref sa : ref sb);
            s.leftStick = leg;
            s.rightStick = arm;
            s.rightTrigger = grab ? 1f : 0f;
            if (jump) s = s.WithButton(GamepadButton.South);
        }

        void Drive()
        {
            Vector3 p = dummy.Center;
            phaseT += Time.deltaTime;
            float steer = Mathf.Clamp(-p.x * 0.8f, -0.5f, 0.5f);
            Vector2 fwd = new Vector2(steer, 1f).normalized;

            Vector2 legL = Vector2.zero, legR = Vector2.zero, armL = Vector2.zero, armR = Vector2.zero;
            bool grabL = false, grabR = false, jump = false;

            bool atGap = p.z > 16.9f && p.z < 18.2f && p.y > 0.9f;
            bool atWall = p.z > 24.6f && p.z < 26.05f && p.y < 2.6f;   // past 26.05 we are on top
            bool atBars = p.z > 33.3f && p.z < 39.8f;
            bool atLever = p.z > 42.0f && p.z < 44.2f && !course.GateOpen;

            if (atGap)
            {
                jump = phaseT > 0.4f;
                if (jump) phaseT = 0f;
                legL = legR = Vector2.zero;
            }
            else if (atWall)
            {
                // Like a person feeling for the edge: sweep the arm stick between half and full up
                // while holding grab, so the hand passes the top edge of the wall.
                // One hand on the edge isn't enough to lift the body: both players have to get a
                // hand on, then pull together. A hand that's already holding waits (arm still up).
                float sweep = 0.35f + 0.65f * Mathf.PingPong(t * 0.8f, 1f);
                bool heldL = dummy.left.grab != null, heldR = dummy.right.grab != null;
                bool upright = p.y > 1.2f;              // don't grab the floor while lying down
                armL = heldL ? new Vector2(0f, 0.6f) : new Vector2(0f, sweep);
                armR = heldR ? new Vector2(0f, 0.6f) : new Vector2(0f, Mathf.Repeat(sweep + 0.3f, 1f) * 0.65f + 0.35f);
                grabL = upright || heldL;
                grabR = upright || heldR;
                if (p.z > 25.95f && dummy.chest.position.y > 2.5f && (heldL || heldR))
                {
                    // Chest is over the top: let go and scramble forward onto it.
                    grabL = grabR = false;
                    Walk(fwd, ref legL, ref legR);
                }
                else if (heldL && heldR)
                {
                    armL = armR = new Vector2(0f, -1f);
                    legL = legR = new Vector2(0, 0.6f);
                }
                else if (!heldL && !heldR && p.z < 25.55f) Walk(fwd, ref legL, ref legR);
                // Hanging on one hand for too long: let go and try again.
                if (heldL != heldR) { oneHandT += Time.deltaTime; if (oneHandT > 4f) { grabL = grabR = false; oneHandT = 0f; } }
                else oneHandT = 0f;
            }
            else if (atBars && !dummy.Supported)
            {
                // Hand over hand: one hand holds, the other reaches forward-up, then swap.
                float cycle = 1.2f;
                if (phaseT > cycle) { phaseT = 0f; hand = 1 - hand; }
                bool reachLeft = hand == 0;
                Vector2 reach = new Vector2(0f, 0.9f);
                armL = armR = reach;
                grabL = !reachLeft || phaseT > 0.7f;
                grabR = reachLeft || phaseT > 0.7f;
                legL = legR = new Vector2(0, phaseT < 0.6f ? 1f : -0.5f);   // swing
            }
            else if (atBars)
            {
                armL = armR = new Vector2(0f, 1f);
                grabL = grabR = true;
                Walk(fwd, ref legL, ref legR);
            }
            else if (atLever)
            {
                armL = armR = new Vector2(0f, 0.3f);
                grabL = grabR = true;
                if (dummy.Hanging) armL = armR = new Vector2(0f, -1f);
                Walk(fwd, ref legL, ref legR);
            }
            else Walk(fwd, ref legL, ref legR);

            Side(true, legL, armL, grabL, jump);
            Side(false, legR, armR, grabR, jump);

            if (p.z > bestZ + 0.5f) { bestZ = p.z; lastProgressT = t; }
            if (t - lastProgressT > 25f)
            {
                Log($"STUCK at z={p.z:F1} y={p.y:F1} for 25s -> respawn");
                lastProgressT = t;
                sa = sa.WithButton(GamepadButton.North);
            }
        }

        // Alternate legs: flick one stick for 0.22 s, release for 0.18 s, then the other side.
        void Walk(Vector2 dir, ref Vector2 legL, ref Vector2 legR)
        {
            const float flick = 0.22f, rest = 0.18f;
            if (phaseT > flick + rest) { phaseT = 0f; stepSide = 1 - stepSide; }
            if (phaseT < flick)
            {
                if (stepSide == 0) legL = dir; else legR = dir;
            }
        }

        void Sample()
        {
            if (t < nextSample) return;
            nextSample = t + 1f;
            Vector3 p = dummy.Center;
            float tilt = Vector3.Angle(dummy.chest.transform.up, Vector3.up);
            float speed = (p.z - lastZ);
            lastZ = p.z;
            Log($"z={p.z,6:F2} x={p.x,5:F2} y={p.y,5:F2} tilt={tilt,5:F1} dz/s={speed,5:F2} supported={dummy.Supported} hanging={dummy.Hanging} hold={(dummy.left.grab != null ? "L" : "-")}{(dummy.right.grab != null ? "R" : "-")} chestY={dummy.chest.position.y:F2} handLY={dummy.HandPos(dummy.left).y:F2} armIn={dummy.left.input.arm.y:F2},{dummy.right.input.arm.y:F2} grabIn={dummy.left.input.grab} cp={flow.CheckpointName}");
        }
    }
}
