namespace FpsHorrorKit
{
    using UnityEngine;

    public class ITOLantern : MonoBehaviour, IInteractable
    {
        [SerializeField] private Item item;
        public Item LanternItem => item;
        [SerializeField] private string interactText = "按 [E] 拿取煤油燈";
        [SerializeField] private ITOLightSwitch mainLightSwitch; // kept so the scene reference stays valid (no longer used)

        [Header("Puzzle")]
        [SerializeField] private string pickupMessage = "拿到煤油燈了！需要時按 1 拿出，再按 F 點亮";

        public void Interact()
        {
            if (PuzzleGameManager.PickupBlocked) return;
            item.hasItem = true;
            item.keepWhenUsed = true;

            // Put the lantern in the inventory list
            if (Inventory.Instance != null && Inventory.Instance.AddItem(item))
            {
                if (UIInventory.Instance != null) UIInventory.Instance.UpdateUI();
            }

            PuzzleGameManager.Hint(StoryText.LanternHint);
            if (PuzzleGameManager.Instance != null) PuzzleGameManager.Instance.OnLanternPickedUp();
            Destroy(gameObject);
        }

        public void Highlight()
        {
            PlayerInteract.Instance.ChangeInteractText(PuzzleGameManager.PickupBlocked ? PuzzleGameManager.WaitForHintText : "按 [E] 拿取煤油燈");
        }

        public void HoldInteract() { }
        public void UnHighlight() { }
    }
}
