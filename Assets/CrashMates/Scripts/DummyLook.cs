using System.Collections.Generic;
using UnityEngine;

namespace CrashMates
{
    /// <summary>
    /// The dummy's looks, kept apart from its physics: glossy yellow torso and head with
    /// crash-test decals, black ball joints, coloured limbs (P1 blue / P2 orange in the mockups),
    /// gloved hands with fingers and chunky boots. All visual children with no colliders, so the
    /// ragdoll behaves exactly as before.
    /// </summary>
    public class DummyLook : MonoBehaviour
    {
        static readonly Color Yellow = new Color(1f, 0.85f, 0.10f);
        static readonly Color Joint = new Color(0.07f, 0.07f, 0.08f);
        static readonly Color Sole = new Color(0.12f, 0.12f, 0.13f);

        readonly List<Renderer> leftParts = new List<Renderer>();
        readonly List<Renderer> rightParts = new List<Renderer>();
        Dummy d;
        Material bodyMat;
        readonly List<Renderer> bodyParts = new List<Renderer>();

        public static DummyLook Dress(Dummy d, Vector3 p, Color leftColor, Color rightColor)
        {
            var look = d.gameObject.AddComponent<DummyLook>();
            look.d = d;
            look.Build(p);
            look.SetColors(leftColor, rightColor);
            return look;
        }

        /// <summary>Round, chubby blob look (Sudhi 2026-12-20: "more round... blob shaped", for kids
        /// and everyone). False = the older jointed crash-test look.</summary>
        public static bool Blob = false;   // Sudhi 06:59Z: keep the crash test dummy; only the world goes round

        void Build(Vector3 p)
        {
            if (Blob) { BuildBlob(p); return; }
            var body = Textures.Gloss(Yellow, 0.72f);
            bodyMat = body;
            var joint = Textures.Gloss(Joint, 0.55f);
            var decal = Textures.Mat("decal", Textures.Decal(), Vector2.one, 0.72f, false);

            // Hide the plain boxes; the colliders stay.
            foreach (var rb in new[] { d.pelvis, d.chest, d.head }) rb.GetComponent<Renderer>().enabled = false;
            foreach (var s in new[] { d.left, d.right }) s.foot.GetComponent<Renderer>().enabled = false;

            // Torso: rounded chest and hips, black waist joint, decals front and back.
            Deco(d.chest, PrimitiveType.Sphere, p + new Vector3(0, 1.31f, 0), new Vector3(0.50f, 0.50f, 0.32f), body);
            Deco(d.chest, PrimitiveType.Cube, p + new Vector3(0, 1.45f, 0), new Vector3(0.46f, 0.14f, 0.28f), body);   // shoulder line
            Deco(d.chest, PrimitiveType.Cylinder, p + new Vector3(0, 1.33f, 0.155f), new Vector3(0.20f, 0.006f, 0.20f), decal, Quaternion.Euler(90f, 0f, 0f));
            Deco(d.chest, PrimitiveType.Cylinder, p + new Vector3(0, 1.33f, -0.155f), new Vector3(0.20f, 0.006f, 0.20f), decal, Quaternion.Euler(-90f, 0f, 0f));
            Deco(d.pelvis, PrimitiveType.Sphere, p + new Vector3(0, 0.95f, 0), new Vector3(0.40f, 0.28f, 0.28f), body);
            Deco(d.pelvis, PrimitiveType.Cylinder, p + new Vector3(0, 1.10f, 0), new Vector3(0.26f, 0.06f, 0.20f), joint);
            // Head: egg shape, decals on both sides, black neck.
            Deco(d.head, PrimitiveType.Sphere, p + new Vector3(0, 1.70f, 0), new Vector3(0.30f, 0.36f, 0.31f), body);
            Deco(d.head, PrimitiveType.Cylinder, p + new Vector3(0.152f, 1.71f, 0), new Vector3(0.12f, 0.006f, 0.12f), decal, Quaternion.Euler(0f, 0f, -90f));
            Deco(d.head, PrimitiveType.Cylinder, p + new Vector3(-0.152f, 1.71f, 0), new Vector3(0.12f, 0.006f, 0.12f), decal, Quaternion.Euler(0f, 0f, 90f));
            Deco(d.chest, PrimitiveType.Cylinder, p + new Vector3(0, 1.54f, 0), new Vector3(0.10f, 0.05f, 0.10f), joint);

            foreach (var s in new[] { d.left, d.right })
            {
                var list = s == d.left ? leftParts : rightParts;
                float sx = 0.29f * s.sign, hx = 0.11f * s.sign;
                // Ball joints.
                Deco(d.chest, PrimitiveType.Sphere, p + new Vector3(sx, 1.48f, 0), Vector3.one * 0.15f, joint);
                Deco(s.upperArm, PrimitiveType.Sphere, p + new Vector3(sx, 1.16f, 0), Vector3.one * 0.12f, joint);
                Deco(d.pelvis, PrimitiveType.Sphere, p + new Vector3(hx, 0.86f, 0), Vector3.one * 0.17f, joint);
                Deco(s.thigh, PrimitiveType.Sphere, p + new Vector3(hx, 0.45f, 0), Vector3.one * 0.15f, joint);
                Deco(s.shin, PrimitiveType.Sphere, p + new Vector3(hx, 0.10f, 0), Vector3.one * 0.11f, joint);
                // Limb shells (slightly fatter than the physics capsules, glossy).
                list.Add(Deco(s.upperArm, PrimitiveType.Capsule, p + new Vector3(sx, 1.33f, 0), new Vector3(0.13f, 0.17f, 0.13f), null));
                list.Add(Deco(s.foreArm, PrimitiveType.Capsule, p + new Vector3(sx, 1.00f, 0), new Vector3(0.12f, 0.16f, 0.12f), null));
                list.Add(Deco(s.thigh, PrimitiveType.Capsule, p + new Vector3(hx, 0.66f, 0), new Vector3(0.18f, 0.21f, 0.18f), null));
                list.Add(Deco(s.shin, PrimitiveType.Capsule, p + new Vector3(hx, 0.28f, 0), new Vector3(0.15f, 0.17f, 0.15f), null));
                // Glove: palm, four fingers, thumb (at the forearm tip, hand at y ~0.81).
                float hy = 0.80f;
                list.Add(Deco(s.foreArm, PrimitiveType.Cube, p + new Vector3(sx, hy, 0), new Vector3(0.05f, 0.11f, 0.10f), null));
                for (int f = 0; f < 4; f++)
                    list.Add(Deco(s.foreArm, PrimitiveType.Capsule, p + new Vector3(sx, hy - 0.09f, -0.036f + f * 0.024f), new Vector3(0.022f, 0.04f, 0.022f), null));
                list.Add(Deco(s.foreArm, PrimitiveType.Capsule, p + new Vector3(sx - 0.035f * s.sign, hy - 0.01f, 0.045f), new Vector3(0.024f, 0.035f, 0.024f), null, Quaternion.Euler(0f, 0f, 35f * s.sign)));
                // Chunky boot with a dark sole.
                list.Add(Deco(s.foot, PrimitiveType.Cube, p + new Vector3(hx, 0.07f, 0.04f), new Vector3(0.15f, 0.10f, 0.28f), null));
                list.Add(Deco(s.foot, PrimitiveType.Sphere, p + new Vector3(hx, 0.07f, 0.17f), new Vector3(0.15f, 0.11f, 0.12f), null));
                Deco(s.foot, PrimitiveType.Cube, p + new Vector3(hx, 0.015f, 0.05f), new Vector3(0.16f, 0.035f, 0.31f), Textures.Gloss(Sole, 0.2f));
            }
        }

