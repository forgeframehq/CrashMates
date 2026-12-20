using UnityEngine;
using UnityEngine.Rendering;

namespace CrashMates
{
    /// <summary>
    /// Everything you see around the course but never touch: the cliff the course is built on,
    /// a city in the valley far below, mountains, clouds, cranes and floodlights. Visual only
    /// (no colliders), kept well clear of the course, and static-batched so it stays cheap on a
    /// modest laptop. The course runs along +Z from z=0 to about z=62, |x| under 2.
    /// </summary>
    public static class Backdrop
    {
        static readonly Color Rock = new Color(0.66f, 0.54f, 0.50f);
        static readonly Color RockDark = new Color(0.50f, 0.42f, 0.44f);
        static readonly Color Grass = new Color(0.42f, 0.62f, 0.32f);
        static readonly Color Mountain = new Color(0.52f, 0.45f, 0.68f);
        static readonly Color MountainFar = new Color(0.66f, 0.56f, 0.76f);
        static readonly Color City = new Color(0.30f, 0.32f, 0.48f);
        static readonly Color CityLight = new Color(1f, 0.82f, 0.45f);
        static readonly Color Cloud = new Color(1f, 0.86f, 0.84f);
        static readonly Color Lamp = new Color(1f, 0.95f, 0.8f);
        static readonly Color Pole = new Color(0.25f, 0.26f, 0.30f);
        static readonly Color Cone = new Color(1f, 0.42f, 0.12f);

        static readonly Color Sea = new Color(0.08f, 0.48f, 0.74f);
        static readonly Color SeaFar = new Color(0.20f, 0.62f, 0.85f);
        static readonly Color Foam = new Color(0.92f, 0.97f, 1f);
        static readonly Color Concrete = new Color(0.72f, 0.72f, 0.70f);
        static readonly Color Banner = new Color(0.96f, 0.96f, 0.94f);

        /// <summary>Seaside world (Sudhi's mockups): the course stands on concrete piers in a bright
        /// blue sea, green islands with a rock arch on the horizon, cranes, floodlights and banners.</summary>
        public static void Build()
        {
            var root = new GameObject("Backdrop").transform;
            var rng = new System.Random(7);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            const float seaY = -5f;

            // Sea: a near, glossy layer and a lighter far layer toward the horizon.
            var sea = Shape(root, PrimitiveType.Cube, new Vector3(0f, seaY - 0.5f, 300f), new Vector3(1400f, 1f, 1200f), Sea);
            sea.GetComponent<Renderer>().sharedMaterial = Textures.Sea(Sea, 160f);
            sea.isStatic = false;   // its ripple map scrolls
            sea.AddComponent<SeaScroll>();
            sea.GetComponent<Renderer>().receiveShadows = true;
            Shape(root, PrimitiveType.Cube, new Vector3(0f, seaY - 0.45f, 1500f), new Vector3(4000f, 1f, 1600f), SeaFar);
            // Foam rings where the piers meet the water (placed by Dress) and a few drifting foam patches.
            for (int i = 0; i < 40; i++)
                Shape(root, PrimitiveType.Cylinder, new Vector3(R(-60f, 60f), seaY + 0.01f, R(-20f, 140f)), new Vector3(R(0.8f, 2.5f), 0.01f, R(0.4f, 1.2f)), Foam);

            // Islands on the horizon, one with a rock arch.
            Island(root, new Vector3(-120f, seaY, 210f), 60f, 26f, true, R);
            Island(root, new Vector3(140f, seaY, 260f), 45f, 18f, false, R);
            Island(root, new Vector3(40f, seaY, 340f), 30f, 12f, false, R);
            Island(root, new Vector3(-220f, seaY, 330f), 50f, 20f, false, R);

            // Fluffy white clouds.
            for (int i = 0; i < 18; i++)
            {
                var c = new Vector3(R(-260f, 260f), R(35f, 80f), R(120f, 460f));
                for (int k = 0; k < 5; k++)
                    Shape(root, PrimitiveType.Sphere, c + new Vector3(R(-14f, 14f), R(-2f, 4f), R(-6f, 6f)), new Vector3(R(14f, 28f), R(8f, 14f), R(10f, 18f)), Color.white);
            }

            // Cranes standing in the sea beside the course.
            // Jibs point away from the course so nothing hangs over the camera (Sudhi's photo).
            Crane(root, new Vector3(34f, seaY, 58f), 30f, 40f);
            Crane(root, new Vector3(-36f, seaY, 92f), 26f, 310f);
            Crane(root, new Vector3(44f, seaY, 140f), 34f, 60f);

            // Floodlights and banners along both sides, clear of the camera corridor.
            for (float z = 14f; z < 96f; z += 28f)
                foreach (float s in new[] { -1f, 1f })
                {
                    float x = s * 17f, zz = z + (s > 0 ? 14f : 0f);
                    Shape(root, PrimitiveType.Cylinder, new Vector3(x, seaY + 0.5f, zz), new Vector3(1.4f, 0.5f, 1.4f), Concrete);
                    Floodlight(root, new Vector3(x, seaY + 1f, zz), 9f);
                    BannerPole(root, new Vector3(x - s * 1.6f, seaY + 1f, zz + 2f));
                }

            StaticBatchingUtility.Combine(root.gameObject);
        }

