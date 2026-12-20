using UnityEngine;

namespace CrashMates
{
    /// <summary>
    /// Timing controls (Sudhi, 2026-12-20: "a bar for my leg, and the AI leg or the player 2 leg,
    /// so each of us can see the time... in sync it goes faster and faster, off sync it slows").
    ///
    /// Each side has a bar with a slider sweeping back and forth and a gap. Turns alternate:
    /// when it's your turn your slider moves; press STEP (A / Space) while it is in the gap.
    /// - PERFECT / GOOD: a clean full step, the sync meter rises, the bars sweep faster and every
    ///   step pushes harder (speed builds with the streak).
    /// - WOBBLY / MISS: a weak step and the body lurches toward that side; the meter drops.
    /// - Pressing on your partner's turn: "WAIT!", a small stumble, the meter drops a little.
    /// Jump: one player presses JUMP, the partner's bar turns into a JUMP bar; hit its gap and
    /// you both jump together (PERFECT), late = wobbly, miss = a little hop.
    /// The result is fed to the same floppy body as before (a synthetic leg swing), so the
    /// walking physics Sudhi liked stays; timing just decides how clean each step is.
    /// </summary>
    /// <summary>The meter changes shape by obstacle (Sudhi: "different shapes, so that adds a challenge").</summary>
    public enum MeterShape { Bar, Circle, Pendulum, Zigzag }

    public class TimingWalk
    {
        public class Bar
        {
            public bool active;          // its turn: the slider moves
            public bool jump;            // showing the JUMP bar instead of the step bar
            public float start = -1f;    // when this turn began
            public float speed = 1.1f;   // sweeps (0 -> 1) per second, fixed for the turn
            public float gap = 0.5f;     // centre of the gap, 0..1
            public string grade = "";
            public float gradeAt = -10f;
            public float swingUntil = -1f;
            public Vector2 swing;
            public float aiPressAt = -1f;
            public int perfects, goods, misses;

            public MeterShape shape;
            public float Pos(float now)
            {
                if (start < 0f) return 0f;
                float t = (now - start) * speed;
                switch (shape)
                {
                    case MeterShape.Circle: return Mathf.Repeat(t * 0.75f, 1f);                  // goes round and round
                    case MeterShape.Pendulum: return 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI);     // eases at the ends like a swing
                    default: return Mathf.PingPong(t, 1f);
                }
            }
            public float Off(float now)
            {
                float off = Mathf.Abs(Pos(now) - gap);
                return shape == MeterShape.Circle ? Mathf.Min(off, 1f - off) : off;
            }
        }

        /// <summary>Shape for this obstacle: walking = bar, beam = zig-zag (narrower gap), wall = circle
        /// (a good press heaves you up), monkey bars = pendulum (a good press swings you forward).</summary>
        public MeterShape shape = MeterShape.Bar;
        public float GapHalfNow => shape == MeterShape.Zigzag ? gapHalf * 0.7f : shape == MeterShape.Circle ? gapHalf * 0.8f : gapHalf;

        public readonly Bar L = new Bar(), R = new Bar();
        public float gapHalf = 0.11f;      // half width of the gap (Training Wheels wider, Hardcore narrower)
        public float baseSpeed = 1.1f;
        public float flow = 0.3f;          // 0..1 sync meter: drives bar speed and step power
        public int streak, bestStreak;
        public bool soloBoth;              // one person driving both legs: STEP goes to whoever's turn it is
        public int aiSide;                 // -1 = AI drives the left bar, +1 = right, 0 = no AI
        public float aiSkill = 0.8f;
        public bool onBeat = true;          // sweet spots land on the music's beat

        readonly Dummy d;
        int turn = -1;                     // -1 left, +1 right
        float lastPressAt = -10f;
        int jumpFirst;                     // side that started a jump (0 = none)
        float jumpFirstAt = -10f;
        float secondJumpAt = -1f;
        int secondJumpSide;

        /// <summary>Last grade for the HUD flash and for sounds: side (-1/+1) and word.</summary>
        public System.Action<int, string> OnGrade;

        /// <summary>The live one (for the test bot: it can read the bars and press in the gap).</summary>
        public static TimingWalk Current;

        public TimingWalk(Dummy dummy)
        {
            Current = this;
            d = dummy;
            Reset();
        }

