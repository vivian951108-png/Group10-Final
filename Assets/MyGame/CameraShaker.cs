namespace FpsHorrorKit
{
    using UnityEngine;

    /// <summary>
    /// Shakes the first-person camera (e.g. when the player is startled).
    /// Runs after the camera system has placed the camera, so the shake is added on top.
    /// </summary>
    [DefaultExecutionOrder(32000)]
    public class CameraShaker : MonoBehaviour
    {
        private static CameraShaker instance;

        private float duration;
        private float timeLeft;
        private float strength;
        private Transform cam;
        private bool cameraIsDriven;     // Cinemachine (or similar) resets the camera every frame
        private Vector3 lastOffset;
        private Quaternion lastTilt = Quaternion.identity;

        public static void Shake(float seconds, float strength = 0.08f)
        {
            if (instance == null) instance = new GameObject("CameraShaker").AddComponent<CameraShaker>();
            Camera main = Camera.main;
            if (main == null) return;
            instance.cam = main.transform;
            instance.cameraIsDriven = main.GetComponent("CinemachineBrain") != null;
            instance.duration = seconds;
            instance.timeLeft = seconds;
            instance.strength = strength;
        }

        private void LateUpdate()
        {
            if (cam == null) return;

            // Undo last frame's shake when nothing else resets the camera
            if (!cameraIsDriven)
            {
                cam.localPosition -= lastOffset;
                cam.localRotation = cam.localRotation * Quaternion.Inverse(lastTilt);
            }
            lastOffset = Vector3.zero;
            lastTilt = Quaternion.identity;

            if (timeLeft <= 0f) return;
            timeLeft -= Time.deltaTime;

            float fade = Mathf.Clamp01(timeLeft / duration);
            float t = Time.time * 28f;
            lastOffset = new Vector3(
                (Mathf.PerlinNoise(t, 0.1f) - 0.5f) * 2f,
                (Mathf.PerlinNoise(0.3f, t) - 0.5f) * 2f,
                0f) * strength * fade;
            lastTilt = Quaternion.Euler(
                (Mathf.PerlinNoise(t, 5.5f) - 0.5f) * 10f * fade,
                (Mathf.PerlinNoise(7.7f, t) - 0.5f) * 10f * fade,
                (Mathf.PerlinNoise(t, 9.1f) - 0.5f) * 14f * fade);

            cam.localPosition += lastOffset;
            cam.localRotation = cam.localRotation * lastTilt;
        }
    }
}