        /// <summary>Chubby blob dummy: one round body, a big round head with cute eyes, fat rounded
        /// limbs, mitten hands and round shoes. No joints showing; everything soft and glossy.</summary>
        void BuildBlob(Vector3 p)
        {
            var body = Textures.Gloss(Yellow, 0.62f);
            bodyMat = body;
            var white = Textures.Gloss(Color.white, 0.8f);
            var black = Textures.Gloss(new Color(0.05f, 0.05f, 0.07f), 0.9f);
            var decal = Textures.Mat("decal", Textures.Decal(), Vector2.one, 0.62f, false);

            foreach (var rb in new[] { d.pelvis, d.chest, d.head }) rb.GetComponent<Renderer>().enabled = false;
            foreach (var s in new[] { d.left, d.right })
                foreach (var rb in new[] { s.upperArm, s.foreArm, s.thigh, s.shin, s.foot })
                    rb.GetComponent<Renderer>().enabled = false;

            // Body: a chubby bean (chest blob + belly blob overlap into one shape).
            Deco(d.chest, PrimitiveType.Sphere, p + new Vector3(0, 1.27f, 0), new Vector3(0.62f, 0.64f, 0.48f), body);
            Deco(d.pelvis, PrimitiveType.Sphere, p + new Vector3(0, 0.98f, 0), new Vector3(0.58f, 0.46f, 0.46f), body);
            // Round crash-test sticker on the tummy.
            Deco(d.chest, PrimitiveType.Cylinder, p + new Vector3(0, 1.22f, 0.235f), new Vector3(0.2f, 0.006f, 0.2f), decal, Quaternion.Euler(90f, 0f, 0f));
            // Big round head sitting on the body, with two big cartoon eyes.
            Deco(d.head, PrimitiveType.Sphere, p + new Vector3(0, 1.72f, 0), new Vector3(0.44f, 0.42f, 0.42f), body);
            foreach (float ex in new[] { -0.085f, 0.085f })
            {
                Deco(d.head, PrimitiveType.Sphere, p + new Vector3(ex, 1.75f, 0.175f), new Vector3(0.12f, 0.14f, 0.07f), white);
                Deco(d.head, PrimitiveType.Sphere, p + new Vector3(ex * 1.05f, 1.745f, 0.21f), new Vector3(0.06f, 0.075f, 0.03f), black);
                Deco(d.head, PrimitiveType.Sphere, p + new Vector3(ex * 1.05f + 0.012f, 1.77f, 0.224f), new Vector3(0.018f, 0.018f, 0.01f), white);
            }

            foreach (var s in new[] { d.left, d.right })
            {
                var list = s == d.left ? leftParts : rightParts;
                float sx = 0.29f * s.sign, hx = 0.11f * s.sign;
                // Soft shoulder and hip blobs hide where the limbs join.
                list.Add(Deco(d.chest, PrimitiveType.Sphere, p + new Vector3(sx * 0.95f, 1.45f, 0), Vector3.one * 0.2f, null));
                // Fat rounded limbs.
                list.Add(Deco(s.upperArm, PrimitiveType.Capsule, p + new Vector3(sx, 1.32f, 0), new Vector3(0.17f, 0.2f, 0.17f), null));
                list.Add(Deco(s.foreArm, PrimitiveType.Capsule, p + new Vector3(sx, 1.0f, 0), new Vector3(0.16f, 0.19f, 0.16f), null));
                list.Add(Deco(s.thigh, PrimitiveType.Capsule, p + new Vector3(hx, 0.66f, 0), new Vector3(0.23f, 0.24f, 0.23f), null));
                list.Add(Deco(s.shin, PrimitiveType.Capsule, p + new Vector3(hx, 0.29f, 0), new Vector3(0.2f, 0.2f, 0.2f), null));
                // Mitten hand and round shoe.
                list.Add(Deco(s.foreArm, PrimitiveType.Sphere, p + new Vector3(sx, 0.8f, 0.01f), new Vector3(0.15f, 0.16f, 0.15f), null));
                list.Add(Deco(s.foreArm, PrimitiveType.Sphere, p + new Vector3(sx - 0.05f * s.sign, 0.83f, 0.05f), new Vector3(0.07f, 0.08f, 0.07f), null));
                list.Add(Deco(s.foot, PrimitiveType.Sphere, p + new Vector3(hx, 0.07f, 0.05f), new Vector3(0.2f, 0.14f, 0.32f), null));
            }
        }