        static void Island(Transform root, Vector3 c, float w, float h, bool arch, System.Func<float, float, float> R)
        {
            var rock = new Color(0.62f, 0.56f, 0.50f);
            var green = new Color(0.30f, 0.62f, 0.28f);
            Shape(root, PrimitiveType.Sphere, c + Vector3.up * h * 0.1f, new Vector3(w, h * 1.6f, w * 0.6f), rock);
            Shape(root, PrimitiveType.Cylinder, c + Vector3.up * 0.05f, new Vector3(w * 1.12f, 0.05f, w * 0.7f), Foam);
            Shape(root, PrimitiveType.Cylinder, c + Vector3.up * 0.4f, new Vector3(w * 1.02f, 0.4f, w * 0.62f), new Color(0.93f, 0.86f, 0.68f));
            Shape(root, PrimitiveType.Sphere, c + Vector3.up * h * 0.95f, new Vector3(w * 0.85f, h * 0.5f, w * 0.5f), green);
            for (int i = 0; i < 8; i++)
                Shape(root, PrimitiveType.Sphere, c + new Vector3(R(-w * 0.35f, w * 0.35f), h * R(1.0f, 1.25f), R(-w * 0.15f, w * 0.15f)),
                      new Vector3(R(5f, 10f), R(4f, 7f), R(5f, 10f)), new Color(0.22f, 0.52f, 0.22f));
            if (arch)
            {
                Vector3 a = c + new Vector3(w * 0.7f, 0f, 0f);
                Shape(root, PrimitiveType.Cube, a + new Vector3(-8f, h * 0.35f, 0f), new Vector3(6f, h * 0.7f, 10f), rock);
                Shape(root, PrimitiveType.Cube, a + new Vector3(8f, h * 0.3f, 0f), new Vector3(6f, h * 0.6f, 10f), rock);
                Shape(root, PrimitiveType.Cube, a + new Vector3(0f, h * 0.72f, 0f), new Vector3(24f, h * 0.22f, 10f), rock);
                Shape(root, PrimitiveType.Sphere, a + new Vector3(0f, h * 0.86f, 0f), new Vector3(24f, 5f, 10f), green);
            }
        }

