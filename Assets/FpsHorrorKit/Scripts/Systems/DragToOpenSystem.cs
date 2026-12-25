namespace FpsHorrorKit
{
    using System.Collections;
    using UnityEngine;

    public class DragToOpenSystem : MonoBehaviour, IInteractable
    {
        public enum DoorDirection { left, right, front, back }

        [Header("Rotation Settings")]
        [Tooltip("Mouse hareket hassasiyeti")]
        [SerializeField] private float rotationSpeed = 5f;

        [Tooltip("Kapının kapalı konumdaki açı değeri (örn. 0)")]
        [SerializeField] private float minAngle = 0f;

        [Tooltip("Kapının tamamen açıldığı açı (örn. 90)")]
        [SerializeField] private float maxAngle = 90f;

        [Tooltip("Kapı'nın player ile etkileşim durumunu kontrol eden yön")]
        [SerializeField] private DoorDirection doorDirection = DoorDirection.left;

        [Header("Collider Settings")]
        [SerializeField] private bool colliderDisabledDuringInteraction = false;

        // Optional explicit override; otherwise resolve a gate on this object or a parent.
        [Header("Optional Instance Lock Gate")]
        [Tooltip("Assign this door's gate, or leave empty to use a gate on this object or a parent.")]
        [SerializeField] private DoorLockGate lockGate;

        [Header("Intercact Text")]
        [SerializeField] Sprite interactImageUi;

        [Header("Use Key (locked doors only)")]
        [Tooltip("Used only when the door has no DoorLockGate.")]
        [SerializeField] private Item requiredKey;
        [SerializeField] private string lockedText = "門鎖住了，需要鑰匙";
        [SerializeField] private string useKeyText = "按 [E] 使用鑰匙";
        [SerializeField] private float autoOpenSpeed = 90f;
        [Tooltip("Optional hint shown when the player walks into the room behind this door after using the key.")]
        [SerializeField] private string enterRoomHint = "";

        private float currentAngle = 0f;
        private float initialAngle;
        private Vector3 initialForward;
        private Collider _collider;
        private Transform player;
        private bool keyUsed;
        private bool soundOpen;    // door is away from its closed position
        private float nextCreakTime;
        private bool isCabinet;

        /// <summary>Raised every time the door starts to open.</summary>
        public event System.Action Opened;

        void Start()
        {
            _collider = GetComponent<Collider>();
            player = GameObject.FindGameObjectWithTag("Player").transform;

            initialAngle = transform.localEulerAngles.y;
            isCabinet = LooksLikeCabinet();

            // Kapının başlangıçtaki sağ yönünü saklıyoruz.
            switch (doorDirection)
            {
                case DoorDirection.left:
                    initialForward = -transform.right;
                    break;
                case DoorDirection.right:
                    initialForward = transform.right;
                    break;
                case DoorDirection.front:
                    initialForward = transform.forward;
                    break;
                case DoorDirection.back:
                    initialForward = -transform.forward;
                    break;
            }
        }

        /// <summary>Makes this a key door (if it has no lock gate) and sets the room hint.</summary>
        public void ConfigureKeyDoor(Item key, string roomHint)
        {
            if (ResolveInstanceLockGate() == null) requiredKey = key;
            enterRoomHint = roomHint;
        }

        // ---------- Lock helpers ----------

        private bool NeedsKey()
        {
            if (keyUsed) return false;
            return ResolveInstanceLockGate() != null || requiredKey != null;
        }

        private bool PlayerHasKey()
        {
            DoorLockGate gate = ResolveInstanceLockGate();
            if (gate != null) return gate.IsUnlocked();
            return requiredKey != null && Inventory.Instance != null && Inventory.Instance.GetItems().ContainsKey(requiredKey);
        }

        // ---------- IInteractable ----------

        public void Interact()
        {
            if (!NeedsKey()) return;

            DoorLockGate gate = ResolveInstanceLockGate();
            bool allowed = gate != null ? gate.TryAuthorize() : PlayerHasKey();
            if (!allowed) return;

            // Use the key: unlock and swing the door open
            keyUsed = true;
            if (!string.IsNullOrEmpty(enterRoomHint)) SpawnRoomHintTrigger();
            StartCoroutine(AutoOpen());
        }

        public void HoldInteract()
        {
            // A locked door must be opened with the key (press E) first.
            if (NeedsKey())
            {
                DoorLockGate activeLockGate = ResolveInstanceLockGate();
                if (activeLockGate != null && !activeLockGate.IsUnlocked()) activeLockGate.TryAuthorize(); // locked feedback
                return;
            }

            if (colliderDisabledDuringInteraction && _collider != null)
            {
                _collider.enabled = false;
            }
            // Mouse'un X eksenindeki hareketi alıyoruz.
            float mouseX = Input.GetAxis("Mouse X");

            // Player'ın kapıya göre solunda mı sağında mı olduğunu belirlemek için:
            float sideMultiplier = 1f; // varsayılan
            if (player != null)
            {
                // Kapı pivotundan player'a doğru vektör
                Vector3 doorToPlayer = player.position - transform.position;
                // initialRight vektörü ile dot product hesaplıyoruz.
                // Eğer sonuç pozitifse, player kapının sağındadır.
                float dot = Vector3.Dot(initialForward, doorToPlayer);

                // Burada; eğer player sağdaysa mouse hareketinin etkisini tersine çeviriyoruz.
                sideMultiplier = (dot > 0) ? -1f : 1f;
            }

            // Mouse hareketine göre açıyı güncelliyoruz.
            currentAngle += mouseX * rotationSpeed * sideMultiplier;
            currentAngle = Mathf.Clamp(currentAngle, minAngle, maxAngle);
            float targetAngle = initialAngle + currentAngle;

            // Kapıyı Y ekseni etrafında döndürüyoruz.
            transform.localEulerAngles = new Vector3(0, targetAngle, 0);
            UpdateDoorSound();
        }

        public void Highlight()
        {
            if (NeedsKey())
            {
                PlayerInteract.Instance.ChangeInteractText(PlayerHasKey() ? useKeyText : lockedText);
                return;
            }
            PlayerInteract.Instance.ChangeInteractImage(interactImageUi);
        }

        public void UnHighlight()
        {
            if (_collider != null)
            {
                _collider.enabled = true;
            }
        }

        // ---------- Helpers ----------

        // Open sound when the door starts to open, close sound when it shuts again
        private void UpdateDoorSound()
        {
            if (!soundOpen && currentAngle > minAngle + 3f)
            {
                soundOpen = true;
                if (Time.time >= nextCreakTime)
                {
                    DoorSounds.PlayOpen(transform.position, isCabinet);
                    nextCreakTime = Time.time + 1.2f;
                }
                Opened?.Invoke();
            }
            else if (soundOpen && currentAngle <= minAngle + 0.5f)
            {
                soundOpen = false;
                DoorSounds.PlayClose(transform.position, isCabinet);
            }
        }

        // Cabinet / wardrobe doors get lighter sounds than room doors
        private bool LooksLikeCabinet()
        {
            for (Transform t = transform; t != null; t = t.parent)
            {
                string n = t.name.ToLowerInvariant();
                if (n.Contains("cabinet") || n.Contains("commode") || n.Contains("wardrobe") || n.Contains("drawer")) return true;
                if (n.Contains("door")) break;
            }
            return _collider != null && _collider.bounds.size.y < 1.4f;
        }

        IEnumerator AutoOpen()
        {
            while (currentAngle < maxAngle - 0.1f)
            {
                currentAngle = Mathf.MoveTowards(currentAngle, maxAngle, autoOpenSpeed * Time.deltaTime);
                transform.localEulerAngles = new Vector3(0, initialAngle + currentAngle, 0);
                UpdateDoorSound();
                yield return null;
            }
        }

        // Places a trigger a little way past the door (on the far side from the player).
        private void SpawnRoomHintTrigger()
        {
            Vector3 doorCenter = _collider != null ? _collider.bounds.center : transform.position;
            Vector3 dir = player != null ? doorCenter - player.position : transform.forward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = transform.forward;
            dir.Normalize();

            var go = new GameObject("RoomHintTrigger");
            go.transform.position = doorCenter + dir * 2f;
            go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(2.5f, 3f, 2f);
            go.AddComponent<HintTrigger>().SetMessage(enterRoomHint);
        }

        /// <summary>
        /// Uses an explicit gate or the nearest gate on this object/parent.
        /// Configure instance-specific locks in the scene, not on the shared door prefab.
        /// </summary>
        private DoorLockGate ResolveInstanceLockGate()
        {
            if (lockGate != null)
            {
                return lockGate;
            }

            return GetComponentInParent<DoorLockGate>();
        }
    }
}
