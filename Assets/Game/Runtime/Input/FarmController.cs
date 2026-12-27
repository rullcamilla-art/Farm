using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Farm
{
    public sealed class FarmController : MonoBehaviour
    {
        [SerializeField] Camera fieldCamera;
        [System.Serializable]
        struct StartingPlant
        {
            [SerializeField] Crop crop;
            [SerializeField] int plot;
            public Crop Crop => crop;
            public int Plot => plot;
        }
        [SerializeField] StartingPlant[] startingPlants;
        [SerializeField] FarmHud hud;
        [SerializeField] Transform[] beds;
        [SerializeField] Transform selection;
        readonly Dictionary<CropType, CropView> models = new();
        CropView[] plants;
        InputAction click;
        int pendingPlot = -1;
        HarvestResult pendingHarvest;
        public Field State { get; private set; }

        void Awake()
        {
            State = new Field(beds.Length, limit => Random.Range(0, limit));
            plants = new CropView[beds.Length];
            foreach (var entry in startingPlants)
            {
                if (!entry.Crop || !entry.Crop.Model)
                    throw new System.InvalidOperationException($"Missing crop or model on plot {entry.Plot}.");
                var type = entry.Crop.Type;
                models[type] = entry.Crop.Model;
                State.PlaceRipe(entry.Plot, new Variety(type));
                plants[entry.Plot] = Instantiate(entry.Crop.Model, beds[entry.Plot]);
            }
            hud.Bind(State, Plant);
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
            var position = pointer.position.ReadValue();
            if (pendingHarvest != null || pendingPlot >= 0 || hud.BlocksField(position)) return;
            int plot = Pick(position);
            if (plot < 0) return;
            if (State.IsEmpty(plot))
            {
                pendingPlot = plot;
                return;
            }
            if (!State.TryHarvest(plot, Time.realtimeSinceStartupAsDouble, out pendingHarvest)) return;
            Destroy(plants[plot].gameObject);
            plants[plot] = null;
            hud.Refresh();
        }

        void LateUpdate()
        {
            // Let the UI finish processing the opening press before exposing the confirm button.
            if (pendingHarvest != null)
            {
                hud.ShowHarvest(pendingHarvest);
                pendingHarvest = null;
            }
            if (pendingPlot < 0) return;
            hud.ChooseSeed(pendingPlot);
            pendingPlot = -1;
        }

        void Plant(int plot, Storage.Slot seed)
        {
            var model = models[seed.Variety.Crop];
            if (!State.TryPlant(plot, seed, Time.realtimeSinceStartupAsDouble)) return;
            plants[plot] = Instantiate(model, beds[plot]);
            plants[plot].Show(0, Time.realtimeSinceStartup);
            hud.Refresh();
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
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) hud.CloseStorage();
            Vector2 position = pointer != null ? pointer.position.ReadValue() : default;
            int hovered = pointer != null && !hud.BlocksField(position) ? Pick(position) : -1;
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
