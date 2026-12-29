using System.Collections.Generic;
using System.IO;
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
        [SerializeField] Crop[] cropCatalog;
        [SerializeField] StartingPlant[] startingPlants;
        [SerializeField] FarmHud hud;
        [SerializeField] Transform[] beds;
        [SerializeField] Transform selection;
        readonly Dictionary<CropType, CropView> models = new();
        readonly Dictionary<string, CropType> crops = new();
        string balanceDirectory;
        CropView[] plants;
        InputAction click, reload;
        Pointer brushDrag;
        int pendingPlot = -1;
        HarvestResult pendingHarvest;
        public Field State { get; private set; }

        void Awake()
        {
            State = new Field(beds.Length, limit => Random.Range(0, limit));
            plants = new CropView[beds.Length];
            foreach (var crop in cropCatalog)
            {
                if (!crop || !crop.Model)
                    throw new System.InvalidOperationException($"Missing crop or model in catalog: {crop}.");
                var type = crop.CreateType();
                if (!crops.TryAdd(crop.Id, type))
                    throw new System.InvalidOperationException($"Duplicate crop ID: {crop.Id}.");
                models.Add(type, crop.Model);
                State.RegisterCrop(type);
            }
            foreach (var entry in startingPlants)
            {
                if (!entry.Crop || !crops.TryGetValue(entry.Crop.Id, out var type))
                    throw new System.InvalidOperationException($"Unknown crop on plot {entry.Plot}.");
                State.PlaceRipe(entry.Plot, new Variety(type));
                plants[entry.Plot] = Instantiate(models[type], beds[entry.Plot]);
            }
            hud.Bind(State, Plant);
            hud.BindTournament(crops);
            balanceDirectory = BalanceTables.DirectoryFor(Application.dataPath, Application.isEditor);
            LoadBalance(balanceDirectory, true);
            FitCamera();
            click = new InputAction("Use plot", InputActionType.Button, "<Pointer>/press");
            click.performed += OnPress;
            click.canceled += OnRelease;
            reload = new InputAction("Reload balance", InputActionType.Button, "<Keyboard>/f5");
            reload.performed += _ => { if (!hud.InTournament) LoadBalance(balanceDirectory); };
        }

        public bool LoadBalance(string directory, bool startup = false)
        {
            try
            {
                var tables = BalanceTables.Read(directory, crops);
                tables.Apply(State, Time.realtimeSinceStartupAsDouble);
                for (int i = 0; i < plants.Length; i++)
                    if (plants[i]) plants[i].ShowMutations(State.PlantedAt(i));
                balanceDirectory = directory;
                if (!startup) hud.BalanceStatus("Баланс обновлён");
                return true;
            }
            catch (InvalidDataException ex)
            {
                Debug.LogWarning($"Баланс ({directory}) - {ex.Message}", this);
                hud.BalanceStatus(startup ? $"Резервные настройки\n{ex.Message}" : $"Без изменений\n{ex.Message}", true);
                return false;
            }
        }

        void OnEnable()
        {
            click.Enable();
            reload.Enable();
        }

        void OnDisable()
        {
            brushDrag = null;
            click.Disable();
            reload.Disable();
        }

        void OnDestroy()
        {
            click.Dispose();
            reload.Dispose();
        }

        void OnPress(InputAction.CallbackContext context)
        {
            if (context.control.device is not Pointer pointer) return;
            var position = pointer.position.ReadValue();
            if (pendingHarvest != null || pendingPlot >= 0 || hud.BlocksField(position)) return;
            int plot = Pick(position);
            if (plot < 0) return;
            if (hud.Crossing)
            {
                if (!hud.CanSelect(plot, Time.realtimeSinceStartupAsDouble)) return;
                if (hud.FirstParent < 0)
                {
                    hud.SelectParent(plot);
                    brushDrag = pointer;
                }
                else if (plot == hud.FirstParent) hud.SelectParent(-1);
                else Cross(plot);
                return;
            }
            if (State.IsEmpty(plot))
            {
                pendingPlot = plot;
                return;
            }
            if (!State.TryHarvest(plot, Time.realtimeSinceStartupAsDouble, out pendingHarvest)) return;
            ClearPlant(plot);
            hud.Refresh();
        }

        void OnRelease(InputAction.CallbackContext context)
        {
            if (brushDrag == null || context.control.device != brushDrag) return;
            var pointer = brushDrag;
            brushDrag = null;
            if (!pointer.added) return;
            var position = pointer.position.ReadValue();
            if (hud.Crossing && !hud.BlocksField(position)) Cross(Pick(position));
        }

        void Cross(int second)
        {
            int first = hud.FirstParent;
            if (!State.TryCross(first, second, Time.realtimeSinceStartupAsDouble, out var result)) return;
            pendingHarvest = result;
            ClearPlant(first);
            ClearPlant(second);
            hud.SetCrossing(false);
            hud.Refresh();
        }

        void ClearPlant(int plot)
        {
            hud.HideHarvestMarker(plot);
            Destroy(plants[plot].gameObject);
            plants[plot] = null;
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
            plants[plot].ShowMutations(seed.Variety);
            plants[plot].Show(0, Time.realtimeSinceStartup);
            hud.Refresh();
        }

        void FitCamera()
        {
            fieldCamera.orthographicSize = Mathf.Max(5.15f, 6.55f / fieldCamera.aspect);
        }

        void Update()
        {
            if (hud.InTournament) return;
            FitCamera();
            double now = Time.realtimeSinceStartupAsDouble;
            var pointer = Pointer.current;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                brushDrag = null;
                hud.CloseStorage();
            }
            Vector2 position = pointer != null ? pointer.position.ReadValue() : default;
            int hovered = pointer != null && !hud.BlocksField(position) ? Pick(position) : -1;
            selection.gameObject.SetActive(hovered >= 0 && (!hud.Crossing || hud.CanSelect(hovered, now)));
            if (hovered >= 0)
            {
                selection.position = beds[hovered].position;
                bool framed = !State.IsEmpty(hovered) && State.PlantedAt(hovered).Mutations.Count > 0;
                selection.localScale = Vector3.one * (framed ? .86f : 1f);
            }
            hud.Guide(State, hovered, now);
            for (int i = 0; i < plants.Length; i++)
                if (!State.IsEmpty(i))
                {
                    double progress = State.Progress(i, now);
                    plants[i].Show((float)progress, (float)now + i);
                    bool dimmed = hud.Crossing && !hud.CanSelect(i, now);
                    plants[i].SetDimmed(dimmed);
                    if (progress >= 1 && !dimmed) hud.ShowHarvestMarker(i, fieldCamera, plants[i]);
                    else hud.HideHarvestMarker(i);
                }
        }

        public int Pick(Vector2 screenPosition)
        {
            int marker = hud.PickHarvestMarker(screenPosition);
            if (marker >= 0) return marker;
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
