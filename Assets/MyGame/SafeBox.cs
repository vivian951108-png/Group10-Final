namespace FpsHorrorKit
{
    using System.Collections;
    using UnityEngine;
    using UnityEngine.Rendering.HighDefinition;

    /// <summary>
    /// A small metal safe built from primitives. Press E to type the code;
    /// the right code swings the door open and shows the key inside.
    /// </summary>
    public class SafeBox : MonoBehaviour, IInteractable
    {
        private const float Width = 0.42f;
        private const float Height = 0.36f;
        private const float Depth = 0.26f;
        private const float Wall = 0.03f;

        [SerializeField] private string password = "1998";
        [SerializeField] private string interactText = "按 [E] 輸入保險箱密碼";
        [SerializeField] private string[] openedHints = { "喀嚓——保險箱打開了！", "裡面好像放著一把鑰匙" };

        [SerializeField] private Transform doorHinge;
        [SerializeField] private SafeKey key;
        private bool opened;

        public SafeKey Key => key;

        public bool IsOpened => opened;

        // ---------- Building ----------

        public static readonly Color SteelColor = new Color(0.16f, 0.17f, 0.18f);
        public static readonly Color DarkSteelColor = new Color(0.07f, 0.07f, 0.08f);
        public static readonly Color BrassColor = new Color(0.72f, 0.55f, 0.22f);

        /// <summary>Builds the safe with materials made at runtime.</summary>
        public static SafeBox Create(Vector3 position, Quaternion rotation, string password, Item keyItem)
        {
            return Create(position, rotation, password, keyItem,
                MakeMaterial(SteelColor, 0.85f, 0.45f),
                MakeMaterial(DarkSteelColor, 0.6f, 0.3f),
                MakeMaterial(BrassColor, 1f, 0.7f));
        }

        /// <summary>Builds the safe with the given materials (used by the editor builder with saved material assets).</summary>
        public static SafeBox Create(Vector3 position, Quaternion rotation, string password, Item keyItem,
            Material steel, Material darkSteel, Material brass)
        {
            var root = new GameObject("Safe");
            root.transform.SetPositionAndRotation(position, rotation);

            // Hollow body (front is +Z)
            Part(root.transform, "Back", new Vector3(0, Height / 2, -Depth / 2 + Wall / 2), new Vector3(Width, Height, Wall), steel);
            Part(root.transform, "Left", new Vector3(-Width / 2 + Wall / 2, Height / 2, 0), new Vector3(Wall, Height, Depth), steel);
            Part(root.transform, "Right", new Vector3(Width / 2 - Wall / 2, Height / 2, 0), new Vector3(Wall, Height, Depth), steel);
            Part(root.transform, "Top", new Vector3(0, Height - Wall / 2, 0), new Vector3(Width, Wall, Depth), steel);
            Part(root.transform, "Bottom", new Vector3(0, Wall / 2, 0), new Vector3(Width, Wall, Depth), steel);
            Part(root.transform, "Inside", new Vector3(0, Height / 2, -Depth / 2 + Wall + 0.002f), new Vector3(Width - Wall * 2, Height - Wall * 2, 0.002f), darkSteel);

            // Door on a hinge at the left front edge
            var hinge = new GameObject("DoorHinge").transform;
            hinge.SetParent(root.transform, false);
            hinge.localPosition = new Vector3(-Width / 2, Height / 2, Depth / 2);
            Part(hinge, "Door", new Vector3(Width / 2, 0, Wall / 2), new Vector3(Width, Height, Wall), steel);
            Part(hinge, "DoorFrame", new Vector3(Width / 2, 0, Wall + 0.004f), new Vector3(Width * 0.86f, Height * 0.84f, 0.008f), darkSteel);
            var dial = Part(hinge, "Dial", new Vector3(Width * 0.62f, 0.035f, Wall + 0.012f), new Vector3(0.09f, 0.01f, 0.09f), brass, PrimitiveType.Cylinder);
            dial.localRotation = Quaternion.Euler(90, 0, 0);
            Part(hinge, "DialMark", new Vector3(Width * 0.62f, 0.08f, Wall + 0.02f), new Vector3(0.008f, 0.02f, 0.006f), darkSteel);
            Part(hinge, "Handle", new Vector3(Width * 0.62f, -0.08f, Wall + 0.02f), new Vector3(0.09f, 0.016f, 0.025f), brass);
            Part(hinge, "HingeTop", new Vector3(0.006f, Height * 0.32f, Wall / 2), new Vector3(0.02f, 0.06f, 0.04f), darkSteel);
            Part(hinge, "HingeBottom", new Vector3(0.006f, -Height * 0.32f, Wall / 2), new Vector3(0.02f, 0.06f, 0.04f), darkSteel);

            // Collider used for interaction while closed
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0, Height / 2, 0.01f);
            box.size = new Vector3(Width, Height, Depth + 0.02f);

            // Key inside
            SafeKey key = SafeKey.Create(root.transform, new Vector3(0, Wall + 0.006f, 0f), brass, keyItem);

            var safe = root.AddComponent<SafeBox>();
            safe.password = password;
            safe.doorHinge = hinge;
            safe.key = key;
            return safe;
        }

        private static Transform Part(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat,
            PrimitiveType type = PrimitiveType.Cube)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        public static Material MakeMaterial(Color color, float metallic, float smoothness)
        {
            Shader shader = Shader.Find("HDRP/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (shader.name == "HDRP/Lit") HDMaterial.ValidateMaterial(mat);
            return mat;
        }

        // ---------- Puzzle ----------

        public bool CheckCode(string code)
        {
            return code == password;
        }

        public void Open()
        {
            if (opened) return;
            opened = true;
            GetComponent<Collider>().enabled = false;
            if (key != null) key.SetPickable(true);
            PuzzleGameManager.Hint(StoryText.SafeOpenedHints);
            StartCoroutine(SwingDoor());
        }

        private IEnumerator SwingDoor()
        {
            float angle = 0f;
            while (angle > -105f)
            {
                angle = Mathf.MoveTowards(angle, -105f, 120f * Time.deltaTime);
                doorHinge.localRotation = Quaternion.Euler(0, angle, 0);
                yield return null;
            }
        }

        // ---------- IInteractable ----------

        public void Interact()
        {
            if (opened || PuzzleGameManager.Instance == null) return;
            PuzzleGameManager.Instance.OpenKeypad(this);
        }

        public void Highlight()
        {
            if (opened) return;
            PlayerInteract.Instance.ChangeInteractText(interactText);
        }

        public void HoldInteract() { }
        public void UnHighlight() { }
    }
}
