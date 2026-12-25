namespace FpsHorrorKit
{
    using UnityEngine;

    /// <summary>
    /// The front door. Clicking it after the power is restored shows the end screen.
    /// Use this on a door model that has no DoorSystem. If the door already has a DoorSystem,
    /// tick "Is Exit Door" on the DoorSystem instead.
    /// The object needs a Collider so the player's interact ray can hit it.
    /// </summary>
    public class ExitDoor : MonoBehaviour, IInteractable
    {
        [SerializeField] private string readyText = "按 [E] 離開莊園";
        [SerializeField] private string lockedText = "大門被鎖住了";

        public void Interact()
        {
            if (PuzzleGameManager.Instance != null) PuzzleGameManager.Instance.TryExit();
        }

        public void Highlight()
        {
            bool ready = PuzzleGameManager.Instance != null && PuzzleGameManager.Instance.IsPowerRestored;
            PlayerInteract.Instance.ChangeInteractText(ready ? readyText : lockedText);
        }

        public void HoldInteract() { }
        public void UnHighlight() { }
    }
}
