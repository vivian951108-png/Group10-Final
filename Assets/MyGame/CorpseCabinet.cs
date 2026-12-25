namespace FpsHorrorKit
{
    using System.Collections;
    using System.Reflection;
    using UnityEngine;

    /// <summary>
    /// Replaces the kit's hiding cabinet in the basement: the player can no longer hide in it.
    /// It stays stuck until the owner's last diary has been read. The first time it opens,
    /// the owner's body is standing inside (not bloody) - and after a moment it is gone.
    /// </summary>
    public class CorpseCabinet : MonoBehaviour, IInteractable
    {
        private float startRotation, openRotation, rotationSpeed = 125f;
        private AudioSource doorAudio;
        private GameObject body;
        private bool busy, scareDone;
        private float lastStuckHint = -10f;

        /// <summary>Turns every hiding cabinet in the scene into this cabinet.</summary>
        public static void ReplaceHidingSystems()
        {
            foreach (HidingSystem hiding in Object.FindObjectsByType<HidingSystem>(FindObjectsInactive.Include))
            {
                var cabinet = hiding.gameObject.AddComponent<CorpseCabinet>();
                cabinet.CopyDoorSettings(hiding);
                Object.Destroy(hiding);
            }
        }

        private void CopyDoorSettings(HidingSystem hiding)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            System.Type t = typeof(HidingSystem);
            object end = t.GetField("endRotation", flags)?.GetValue(hiding);
            object speed = t.GetField("rotationSpeed", flags)?.GetValue(hiding);
            doorAudio = t.GetField("doorAudioSource", flags)?.GetValue(hiding) as AudioSource;

            startRotation = transform.localEulerAngles.y;
            openRotation = end is float e ? e : startRotation - 90f;
            if (speed is float s && s > 1f) rotationSpeed = s;
            if (Mathf.Abs(Mathf.DeltaAngle(startRotation, openRotation)) < 10f) openRotation = startRotation - 90f;

            BuildBody();
        }

        public void Interact()
        {
            if (busy) return;
            if (!StoryContent.HasBreakerKey && !scareDone)
            {
                if (Time.unscaledTime - lastStuckHint > 3f)
                {
                    lastStuckHint = Time.unscaledTime;
                    PuzzleGameManager.Hint(StoryText.CabinetStuckHint);
                }
                return;
            }
            StartCoroutine(scareDone ? OpenAndClose() : BodyScare());
        }

        public void Highlight()
        {
            PlayerInteract.Instance.ChangeInteractText(busy ? "" : StoryText.CabinetOpenText);
        }

        public void HoldInteract() { }
        public void UnHighlight() { }

        // ---------- Door ----------

        private IEnumerator BodyScare()
        {
            busy = true;
            if (doorAudio != null) doorAudio.Play();
            else DoorSounds.PlayOpen(transform.position, true);
            if (body != null) body.SetActive(true);
            yield return Rotate(openRotation);

            yield return new WaitForSeconds(0.35f);
            CameraShaker.Shake(0.6f, 0.05f);
            StoryFx.PlayWhisper(transform.position, 0.7f);
            PuzzleGameManager.Instance?.ShowStartledSubtitle(StoryText.CabinetSeeBody, 0.6f);

            // Let the player look at him for a moment
            yield return new WaitForSeconds(2.4f);

            // The light stutters ... and he is gone
            LightFlicker.BurstNear(transform.position, 15f);
            yield return FlickerBody(0.7f);
            if (body != null) Destroy(body);
            scareDone = true;
            PuzzleGameManager.Instance?.ShowStartledSubtitle(StoryText.CabinetBodyGone, 0.3f);

            yield return new WaitForSeconds(1.2f);
            yield return Rotate(startRotation);
            DoorSounds.PlayClose(transform.position, true);
            busy = false;
        }

        private IEnumerator OpenAndClose()
        {
            busy = true;
            if (doorAudio != null) doorAudio.Play();
            else DoorSounds.PlayOpen(transform.position, true);
            yield return Rotate(openRotation);
            yield return new WaitForSeconds(1.5f);
            yield return Rotate(startRotation);
            DoorSounds.PlayClose(transform.position, true);
            busy = false;
        }

        private IEnumerator Rotate(float target)
        {
            while (Mathf.Abs(Mathf.DeltaAngle(transform.localEulerAngles.y, target)) > 0.1f)
            {
                Vector3 e = transform.localEulerAngles;
                e.y = Mathf.MoveTowardsAngle(e.y, target, rotationSpeed * Time.deltaTime);
                transform.localEulerAngles = e;
                yield return null;
            }
            Vector3 f = transform.localEulerAngles;
            f.y = target;
            transform.localEulerAngles = f;
        }

        private IEnumerator FlickerBody(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end && body != null)
            {
                body.SetActive(!body.activeSelf);
                yield return new WaitForSeconds(Random.Range(0.04f, 0.12f));
            }
        }

        // ---------- The body (simple shapes, no blood) ----------

        private void BuildBody()
        {
            Transform cabinet = transform.parent != null ? transform.parent : transform;
            Bounds box = ManorSetup.GetBounds(cabinet);
            Bounds door = ManorSetup.GetBounds(transform);

            // "Out" is from the middle of the cabinet towards its door
            Vector3 outDir = door.center - box.center;
            outDir.y = 0f;
            if (outDir.sqrMagnitude < 0.0001f) outDir = transform.forward;
            outDir.Normalize();

            float floor = door.min.y + 0.02f;
            float height = Mathf.Clamp(door.size.y - 0.08f, 1.2f, 1.78f);
            Vector3 feet = new Vector3(box.center.x, floor, box.center.z) - outDir * 0.05f;

            body = new GameObject("Owner_Body");
            body.transform.SetParent(cabinet, true);
            body.transform.SetPositionAndRotation(feet, Quaternion.LookRotation(outDir, Vector3.up));
            float k = height / 1.75f;
            body.transform.localScale = Vector3.one * k / Mathf.Max(0.001f, cabinet.lossyScale.x);

            Material shirt = Mat(new Color(0.2f, 0.21f, 0.23f));   // old grey cardigan
            Material trousers = Mat(new Color(0.08f, 0.08f, 0.09f));
            Material skin = Mat(new Color(0.55f, 0.53f, 0.5f));    // pale, greyish
            Material hair = Mat(new Color(0.32f, 0.31f, 0.3f));    // grey hair

            Transform root = body.transform;
            // Legs, slightly bent, leaning on the back wall
            Part(root, PrimitiveType.Capsule, new Vector3(-0.1f, 0.45f, -0.02f), new Vector3(0.13f, 0.45f, 0.13f), Vector3.zero, trousers);
            Part(root, PrimitiveType.Capsule, new Vector3(0.1f, 0.45f, 0.02f), new Vector3(0.13f, 0.45f, 0.13f), new Vector3(6f, 0, 0), trousers);
            Part(root, PrimitiveType.Cube, new Vector3(-0.1f, 0.03f, 0.06f), new Vector3(0.1f, 0.06f, 0.24f), Vector3.zero, trousers);
            Part(root, PrimitiveType.Cube, new Vector3(0.1f, 0.03f, 0.08f), new Vector3(0.1f, 0.06f, 0.24f), Vector3.zero, trousers);
            // Body slumped forward a little
            Part(root, PrimitiveType.Capsule, new Vector3(0f, 1.2f, -0.04f), new Vector3(0.38f, 0.34f, 0.24f), new Vector3(8f, 0, 3f), shirt);
            // Arms hanging down
            Part(root, PrimitiveType.Capsule, new Vector3(-0.25f, 1.08f, 0f), new Vector3(0.1f, 0.33f, 0.1f), new Vector3(4f, 0, -4f), shirt);
            Part(root, PrimitiveType.Capsule, new Vector3(0.25f, 1.08f, 0.01f), new Vector3(0.1f, 0.33f, 0.1f), new Vector3(4f, 0, 4f), shirt);
            Part(root, PrimitiveType.Sphere, new Vector3(-0.27f, 0.72f, 0.03f), new Vector3(0.08f, 0.1f, 0.06f), Vector3.zero, skin);
            Part(root, PrimitiveType.Sphere, new Vector3(0.27f, 0.72f, 0.04f), new Vector3(0.08f, 0.1f, 0.06f), Vector3.zero, skin);
            // Head bowed, face hidden
            Part(root, PrimitiveType.Capsule, new Vector3(0f, 1.52f, 0.02f), new Vector3(0.09f, 0.06f, 0.09f), Vector3.zero, skin);
            Transform head = Part(root, PrimitiveType.Sphere, new Vector3(0.02f, 1.6f, 0.1f), new Vector3(0.2f, 0.24f, 0.21f), new Vector3(38f, 0, 8f), skin);
            Part(head, PrimitiveType.Sphere, new Vector3(0f, 0.18f, -0.08f), new Vector3(1.04f, 0.7f, 0.95f), Vector3.zero, hair, true);

            body.SetActive(false); // only appears when the door opens
        }

        private static Transform Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Vector3 euler, Material mat, bool localScaleRelative = false)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        private static Material Mat(Color c)
        {
            Shader shader = Shader.Find("HDRP/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
            return m;
        }
    }
}
