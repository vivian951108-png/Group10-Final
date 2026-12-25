namespace FpsHorrorKit
{
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;
    using UnityEngine.Rendering.HighDefinition;

    /// <summary>
    /// Mood for the manor: thin volumetric fog everywhere, thicker fog in the basement,
    /// and some lights that flicker now and then.
    /// </summary>
    public static class AtmosphereFx
    {
        public static void Setup()
        {
            AddHouseFog();
            AddGroundMist();
            AddFlickeringLights();
        }

        private static void AddHouseFog()
        {
            var go = new GameObject("ManorFog");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1000f; // above the scene's own Sky and Fog Volume
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile = profile;

            Fog fog = profile.Add<Fog>(true);
            // Plain (non-volumetric) fog: volumetrics are switched off in this project's HDRP settings,
            // so a constant grey-blue colour is used to make the haze visible in the dark rooms.
            fog.enabled.Override(true);
            fog.colorMode.Override(FogColorMode.ConstantColor);
            fog.color.Override(new Color(0.16f, 0.17f, 0.19f));
            fog.meanFreePath.Override(13f);
            fog.baseHeight.Override(-4f);
            fog.maximumHeight.Override(12f);
            fog.maxFogDistance.Override(200f);
        }

        // ----- Low mist drifting over the floors (soft see-through layers) -----

        private static Texture2D mistTexture;

        // (x0, x1, z0, z1, floor height) of the places that get mist
        private static readonly Vector4[] MistAreas =
        {
            new Vector4(-8.8f, -5.5f, -27.5f, -0.5f), // 1F corridor
            new Vector4(-8.8f, -2.8f, -27.5f, -3.5f), // 2F corridor
            new Vector4(-14.5f, 2.5f, -25.5f, -5.2f), // basement
            new Vector4(-18.5f, -9f, -12.3f, -4.2f),  // Room 8
        };
        private static readonly float[] MistFloors = { 0f, 3f, -3f, 3f };

        private static void AddGroundMist()
        {
            Material mat = MakeMistMaterial();
            if (mat == null) return;
            var root = new GameObject("GroundMist");
            for (int i = 0; i < MistAreas.Length; i++)
            {
                Vector4 a = MistAreas[i];
                float w = a.y - a.x, d = a.w - a.z;
                int count = Mathf.Clamp(Mathf.RoundToInt(w * d / 18f), 2, 14);
                for (int k = 0; k < count; k++)
                {
                    var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.Destroy(quad.GetComponent<Collider>());
                    quad.name = "Mist";
                    quad.transform.SetParent(root.transform, false);
                    float size = Random.Range(3.5f, 6f);
                    quad.transform.position = new Vector3(Random.Range(a.x, a.y), MistFloors[i] + Random.Range(0.12f, 0.55f), Random.Range(a.z, a.w));
                    quad.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
                    quad.transform.localScale = new Vector3(size, size, 1f);
                    var r = quad.GetComponent<Renderer>();
                    r.sharedMaterial = mat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    quad.AddComponent<MistDrift>().Init(new Vector2(a.x, a.y), new Vector2(a.z, a.w));
                }
            }
        }

        private static Material MakeMistMaterial()
        {
            // Use the saved material asset (made by the editor): it works in a build.
            // Without it, skip the mist instead of showing white squares.
            Material asset = Resources.Load<Material>("FX_Mist");
            if (asset != null || !Application.isEditor) return asset;
            Shader shader = Shader.Find("HDRP/Unlit");
            if (shader == null) return null;
            if (mistTexture == null) mistTexture = MakeMistTexture(128);
            var mat = new Material(shader);
            mat.SetTexture("_UnlitColorMap", mistTexture);
            mat.SetColor("_UnlitColor", new Color(0.62f, 0.66f, 0.72f, 0.16f));
            HDMaterial.SetSurfaceType(mat, true); // transparent
            mat.SetFloat("_BlendMode", 0f);       // alpha blend
            mat.SetFloat("_DoubleSidedEnable", 1f);
            HDMaterial.ValidateMaterial(mat);
            return mat;
        }

        private static Texture2D MakeMistTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float ox = Random.value * 50f, oy = Random.value * 50f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size - 0.5f, v = (float)y / size - 0.5f;
                    float radial = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v) * 2f);
                    float n = Mathf.PerlinNoise(ox + x * 0.05f, oy + y * 0.05f) * 0.65f + Mathf.PerlinNoise(ox + x * 0.13f, oy + y * 0.13f) * 0.35f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(radial * radial * (0.4f + n))));
                }
            }
            tex.Apply();
            return tex;
        }

        // Corridor and stair lights flicker from time to time
        private static void AddFlickeringLights()
        {
            int added = 0;
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (light.type == LightType.Directional) continue;
                string path = PathOf(light.transform);
                if (!(path.Contains("Corridor") || path.Contains("Stairs") || path.Contains("Bodrum"))) continue;
                if (light.GetComponent<LightFlicker>() != null) continue;
                light.gameObject.AddComponent<LightFlicker>();
                if (++added >= 14) break;
            }
        }

        private static string PathOf(Transform t)
        {
            string p = t.name;
            for (Transform c = t.parent; c != null; c = c.parent) p = c.name + "/" + p;
            return p;
        }
    }

    /// <summary>Slowly drifts and turns a mist layer inside its area.</summary>
    public class MistDrift : MonoBehaviour
    {
        private Vector2 xRange, zRange;
        private Vector3 velocity;
        private float spin;

        public void Init(Vector2 xr, Vector2 zr)
        {
            xRange = xr;
            zRange = zr;
            velocity = new Vector3(Random.Range(-0.12f, 0.12f), 0f, Random.Range(-0.12f, 0.12f));
            spin = Random.Range(-3f, 3f);
        }

        private void Update()
        {
            Vector3 p = transform.position + velocity * Time.deltaTime;
            if (p.x < xRange.x || p.x > xRange.y) velocity.x = -velocity.x;
            if (p.z < zRange.x || p.z > zRange.y) velocity.z = -velocity.z;
            transform.position = p;
            transform.Rotate(0f, 0f, spin * Time.deltaTime, Space.Self);
        }
    }

    /// <summary>Makes a light stutter briefly every few seconds, like bad wiring.</summary>
    public class LightFlicker : MonoBehaviour
    {
        private static readonly List<LightFlicker> All = new List<LightFlicker>();

        private Light lightSource;
        private float baseIntensity;
        private bool bursting;

        private void OnEnable() { All.Add(this); }
        private void OnDisable() { All.Remove(this); }

        private IEnumerator Start()
        {
            lightSource = GetComponent<Light>();
            baseIntensity = lightSource.intensity;
            yield return new WaitForSeconds(Random.Range(2f, 12f));
            while (true)
            {
                yield return Burst(Random.Range(0.3f, 1.1f));
                yield return new WaitForSeconds(Random.Range(5f, 16f));
            }
        }

        private IEnumerator Burst(float seconds)
        {
            if (bursting) yield break;
            bursting = true;
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                lightSource.intensity = baseIntensity * (Random.value < 0.5f ? Random.Range(0f, 0.15f) : Random.Range(0.6f, 1.1f));
                yield return new WaitForSeconds(Random.Range(0.03f, 0.12f));
            }
            lightSource.intensity = baseIntensity;
            bursting = false;
        }

        /// <summary>Makes every flickering light near a point stutter at once (used by the ghost).</summary>
        public static void BurstNear(Vector3 point, float radius)
        {
            foreach (LightFlicker f in All.ToArray())
            {
                if (f != null && Vector3.Distance(f.transform.position, point) < radius)
                    f.StartCoroutine(f.Burst(1.5f));
            }
        }
    }
}
