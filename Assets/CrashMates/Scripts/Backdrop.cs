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

        public static void Build()
        {
            var root = new GameObject("Backdrop").transform;
            var rng = new System.Random(7);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            // The cliff the course sits on: a big rock mass under the course, falling away to the right.
            Block(root, new Vector3(-9f, -22f, 30f), new Vector3(10f, 44f, 80f), Rock, 0f);
            Block(root, new Vector3(-16f, -16f, 20f), new Vector3(9f, 34f, 30f), RockDark, 8f);
            Block(root, new Vector3(-14f, -12f, 55f), new Vector3(8f, 30f, 26f), RockDark, -6f);
            for (int i = 0; i < 14; i++)
                Block(root, new Vector3(R(-26f, -7f), R(-30f, -6f), R(-10f, 80f)), new Vector3(R(4f, 9f), R(6f, 16f), R(4f, 9f)),
                      i % 2 == 0 ? Rock : RockDark, R(-25f, 25f));
            // Grassy tufts on the cliff top to the left of the course.
            for (int i = 0; i < 10; i++)
                Shape(root, PrimitiveType.Sphere, new Vector3(R(-12f, -5.5f), R(-1.5f, 0.2f), R(0f, 70f)), new Vector3(R(1.5f, 3f), R(0.8f, 1.4f), R(1.5f, 3f)), Grass);

            // City in the valley far below, lights glowing through the haze.
            for (int i = 0; i < 140; i++)
            {
                float x = R(18f, 220f), z = R(-40f, 320f);
                float h = R(4f, 30f) * (1f - Mathf.Clamp01((x - 18f) / 400f));
                var b = Shape(root, PrimitiveType.Cube, new Vector3(x, -60f + h / 2f, z), new Vector3(R(4f, 10f), h, R(4f, 10f)), City);
                if (i % 3 == 0)
                {
                    var top = Shape(root, PrimitiveType.Cube, b.transform.position + Vector3.up * (h / 2f + 0.3f), new Vector3(1.5f, 0.6f, 1.5f), CityLight);
                    top.GetComponent<Renderer>().sharedMaterial = Look.Glow(CityLight, 4f);
                }
            }
            Shape(root, PrimitiveType.Cube, new Vector3(120f, -60.5f, 140f), new Vector3(320f, 1f, 460f), new Color(0.36f, 0.40f, 0.42f));
            // A river winding through the valley.
            for (int i = 0; i < 8; i++)
                Shape(root, PrimitiveType.Cube, new Vector3(60f + i * 18f, -59.9f, 40f + i * 32f), new Vector3(14f, 0.2f, 40f),
                      new Color(0.55f, 0.65f, 0.85f), Quaternion.Euler(0f, 25f, 0f));

            // Mountain ranges on the horizon.
            for (int i = 0; i < 18; i++)
            {
                float a = R(-40f, 120f) * Mathf.Deg2Rad;
                float d = R(260f, 420f);
                var pos = new Vector3(Mathf.Sin(a) * d, -60f, 30f + Mathf.Cos(a) * d);
                float h = R(60f, 140f);
                Shape(root, PrimitiveType.Sphere, pos, new Vector3(R(90f, 180f), h * 2f, R(90f, 160f)), d > 340f ? MountainFar : Mountain);
            }

            // Soft pink clouds.
            for (int i = 0; i < 16; i++)
            {
                var c = new Vector3(R(-150f, 250f), R(25f, 70f), R(80f, 380f));
                for (int k = 0; k < 4; k++)
                    Shape(root, PrimitiveType.Sphere, c + new Vector3(R(-12f, 12f), R(-2f, 2f), R(-5f, 5f)), new Vector3(R(14f, 26f), R(5f, 9f), R(10f, 16f)), Cloud);
            }

            // Cranes.
            Crane(root, new Vector3(16f, -30f, 34f), 55f, 200f);
            Crane(root, new Vector3(-22f, -20f, 74f), 48f, 120f);
            Crane(root, new Vector3(40f, -50f, 120f), 70f, 230f);

            // Floodlights along both sides of the course, and traffic cones.
            for (float z = 6f; z < 66f; z += 14f)
                foreach (float s in new[] { -1f, 1f })
                    Floodlight(root, new Vector3(s * 5.5f, z < 26f ? 0f : 2.2f, z + (s > 0 ? 7f : 0f)));
            for (int i = 0; i < 8; i++)
            {
                float s = i % 2 == 0 ? -1f : 1f;
                float z = 3f + i * 7.5f;
                float y = z < 26f ? (z < 10f ? 0f : 0.6f) : 2.2f;
                var cone = Shape(root, PrimitiveType.Cylinder, new Vector3(s * 2.15f, y + 0.25f, z), new Vector3(0.28f, 0.25f, 0.28f), Cone);
                cone.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
            }

            StaticBatchingUtility.Combine(root.gameObject);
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

        static void Floodlight(Transform root, Vector3 foot)
        {
            Shape(root, PrimitiveType.Cylinder, foot + Vector3.up * 3.5f, new Vector3(0.14f, 3.5f, 0.14f), Pole);
            var head = Shape(root, PrimitiveType.Cube, foot + Vector3.up * 7.1f, new Vector3(1.1f, 0.55f, 0.25f), Pole);
            for (int i = 0; i < 2; i++)
            {
                var bulb = Shape(root, PrimitiveType.Cube, foot + new Vector3(-0.27f + i * 0.54f, 7.1f, -0.14f), new Vector3(0.42f, 0.4f, 0.05f), Lamp);
                bulb.GetComponent<Renderer>().sharedMaterial = Look.Glow(Lamp, 5f);
            }
            head.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
