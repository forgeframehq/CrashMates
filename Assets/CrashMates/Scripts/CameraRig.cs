using UnityEngine;

namespace CrashMates
{
    /// <summary>Follows the dummy from behind and a little to the side, smoothly.</summary>
    public class CameraRig : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(1.8f, 3.4f, -6.2f);
        public float lookAhead = 2.5f;
        Vector3 vel;
        Vector3 focus;

        public Camera Cam { get; private set; }

        public static CameraRig Create()
        {
            var existing = Camera.main;
            if (existing != null) Destroy(existing.gameObject);
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 300f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Look.Sky;
            go.AddComponent<AudioListener>();
            var rig = go.AddComponent<CameraRig>();
            rig.Cam = cam;
            return rig;
        }

        public void Snap()
        {
            if (target == null) return;
            focus = target.position;
            transform.position = focus + offset;
            transform.LookAt(focus + Vector3.forward * lookAhead + Vector3.up * 0.3f);
            vel = Vector3.zero;
        }

        void LateUpdate()
        {
            if (target == null) return;
            // Ignore the small bounce of every step so the picture stays calm.
            Vector3 t = target.position;
            focus = new Vector3(
                Mathf.Lerp(focus.x, t.x, 1f - Mathf.Exp(-6f * Time.deltaTime)),
                Mathf.Lerp(focus.y, t.y, 1f - Mathf.Exp(-3f * Time.deltaTime)),
                Mathf.Lerp(focus.z, t.z, 1f - Mathf.Exp(-6f * Time.deltaTime)));
            Vector3 want = focus + offset;
            transform.position = Vector3.SmoothDamp(transform.position, want, ref vel, 0.18f);
            transform.LookAt(focus + Vector3.forward * lookAhead + Vector3.up * 0.3f);
        }

        /// <summary>Stick "up" moves away from the camera, flattened onto the ground.</summary>
        public void InputBasis(out Vector3 forward, out Vector3 right)
        {
            forward = transform.forward; forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            right = Vector3.Cross(Vector3.up, forward);
        }
    }
}
