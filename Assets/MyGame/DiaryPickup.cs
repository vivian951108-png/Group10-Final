namespace FpsHorrorKit
{
    using UnityEngine;
    using UnityEngine.InputSystem;

    /// <summary>
    /// A diary page that can be read and put into the inventory.
    /// Press E to pick it up and read it; read it again by clicking it in the inventory (I).
    /// </summary>
    public class DiaryPickup : MonoBehaviour, IInteractable
    {
        [SerializeField] private Item diaryItem;
        [SerializeField] private string interactText = "按 [E] 撿起日記";
        [SerializeField] private string title = "11月17日，星期三，凌晨 3:17";
        [TextArea(10, 30)]
        [SerializeField] private string body = DefaultBody;

        public const string DefaultBody =
            "我已經分不清楚，究竟是我瘋了，還是這棟宅邸裡真的存在著某種東西。\n" +
            "最近，每當夜深人靜，我總能聽見走廊傳來腳步聲。可當我鼓起勇氣打開房門，外頭卻空無一人。\n" +
            "有時候，我甚至能感覺到，有什麼東西正站在我的床邊，靜靜地注視著我。\n" +
            "我的身體一天比一天虛弱。頭痛、失眠、噁心……醫生說這只是壓力造成的，可他們根本不知道我經歷了什麼。\n" +
            "我開始害怕自己的影子，害怕鏡子裡的自己。\n" +
            "更可怕的是，我發現自己越來越常出現結束生命的念頭。\n" +
            "我試圖傷害自己，彷彿只有疼痛才能讓我確定，我還活在現實之中。\n" +
            "但那些傷痕並沒有讓一切好轉。\n" +
            "我不知道自己還能撐多久。\n" +
            "昨晚，我又聽見那個聲音了。\n" +
            "它在我的耳邊輕聲說著什麼。\n" +
            "我聽不清楚。\n" +
            "不……或許我只是不願意承認，我聽懂了。\n" +
            "如果有一天我真的消失了，我希望有人能找到這本日記。因為我開始懷疑，想讓我死去的，或許從來就不只是我自己。";

        [Tooltip("Pick-up distance when looking at the diary (works even if the interact ray misses the thin paper).")]
        [SerializeField] private float reachDistance = 1.8f;
        [SerializeField] private float lookAngle = 15f;

        private bool taken;

        private void Awake()
        {
            // Older scene copies saved larger values: keep the detection range small
            reachDistance = Mathf.Min(reachDistance, 1.8f);
            lookAngle = Mathf.Min(lookAngle, 15f);

            // The paper is very thin: give it a click box of at least 40 x 25 x 45 cm
            var box = GetComponent<BoxCollider>();
            if (box == null) box = gameObject.AddComponent<BoxCollider>();
            Vector3 s = transform.lossyScale;
            box.size = new Vector3(0.40f / Mathf.Abs(s.x), 0.25f / Mathf.Abs(s.y), 0.45f / Mathf.Abs(s.z));
            box.center = new Vector3(0f, 0.11f / Mathf.Abs(s.y), 0f);
        }

        private void Update()
        {
            PuzzleGameManager manager = PuzzleGameManager.Instance;
            if (taken || manager == null || manager.RecentlyClosedMenu) return;
            if (!ProximityPrompt.IsLookedAt(transform, reachDistance, lookAngle)) return;

            manager.ShowProximityPrompt(PuzzleGameManager.PickupBlocked ? PuzzleGameManager.WaitForHintText : interactText);
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame) Interact();
        }

        public void Setup(Item item, string diaryTitle, string diaryBody)
        {
            diaryItem = item;
            title = diaryTitle;
            body = diaryBody;
        }

        public void Interact()
        {
            if (taken || PuzzleGameManager.PickupBlocked || (PuzzleGameManager.Instance != null && PuzzleGameManager.Instance.RecentlyClosedMenu)) return;
            taken = true;
            if (diaryItem != null && Inventory.Instance != null)
            {
                diaryItem.keepWhenUsed = true;
                string t = title, b = body;
                diaryItem.useItemAction = () => PuzzleGameManager.Instance?.OpenDocument(t, b); // read again from the inventory
                if (Inventory.Instance.AddItem(diaryItem) && UIInventory.Instance != null) UIInventory.Instance.UpdateUI();
            }

            if (PuzzleGameManager.Instance != null) PuzzleGameManager.Instance.OpenDocument(title, body);
            Destroy(gameObject);
        }

        public void Highlight()
        {
            PlayerInteract.Instance.ChangeInteractText(interactText);
        }

        public void HoldInteract() { }
        public void UnHighlight() { }
    }
}
