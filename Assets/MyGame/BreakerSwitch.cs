namespace FpsHorrorKit
{
    using UnityEngine;

    /// <summary>
    /// The breaker (electric switch box) in the basement. Turning it on restores the house lights.
    /// The object needs a Collider so the player's interact ray can hit it.
    /// </summary>
    public class BreakerSwitch : MonoBehaviour, IInteractable
    {
        [SerializeField] private string interactText = "按 [E] 打開電閘";
        [SerializeField] private string notNeededHint = "現在還有電，不需要動電閘";
        [SerializeField] private AudioSource switchSound;
        [Tooltip("Optional: a door-unlock sound played shortly after the lights come back.")]
        [SerializeField] private AudioSource unlockSound;
        [SerializeField] private float unlockSoundDelay = 3.8f;
        [Tooltip("Optional: the lever part that rotates when the breaker is turned on.")]
        [SerializeField] private Transform lever;
        [SerializeField] private Vector3 leverOnRotation = new Vector3(-60f, 0f, 0f);

        private bool isOn;

        public void Interact()
        {
            if (isOn) return;

            PuzzleGameManager manager = PuzzleGameManager.Instance;
            if (manager == null) return;

            if (!manager.IsPowerOut)
            {
                manager.ShowHint(notNeededHint);
                return;
            }

            isOn = true;
            if (switchSound != null) switchSound.Play();
            if (lever != null) lever.localEulerAngles = leverOnRotation;
            manager.RestorePower();
            if (unlockSound != null) unlockSound.PlayDelayed(unlockSoundDelay);
        }

        public void Highlight()
        {
            if (isOn) return;
            PlayerInteract.Instance.ChangeInteractText(interactText);
        }

        public void HoldInteract() { }
        public void UnHighlight() { }
    }
}
