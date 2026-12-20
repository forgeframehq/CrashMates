using System.Collections.Generic;
using UnityEngine;

namespace CrashMates
{
    /// <summary>
    /// The jointed "Human Character Dummy" (Kevin Iglesias, Asset Store; laptop builds only, the
    /// repo is public so the pack is gitignored) worn over our ragdoll as a skin. Physics and
    /// controls are untouched: every frame each bone copies the rotation of the ragdoll body it
    /// belongs to. The mesh is split into four colour groups by bone weight: yellow torso and
    /// head, blue left limbs, orange right limbs, black joints, plus crash-test decals.
    /// When the pack isn't there, TryCreate returns null and the primitive look stays.
    /// </summary>
    public class DummySkin : MonoBehaviour
    {
        struct Drive { public Transform bone; public Transform a, b; public float t; public Quaternion offset; }

        readonly List<Drive> drives = new List<Drive>();
        Transform hips, pelvis;
        Vector3 hipsOffset;
        Material bodyMat, leftMat, rightMat, jointMat;
        SkinnedMeshRenderer smr;

        /// <summary>Selectable characters (Sudhi 07:03Z: the crash test dummy is the default, the
        /// stick man is another character players can choose). Same ragdoll, controls and limb colours.</summary>
        public static readonly string[] Names = { "CRASH TEST DUMMY", "STICK MAN" };
        static readonly string[] Paths = { "HumanDummy/HumanDummy", "StickMan/StickMan" };
        public static int Character
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("character", 0), 0, Names.Length - 1);
            set { PlayerPrefs.SetInt("character", value); PlayerPrefs.Save(); }
        }

        /// <summary>Bone names per character: our name -> that rig's bone name. The crash test dummy
        /// uses ours as they are; the stick man's rig gets its own entries here.</summary>
        static readonly Dictionary<string, string>[] BoneMaps =
        {
            new Dictionary<string, string>(),
            new Dictionary<string, string>   // StickMan (PolyOne "Free Pack - Stick Man", Mixamo-style rig)
            {
                { "B-hips", "Root" }, { "B-spine", "Spine" }, { "B-chest", "Spine2" }, { "B-neck", "Neck" }, { "B-head", "Head" },
                { "B-upperArm.L", "LeftArm" }, { "B-forearm.L", "LeftForeArm" }, { "B-hand.L", "LeftHand" },
                { "B-upperArm.R", "RightArm" }, { "B-forearm.R", "RightForeArm" }, { "B-hand.R", "RightHand" },
                { "B-thigh.L", "LeftUpLeg" }, { "B-shin.L", "LeftLeg" }, { "B-foot.L", "LeftFoot" },
                { "B-thigh.R", "RightUpLeg" }, { "B-shin.R", "RightLeg" }, { "B-foot.R", "RightFoot" },
            },
        };
        int character;
        string Map(string ours) => BoneMaps[character].TryGetValue(ours, out var theirs) ? theirs : ours;

        public static bool Available(int c) => c >= 0 && c < Paths.Length && Look.Store<GameObject>(Paths[c]) != null;

        public static DummySkin TryCreate(Dummy d, Vector3 feet, Color leftColor, Color rightColor) =>
            TryCreate(d, feet, leftColor, rightColor, Character);

        public static DummySkin TryCreate(Dummy d, Vector3 feet, Color leftColor, Color rightColor, int character)
        {
            var src = Look.Store<GameObject>(Paths[Mathf.Clamp(character, 0, Paths.Length - 1)]);
            if (src == null) return null;
            var go = Instantiate(src, feet, Quaternion.identity, d.transform);
            go.name = "Skin";
            foreach (var an in go.GetComponentsInChildren<Animator>()) an.enabled = false;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            var skin = go.AddComponent<DummySkin>();
            skin.character = Mathf.Clamp(character, 0, Paths.Length - 1);
            if (!skin.Setup(d, leftColor, rightColor)) { Destroy(go); return null; }
            // Hide the primitive look (shells and the physics parts' own renderers).
            foreach (var r in d.GetComponentsInChildren<Renderer>(true))
                if (!r.transform.IsChildOf(go.transform)) r.enabled = false;
            return skin;
        }

        static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        bool Setup(Dummy d, Color leftColor, Color rightColor)
        {
            smr = GetComponentInChildren<SkinnedMeshRenderer>();
            hips = Find(transform, Map("B-hips"));
            if (smr == null || hips == null || smr.sharedMesh == null || !smr.sharedMesh.isReadable) return false;
            smr.updateWhenOffscreen = true;
            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

            // Our ragdoll was built unrotated, standing, arms hanging: rest rotation = identity and
            // every limb segment points straight down. The skin is in a T-pose, so each limb bone is
            // first turned to point down; that rest-pose rotation is the per-bone offset.
            pelvis = d.pelvis.transform;
            hipsOffset = hips.position - pelvis.position;
            Add("B-hips", d.pelvis, null, 0f, false);
            Add("B-spine", d.pelvis, d.chest, 0.5f, false);
            Add("B-chest", d.chest, null, 0f, false);
            Add("B-neck", d.chest, d.head, 0.5f, false);
            Add("B-head", d.head, null, 0f, false);
            foreach (var (side, tag) in new[] { (d.left, ".L"), (d.right, ".R") })
            {
                Add("B-upperArm" + tag, side.upperArm, null, 0f, true);
                Add("B-forearm" + tag, side.foreArm, null, 0f, true);
                Add("B-hand" + tag, side.foreArm, null, 0f, true);
                Add("B-thigh" + tag, side.thigh, null, 0f, true);
                Add("B-shin" + tag, side.shin, null, 0f, true);
                Add("B-foot" + tag, side.foot, null, 0f, false);
            }
            Recolour(leftColor, rightColor);
            Decals();
            return drives.Count >= 15;
        }

        void Add(string boneName, Rigidbody a, Rigidbody b, float t, bool alignDown)
        {
            var bone = Find(transform, Map(boneName));
            if (bone == null || a == null) return;
            Quaternion rest = bone.rotation;
            if (alignDown)
            {
                Transform child = null;
                foreach (Transform c in bone) if ((c.name.StartsWith("B-") || character != 0) && !c.name.Contains("Prop") && !c.name.EndsWith("_End")) { child = c; break; }
                if (child != null)
                {
                    Vector3 dir = (child.position - bone.position).normalized;
                    rest = Quaternion.FromToRotation(dir, Vector3.down) * rest;
                }
            }
            drives.Add(new Drive { bone = bone, a = a.transform, b = b != null ? b.transform : null, t = t, offset = rest });
        }

        void LateUpdate()
        {
            if (pelvis == null) return;
            hips.position = pelvis.position + pelvis.rotation * hipsOffset;
            foreach (var dr in drives)
            {
                if (dr.bone == null || dr.a == null) continue;
                Quaternion body = dr.b != null ? Quaternion.Slerp(dr.a.rotation, dr.b.rotation, dr.t) : dr.a.rotation;
                dr.bone.rotation = body * dr.offset;
            }
        }

        // ---------------------------------------------------------------- colours

        enum Group { Body = 0, Left = 1, Right = 2, Joint = 3 }

        static Group GroupOf(string bone)
        {
            if (bone.Contains("shoulder") || bone.Contains("Shoulder")) return Group.Body;
            if (bone.StartsWith("Left")) return Group.Left;      // stick man rig: LeftArm, LeftUpLeg...
            if (bone.StartsWith("Right")) return Group.Right;
            if (bone.EndsWith(".L") || bone.Contains(".L.") || bone.Contains("_L")) return Group.Left;
            if (bone.EndsWith(".R") || bone.Contains(".R.") || bone.Contains("_R")) return Group.Right;
            return Group.Body;
        }

        void Recolour(Color leftColor, Color rightColor)
        {
            var mesh = Instantiate(smr.sharedMesh);
            var bones = smr.bones;
            var weights = mesh.boneWeights;
            var vg = new Group[mesh.vertexCount];
            for (int i = 0; i < vg.Length; i++)
            {
                var w = i < weights.Length ? weights[i] : default;
                string b0 = w.boneIndex0 < bones.Length && bones[w.boneIndex0] != null ? bones[w.boneIndex0].name : "";
                string b1 = w.boneIndex1 < bones.Length && bones[w.boneIndex1] != null ? bones[w.boneIndex1].name : "";
                var g0 = GroupOf(b0);
                // Where two segments blend (elbow, knee, hip, neck...) it's a joint: black, like the
                // mockups' ball joints. Fingers and toes blend too but stay their limb's colour.
                bool blend = w.weight0 < 0.8f && b1 != "" && b0 != b1 && !b0.Contains("finger") && !b0.Contains("toe")
                             && !b0.Contains("Finger") && !b0.Contains("thumb") && !b0.Contains("Thumb");
                vg[i] = g0;   // per-vertex black joints came out as jagged sawtooth: colour by segment only
                _ = blend;
            }
            var src = mesh.triangles;
            var lists = new List<int>[4];
            for (int g = 0; g < 4; g++) lists[g] = new List<int>();
            for (int i = 0; i < src.Length; i += 3)
            {
                Group a = vg[src[i]], b = vg[src[i + 1]], c = vg[src[i + 2]];
                Group g = (a == b || a == c) ? a : (b == c ? b : a);
                lists[(int)g].Add(src[i]); lists[(int)g].Add(src[i + 1]); lists[(int)g].Add(src[i + 2]);
            }
            mesh.subMeshCount = 4;
            for (int g = 0; g < 4; g++) mesh.SetTriangles(lists[g], g);
            smr.sharedMesh = mesh;
            bodyMat = Textures.Gloss(Look.DummyBody, 0.72f);
            jointMat = Textures.Gloss(Look.DummyDark, 0.55f);
            SetColors(leftColor, rightColor);
        }

        public void SetColors(Color leftColor, Color rightColor)
        {
            leftMat = Textures.Gloss(leftColor, 0.68f);
            rightMat = Textures.Gloss(rightColor, 0.68f);
            Apply();
        }

        public void SetBody(Color c) { bodyMat = Textures.Gloss(c, 0.72f); Apply(); }

        void Apply()
        {
            if (smr != null) smr.sharedMaterials = new[] { bodyMat, leftMat, rightMat, jointMat };
        }

        /// <summary>Crash-test quadrant decals on the chest and the face, placed on the mesh surface
        /// found from the bind-pose vertices, then parented to the bones.</summary>
        void Decals()
        {
            var verts = smr.sharedMesh.vertices;
            float chestZ = float.MinValue, headZ = float.MinValue;
            foreach (var v0 in verts)
            {
                Vector3 v = smr.transform.TransformPoint(v0) - transform.position;
                if (Mathf.Abs(v.x) < 0.04f && v.y > 1.28f && v.y < 1.38f) chestZ = Mathf.Max(chestZ, v.z);
                if (Mathf.Abs(v.x) < 0.04f && v.y > 1.68f && v.y < 1.76f) headZ = Mathf.Max(headZ, v.z);
            }
            var mat = Textures.Mat("decal", Textures.Decal(), Vector2.one, 0.5f, false);
            Place(Find(transform, "B-chest"), new Vector3(0f, 1.33f, chestZ + 0.004f), 0.16f, chestZ > -1f, mat);

        }

        void Place(Transform bone, Vector3 local, float size, bool ok, Material m)
        {
            if (bone == null || !ok) return;
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(disc.GetComponent<Collider>());
            disc.name = "Decal";
            disc.transform.SetPositionAndRotation(transform.position + local, Quaternion.Euler(90f, 0f, 0f));
            disc.transform.localScale = new Vector3(size, 0.002f, size);
            disc.transform.SetParent(bone, true);
            var r = disc.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