        static void BannerPole(Transform root, Vector3 foot)
        {
            Shape(root, PrimitiveType.Cylinder, foot + Vector3.up * 3f, new Vector3(0.1f, 3f, 0.1f), Pole);
            Shape(root, PrimitiveType.Cube, foot + new Vector3(0f, 4.6f, 0.05f), new Vector3(1.1f, 2.4f, 0.04f), Banner);
            var d = Shape(root, PrimitiveType.Cylinder, foot + new Vector3(0f, 4.8f, -0.01f), new Vector3(0.75f, 0.01f, 0.75f), Color.white, Quaternion.Euler(-90f, 0f, 0f));
            d.GetComponent<Renderer>().sharedMaterial = Textures.Mat("decal", Textures.Decal(), Vector2.one, 0.5f, false);
        }

        static GameObject Block(Transform root, Vector3 pos, Vector3 size, Color c, float yaw)
            => Shape(root, PrimitiveType.Cube, pos, size, c, Quaternion.Euler(0f, yaw, 0f));

        static GameObject Shape(Transform root, PrimitiveType type, Vector3 pos, Vector3 scale, Color c, Quaternion? rot = null)
        {
            var go = Look.Prop(root, type, pos, scale, c, rot);
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.isStatic = true;
            return go;
        }

        static void Crane(Transform root, Vector3 foot, float height, float yaw)
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            // Lattice tower: four corner posts with cross braces.
            for (int i = 0; i < 4; i++)
            {
                var off = new Vector3((i & 1) == 0 ? -0.9f : 0.9f, 0f, (i & 2) == 0 ? -0.9f : 0.9f);
                Shape(root, PrimitiveType.Cube, foot + off + Vector3.up * height / 2f, new Vector3(0.25f, height, 0.25f), Look.Metal);
            }
            for (float y = 2f; y < height; y += 3f)
                Shape(root, PrimitiveType.Cube, foot + Vector3.up * y, new Vector3(2f, 0.18f, 0.18f), Look.Metal, Quaternion.Euler(0f, 0f, 35f));
            // Jib and counter-jib.
            Vector3 top = foot + Vector3.up * height;
            Vector3 fwd = rot * Vector3.forward;
            Shape(root, PrimitiveType.Cube, top + fwd * 14f, new Vector3(1.2f, 1.2f, 34f), Look.Metal, rot);
            Shape(root, PrimitiveType.Cube, top - fwd * 6f + Vector3.down * 1.4f, new Vector3(2.4f, 2f, 3.2f), new Color(0.4f, 0.4f, 0.44f), rot);
            Shape(root, PrimitiveType.Cube, top + Vector3.up * 2.5f, new Vector3(0.4f, 5f, 0.4f), Look.Metal);
            // Hanging load.
            Vector3 hook = top + fwd * 24f;
            Shape(root, PrimitiveType.Cube, hook + Vector3.down * 7f, new Vector3(0.06f, 14f, 0.06f), Pole);
            Shape(root, PrimitiveType.Cube, hook + Vector3.down * 15f, new Vector3(3f, 1.6f, 2f), new Color(0.75f, 0.72f, 0.68f), rot);
            var lamp = Shape(root, PrimitiveType.Sphere, top + Vector3.up * 5.2f, Vector3.one * 0.7f, new Color(1f, 0.25f, 0.2f));
            lamp.GetComponent<Renderer>().sharedMaterial = Look.Glow(new Color(1f, 0.25f, 0.2f), 6f);
        }

        static void Floodlight(Transform root, Vector3 foot, float height)
        {
            Shape(root, PrimitiveType.Cylinder, foot + Vector3.up * height / 2f, new Vector3(0.18f, height / 2f, 0.18f), Pole);
            float top = height + 0.1f;
            var head = Shape(root, PrimitiveType.Cube, foot + Vector3.up * top, new Vector3(1.1f, 0.55f, 0.25f), Pole);
            for (int i = 0; i < 2; i++)
            {
                var bulb = Shape(root, PrimitiveType.Cube, foot + new Vector3(-0.27f + i * 0.54f, top, -0.14f), new Vector3(0.42f, 0.4f, 0.05f), Lamp);
                bulb.GetComponent<Renderer>().sharedMaterial = Look.Glow(Lamp, 5f);
            }
            head.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
