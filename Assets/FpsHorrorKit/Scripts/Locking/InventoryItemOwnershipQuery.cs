namespace FpsHorrorKit
{
    using UnityEngine;

    /// <summary>
    /// Read-only adapter around the existing Inventory.
    /// It deliberately does not own inventory data, so it can be replaced later
    /// by another inventory implementation without changing door-lock scripts.
    /// </summary>
    public class InventoryItemOwnershipQuery : MonoBehaviour
    {
        /// <summary>Returns true when the current Inventory contains at least one of item.</summary>
        public bool HasItem(Item item)
        {
            if (item == null || Inventory.Instance == null)
            {
                return false;
            }

            return Inventory.Instance.GetItems().TryGetValue(item, out int count) && count > 0;
        }
    }
}
