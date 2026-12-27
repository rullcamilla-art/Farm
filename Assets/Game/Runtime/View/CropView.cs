using UnityEngine;

namespace Farm
{
    public sealed class CropView : MonoBehaviour
    {
        [SerializeField] Transform root;
        [SerializeField] Transform leaves;
        [SerializeField, Min(0)] float leafLift = .78f;
        public float PickHeight => (leaves.localPosition.y + leaves.localScale.y) * .79f;

        public void Show(float progress, float time)
        {
            float size = Mathf.SmoothStep(0, 1, (progress - .35f) / .65f);
            root.localScale = Vector3.one * size;
            leaves.localPosition = Vector3.up * (.03f + leafLift * size);
            leaves.localScale = Vector3.one * (.25f + progress * .75f);
            leaves.localRotation = Quaternion.Euler(0, 0, 3f * Mathf.Sin(time * 2.5f));
        }
    }
}