        public Bar BarOf(int side) => side < 0 ? L : R;
        public int Turn => turn;
        public float Boost => Mathf.Lerp(0.72f, 1.45f, flow);   // capped: past ~1.5x the dummy outruns its own feet and trips
        public bool Synced => streak >= 3;

        public void Reset()
        {
            flow = 0.3f; streak = 0; bestStreak = 0;
            foreach (var b in new[] { L, R })
            {
                b.active = b.jump = false; b.start = -1f; b.grade = ""; b.gradeAt = -10f;
                b.swingUntil = -1f; b.aiPressAt = -1f; b.perfects = b.goods = b.misses = 0;
            }
            jumpFirst = 0; secondJumpAt = -1f;
            StartTurn(-1, Time.time);
        }

        void StartTurn(int side, float now)
        {
            turn = side;
            var b = BarOf(side);
            var o = BarOf(-side);
            o.active = false; o.aiPressAt = -1f;
            if (!o.jump) o.start = -1f;
            b.active = true;
            b.jump = false;
            b.start = now;
            b.speed = baseSpeed * (1f + 0.5f * flow);
            b.gap = Random.Range(0.42f, 0.66f);
            // On the music's beat: the slider reaches the gap exactly on a beat. In sync you get a
            // beat every step; off sync it waits for a later beat (slower).
            float beat = Audio.BeatPeriod;
            if (onBeat && beat > 0f && shape == MeterShape.Bar || onBeat && beat > 0f && shape == MeterShape.Zigzag)
            {
                float lead = flow > 0.6f ? 0.22f : flow > 0.3f ? 0.32f : 0.5f;
                float dt = Audio.UntilBeat(lead);
                if (dt > 0.15f) b.speed = Mathf.Clamp(b.gap / dt, 0.5f, 3f);
            }
            b.aiPressAt = -1f;
            b.shape = shape;
        }

        /// <summary>Turn this frame's raw input into leg swings and jumps for the body.</summary>
        public void Process(ref SideInput l, ref SideInput r, bool allowSteps)
        {
            float now = Time.time;
            if (!allowSteps) { l.leg = r.leg = Vector2.zero; l.jump = r.jump = false; d.timingBoost = Boost; return; }
            // New obstacle shape: the bar whose turn it is changes now (the other changes on its turn).
            var tb = BarOf(turn);
            if (tb.active && tb.shape != shape) { tb.shape = shape; }

            bool stepL = l.step, stepR = r.step;
            bool jumpL = l.jump, jumpR = r.jump;
            l.jump = r.jump = false;
            if (soloBoth)
            {
                if (stepL || stepR) { stepL = turn < 0; stepR = turn > 0; }
                if (jumpL || jumpR) { l.jump = r.jump = true; jumpL = jumpR = false; }
            }

            // The AI side presses on its own, with a human-sized error.
            if (aiSide != 0)
            {
                var ab = BarOf(aiSide);
                if (ab.active || ab.jump)
                {
                    if (ab.aiPressAt < 0f)
                    {
                        float ideal = ab.start + IdealTime(ab);
                        float err = (Random.value + Random.value + Random.value - 1.5f) * Mathf.Lerp(0.2f, 0.05f, aiSkill);
                        ab.aiPressAt = ideal + err;
                    }
                    if (now >= ab.aiPressAt)
                    {
                        if (ab.jump) { if (aiSide < 0) jumpL = true; else jumpR = true; }
                        else { if (aiSide < 0) stepL = true; else stepR = true; }
                        ab.aiPressAt = float.MaxValue;
                    }
                }
                if (aiSide < 0) { l.jump = false; } else { r.jump = false; }
            }

            // ---- jumps
            if (jumpFirst == 0 && jumpL && jumpR && aiSide == 0)
            {
                // Both pressed on the very same frame: that's as together as it gets.
                l.jump = r.jump = true;
                Flash(-1, "PERFECT"); Flash(+1, "PERFECT");
            }
            else if (jumpFirst == 0)
            {
                if (jumpL && !(aiSide < 0)) BeginJump(-1, now);
                else if (jumpR && !(aiSide > 0)) BeginJump(+1, now);
            }
            else
            {
                var jb = BarOf(-jumpFirst);
                bool partner = jumpFirst < 0 ? jumpR : jumpL;
                if (partner)
                {
                    string g = Grade(jb, now);
                    Emit(jumpFirst, ref l, ref r);
                    float delay = g == "PERFECT" ? 0f : g == "GOOD" ? 0.2f : g == "WOBBLY" ? 0.36f : -1f;
                    if (delay == 0f) Emit(-jumpFirst, ref l, ref r);
                    else if (delay > 0f) { secondJumpAt = now + delay; secondJumpSide = -jumpFirst; }
                    Flash(-jumpFirst, g == "MISS" ? "TOO LATE" : g);
                    EndJump(now);
                }
                else if (now - jumpFirstAt > 1.3f)
                {
                    Emit(jumpFirst, ref l, ref r);   // partner never pressed: a lonely hop
                    Flash(-jumpFirst, "MISSED");
                    EndJump(now);
                }
            }
            if (secondJumpAt > 0f && now >= secondJumpAt) { Emit(secondJumpSide, ref l, ref r); secondJumpAt = -1f; }

            // ---- steps
            if (jumpFirst == 0)
            {
                if (stepL) Press(-1, l.steer, now);
                if (stepR) Press(+1, r.steer, now);
            }

            // Idle: nobody stepped for a while, the meter cools and the turn goes back to
            // whoever didn't step last.
            if (now - lastPressAt > 1.8f)
            {
                flow = Mathf.Max(0.2f, flow - Time.deltaTime * 0.35f);
                if (streak > 0) streak = 0;
            }

            l.leg = Leg(L, l.leg, now);
            r.leg = Leg(R, r.leg, now);
            d.timingBoost = Boost;
        }

