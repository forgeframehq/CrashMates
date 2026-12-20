using UnityEngine;
using UnityEngine.Rendering;

namespace CrashMates
{
    /// <summary>
    /// Dresses whatever course was built (without changing it): hazard-stripe edges and front
    /// bands on every static platform, and yellow chevrons on the deck pointing the way.
    /// Visual only, no colliders, so the course plays exactly the same.
    /// </summary>
    public static class Dress
    {
        public static void Course(Transform course)
        {
            var stripes = Textures.Mat("stripes", Textures.Stripes(), Vector2.one, 0.35f, false);
            var root = new GameObject("Dressing").transform;
            root.SetParent(course, false);   // goes away with the course when a new one is built
            foreach (var box in course.GetComponentsInChildren<BoxCollider>())
            {
                if (box.attachedRigidbody != null || box.isTrigger) continue;
                Bounds b = box.bounds;
                if (b.size.x < 2.8f || b.size.z < 0.9f) continue;          // platforms only (not bars, posts, walls)
                if (b.size.y > 6f) continue;
                float top = b.max.y, len = b.size.z;

                // Striped edges along both sides of the deck.
                foreach (float s in new[] { -1f, 1f })
                {
                    var edge = Strip(root, new Vector3(b.center.x + s * (b.extents.x - 0.18f), top + 0.012f, b.center.z), new Vector3(0.36f, 0.02f, len), stripes);
                    edge.sharedMaterial = Textures.Mat("stripes", Textures.Stripes(), new Vector2(1f, len / 0.45f), 0.35f, false);
                }
                // Striped band across the front face (the side you run up to).
                float band = Mathf.Min(0.3f, b.size.y);
                var front = Strip(root, new Vector3(b.center.x, top - band / 2f, b.min.z - 0.012f), new Vector3(b.size.x, band, 0.02f), stripes);
                front.sharedMaterial = Textures.Mat("stripes", Textures.Stripes(), new Vector2(b.size.x / 0.45f, 1f), 0.35f, false);

                // Concrete piers down into the sea, with a foam ring where they meet the water.
                float bottom = b.min.y, seaY = -5f;
                if (bottom > seaY + 0.3f)
                {
                    int rows = Mathf.Max(1, Mathf.RoundToInt(len / 4f));
                    for (int i = 0; i < rows; i++)
                        foreach (float s in new[] { -1f, 1f })
                        {
                            float z = b.min.z + len * (i + 0.5f) / rows;
                            float h = bottom - seaY;
                            var pier = Look.Prop(root, PrimitiveType.Cylinder, new Vector3(b.center.x + s * (b.extents.x - 0.45f), seaY + h / 2f, z),
                                                 new Vector3(0.55f, h / 2f, 0.55f), new Color(0.70f, 0.70f, 0.68f));
                            pier.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                            Look.Prop(root, PrimitiveType.Cylinder, new Vector3(pier.transform.position.x, seaY + 0.02f, z), new Vector3(1.0f, 0.01f, 1.0f), new Color(0.92f, 0.97f, 1f));
                        }
                }

                // Chevrons down the middle of longer decks.
                if (len >= 1.4f)
                {
                    var chev = Textures.Mat("chevron", Textures.Chevron(), Vector2.one, 0.3f, true);
                    int n = Mathf.Max(1, Mathf.FloorToInt((len - 0.4f) / 2.6f));
                    float size = Mathf.Min(1.6f, len * 0.85f);
                    for (int i = 0; i < n; i++)
                    {
                        float z = b.min.z + (len / n) * (i + 0.5f);
                        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                        Object.DestroyImmediate(q.GetComponent<Collider>());
                        q.name = "Chevron";
                        q.transform.SetParent(root, false);
                        q.transform.position = new Vector3(b.center.x, top + 0.008f, z);
                        q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // lies flat, texture "up" = +Z (forward)
                        q.transform.localScale = new Vector3(size, size, 1f);
                        var r = q.GetComponent<Renderer>();
                        r.sharedMaterial = chev;
                        r.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
            }
        }

        static Renderer Strip(Transform root, Vector3 pos, Vector3 size, Material m)
        {
            var go = Look.Prop(root, PrimitiveType.Cube, pos, size, Color.white);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return r;
        }
    }
}
