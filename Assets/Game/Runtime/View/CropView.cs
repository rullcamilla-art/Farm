using UnityEngine;

namespace Farm
{
    public sealed class CropView : MonoBehaviour
    {
        [SerializeField] Transform root;
        [SerializeField] Transform leaves;
        [SerializeField, Min(0)] float leafLift = .78f;
        [SerializeField] AnimationClip growth, idle;
        [SerializeField] float matureHeight;
        MaterialPropertyBlock properties;
        MeshRenderer[] parts;
        Mesh frame;
        bool golden, dimmed;
        public float PickHeight => growth ? matureHeight * root.localScale.y :
            (leaves.localPosition.y + leaves.localScale.y) * .79f;

        public void ShowMutations(Variety plant)
        {
            if (plant.Mutations.Count == 0) return;
            if (!frame)
            {
                // Only the plant meshes receive the gold and brush effects.
                parts = GetComponentsInChildren<MeshRenderer>();
                frame = MutationFrame.Create(transform, parts[0].sharedMaterial);
                if (plant.IsGolden) ShowGold();
            }
            MutationFrame.Rebuild(frame, plant);
        }

        void OnDestroy()
        {
            if (frame) Destroy(frame);
        }

        public void ShowGold()
        {
            golden = true;
            RefreshTint();
        }

        public void SetDimmed(bool value)
        {
            if (dimmed == value) return;
            dimmed = value;
            RefreshTint();
        }

        void RefreshTint()
        {
            properties ??= new MaterialPropertyBlock();
            parts ??= GetComponentsInChildren<MeshRenderer>();
            properties.SetFloat("_Gold", golden ? 1f : 0f);
            properties.SetFloat("_Dim", dimmed ? 1f : 0f);
            foreach (var part in parts) part.SetPropertyBlock(golden || dimmed ? properties : null);
        }

        public void Show(float progress, float time)
        {
            if (growth)
            {
                growth.SampleAnimation(gameObject, progress * growth.length);
                idle.SampleAnimation(gameObject, Mathf.Repeat(time, idle.length));
                return;
            }
            float size = Mathf.SmoothStep(0, 1, (progress - .35f) / .65f);
            root.localScale = Vector3.one * size;
            leaves.localPosition = Vector3.up * (.03f + leafLift * size);
            leaves.localScale = Vector3.one * (.25f + progress * .75f);
            leaves.localRotation = Quaternion.Euler(0, 0, 3f * Mathf.Sin(time * 2.5f));
        }
    }
}