        Vector2 Leg(Bar b, Vector2 raw, float now)
        {
            if (now < b.swingUntil) return b.swing;
            return d.Hanging ? raw : Vector2.zero;   // hanging: the stick swings the legs for momentum
        }

        void Press(int side, Vector2 steer, float now)
        {
            var b = BarOf(side);
            if (!b.active)
            {
                // Not your turn: a small stumble, the meter drops a little.
                Flash(side, "WAIT!");
                flow = Mathf.Max(0f, flow - 0.06f);
                streak = 0;
                d.Wobble(side < 0 ? d.left : d.right, 0.7f, 0f);
                return;
            }
            string g = Grade(b, now);
            float mag;
            switch (g)
            {
                case "PERFECT": mag = 1f; flow = Mathf.Min(1f, flow + 0.14f); streak++; b.perfects++; break;
                case "GOOD": mag = 0.9f; flow = Mathf.Min(1f, flow + 0.07f); streak++; b.goods++; break;
                case "WOBBLY": mag = 0.62f; flow = Mathf.Max(0f, flow - 0.14f); streak = 0; d.Wobble(side < 0 ? d.left : d.right, 1.1f, 0.15f); break;
                default:
                    mag = 0.45f; flow = Mathf.Max(0f, flow - 0.28f); streak = 0; b.misses++;
                    // A way-off press: a big silly crash. A near miss: a hard lurch.
                    if (b.Off(now) > GapHalfNow * 4f || Random.value < 0.35f) d.Crash(side < 0 ? d.left : d.right, 0.7f);
                    else d.Wobble(side < 0 ? d.left : d.right, 2.2f, 0.45f);
                    break;
            }
            bestStreak = Mathf.Max(bestStreak, streak);
            // Obstacle shapes: the press also helps on the wall (heave up) and the bars (swing on).
            float q = g == "PERFECT" ? 1f : g == "GOOD" ? 0.8f : 0f;
            if (q > 0f && d.Hanging)
            {
                if (b.shape == MeterShape.Circle) d.Push(Vector3.up * 2.6f * q + Vector3.forward * 0.5f * q);
                else if (b.shape == MeterShape.Pendulum) d.Push(Vector3.forward * 1.8f * q + Vector3.up * 0.4f * q);
            }
            Vector2 dir = steer.sqrMagnitude < 0.04f ? Vector2.up
                        : steer.y < -0.5f ? new Vector2(steer.x, -1f) : new Vector2(steer.x * 0.8f, 1f);
            b.swing = dir.normalized * mag;
            b.swingUntil = now + 0.22f;
            lastPressAt = now;
            Flash(side, g);
            StartTurn(-side, now);
        }

        string Grade(Bar b, float now)
        {
            float off = b.Off(now);
            float gh = b.jump ? gapHalf : GapHalfNow;
            if (off <= gh * 0.45f) return "PERFECT";
            if (off <= gh) return "GOOD";
            if (off <= gh * 2.6f) return "WOBBLY";
            return "MISS";
        }

