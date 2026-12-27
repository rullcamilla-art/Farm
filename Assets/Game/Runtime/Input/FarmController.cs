using UnityEngine;
using UnityEngine.InputSystem;

namespace Farm
{
    public sealed class FarmController : MonoBehaviour
    {
        [SerializeField] Camera fieldCamera;
        [SerializeField] Crop crop;
        [SerializeField] FarmHud hud;
        [SerializeField] Transform[] beds;
        [SerializeField] Transform selection;
        [SerializeField] int firstPlot;
        CropView[] plants;
        InputAction click;
        public Field State { get; private set; }

        void Awake()
        {
            State = new Field(beds.Length, crop.GrowthSeconds, crop.SeedYield, crop.CropYield, firstPlot);
            plants = new CropView[beds.Length];
            for (int i = 0; i < beds.Length; i++)
            {
                plants[i] = Instantiate(crop.Model, beds[i]);
                plants[i].gameObject.SetActive(!State.IsEmpty(i));
            }
            hud.Refresh(State, crop);
            FitCamera();
            click = new InputAction("Use plot", InputActionType.Button, "<Pointer>/press");
            click.performed += OnPress;
        }

        void OnEnable() => click.Enable();
        void OnDisable() => click.Disable();
        void OnDestroy() => click.Dispose();

        void OnPress(InputAction.CallbackContext context)
        {
            if (context.control.device is not Pointer pointer) return;
            int plot = Pick(pointer.position.ReadValue());
            if (plot < 0 || !State.TryUse(plot, Time.realtimeSinceStartupAsDouble)) return;
            plants[plot].gameObject.SetActive(!State.IsEmpty(plot));
            hud.Refresh(State, crop);
        }

        void FitCamera()
        {
            fieldCamera.orthographicSize = Mathf.Max(5.15f, 6.55f / fieldCamera.aspect);
        }

        void Update()
        {
            FitCamera();
            double now = Time.realtimeSinceStartupAsDouble;
            var pointer = Pointer.current;
            int hovered = pointer != null ? Pick(pointer.position.ReadValue()) : -1;
            selection.gameObject.SetActive(hovered >= 0);
            if (hovered >= 0) selection.position = beds[hovered].position;
            hud.Guide(State, hovered, now);
            for (int i = 0; i < plants.Length; i++)
                if (!State.IsEmpty(i))
                    plants[i].Show((float)State.Progress(i, now), (float)now + i);
        }

        public int Pick(Vector2 screenPosition)
        {
            Ray ray = fieldCamera.ScreenPointToRay(screenPosition);
            var ground = new Plane(Vector3.up, beds[0].position);
            if (!ground.Raycast(ray, out float distance)) return -1;
            Vector3 hit = ray.GetPoint(distance);
            int plot = -1;
            for (int i = 0; i < beds.Length; i++)
            {
                Vector3 p = beds[i].position;
                if (Mathf.Abs(hit.x - p.x) < .96f && Mathf.Abs(hit.z - p.z) < .96f) plot = i;
                if (State.IsEmpty(i)) continue;
                // The foliage can project beyond the far edge of its own bed.
                Vector2 center = fieldCamera.WorldToScreenPoint(p);
                Vector2 offset = (screenPosition - center) * (2 * fieldCamera.orthographicSize / fieldCamera.pixelHeight);
                if (Mathf.Abs(offset.x) < .46f && offset.y > 0 && offset.y < plants[i].PickHeight)
                    return i;
            }
            return plot;
        }
    }
}
