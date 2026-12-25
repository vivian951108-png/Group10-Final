
namespace FpsHorrorKit
{
    using UnityEngine;

    public class KeyPickup : MonoBehaviour, IInteractable
    {
        [Header("Key Settings")]
        [SerializeField] private Item keyItem;

        [Header("Puzzle")]
        [Tooltip("Hints shown one after another after the key is picked up.")]
        [SerializeField] private string[] pickupHints = { "這是二樓房間的鑰匙。", "感覺燈光電力不足，去找一下有沒有手電筒好了" };
        [Tooltip("Mission hint shown after the pickup hints.")]
        [SerializeField] private string missionHint = "任務二：一樓探索完後，記得去二樓書房看看";
        [Tooltip("Optional: the door this key unlocks.")]
        [SerializeField] private DoorSystem unlockDoor;

        [Header("Locked Door")]
        [Tooltip("Name of the door this key opens (the 2F room door).")]
        [SerializeField] private string lockedDoorName = "Glass_Door_6";
        [Tooltip("Hint shown when the player walks into the room behind that door.")]
        [SerializeField] private string roomEnterHint = "看看這裡有什麼吧";

        private bool collected = false;

        public Item KeyItem => keyItem;

        private void Start()
        {
            if (keyItem != null) keyItem.keepWhenUsed = true;
            if (string.IsNullOrEmpty(lockedDoorName)) return;

            GameObject doorObject = GameObject.Find(lockedDoorName);
            if (doorObject == null)
            {
                Debug.LogWarning("KeyPickup: door '" + lockedDoorName + "' not found.");
                return;
            }

            DragToOpenSystem dragDoor = doorObject.GetComponentInChildren<DragToOpenSystem>(true);
            if (dragDoor != null)
            {
                dragDoor.ConfigureKeyDoor(keyItem, StoryText.StudyEnterHint);
                return;
            }

            DoorSystem door = doorObject.GetComponentInChildren<DoorSystem>(true);
            if (door != null)
            {
                door.isLocked = true;
                door.hasKey = false;
                unlockDoor = door;
            }
        }

        // Player presses E
        public void Interact()
        {
            if (collected || PuzzleGameManager.PickupBlocked)
                return;

            if (keyItem == null)
            {
                Debug.LogError("Key Item is not assigned!");
                return;
            }

            // Add to the inventory
            bool success = Inventory.Instance.AddItem(keyItem);

            if (!success)
            {
                Debug.Log("Inventory is full, cannot pick up the key!");
                return;
            }

            collected = true;

            // Refresh inventory UI
            UIInventory.Instance.UpdateUI();

            if (unlockDoor != null)
                unlockDoor.hasKey = true;

            PuzzleGameManager.Hint(StoryText.FirstKeyHints);
            PuzzleGameManager.Hint(StoryText.FirstKeyMission);
            StoryContent.OnFirstKeyTaken();

            Debug.Log("Key collected!");

            // Remove the key from the scene
            Destroy(gameObject);
        }

        // Holding the mouse button
        public void HoldInteract()
        {
        }

        // Looking at the key
        public void Highlight()
        {
            if (PlayerInteract.Instance != null)
            {
                PlayerInteract.Instance.ChangeInteractText(
                    PuzzleGameManager.PickupBlocked ? PuzzleGameManager.WaitForHintText : "按 [E] 拿起鑰匙"
                );
            }
        }

        // No longer looking at the key
        public void UnHighlight()
        {
        }
    }
}