        /// <summary>Visual child on a body part at a world pose. Size is in the shape's own axes
        /// (e.g. a cylinder's thickness is its Y), in metres; all parts start unrotated.</summary>
        Renderer Deco(Rigidbody on, PrimitiveType type, Vector3 worldPos, Vector3 size, Material m, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            DestroyImmediate(go.GetComponent<Collider>());
            go.name = "Look";
            var t = go.transform;
            t.SetParent(on.transform, false);
            t.position = worldPos;
            t.rotation = rot ?? Quaternion.identity;
            Vector3 ps = on.transform.lossyScale;
            float Along(Vector3 dir) => Mathf.Abs(dir.x) * ps.x + Mathf.Abs(dir.y) * ps.y + Mathf.Abs(dir.z) * ps.z;
            t.localScale = new Vector3(size.x / Along(t.rotation * Vector3.right),
                                       size.y / Along(t.rotation * Vector3.up),
                                       size.z / Along(t.rotation * Vector3.forward));
            var r = go.GetComponent<Renderer>();
            if (m != null) r.sharedMaterial = m;
            if (m != null && m == bodyMat) bodyParts.Add(r);
            return r;
        }

        /// <summary>Customise: repaint the torso/head/hip shells (decals and joints stay).</summary>
        public void SetBody(Color c)
        {
            var m = Textures.Gloss(c, 0.72f);
            foreach (var r in bodyParts) if (r != null) r.sharedMaterial = m;
        }

        public void SetColors(Color leftColor, Color rightColor)
        {
            var lm = Textures.Gloss(leftColor, 0.68f);
            var rm = Textures.Gloss(rightColor, 0.68f);
            foreach (var r in leftParts) if (r != null) r.sharedMaterial = lm;
            foreach (var r in rightParts) if (r != null) r.sharedMaterial = rm;
        }
    }
}
