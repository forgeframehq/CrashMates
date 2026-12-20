using UnityEngine;

namespace CrashMates
{
    /// <summary>
    /// Nobody steers the camera: coordinating half a body is hard enough (Sudhi's rule).
    /// Default shot is an elevated third-person view (about 6 m back, ~23° down, 62° FOV). On
    /// some obstacles it eases into a better angle: rear looking up at the climbing wall, side
    /// view on the monkey bars, higher overhead on the wobbly tiles. It follows a smoothed centre
    /// of the body, not every ragdoll wobble.
    ///
    /// Stick directions never change with the camera: "up" always means along the course, so a
    /// side-on shot doesn't turn the controls sideways.
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        public struct Shot
        {
            public Vector3 offset;   // camera position relative to the focus
            public Vector3 look;     // point looked at, relative to the focus
            public float fov;
            public Shot(Vector3 offset, Vector3 look, float fov) { this.offset = offset; this.look = look; this.fov = fov; }
            public static Shot Lerp(Shot a, Shot b, float t) =>
                new Shot(Vector3.Lerp(a.offset, b.offset, t), Vector3.Lerp(a.look, b.look, t), Mathf.Lerp(a.fov, b.fov, t));
        }

        // Dummy about 35-40% of the screen height (Sudhi's brief).
        public static readonly Shot Default = new Shot(new Vector3(0.35f, 2.0f, -3.7f), new Vector3(0f, 0.55f, 1.2f), 60f);
        public static readonly Shot WallShot = new Shot(new Vector3(0.4f, 0.8f, -4.0f), new Vector3(0f, 2.0f, 1.2f), 64f);
        public static readonly Shot SideShot = new Shot(new Vector3(5.6f, 1.4f, 0.6f), new Vector3(0f, 0.8f, 0.9f), 60f);
        /// <summary>Team lobby: close behind and a little below, dummy big in the middle of the screen.</summary>
        public static readonly Shot Lobby = new Shot(new Vector3(0.0f, 0.9f, -3.4f), new Vector3(0f, 0.35f, 0f), 52f);
        public static readonly Shot Overhead = new Shot(new Vector3(0.4f, 4.4f, -3.4f), new Vector3(0f, 0.1f, 1.4f), 60f);


        public Transform target;
        /// <summary>The course being played: its sections decide the shot.</summary>
        public Course course;
        /// <summary>When set, this shot is used everywhere (lobby).</summary>
        public Shot? Override;
        Vector3 vel;
        Vector3 focus;
        Shot shot = Default;

        public Camera Cam { get; private set; }

        public static CameraRig Create()
        {
            var existing = Camera.main;
            if (existing != null) Destroy(existing.gameObject);
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = Default.fov;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 600f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Look.Sky;
            go.AddComponent<AudioListener>();
            var rig = go.AddComponent<CameraRig>();
            rig.Cam = cam;
            return rig;
        }

        Shot Want(Vector3 p) => Override ?? ShotAt(p);

        /// <summary>Shot for the obstacle at this point: rear-up at a wall, side-on under monkey bars,
        /// overhead over wobbly tiles and the balance beam, the default elsewhere.</summary>
        public Shot ShotAt(Vector3 p)
        {
            if (course == null) return Default;
            foreach (var s in course.sections)
            {
                switch (s.kind)
                {
                    case Course.SectionKind.Wall:
                        if (p.z > s.keyZ0 - 3.4f && p.z < s.keyZ0 + 0.3f && p.y < s.exitY + 0.3f) return WallShot;
                        break;
                    case Course.SectionKind.MonkeyBars:
                        if (p.z > s.keyZ0 - 0.9f && p.z < s.keyZ1 + 0.5f) return SideShot;
                        break;
                    case Course.SectionKind.Tiles:
                    case Course.SectionKind.Beam:
                        if (p.z > s.keyZ0 - 0.5f && p.z < s.keyZ1 + 0.5f) return Overhead;
                        break;
                }
            }
            return Default;
        }

        public void Snap()
        {
            if (target == null) return;
            focus = target.position;
            shot = Want(focus);
            Apply(true);
        }

        void LateUpdate()
        {
            if (target == null) return;
            // Smooth the body's centre so step bounces and wobbles don't shake the picture.
            Vector3 t = target.position;
            float k = 1f - Mathf.Exp(-5f * Time.deltaTime);
            focus = new Vector3(Mathf.Lerp(focus.x, t.x, k),
                                Mathf.Lerp(focus.y, t.y, 1f - Mathf.Exp(-2.5f * Time.deltaTime)),
                                Mathf.Lerp(focus.z, t.z, k));
            shot = Shot.Lerp(shot, Want(focus), 1f - Mathf.Exp(-3f * Time.deltaTime));
            Apply(false);
        }

        void Apply(bool snap)
        {
            Vector3 want = focus + shot.offset;
            if (snap) { transform.position = want; vel = Vector3.zero; }
            else transform.position = Vector3.SmoothDamp(transform.position, want, ref vel, 0.22f);
            transform.rotation = Quaternion.LookRotation(focus + shot.look - transform.position, Vector3.up);
            Cam.fieldOfView = shot.fov;
        }

        /// <summary>Stick "up" always runs along the course (+Z), whatever the camera shot.</summary>
        public void InputBasis(out Vector3 forward, out Vector3 right)
        {
            forward = Vector3.forward;
            right = Vector3.right;
        }
    }
}
