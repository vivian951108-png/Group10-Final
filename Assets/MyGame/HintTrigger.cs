namespace FpsHorrorKit
{
    using UnityEngine;

    /// <summary>
    /// Shows a hint once when the player walks into this trigger area.
    /// Put it on an empty object with a Box Collider (Is Trigger is turned on automatically).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class HintTrigger : MonoBehaviour
    {
        [TextArea(2, 4)]
        [SerializeField] private string hintMessage = "看看這裡有什麼吧";
        [SerializeField] private bool showOnlyOnce = true;

        private bool hasShown;

        public void SetMessage(string message)
        {
            hintMessage = message;
        }

        private void Reset()
        {
            GetComponent<BoxCollider>().isTrigger = true;
        }

        private void Awake()
        {
            GetComponent<BoxCollider>().isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (hasShown && showOnlyOnce) return;
            if (other.GetComponentInParent<FpsController>() == null) return;

            hasShown = true;
            PuzzleGameManager.Hint(hintMessage);
        }

        private void OnDrawGizmos()
        {
            var box = GetComponent<BoxCollider>();
            if (box == null) return;
            Gizmos.color = new Color(1f, 0.8f, 0f, 0.25f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(box.center, box.size);
        }
    }
}
