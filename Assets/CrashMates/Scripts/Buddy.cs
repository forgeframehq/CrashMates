using System.Collections.Generic;
using UnityEngine;

namespace CrashMates
{
    /// <summary>
    /// AI teammate for one player (Sudhi: "I am only one person"). It drives the other half of
    /// the dummy but FOLLOWS the human's rhythm instead of racing ahead:
    /// - steps its leg a beat after the human's foot plants (so LEFT-RIGHT alternation happens
    ///   when the human keeps a rhythm),
    /// - joins a jump shortly after the human presses A (usually inside the PERFECT window,
    ///   sometimes late and wobbly, by skill),
    /// - copies the human's arm and grab a moment later (wall, lever),
    /// - on the monkey bars it holds while the human swings, then lets go and reaches for the
    ///   next bar once the human has caught one: hand over hand together.
    /// It says short cues over its hand tag ("YOUR STEP!", "JUMP!", "MY TURN!").
    /// </summary>
    public class Buddy
    {
        public float skill = 0.8f;   // 0 = clumsy, 1 = near perfect
        public string Cue => Time.time < cueUntil ? cue : null;

        readonly Dummy d;
        readonly Dummy.Side me, human;
        float stepAt = -1f, stepEnd = -1f;
        Vector2 stepDir;
        float jumpAt = -1f;
        float humanHoldSince = -1f, releaseUntil = -1f;
        string cue;
        float cueUntil;
        readonly Queue<(float t, Vector2 arm, bool grab)> lag = new Queue<(float, Vector2, bool)>();
        (Vector2 arm, bool grab) lagged;

        public Buddy(Dummy dummy, bool aiIsLeft)
        {
            d = dummy;
            me = aiIsLeft ? d.left : d.right;
            human = aiIsLeft ? d.right : d.left;
            d.OnStepSide += OnStep;
        }

        public void Dispose() => d.OnStepSide -= OnStep;

        void Say(string text, float seconds) { cue = text; cueUntil = Time.time + seconds; }

        void OnStep(Dummy.Side s, int streak)
        {
            if (s == human)
            {
                float delay = Mathf.Lerp(0.34f, 0.16f, skill) + Random.Range(0f, 0.08f);
                stepAt = Time.time + delay;
                stepEnd = stepAt + 0.26f;
                Vector3 dir = s.pendingDir.sqrMagnitude > 0.01f ? s.pendingDir : d.facing;
                stepDir = new Vector2(dir.x, dir.z).normalized * Random.Range(0.85f, 1f);
            }
            else if (s == me && !Keymap.Timing) Say("YOUR STEP!", 0.6f);
        }

        public SideInput Drive(SideInput h, Course course)
        {
            float now = Time.time;
            var o = new SideInput();

            // Leg: one swing a beat after the human's step (timing controls press for the AI instead).
            if (!Keymap.Timing && stepAt > 0f && now >= stepAt && now < stepEnd) o.leg = stepDir;

            // Jump: join the human's jump.
            if (h.jump && !Keymap.Timing)
            {
                bool clean = Random.value < skill;
                jumpAt = now + (clean ? Random.Range(0.03f, 0.11f) : Random.Range(0.17f, 0.32f));
                Say("JUMP!", 0.5f);
            }
            if (jumpAt > 0f && now >= jumpAt) { o.jump = true; jumpAt = -1f; }

            // Arms: copy the human a moment later.
            float delayArm = Mathf.Lerp(0.25f, 0.1f, skill);
            lag.Enqueue((now, h.arm, h.grab));
            while (lag.Count > 0 && lag.Peek().t <= now - delayArm) { var e = lag.Dequeue(); lagged = (e.arm, e.grab); }
            o.arm = lagged.arm;
            o.grab = lagged.grab;

            // Wall: no lag. Reach and grab the moment the human does; once our hand is on the edge
            // keep holding and pull with the human; if the human pulls and we aren't holding yet,
            // keep reaching up with grab held so the hand catches the edge.
            var wsec = course != null ? course.SectionAt(d.Center.z) : null;
            if (wsec != null && wsec.kind == Course.SectionKind.Wall && (h.grab || me.grab != null))
            {
                o.arm = h.arm;
                o.grab = h.grab || me.grab != null;
                if (me.grab == null && h.arm.y < 0.3f) o.arm = new Vector2(0f, 1f);
                if (!h.grab && me.grab != null && h.arm.y > -0.3f) o.grab = false;   // human let go: so do we
            }

            // Monkey bars: alternate hands with the human.
            var sec = course != null ? course.SectionAt(d.Center.z) : null;
            if (sec != null && sec.kind == Course.SectionKind.MonkeyBars && (d.Hanging || h.grab))
            {
                bool humanHolding = human.grab != null, meHolding = me.grab != null;
                if (humanHolding) { if (humanHoldSince < 0f) humanHoldSince = now; } else humanHoldSince = -1f;
                if (humanHolding && meHolding && now - humanHoldSince > 0.35f && releaseUntil < 0f)
                {
                    releaseUntil = now + 0.5f;
                    Say("MY TURN!", 0.8f);
                }
                o.arm = new Vector2(0f, 1f);
                if (releaseUntil > 0f)
                {
                    // Let go, swing, then reach for the next bar: only close the hand once it is
                    // ahead of the human's hand, so we move forward instead of re-grabbing behind.
                    bool ahead = d.HandPos(me).z > d.HandPos(human).z + 0.25f;
                    o.grab = now >= releaseUntil && (ahead || now > releaseUntil + 0.8f);
                    if (o.grab && (meHolding || now > releaseUntil + 1.2f)) releaseUntil = -1f;
                }
                else o.grab = true;               // hold on while the human swings
                // At the far end the human lets go to drop onto the landing: drop with them
                // (otherwise our hand keeps the dummy dangling from the last bar for ever).
                if (!h.grab && !humanHolding && d.Center.z > sec.keyZ1 - 0.8f) { o.grab = false; releaseUntil = -1f; }
                o.leg = h.leg;                      // swing the legs together for momentum
            }
            else { humanHoldSince = -1f; releaseUntil = -1f; }

            return o;
        }
    }
}
