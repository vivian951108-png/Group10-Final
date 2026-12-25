namespace FpsHorrorKit
{
    using System.Collections;
    using UnityEngine;


    public class DoorSystem : MonoBehaviour, IInteractable
    {
        [Header("Highlight UI")]
        [SerializeField] private string interactText = "Door Open/Close [E]";
        [SerializeField] private string doorLockedText = "Find Key";
        [SerializeField] private string useKeyText = "Use Key";

        [Header("Door Settings")]
        [Tooltip("Kapı kilitli mi?")] public bool isLocked;
        [Tooltip("Kapının anahtarına sahip mi?")] public bool hasKey;
        [Tooltip("Kapının menteşe etrafında dönme hızı")] public float rotationSpeed = 100f;
        public float endRotation;
        public AudioSource doorAudioSource;

        [Header("Puzzle")]
        [Tooltip("Front door: clicking it after the power is restored ends the game.")]
        public bool isExitDoor;
        [SerializeField] private string exitText = "按 [E] 離開莊園";

        // Set from code (ManorSetup)
        private Item requiredKey;
        private bool permanentlyLocked;
        private string lockedHint;
        private float nextHintTime;

        /// <summary>Locks the door until the player has the given key item in the inventory.</summary>
        public void ConfigureKeyLock(Item key, string lockedText, string useKeyLabel)
        {
            isLocked = true;
            hasKey = false;
            requiredKey = key;
            doorLockedText = lockedText;
            useKeyText = useKeyLabel;
        }

        /// <summary>Locks the door for good. Looking at it shows the hint.</summary>
        public void ConfigurePermanentLock(string lockedText, string hint)
        {
            isLocked = true;
            hasKey = false;
            permanentlyLocked = true;
            doorLockedText = lockedText;
            lockedHint = hint;
        }

        private void RefreshHasKey()
        {
            if (requiredKey == null || hasKey || Inventory.Instance == null) return;
            if (Inventory.Instance.GetItems().ContainsKey(requiredKey)) hasKey = true;
        }

        private void ShowLockedHint()
        {
            if (string.IsNullOrEmpty(lockedHint) || Time.time < nextHintTime) return;
            nextHintTime = Time.time + 6f;
            PuzzleGameManager.Hint(lockedHint);
        }


        private float startRotation = 0;
        private bool isFinished = false;
        private bool isOpen;

        private void Start()
        {
            isFinished = true;
            startRotation = transform.localEulerAngles.y;
        }

        public void Interact()
        {
            if (isExitDoor && PuzzleGameManager.Instance != null)
            {
                PuzzleGameManager.Instance.TryExit();
                if (PuzzleGameManager.Instance.IsGameOver) return;
            }

            if (permanentlyLocked)
            {
                nextHintTime = 0f;
                ShowLockedHint();
                return;
            }
            RefreshHasKey();

            if (hasKey)
            {
                isLocked = false;
            }
            if (isLocked) { return; }

            if (!isOpen && isFinished)
            {
                StartCoroutine(OpenDoor(endRotation));
                isOpen = true;
            }
            else if (isOpen && isFinished)
            {
                StartCoroutine(OpenDoor(startRotation));
                isOpen = false;
            }

        }

        public void Highlight()
        {
            if (permanentlyLocked)
            {
                PlayerInteract.Instance.ChangeInteractText(doorLockedText);
                ShowLockedHint();
                return;
            }
            RefreshHasKey();

            if (isExitDoor && PuzzleGameManager.Instance != null && PuzzleGameManager.Instance.IsPowerRestored)
            {
                PlayerInteract.Instance.ChangeInteractText(exitText);
            }
            else if (hasKey && isLocked)
            {
                PlayerInteract.Instance.ChangeInteractText(useKeyText);
            }
            else if (isLocked)
            {
                PlayerInteract.Instance.ChangeInteractText(doorLockedText);
            }
            else
            {
                PlayerInteract.Instance.ChangeInteractText(interactText);
            }
        }

        IEnumerator OpenDoor(float targetRotation)
        {
            isFinished = false;
            bool opening = Mathf.Abs(Mathf.DeltaAngle(targetRotation, startRotation)) > 1f;
            if (doorAudioSource != null && doorAudioSource.clip != null) doorAudioSource.Play();
            else if (opening) DoorSounds.PlayOpen(transform.position);

            while (Mathf.Abs(Mathf.DeltaAngle(transform.localEulerAngles.y, targetRotation)) > 0.1f)
            {
                float step = rotationSpeed * Time.deltaTime;
                float newY = Mathf.MoveTowardsAngle(transform.localEulerAngles.y, targetRotation, step);
                transform.localEulerAngles = new Vector3(transform.localEulerAngles.x, newY, transform.localEulerAngles.z);
                yield return null;
            }
            // Son rotasyonu kesinleştir
            transform.localEulerAngles = new Vector3(transform.localEulerAngles.x, targetRotation, transform.localEulerAngles.z);
            isFinished = true;
            if (!opening) DoorSounds.PlayClose(transform.position);
            Debug.Log("Door opened");
        }
        public void HoldInteract() { }
        public void UnHighlight() { }
    }
}