        /// <summary>Seconds after the turn starts when the slider first reaches the gap centre.</summary>
        static float IdealTime(Bar b)
        {
            switch (b.shape)
            {
                case MeterShape.Circle: return b.gap / (b.speed * 0.75f);
                case MeterShape.Pendulum: return Mathf.Acos(1f - 2f * b.gap) / (Mathf.PI * b.speed);
                default: return b.gap / b.speed;
            }
        }

        void BeginJump(int side, float now)
        {
            jumpFirst = side;
            jumpFirstAt = now;
            var jb = BarOf(-side);
            jb.jump = true;
            jb.active = false;
            jb.start = now;
            jb.speed = 1.3f;
            jb.gap = 0.45f;
            jb.shape = MeterShape.Bar;
            jb.aiPressAt = -1f;
            Flash(side, "JUMP!");
        }

        void EndJump(float now)
        {
            BarOf(-jumpFirst).jump = false;
            jumpFirst = 0;
            StartTurn(turn, now);   // the step turn carries on where it was
        }

        static void Emit(int side, ref SideInput l, ref SideInput r)
        {
            if (side < 0) l.jump = true; else r.jump = true;
        }

        void Flash(int side, string word)
        {
            var b = BarOf(side);
            b.grade = word;
            b.gradeAt = Time.time;
            OnGrade?.Invoke(side, word);
        }
    }

    /// <summary>
    /// Guitar Hero style arrow sequence for special moments (pull a lever, get up after a fall).
    /// Arrows scroll toward the hit ring; each arrow belongs to one player (their colour) and they
    /// press that arrow (arrow keys / D-pad) as it reaches the ring. Hit most of them = success;
    /// hit all of them = PERFECT COMBO.
    /// </summary>
    public class ArrowSeq
    {
        public class Note { public int dir, side; public float t; public string result; public float resultAt; }

        public const float Lead = 1.4f;     // seconds an arrow takes to cross the lane
        public readonly System.Collections.Generic.List<Note> notes = new System.Collections.Generic.List<Note>();
        public readonly string title;
        public bool Done { get; private set; }
        public bool Success { get; private set; }
        public int hits, perfects;
        public float doneAt;
        readonly int aiSide;
        readonly float aiSkill;

        public ArrowSeq(string title, int count, bool soloBoth, int aiSide, float aiSkill)
        {
            this.title = title;
            this.aiSide = aiSide;
            this.aiSkill = aiSkill;
            float now = Time.time;
            int side = Random.value < 0.5f ? -1 : 1;
            for (int i = 0; i < count; i++)
            {
                notes.Add(new Note { dir = Random.Range(1, 5), side = soloBoth ? 0 : side, t = now + Lead + i * 0.6f });
                side = -side;
            }
        }

        public void Process(int arrowL, int arrowR)
        {
            if (Done) return;
            float now = Time.time;
            foreach (var n in notes)
            {
                if (n.result != null) continue;
                // The AI plays its own arrows.
                if (n.side != 0 && n.side == aiSide && now >= n.t - 0.01f)
                {
                    float r = Random.value;
                    Resolve(n, r < aiSkill * 0.55f ? "PERFECT" : r < aiSkill + 0.1f ? "GOOD" : "MISS", now);
                    continue;
                }
                if (now > n.t + 0.22f) Resolve(n, "MISS", now);
            }
            // A press counts for the earliest open arrow of that player, if it is near the ring.
            TryPress(-1, arrowL, now);
            TryPress(+1, arrowR, now);
            bool all = true;
            foreach (var n in notes) if (n.result == null) { all = false; break; }
            if (all)
            {
                Done = true;
                doneAt = now;
                Success = hits >= Mathf.CeilToInt(notes.Count * 0.6f);
            }
        }

        void TryPress(int side, int arrow, float now)
        {
            if (arrow == 0) return;
            foreach (var n in notes)
            {
                if (n.result != null) continue;
                if (n.side != 0 && n.side != side) continue;
                float off = Mathf.Abs(now - n.t);
                if (off > 0.3f) return;   // too early: nothing near the ring yet
                Resolve(n, n.dir != arrow ? "MISS" : off < 0.08f ? "PERFECT" : off < 0.18f ? "GOOD" : "OK", now);
                return;
            }
        }

        void Resolve(Note n, string result, float now)
        {
            n.result = result;
            n.resultAt = now;
            if (result != "MISS") hits++;
            if (result == "PERFECT") perfects++;
        }

        public bool AllHit => Done && hits == notes.Count;
    }
}
