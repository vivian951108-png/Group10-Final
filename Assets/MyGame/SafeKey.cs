namespace FpsHorrorKit
{
    using UnityEngine;

    /// <summary>The old key inside the safe. It opens the Killer room door (Single_Door_1).</summary>
    public class SafeKey : MonoBehaviour, IInteractable
    {
        [SerializeField] private string interactText = "按 [E] 拿取鑰匙";

        [SerializeField] private Item keyItem;
        [SerializeField] private Collider pickCollider;

        public Item KeyItem => keyItem;

        public static SafeKey Create(Transform parent, Vector3 localPos, Material mat, Item item)
        {
            var root = new GameObject("OldKey");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = Quaternion.Euler(0, 15, 0);
            root.transform.localScale = Vector3.one * 0.85f;

            Piece(root.transform, PrimitiveType.Cylinder, new Vector3(-0.07f, 0, 0), new Vector3(0.05f, 0.006f, 0.05f), mat); // bow
            Piece(root.transform, PrimitiveType.Cube, new Vector3(0.0f, 0, 0), new Vector3(0.11f, 0.008f, 0.012f), mat);       // shaft
            Piece(root.transform, PrimitiveType.Cube, new Vector3(0.045f, 0, 0.012f), new Vector3(0.012f, 0.008f, 0.02f), mat); // tooth
            Piece(root.transform, PrimitiveType.Cube, new Vector3(0.025f, 0, 0.01f), new Vector3(0.01f, 0.008f, 0.014f), mat);  // tooth

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(-0.01f, 0.02f, 0);
            col.size = new Vector3(0.22f, 0.08f, 0.16f);
            col.enabled = false;

            var key = root.AddComponent<SafeKey>();
            key.keyItem = item;
            key.pickCollider = col;
            return key;
        }

        private static void Piece(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        public void SetPickable(bool pickable)
        {
            if (pickCollider != null) pickCollider.enabled = pickable;
        }

        public void Interact()
        {
            if (keyItem == null || Inventory.Instance == null || PuzzleGameManager.PickupBlocked) return;
            if (!Inventory.Instance.AddItem(keyItem)) return;

            keyItem.keepWhenUsed = true;
            if (UIInventory.Instance != null) UIInventory.Instance.UpdateUI();

            // The moment the key is taken, the power trips
            if (PuzzleGameManager.Instance != null) PuzzleGameManager.Instance.TriggerSafeBlackout();
            Destroy(gameObject);
        }

        public void Highlight()
        {
            PlayerInteract.Instance.ChangeInteractText(PuzzleGameManager.PickupBlocked ? PuzzleGameManager.WaitForHintText : interactText);
        }

        public void HoldInteract() { }
        public void UnHighlight() { }
    }
}
