namespace FpsHorrorKit
{
    using UnityEngine;

    /// <summary>
    /// The book (BOOK/NPC). Press E to pick it up; it goes into the inventory like the lantern.
    /// Press 2 to hold it, then F to open it: a full-screen guide of all the controls.
    /// </summary>
    public class BookPickup : MonoBehaviour, IInteractable
    {
        [SerializeField] private string interactText = "按 [E] 拿起書";
        [SerializeField] private string[] pickupHints = { "打開看看好了", "按 I 可以打開物品列表", "按 2 從物品欄拿出來，再按 F 打開書" };

        private Item bookItem;

        /// <summary>Makes the given object a pickable book (adds a collider if it has none).</summary>
        public static BookPickup MakePickable(GameObject bookObject)
        {
            foreach (MonoBehaviour mb in bookObject.GetComponents<MonoBehaviour>())
            {
                if (mb is IInteractable && !(mb is BookPickup)) Destroy(mb); // e.g. an old NPC dialogue script
            }

            if (bookObject.GetComponent<Collider>() == null)
            {
                Bounds b = ManorSetup.GetBounds(bookObject.transform);
                var box = bookObject.AddComponent<BoxCollider>();
                Vector3 scale = bookObject.transform.lossyScale;
                box.center = bookObject.transform.InverseTransformPoint(b.center);
                box.size = new Vector3(
                    Mathf.Max(b.size.x / Mathf.Abs(scale.x), 0.001f) * 1.3f,
                    Mathf.Max(b.size.y / Mathf.Abs(scale.y), 0.001f) * 2.5f,
                    Mathf.Max(b.size.z / Mathf.Abs(scale.z), 0.001f) * 1.3f);
            }

            BookPickup pickup = bookObject.GetComponent<BookPickup>();
            if (pickup == null) pickup = bookObject.AddComponent<BookPickup>();
            pickup.bookItem = CreateBookItem();
            return pickup;
        }

        private static Item CreateBookItem()
        {
            Item item = ScriptableObject.CreateInstance<Item>();
            item.name = "Book";
            item.itemName = "Book";
            item.isStackable = false;
            item.maxStackSize = 1;
            item.keepWhenUsed = true;
            item.icon = MakeIcon();
            return item;
        }

        // Simple book icon for the inventory slot
        private static Sprite MakeIcon()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var cover = new Color(0.35f, 0.12f, 0.08f);
            var pages = new Color(0.9f, 0.85f, 0.72f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Color c = Color.clear;
                    if (x > 10 && x < 54 && y > 6 && y < 58) c = cover;
                    if (x > 48 && x < 54 && y > 9 && y < 55) c = pages;
                    if (x > 10 && x < 15 && y > 6 && y < 58) c = cover * 0.7f;
                    if (x > 22 && x < 44 && (y == 40 || y == 41 || y == 34)) c = new Color(0.8f, 0.65f, 0.3f);
                    if (c.a > 0) c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        public void Interact()
        {
            if (PuzzleGameManager.PickupBlocked) return;
            bookItem.hasItem = true;
            if (Inventory.Instance != null && Inventory.Instance.AddItem(bookItem) && UIInventory.Instance != null)
                UIInventory.Instance.UpdateUI();

            // Clicking it in the inventory also opens it
            bookItem.useItemAction = () => PuzzleGameManager.Instance?.OpenControlsGuide();

            if (ItemUsageSystem.Instance != null)
            {
                ItemUsageSystem.Instance.bookItem = bookItem;
                ItemUsageSystem.Instance.bookHeld = MakeHeldCopy();
            }

            PuzzleGameManager.Hint(StoryText.BookHints);
            Destroy(gameObject);
        }

        // A copy of the book that appears in front of the camera when the player presses 2.
        private GameObject MakeHeldCopy()
        {
            Camera cam = Camera.main;
            if (cam == null) return null;

            GameObject copy = Instantiate(gameObject);
            foreach (Collider c in copy.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (MonoBehaviour mb in copy.GetComponentsInChildren<MonoBehaviour>()) Destroy(mb);
            copy.name = "HeldBook";

            Vector3 worldScale = transform.lossyScale;
            copy.transform.SetParent(cam.transform, false);
            Vector3 parentScale = cam.transform.lossyScale;
            copy.transform.localScale = new Vector3(worldScale.x / parentScale.x, worldScale.y / parentScale.y, worldScale.z / parentScale.z);
            copy.transform.localPosition = new Vector3(0.22f, -0.22f, 0.45f);
            copy.transform.localRotation = Quaternion.Euler(-60f, 160f, 0f);
            copy.SetActive(false);
            return copy;
        }

        public void Highlight()
        {
            PlayerInteract.Instance.ChangeInteractText(PuzzleGameManager.PickupBlocked ? PuzzleGameManager.WaitForHintText : interactText);
        }

        public void HoldInteract() { }
        public void UnHighlight() { }
    }
}
