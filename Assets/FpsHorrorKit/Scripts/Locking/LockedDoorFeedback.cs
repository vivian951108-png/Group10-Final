namespace FpsHorrorKit
{
    using UnityEngine;
    using UnityEngine.Events;

    /// <summary>
    /// Reusable presentation component for a denied lock attempt.
    /// Wire ShowLockedFeedback to DoorLockGate.onAccessDenied in the Inspector.
    /// </summary>
    public class LockedDoorFeedback : MonoBehaviour
    {
        [Header("Message")]
        [SerializeField, TextArea] private string lockedMessage = "The door is locked. I need a key.";
        [SerializeField] private float cooldownSeconds = 0.75f;

        [Header("Optional Feedback")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip lockedClip;
        [SerializeField] private Animator animator;
        [SerializeField] private string animatorTrigger = "Locked";
        [SerializeField] private UnityEvent onFeedbackPlayed;

        private float nextAllowedTime;

        /// <summary>Displays and plays the configured feedback, subject to a small anti-spam cooldown.</summary>
        public void ShowLockedFeedback()
        {
            if (Time.unscaledTime < nextAllowedTime)
            {
                return;
            }

            nextAllowedTime = Time.unscaledTime + cooldownSeconds;
            InteractMessageScript.Instance?.ShowMessage(lockedMessage);

            if (audioSource != null && lockedClip != null)
            {
                audioSource.PlayOneShot(lockedClip);
            }

            if (animator != null && !string.IsNullOrWhiteSpace(animatorTrigger))
            {
                animator.SetTrigger(animatorTrigger);
            }

            onFeedbackPlayed?.Invoke();
        }
    }
}
