namespace FpsHorrorKit
{
    using UnityEngine;
    using UnityEngine.Events;

    /// <summary>
    /// Configurable access rule for an interactable door.
    /// Add it to a door and call TryAuthorize before performing the actual opening action.
    /// </summary>
    public class DoorLockGate : MonoBehaviour
    {
        [Header("Requirement")]
        [SerializeField] private Item requiredItem;
        [SerializeField] private InventoryItemOwnershipQuery ownershipQuery;

        [Header("Events")]
        [SerializeField] private UnityEvent onAccessDenied;
        [SerializeField] private UnityEvent onUnlocked;

        private bool wasUnlocked;

        /// <summary>
        /// Checks the configured requirement and fires the appropriate event.
        /// A missing required item means this gate is intentionally unlocked.
        /// </summary>
        public bool TryAuthorize()
        {
            if (IsUnlocked())
            {
                if (!wasUnlocked)
                {
                    wasUnlocked = true;
                    onUnlocked?.Invoke();
                }
                return true;
            }

            onAccessDenied?.Invoke();
            return false;
        }

        /// <summary>Performs only the ownership test; it has no feedback side effects.</summary>
        public bool IsUnlocked()
        {
            if (requiredItem == null)
            {
                return true;
            }

            InventoryItemOwnershipQuery query = ResolveOwnershipQuery();
            return query != null && query.HasItem(requiredItem);
        }

        private InventoryItemOwnershipQuery ResolveOwnershipQuery()
        {
            // A reference dragged from the Project window can point at a prefab asset rather
            // than the active scene instance. Prefab components are not active at runtime and
            // must not be used as the ownership-query provider.
            if (ownershipQuery == null || !ownershipQuery.isActiveAndEnabled)
            {
                ownershipQuery = FindFirstObjectByType<InventoryItemOwnershipQuery>();
            }

            return ownershipQuery;
        }
    }
}
