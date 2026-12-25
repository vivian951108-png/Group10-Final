namespace FpsHorrorKit
{
    using UnityEngine;
    using UnityEngine.InputSystem;

    /// <summary>
    /// Shows hints once when the player walks into a box-shaped area (e.g. a room).
    /// Uses the player's position directly, so it does not depend on physics triggers.
    /// </summary>
    public class AreaHint : MonoBehaviour
    {
        private Bounds area;
        private string[] messages;
        private Transform player;
        private bool shown;

        public bool Visited => shown;

        /// <summary>Optional extra action when the area is entered (e.g. a new objective).</summary>
        public System.Action onEnter;

        public static AreaHint Create(string name, Vector3 center, Vector3 size, params string[] messages)
        {
            var go = new GameObject("AreaHint_" + name);
            var hint = go.AddComponent<AreaHint>();
            hint.area = new Bounds(center, size);
            hint.messages = messages;
            return hint;
        }

        private void Update()
        {
            if (shown) return;
            if (player == null)
            {
                FpsController fps = FindAnyObjectByType<FpsController>();
                if (fps == null) return;
                player = fps.transform;
            }
            if (!area.Contains(player.position)) return;
            if (PuzzleGameManager.Instance == null || PuzzleGameManager.Instance.IsMenuOpen) return;

            shown = true;
            PuzzleGameManager.Hint(messages);
            onEnter?.Invoke();
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.2f);
            Gizmos.DrawCube(area.center, area.size);
        }
    }

    /// <summary>
    /// When the player stands close to this object AND looks at it, a small prompt appears under the crosshair
    /// ("按 E 觀看"). Nothing shows when the player walks past without looking, or through a wall.
    /// </summary>
    public class ProximityPrompt : MonoBehaviour
    {
        public const string ReadText = "按 E 觀看";

        [SerializeField] private string text = ReadText;
        [SerializeField] private float distance = 1.6f;

        public static void Add(GameObject target, string promptText = ReadText, float range = 1.6f)
        {
            if (target == null) return;
            ProximityPrompt p = target.GetComponent<ProximityPrompt>();
            if (p == null) p = target.AddComponent<ProximityPrompt>();
            p.text = promptText;
            p.distance = range;
        }

        private void Update()
        {
            PuzzleGameManager manager = PuzzleGameManager.Instance;
            if (manager == null) return;
            // The interact ray already shows its own prompt for this object: don't show a second one
            PlayerInteract pi = PlayerInteract.Instance;
            if (pi != null && pi.higlightObject != null && pi.higlightObject.activeInHierarchy) return;
            if (manager.RecentlyClosedMenu || !IsLookedAt(transform, distance, 14f)) return;
            manager.ShowProximityPrompt(text);

            // The interact ray missed (e.g. a thin object on furniture): E still works
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame)
            {
                IInteractable target = GetComponent<IInteractable>();
                if (target != null) target.Interact();
            }
        }

        /// <summary>
        /// True when the camera is within range of the object, the object is near the centre of the view,
        /// nothing solid is in between, and the player is free to move (not inspecting or reading).
        /// </summary>
        public static bool IsLookedAt(Transform target, float range, float maxAngle)
        {
            PuzzleGameManager manager = PuzzleGameManager.Instance;
            Camera cam = Camera.main;
            if (manager == null || cam == null || manager.IsMenuOpen || manager.IsInventoryOpen || manager.IsPlayerBusy) return false;

            Bounds b = ManorSetup.GetBounds(target);
            Vector3 center = b.size == Vector3.zero ? target.position : b.center;
            Vector3 eye = cam.transform.position;
            Vector3 closest = b.size == Vector3.zero ? center : b.ClosestPoint(eye);
            if (Vector3.Distance(eye, closest) > range) return false;

            // The crosshair must point at the object: either the ray hits its box, or it is within a small angle
            Ray ray = new Ray(eye, cam.transform.forward);
            bool rayHits = b.size != Vector3.zero && b.IntersectRay(ray, out float hitDist) && hitDist <= range + 0.3f;
            if (!rayHits && Vector3.Angle(cam.transform.forward, center - eye) > maxAngle) return false;

            // Not through walls: the first solid thing on the way must belong to the object
            if (Physics.Linecast(eye, center, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(target) && !target.IsChildOf(hit.transform) &&
                    Vector3.Distance(hit.point, center) > 0.25f) return false;
            }
            return true;
        }
    }
}
