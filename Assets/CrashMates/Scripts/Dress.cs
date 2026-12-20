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
            Extras(course, root);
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
                // Soft padded blocks (Sudhi 2026-12-20: objects "cute and blobby", not boxy): a
                // skirt hangs under the thin deck, the front and back are ROUNDED noses (half-sunk
                // cylinders inside the deck's own length, so nothing sticks out past the real edge),
                // and a padded hazard bumper runs along each side.
                const float skirt = 1.1f, band = 0.42f;
                float H = b.size.y + skirt, nr = H / 2f;
                bool round = len > 2f * nr + 0.4f;
                float z0 = round ? b.min.z + nr : b.min.z, z1 = round ? b.max.z - nr : b.max.z;
                var grey = new Color(0.72f, 0.74f, 0.78f);
                var sk = Look.Prop(root, PrimitiveType.Cube, new Vector3(b.center.x, b.min.y - skirt / 2f + 0.01f, (z0 + z1) / 2f),
                                   new Vector3(b.size.x - 0.04f, skirt, z1 - z0), grey);
                sk.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                var bandMat = Textures.Mat("stripes", Textures.Stripes(), new Vector2(b.size.x / 0.6f, 2f), 0.35f, false);
                if (round)
                {
                    foreach (float z in new[] { z0, z1 })
                    {
                        // Cylinder: height along its Y (2 x scale.y), turned to run across the deck.
                        var nose = Look.Prop(root, PrimitiveType.Cylinder, new Vector3(b.center.x, top - nr, z),
                                             new Vector3(H - 0.02f, (b.size.x - 0.04f) / 2f, H - 0.02f), grey, Quaternion.Euler(0f, 0f, 90f));
                        nose.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                        // Hazard band wrapped round the top of the nose.
                        var wrap = Look.Prop(root, PrimitiveType.Cylinder, new Vector3(b.center.x, top - nr, z),
                                             new Vector3(H + 0.02f, b.size.x / 2f - 0.05f, H + 0.02f), Color.white, Quaternion.Euler(0f, 0f, 90f));
                        var wr = wrap.GetComponent<Renderer>();
                        wr.sharedMaterial = bandMat;
                        wr.shadowCastingMode = ShadowCastingMode.Off;
                        wrap.transform.localScale = new Vector3(H + 0.02f, 0.08f, H + 0.02f);   // thin ring at each side
                        foreach (float sx in new[] { -1f, 1f })
                        {
                            var ring = Object.Instantiate(wrap, root);
                            ring.transform.position = new Vector3(b.center.x + sx * (b.extents.x - 0.1f), top - nr, z);
                        }
                        Object.Destroy(wrap);
                    }
                }
                foreach (float sx in new[] { -1f, 1f })
                {
                    // Padded bumper along the side (capsule: length along its Y = 2 x scale.y).
                    float bl = (z1 - z0) + (round ? 0f : -0.1f);
                    var bump = Look.Prop(root, PrimitiveType.Capsule, new Vector3(b.center.x + sx * (b.extents.x - 0.02f), top - band / 2f, (z0 + z1) / 2f),
                                         new Vector3(band, Mathf.Max(band, bl / 2f), band), Color.white, Quaternion.Euler(90f, 0f, 0f));
                    var br = bump.GetComponent<Renderer>();
                    br.sharedMaterial = Textures.Mat("stripes", Textures.Stripes(), new Vector2(1f, bl / 0.6f), 0.35f, false);
                    br.shadowCastingMode = ShadowCastingMode.Off;
                }

                // Concrete piers down into the sea, with a foam ring where they meet the water.
                float bottom = b.min.y - skirt, seaY = -5f;
                if (bottom > seaY + 0.3f)
                {
                    int rows = Mathf.Max(1, Mathf.RoundToInt(len / 5f));
                    for (int i = 0; i < rows; i++)
                        foreach (float s in new[] { -1f, 1f })
                        {
                            float z = b.min.z + len * (i + 0.5f) / rows;
                            float h = bottom - seaY;
                            var pier = Look.Prop(root, PrimitiveType.Cylinder, new Vector3(b.center.x + s * (b.extents.x - 0.6f), seaY + h / 2f, z),
                                                 new Vector3(1f, h / 2f, 1f), new Color(0.74f, 0.74f, 0.72f));
                            pier.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                            Look.Prop(root, PrimitiveType.Cylinder, new Vector3(pier.transform.position.x, seaY + 0.02f, z), new Vector3(1.9f, 0.01f, 1.9f), new Color(0.92f, 0.97f, 1f));
                        }
                }

                // Big yellow chevrons down the middle pointing the way (solid strips, so they
                // show at any angle), about half the deck width like the mockups.
                if (len >= 1.4f)
                {
                    var yellow = Textures.Gloss(new Color(1f, 0.80f, 0.08f), 0.45f);
                    int n = Mathf.Max(1, Mathf.FloorToInt(len / 2.4f));
                    float arm = Mathf.Min(1.05f, len * 0.4f);
                    for (int i = 0; i < n; i++)
                    {
                        float z = b.min.z + (len / n) * (i + 0.5f);
                        foreach (float s in new[] { -1f, 1f })
                        {
                            // Each half of the ">" runs from the tip (centre, ahead) back to the side.
                            var rot = Quaternion.Euler(0f, s * 45f, 0f);
                            var pos = new Vector3(b.center.x + s * arm * 0.35f, top + 0.006f, z - arm * 0.35f);
                            var c = Look.Prop(root, PrimitiveType.Cube, pos, new Vector3(0.32f, 0.012f, arm), Color.white, rot);
                            var r = c.GetComponent<Renderer>();
                            r.sharedMaterial = yellow;
                            r.shadowCastingMode = ShadowCastingMode.Off;
                        }
                    }
                }
            }
        }

        /// <summary>Course-level dressing: the round Kenney finish arch over the line (replacing the
        /// plain box arch) and orange cones at the start.</summary>
        static void Extras(Transform course, Transform root)
        {
            var c = course.GetComponent<CrashMates.Course>();
            if (c == null) return;
            float y = 0f;
            foreach (var t in course.GetComponentsInChildren<Transform>())
                if (t.name == "FinishLine") { y = t.position.y; break; }
            var arch = Look.Model("KenneyWatercraft/gate-finish", root, new Vector3(0f, y - 0.01f, c.finishZ), Quaternion.identity, 0.72f);
            if (arch != null)
                foreach (var t in course.GetComponentsInChildren<Transform>())
                    if (t.name == "ArchPost" || t.name == "ArchTop")
                    {
                        var r = t.GetComponent<Renderer>();
                        if (r != null) r.enabled = false;
                    }
            // Racing pylons at the start deck corners (pylon pivot is centred).
            foreach (float s in new[] { -1f, 1f })
                foreach (float z in new[] { 1.0f, 8.5f })
                    Look.Model("KenneyRacing/pylon", root, new Vector3(s * (CrashMates.Course.W / 2f - 0.35f), 0f, z), Quaternion.identity, 0.5f);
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
