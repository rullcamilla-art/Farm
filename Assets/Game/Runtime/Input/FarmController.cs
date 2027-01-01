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
        TournamentRules rules;
        bool fetching;
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        internal static string BalancePathOverride, SavePathOverride;
        FarmSave save;
        double retryAfter;
        double lastSave = double.NegativeInfinity;
        int savedFightTime;
        CropView[] plants;
        InputAction click, reload;
        Pointer brushDrag;
        int pendingPlot = -1;
        int pendingFertilizer = -1;
        HarvestResult pendingHarvest;
        public Field State { get; private set; }

        void Awake()
        {
            plants = new CropView[beds.Length];
            foreach (var crop in cropCatalog)
            {
                if (!crop || !crop.Model)
                    throw new System.InvalidOperationException($"Missing crop or model in catalog: {crop}.");
                var type = crop.CreateType();
                if (!crops.TryAdd(crop.Id, type))
                    throw new System.InvalidOperationException($"Duplicate crop ID: {crop.Id}.");
                models.Add(type, crop.Model);
            }
            reload = new InputAction("Reload balance", InputActionType.Button, "<Keyboard>/f5");
            reload.performed += _ => Reload();
#if (UNITY_ANDROID || UNITY_WEBGL) && !UNITY_EDITOR
            StartCoroutine(FetchBalance());
#else
            balanceDirectory = BalancePathOverride ?? BalanceTables.DirectoryFor(Application.dataPath, Application.isEditor);
            LoadBalance(balanceDirectory, true);
#endif
        }

        void Reload()
        {
            if (fetching || hud.InTournament || State?.Guided == true) return;
            if (State?.CurrentTournament != null)
            {
                hud.BalanceStatus("Обновить баланс можно после завершения турнира");
                return;
            }
#if (UNITY_ANDROID || UNITY_WEBGL) && !UNITY_EDITOR
            StartCoroutine(FetchBalance());
#else
            LoadBalance(balanceDirectory);
#endif
        }

        internal System.Collections.IEnumerator FetchBalance()
        {
            fetching = true;
            var source = new BalanceSource();
            string error = null;
            yield return source.Fetch(Application.streamingAssetsPath, reason => error = reason);
            fetching = false;
            if (error != null) BalanceError(error);
            else if (!hud.InTournament && State?.CurrentTournament == null)
                ApplySource(() => source, State == null);
        }

        TournamentRules RulesForNewRun()
        {
#if (UNITY_ANDROID || UNITY_WEBGL) && !UNITY_EDITOR
            return rules;
#else
            return TournamentRules.Read(Path.Combine(Application.streamingAssetsPath, TournamentRules.FileName), crops);
#endif
        }

        void Initialize(BalanceTables tables)
        {
            State = LoadFarm(tables);
            if (save != null) State.Opponents = save.ReadOpponents();
            for (int i = 0; i < State.Count; i++)
            {
                var plant = State.PlantedAt(i);
                if (plant == null) continue;
                plants[i] = Instantiate(models[plant.Crop], beds[i]);
                plants[i].ShowMutations(plant);
            }
            hud.Bind(State, Plant);
            hud.BindTournament(RulesForNewRun);
            FitCamera();
            hud.BindBuildings(fieldCamera, beds[0]);
            hud.BindTutorial(fieldCamera, beds);
            click = new InputAction("Use plot", InputActionType.Button, "<Pointer>/press");
            click.performed += OnPress;
            click.canceled += OnRelease;
            if (isActiveAndEnabled) click.Enable();
        }

        Field LoadFarm(BalanceTables tables)
        {
            double now = FarmClock.Seconds;
            int Roll(int limit) => Random.Range(0, limit);
            Field Create()
            {
                var field = new Field(beds.Length, Roll);
                foreach (var type in crops.Values) field.RegisterCrop(type);
                tables.Apply(field, now);
                return field;
            }
            Tournament CreateTournament(Field field) => new(field, rules, Roll);

#if UNITY_WEBGL && !UNITY_EDITOR
            string profile = "farm.json";
#else
            string profile = FarmSave.ProfileName(System.Environment.GetCommandLineArgs(), Application.isEditor);
#endif
            string path = SavePathOverride ?? Path.Combine(Application.persistentDataPath, profile);
            if (path.Length > 0)
            {
                save = new FarmSave(path, crops);
                try
                {
                    var loaded = save.Load(Create, CreateTournament, now, FarmClock.UtcNow());
                    if (loaded != null)
                    {
                        if (save.Recovered) hud.BalanceStatus("Ферма восстановлена из резервной копии", true);
                        savedFightTime = loaded.CurrentTournament?.Fight?.ElapsedMs ?? 0;
                        return loaded;
                    }
                }
                catch (System.Exception ex) when (ex is IOException || ex is InvalidDataException ||
                    ex is System.UnauthorizedAccessException || ex is System.ArgumentException || ex is System.NotSupportedException)
                {
                    save = null;
                    Debug.LogWarning($"Загрузка фермы ({path}) - {ex.Message}", this);
                    hud.BalanceStatus("Не удалось загрузить ферму. Автосохранение отключено", true);
                }
            }

            var fresh = Create();
            fresh.BeginTutorial();
            fresh.GrantLeagueSeeds();
            foreach (var entry in startingPlants)
            {
                if (!entry.Crop || !crops.TryGetValue(entry.Crop.Id, out var type))
                    throw new System.InvalidOperationException($"Unknown crop on plot {entry.Plot}.");
                fresh.PlaceRipe(entry.Plot, new Variety(type));
            }
            return fresh;
        }

        void SaveProgress(bool flush)
        {
            if (save == null || State == null) return;
            double now = FarmClock.Seconds;
            if (!flush && now < retryAfter) return;
            var run = State.CurrentTournament;
            int elapsed = run?.Fight?.ElapsedMs ?? 0;
            if (!State.HasChanges && run?.HasChanges != true && !save.Recovered &&
                (flush ? elapsed == savedFightTime && now - lastSave < 1 : elapsed < savedFightTime + 1000)) return;
            try
            {
                save.Write(State, now, FarmClock.UtcNow());
                lastSave = now;
                savedFightTime = elapsed;
                retryAfter = 0;
            }
            catch (System.Exception ex) when (ex is IOException || ex is System.UnauthorizedAccessException ||
                ex is InvalidDataException || ex is System.NotSupportedException || ex is System.ArgumentException)
            {
                if (retryAfter == 0)
                {
                    Debug.LogWarning($"Сохранение фермы - {ex.Message}", this);
                    if (hud) hud.BalanceStatus("Не удалось сохранить прогресс. Повторим через 5 секунд", true);
                }
                retryAfter = now + 5;
            }
        }

        void OnApplicationPause(bool paused) { if (paused) SaveProgress(true); }
        void OnApplicationFocus(bool focused) { if (!focused) SaveProgress(true); }
        void OnApplicationQuit() => SaveProgress(true);

        void BalanceError(string message)
        {
            Debug.LogWarning($"Баланс - {message}", this);
#if !UNITY_EDITOR && !UNITY_STANDALONE_WIN
            message = "Ошибка загрузки данных. Перезапустите игру";
#endif
            if (State == null) hud.StartupError(message);
            else hud.BalanceStatus($"Без изменений\n{message}", true);
        }

        public bool LoadBalance(string directory, bool startup = false)
        {
            if (!ApplySource(() => BalanceSource.Local(directory, Application.streamingAssetsPath), startup)) return false;
            balanceDirectory = directory;
            return true;
        }

        bool ApplySource(System.Func<BalanceSource> read, bool startup)
        {
            if (hud.InTournament || State?.CurrentTournament != null) return false;
            BalanceTables tables;
            try { tables = BalanceTables.Parse(read(), crops); }
            catch (InvalidDataException e)
            {
                BalanceError(e.Message);
                return false;
            }
            rules = tables.Tournament;
            if (State == null)
            {
                Initialize(tables);
                return true;
            }
            tables.Apply(State, FarmClock.Seconds);
            State.GrantLeagueSeeds();
            State.HasChanges = true;
            hud.Refresh();
            for (int i = 0; i < plants.Length; i++)
                if (plants[i]) plants[i].ShowMutations(State.PlantedAt(i));
            if (!startup) hud.BalanceStatus("Баланс обновлён");
            return true;
        }

        void OnEnable()
        {
            click?.Enable();
            reload?.Enable();
        }

        void OnDisable()
        {
            SaveProgress(true);
            brushDrag = null;
            pendingFertilizer = -1;
            click?.Disable();
            reload?.Disable();
        }

        void OnDestroy()
        {
            click?.Dispose();
            reload?.Dispose();
        }

        void OnPress(InputAction.CallbackContext context)
        {
            if (context.control.device is not Pointer pointer) return;
            var position = pointer.position.ReadValue();
            if (pendingHarvest != null || pendingPlot >= 0 || pendingFertilizer >= 0 || hud.BlocksField(position)) return;
            int plot = Pick(position);
            if (plot < 0 || !hud.AllowsPlot(plot)) return;
            if (State.IsLocked(plot))
            {
                hud.ShowPlotRequirement(plot);
                return;
            }
            double now = FarmClock.Seconds;
            if (hud.UsingClock)
            {
                if (State.TryUseClock(plot, now))
                {
                    if (State.Clocks == 0) hud.CancelTool();
                    else hud.Refresh();
                }
                return;
            }
            if (hud.Crossing)
            {
                if (!hud.CanSelect(plot, now)) return;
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
            if (!State.TryHarvest(plot, now, out pendingHarvest))
            {
                if (!State.Guided && State.Composter.CanApply(plot, now)) pendingFertilizer = plot;
                return;
            }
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
            if (!State.TryCross(first, second, FarmClock.Seconds, out var result)) return;
            pendingHarvest = result;
            ClearPlant(first);
            ClearPlant(second);
            hud.CancelTool();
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
            if (State == null) return;
            SaveProgress(false);
            // A harvest marker can sit directly under the receipt's confirm button.
            if (pendingHarvest != null && !click.IsPressed())
            {
                hud.ShowHarvest(pendingHarvest);
                pendingHarvest = null;
            }
            if (pendingFertilizer >= 0 && !click.IsPressed())
            {
                hud.ChooseFertilizer(pendingFertilizer);
                pendingFertilizer = -1;
            }
            if (pendingPlot < 0) return;
            hud.ChooseSeed(pendingPlot);
            pendingPlot = -1;
        }

        void Plant(int plot, Storage.Slot seed)
        {
            var model = models[seed.Variety.Crop];
            if (!State.TryPlant(plot, seed, FarmClock.Seconds)) return;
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
            if (State == null || hud.InTournament) return;
            FitCamera();
            double now = FarmClock.Seconds;
            var pointer = Pointer.current;
            if (!State.Guided && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                brushDrag = null;
                pendingFertilizer = -1;
                hud.CloseStorage();
            }
            Vector2 position = pointer != null ? pointer.position.ReadValue() : default;
            int hovered = pointer != null && !hud.BlocksField(position) ? Pick(position) : -1;
            if (!hud.AllowsPlot(hovered)) hovered = -1;
            selection.gameObject.SetActive(!State.Guided && hovered >= 0 && hud.CanSelect(hovered, now));
            if (hovered >= 0)
            {
                selection.position = beds[hovered].position;
                bool framed = !State.IsEmpty(hovered) && State.PlantedAt(hovered).Mutations.Count > 0;
                selection.localScale = Vector3.one * (framed ? .86f : 1f);
            }
            hud.Guide(State, hovered, now);
            for (int i = 0; i < plants.Length; i++)
            {
                hud.UpdatePlotLock(i, fieldCamera, beds[i]);
                if (!State.IsEmpty(i))
                {
                    double progress = State.Progress(i, now);
                    plants[i].Show((float)progress, (float)now + i);
                    bool dimmed = !hud.CanSelect(i, now);
                    plants[i].SetDimmed(dimmed);
                    if (progress >= 1 && !dimmed) hud.ShowHarvestMarker(i, fieldCamera, plants[i]);
                    else hud.HideHarvestMarker(i);
                }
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
