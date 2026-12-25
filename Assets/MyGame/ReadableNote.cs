namespace FpsHorrorKit
{
    using UnityEngine;
    using UnityEngine.InputSystem;

    /// <summary>A note, letter or photo that can be read with E. It stays where it is.</summary>
    public class ReadableNote : MonoBehaviour, IInteractable
    {
        [SerializeField] private string interactText = "按 [E] 觀看";
        [SerializeField] private float reachDistance = 1.7f;
        [SerializeField] private float lookAngle = 15f;
        [SerializeField] private string title = "";
        [TextArea(5, 20)]
        [SerializeField] private string body = "";

        public void Setup(string noteTitle, string noteBody, string prompt)
        {
            title = noteTitle;
            body = noteBody;
            if (!string.IsNullOrEmpty(prompt)) interactText = prompt;
        }

        private void Awake()
        {
            // Older scene copies saved larger values: keep the detection range small
            reachDistance = Mathf.Min(reachDistance, 1.8f);
            lookAngle = Mathf.Min(lookAngle, 15f);

            // Thin papers get an easier-to-hit box
            var box = GetComponent<BoxCollider>();
            if (box == null) return;
            Vector3 s = transform.lossyScale;
            box.size = new Vector3(0.36f / Mathf.Abs(s.x), 0.2f / Mathf.Abs(s.y), 0.4f / Mathf.Abs(s.z));
            box.center = new Vector3(0f, 0.09f / Mathf.Abs(s.y), 0f);
        }

        /// <summary>Called once, the first time the note is read.</summary>
        public System.Action onFirstRead;
        private bool read;

        // Works even when furniture colliders hide the thin paper from the interact ray.
        // The prompt only shows when the player is close AND looking at the paper.
        private void Update()
        {
            PuzzleGameManager manager = PuzzleGameManager.Instance;
            if (manager == null || manager.RecentlyClosedMenu) return;
            if (!ProximityPrompt.IsLookedAt(transform, reachDistance, lookAngle)) return;

            manager.ShowProximityPrompt(interactText);
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame) Interact();
        }

        public void Interact()
        {
            PuzzleGameManager manager = PuzzleGameManager.Instance;
            if (manager == null || manager.IsMenuOpen || manager.RecentlyClosedMenu) return;
            manager.OpenDocument(title, body);
            if (!read)
            {
                read = true;
                onFirstRead?.Invoke();
            }
        }

        public void Highlight()
        {
            PlayerInteract.Instance.ChangeInteractText(interactText);
        }

        public void HoldInteract() { }
        public void UnHighlight() { }
    }

    /// <summary>A soft pulsing glint so a small item is easier to spot.</summary>
    public class ItemGlint : MonoBehaviour
    {
        private Light glint;

        public static void Add(Transform item)
        {
            if (item == null || item.GetComponentInChildren<ItemGlint>() != null) return;
            var go = new GameObject("Glint");
            go.transform.SetParent(item, false);
            go.transform.position = ManorSetup.GetBounds(item).center + Vector3.up * 0.12f;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.85f, 0.55f);
            l.range = 0.8f;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            go.AddComponent<ItemGlint>().glint = l;
        }

        private void Update()
        {
            float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(Time.time * 2.4f), 3f);
            glint.intensity = 15f + 70f * pulse; // HDRP point lights use lumens
        }
    }
}
