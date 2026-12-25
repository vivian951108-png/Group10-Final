namespace FpsHorrorKit
{
    using System.Collections;
    using UnityEngine;
    using UnityEngine.Rendering.HighDefinition;

    /// <summary>
    /// A screaming ghost (built from simple shapes) that rushes out of a room straight at the player.
    /// When it reaches the camera it vanishes, the view shakes for 1.3 s and a subtitle appears.
    /// </summary>
    public class GhostJumpscare : MonoBehaviour
    {
        private const float ShakeSeconds = 1.3f;

        private Transform target;
        private float speed = 9f;
        private string subtitle;

        public static void Play(Vector3 doorCenter, string subtitleText, float startDistance = 3.2f, float rushSpeed = 9f)
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 dir = doorCenter - cam.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = cam.transform.forward;
            dir.Normalize();

            Vector3 start = doorCenter + dir * startDistance;
            start.y = cam.transform.position.y - 0.05f;

            var ghost = Build(start, Quaternion.LookRotation(-dir, Vector3.up));
            var scare = ghost.AddComponent<GhostJumpscare>();
            scare.target = cam.transform;
            scare.subtitle = subtitleText;
            scare.speed = rushSpeed;
        }

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(0.15f);
            DoorSounds.PlayScream(transform.position);

            float life = 0f;
            while (target != null)
            {
                life += Time.deltaTime;
                Vector3 to = target.position + target.forward * 0.15f - transform.position;
                if (to.magnitude < 0.35f || life > 1.4f) break;

                transform.position += to.normalized * speed * Time.deltaTime;
                transform.rotation = Quaternion.LookRotation(-to.normalized, Vector3.up);
                // Twitching wobble
                transform.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(life * 45f));
                // Fade in and out like it is barely there
                SetAlpha(0.12f + 0.1f * Mathf.PerlinNoise(life * 12f, 0.5f));
                yield return null;
            }

            CameraShaker.Shake(ShakeSeconds, 0.09f);
            LightFlicker.BurstNear(transform.position, 12f);
            Destroy(gameObject);
            if (PuzzleGameManager.Instance != null) PuzzleGameManager.Instance.ShowStartledSubtitle(subtitle, ShakeSeconds);
        }

        private void SetAlpha(float a)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                Material m = r.material;
                Color c = m.HasProperty("_UnlitColor") ? m.GetColor("_UnlitColor") : m.color;
                if (c.r < 0.2f) continue; // keep the dark face holes as they are
                c.a = a;
                if (m.HasProperty("_UnlitColor")) m.SetColor("_UnlitColor", c);
                else m.color = c;
            }
        }

        // ---------- Building the ghost from simple shapes ----------

        private static GameObject Build(Vector3 position, Quaternion rotation)
        {
            var root = new GameObject("Ghost");
            root.transform.SetPositionAndRotation(position, rotation);

            // Almost see-through, pale body; the face holes stay a bit darker
            Material body = MakeGhostMaterial(new Color(0.9f, 0.94f, 1f, 0.18f), new Color(0.5f, 0.6f, 0.8f) * 0.6f);
            Material dark = MakeGhostMaterial(new Color(0.02f, 0.02f, 0.04f, 0.55f), Color.black);

            // Head and a long body that thins into a tail behind it
            Part(root.transform, PrimitiveType.Sphere, new Vector3(0, 0, 0), new Vector3(0.36f, 0.44f, 0.36f), body);
            for (int i = 1; i <= 6; i++)
            {
                float k = i / 6f;
                Part(root.transform, PrimitiveType.Sphere, new Vector3(0, -0.25f - k * 0.55f, -k * 0.45f),
                    Vector3.one * Mathf.Lerp(0.5f, 0.12f, k), body);
            }

            // Arms reaching out at the player
            var armL = Part(root.transform, PrimitiveType.Capsule, new Vector3(-0.26f, -0.18f, 0.28f), new Vector3(0.08f, 0.32f, 0.08f), body);
            armL.localRotation = Quaternion.Euler(70f, 0f, 18f);
            var armR = Part(root.transform, PrimitiveType.Capsule, new Vector3(0.26f, -0.18f, 0.28f), new Vector3(0.08f, 0.32f, 0.08f), body);
            armR.localRotation = Quaternion.Euler(70f, 0f, -18f);

            // Hollow eyes and a wide screaming mouth
            Part(root.transform, PrimitiveType.Sphere, new Vector3(-0.075f, 0.05f, 0.16f), new Vector3(0.08f, 0.11f, 0.05f), dark);
            Part(root.transform, PrimitiveType.Sphere, new Vector3(0.075f, 0.05f, 0.16f), new Vector3(0.08f, 0.11f, 0.05f), dark);
            Part(root.transform, PrimitiveType.Sphere, new Vector3(0f, -0.1f, 0.16f), new Vector3(0.11f, 0.17f, 0.05f), dark);

            // Cold light so it shows up in the dark room
            var lightGo = new GameObject("GhostGlow");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0, 0, 0.4f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.6f, 0.75f, 1f);
            light.range = 4f;
            light.intensity = 150f; // lumens

            return root;
        }

        public static Transform Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        public static Material MakeGhostMaterial(Color color, Color emission)
        {
            // See-through ghosts copy the saved transparent material so they also work in a build
            Material transparent = color.a < 0.99f ? Resources.Load<Material>("FX_Ghost") : null;
            if (transparent != null)
            {
                var copy = new Material(transparent);
                copy.SetColor("_UnlitColor", color);
                if (copy.HasProperty("_EmissiveColor")) copy.SetColor("_EmissiveColor", emission);
                return copy;
            }

            Shader shader = Shader.Find("HDRP/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            var mat = new Material(shader);
            if (mat.HasProperty("_UnlitColor")) mat.SetColor("_UnlitColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_EmissiveColor")) mat.SetColor("_EmissiveColor", emission);
            if (color.a < 0.99f && shader.name.StartsWith("HDRP"))
            {
                HDMaterial.SetSurfaceType(mat, true); // transparent
                mat.SetFloat("_BlendMode", 0f);       // alpha blend
            }
            if (shader.name.StartsWith("HDRP")) HDMaterial.ValidateMaterial(mat);
            return mat;
        }
    }
}
