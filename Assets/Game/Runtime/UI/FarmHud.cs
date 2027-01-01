using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Farm
{
    public sealed class FarmHud : MonoBehaviour
    {
        [SerializeField] Text seeds;
        [SerializeField] Text harvest;
        [SerializeField] Text hint;
        [SerializeField] Button openSeeds;
        [SerializeField] Button openFruits;
        [SerializeField] StorageWindow storage;
        [SerializeField] Button openShop;
        [SerializeField] Text coins;
        [SerializeField] ShopWindow shop;
        Field state;
        Badge[] harvestMarkers;
        Badge[] plotLocks;
        MaterialPropertyBlock lockedSoil;
        Button brush, clock;
        Badge levelBar;
        Text levelLabel;
        TournamentWindow tournament;
        ComposterWindow composter;
        TelevisionWindow television;
        DailyRewardWindow rewards;
        HandbookWindow handbook;
        LevelWindow levels;
        LeagueWindow leagues;
        FarmTutorial tutorial;
        internal void BindTutorial(Camera view, Transform[] beds)
        {
            if (!state.TutorialEnabled) return;
            tutorial = gameObject.AddComponent<FarmTutorial>();
            tutorial.Bind(this, state, hint.font, view, beds, storage, shop, tournament, composter,
                (RectTransform)openShop.transform, (RectTransform)brush.transform, (RectTransform)clock.transform);
        }

        internal bool AllowsPlot(int plot) => !state.Guided || tutorial && tutorial.AllowsPlot(plot);
        internal bool WindowOpenForTutorial => WindowOpen;
        internal void BindBuildings(Camera view, Transform bed)
        {
            composter = gameObject.AddComponent<ComposterWindow>();
            composter.Bind(this, state, shop, hint.font, view, bed);
            television = gameObject.AddComponent<TelevisionWindow>();
            television.Bind(this, state, hint.font, view, bed);
        }

        internal void ChooseFertilizer(int plot)
        {
            if (!WindowOpen && !InTournament) composter.ChooseFertilizer(plot);
        }
        public bool InTournament => tournament && tournament.IsOpen;

        public void BindTournament(System.Func<TournamentRules> rules)
        {
            tournament = gameObject.AddComponent<TournamentWindow>();
            tournament.Bind(this, state, rules, hint.font);
        }
        enum Tool { None, Brush, Clock }
        Tool tool;
        Text brushLabel, brushCount, clockLabel, clockCount;
        public bool Crossing => tool == Tool.Brush;
        public bool UsingClock => tool == Tool.Clock;
        public int FirstParent { get; private set; } = -1;
        double noticeUntil;
        string notice;

        public void Bind(Field field, System.Action<int, Storage.Slot> plant)
        {
            state = field;
            CreateLevelBar();
            harvestMarkers = new Badge[field.Count];
            plotLocks = new Badge[field.Count];
            lockedSoil = new MaterialPropertyBlock();
            lockedSoil.SetFloat("_Dim", .82f);
            brush = CreateTool("Brush", -420, Tool.Brush, out brushLabel, out brushCount);
            clock = CreateTool("Clock", -196, Tool.Clock, out clockLabel, out clockCount);
            CancelTool();
            var hintPanel = (RectTransform)hint.transform.parent;
            hintPanel.anchoredPosition = new Vector2(40, 46);
            hintPanel.sizeDelta = new Vector2(238, 50);
            hint.rectTransform.sizeDelta = new Vector2(226, 44);
            hint.resizeTextForBestFit = true;
            hint.resizeTextMaxSize = hint.fontSize;
            storage.Bind(plant, field);
            shop.Bind(state, Refresh);
            rewards = gameObject.AddComponent<DailyRewardWindow>();
            rewards.Bind(this, state, hint.font, openSeeds.targetGraphic.rectTransform);
            handbook = gameObject.AddComponent<HandbookWindow>();
            handbook.Bind(this, state, hint.font, openShop.targetGraphic.rectTransform);
            leagues = gameObject.AddComponent<LeagueWindow>();
            leagues.Bind(this, state, hint.font, openShop.targetGraphic.rectTransform);
            openShop.onClick.AddListener(CancelTool);
            openSeeds.onClick.AddListener(CancelTool);
            openFruits.onClick.AddListener(CancelTool);
            openShop.onClick.AddListener(shop.Open);
            openSeeds.onClick.AddListener(() => storage.Show(state.SeedStorage, true));
            openFruits.onClick.AddListener(() => storage.Show(state.FruitStorage, false));
            Refresh();
        }

        void CreateLevelBar()
        {
            var offset = new Vector2(96, 0);
            openSeeds.targetGraphic.rectTransform.anchoredPosition -= offset;
            openFruits.targetGraphic.rectTransform.anchoredPosition -= offset;
            ((RectTransform)coins.transform.parent).anchoredPosition += offset;
            openShop.targetGraphic.rectTransform.anchoredPosition += offset;
            levelBar = new GameObject("Level", typeof(RectTransform), typeof(Badge)).GetComponent<Badge>();
            levelBar.SetKind(Badge.Kind.Level);
            var rect = levelBar.rectTransform;
            rect.SetParent(transform, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
            rect.anchoredPosition = new Vector2(52, -48);
            rect.sizeDelta = new Vector2(212, 56);
            levelLabel = Instantiate(coins, rect);
            levelLabel.name = "Label";
            levelLabel.rectTransform.anchoredPosition = new Vector2(0, 7);
            levelLabel.rectTransform.sizeDelta = new Vector2(184, 28);
            levelLabel.alignment = TextAnchor.MiddleCenter;
            levelLabel.resizeTextForBestFit = true;
            levelLabel.fontSize = levelLabel.resizeTextMaxSize = 19;
            levelLabel.resizeTextMinSize = 11;
            levelLabel.raycastTarget = false;
            levels = gameObject.AddComponent<LevelWindow>();
            var button = levelBar.gameObject.AddComponent<Button>();
            button.targetGraphic = levelBar;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                if (WindowOpen || InTournament || state.Guided) return;
                CancelTool();
                levels.Open(state, hint.font);
            });
        }

        Button CreateTool(string name, float x, Tool action, out Text label, out Text count)
        {
            var button = Instantiate(openSeeds, transform);
            button.name = name;
            var rect = (RectTransform)button.transform;
            rect.SetAsFirstSibling();
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0);
            rect.anchoredPosition = new Vector2(x, 46);
            rect.sizeDelta = new Vector2(214, 56);
            label = rect.Find("Label").GetComponent<Text>();
            label.rectTransform.anchoredPosition = new Vector2(-1, 1);
            label.rectTransform.sizeDelta = new Vector2(112, 42);
            count = rect.Find("Count").GetComponent<Text>();
            count.rectTransform.anchoredPosition = new Vector2(75, 1);
            button.onClick.AddListener(() => ToggleTool(action));
            return button;
        }

        void ToggleTool(Tool action)
        {
            if (WindowOpen) return;
            noticeUntil = 0;
            bool cancel = action == tool;
            CancelTool();
            if (cancel) return;
            if (action == Tool.Brush && state.Brushes == 0) shop.OpenBrush();
            else if (action == Tool.Clock && state.Clocks == 0) shop.OpenClock();
            else SetTool(action);
        }

        public void CancelTool() => SetTool(Tool.None);

        void SetTool(Tool active)
        {
            tool = active;
            FirstParent = -1;
            brush.GetComponent<Badge>().SetKind(Crossing ? Badge.Kind.ActiveBrush : Badge.Kind.Brush);
            clock.GetComponent<Badge>().SetKind(UsingClock ? Badge.Kind.ActiveClock : Badge.Kind.Clock);
            RefreshTools();
        }

        public void SelectParent(int plot) => FirstParent = plot;

        public bool CanSelect(int plot, double now)
        {
            if (state.IsLocked(plot)) return false;
            if (UsingClock) return state.CanUseClock(plot, now);
            if (!Crossing) return true;
            return FirstParent < 0 ? state.HasPartner(plot, now)
                : FirstParent == plot || state.CanCross(FirstParent, plot, now);
        }

        internal void UpdatePlotLock(int plot, Camera camera, Transform bed)
        {
            var marker = plotLocks[plot];
            bool locked = state.IsLocked(plot);
            if (locked && !marker)
            {
                marker = new GameObject($"PlotLock{plot}", typeof(RectTransform), typeof(Badge)).GetComponent<Badge>();
                plotLocks[plot] = marker;
                marker.SetKind(Badge.Kind.PlotLock);
                marker.raycastTarget = false;
                marker.transform.SetParent(transform, false);
                marker.transform.SetAsFirstSibling();
                marker.rectTransform.sizeDelta = new Vector2(32, 36);
                marker.gameObject.SetActive(false);
            }
            if (!marker) return;
            if (marker.gameObject.activeSelf != locked)
            {
                bed.GetComponent<MeshRenderer>().SetPropertyBlock(locked ? lockedSoil : null);
                marker.gameObject.SetActive(locked);
            }
            if (!locked) return;
            marker.transform.position = camera.WorldToScreenPoint(bed.position);
            float pixels = camera.pixelHeight / (2 * camera.orthographicSize);
            marker.transform.localScale = Vector3.one * (pixels / (78 * transform.lossyScale.y));
        }

        public void ShowHarvestMarker(int plot, Camera camera, CropView plant)
        {
            bool selected = FirstParent == plot;
            var badge = harvestMarkers[plot];
            if (!badge) badge = harvestMarkers[plot] = Badge.CreateHarvestMarker(transform, plot);
            badge.SetKind(!Crossing ? Badge.Kind.Harvest : selected ? Badge.Kind.SelectedParent : Badge.Kind.Parent);
            var marker = badge.rectTransform;
            if (!marker.gameObject.activeSelf) marker.gameObject.SetActive(true);

            // Offset the pin so it leaves the center of the bed behind the plant clickable.
            float pixelsPerUnit = camera.pixelHeight / (2 * camera.orthographicSize);
            Vector2 position = camera.WorldToScreenPoint(plant.transform.position);
            position += new Vector2(.56f, plant.PickHeight + .16f) * pixelsPerUnit;
            float scale = pixelsPerUnit / (78f * transform.lossyScale.y);
            marker.localScale = Vector3.one * scale;
            var toolbar = openSeeds.targetGraphic.rectTransform;
            float ceiling = toolbar.TransformPoint(toolbar.rect.min).y;
            position.y = Mathf.Min(position.y, ceiling - 31 * scale * transform.lossyScale.y);
            marker.position = position;
        }

        public void HideHarvestMarker(int plot)
        {
            var marker = harvestMarkers[plot];
            if (marker && marker.gameObject.activeSelf) marker.gameObject.SetActive(false);
        }

        public int PickHarvestMarker(Vector2 position)
        {
            for (int i = 0; i < harvestMarkers.Length; i++)
            {
                var marker = harvestMarkers[i];
                if (marker && marker.gameObject.activeInHierarchy &&
                    RectTransformUtility.RectangleContainsScreenPoint(marker.rectTransform, position)) return i;
            }
            return -1;
        }

        public void Refresh()
        {
            seeds.text = state.Seeds.ToString();
            harvest.text = state.Harvest.ToString();
            coins.text = state.Coins.ToString();
            leagues.Refresh();
            levelLabel.text = state.AtMaxLevel ? $"Ур. {state.Level}  ·  Максимум" :
                $"Ур. {state.Level}  ·  {state.LevelProgress}/{state.LevelCost} опыта";
            levelBar.SetProgress(state.AtMaxLevel ? 1 : (float)state.LevelProgress / state.LevelCost);
            RefreshTools();
        }

        void RefreshTools()
        {
            brushCount.text = state.Brushes.ToString();
            brushLabel.text = Crossing ? "Отмена" : state.Brushes > 0 ? "Скрестить" : "Купить";
            clockCount.text = state.Clocks.ToString();
            clockLabel.text = UsingClock ? "Отмена" : state.Clocks > 0 ? "Ускорить" : "Часы";
        }

        public void ChooseSeed(int plot)
        {
            if (state.CanPlant(plot)) storage.Show(state.SeedStorage, true, plot);
        }

        string PlotRequirement(int plot) => $"Грядка откроется на уровне {state.PlotUnlockLevel(plot)}";

        internal void ShowPlotRequirement(int plot)
        {
            notice = PlotRequirement(plot);
            noticeUntil = FarmClock.Seconds + 2;
        }
        public void ShowHarvest(HarvestResult result)
        {
            var unlocked = state.Crops.Where(c => c.UnlockLevel > result.PreviousLevel && c.UnlockLevel <= result.Level)
                .OrderBy(c => c.UnlockLevel).Select(c => c.Name);
            int? unlock = state.Composter.Next?.Unlock;
            if (unlock > result.PreviousLevel && unlock <= result.Level)
                unlocked = unlocked.Append(state.Composter.Level == 0 ? "Компостер" : "Улучшение компостера");
            int total = state.OpenPlotsAt(result.Level);
            int added = total - state.OpenPlotsAt(result.PreviousLevel);
            storage.ShowHarvest(result, string.Join(", ", unlocked), added > 0 ? $"+{added} грядок · Всего {total}" : "");
        }
        internal void StartupError(string message)
        {
            hint.transform.parent.gameObject.SetActive(true);
            hint.transform.parent.SetAsLastSibling();
            hint.resizeTextForBestFit = true;
            hint.text = message;
        }

        public void BalanceStatus(string message, bool error = false)
        {
            notice = message;
            noticeUntil = Time.realtimeSinceStartupAsDouble + (error ? 8 : 2);
            hint.transform.parent.SetAsLastSibling();
            hint.transform.parent.GetComponent<Badge>().raycastTarget = false;
            if (!error)
            {
                storage.RefreshBalance();
                composter?.Refresh();
                television?.Refresh();
                rewards?.Refresh();
                handbook?.Refresh();
                levels?.Refresh();
                if (shop.gameObject.activeSelf) shop.Refresh();
            }
        }
        public void CloseStorage()
        {
            CancelTool();
            tournament?.CloseBattleStorage();
            composter?.Close();
            television?.Close();
            rewards?.Close();
            handbook?.Close();
            levels?.Close();
            leagues?.Close();
            storage.gameObject.SetActive(false);
            shop.gameObject.SetActive(false);
        }

        bool WindowOpen => storage.gameObject.activeSelf || shop.gameObject.activeSelf ||
            tournament && tournament.StorageOpen || composter && composter.HasWindow ||
            television && television.IsOpen || rewards && rewards.IsOpen || handbook && handbook.IsOpen ||
            levels && levels.IsOpen || leagues && leagues.IsOpen;

        public bool BlocksField(Vector2 position) => WindowOpen || InTournament || tournament.Hit(position) ||
            tutorial && tutorial.Hit(position) ||
            composter.Hit(position) ||
            television.Hit(position) ||
            rewards.Hit(position) ||
            handbook.Hit(position) ||
            leagues.Hit(position) ||
            RectTransformUtility.RectangleContainsScreenPoint(levelBar.rectTransform, position) ||
            RectTransformUtility.RectangleContainsScreenPoint(brush.targetGraphic.rectTransform, position) ||
            RectTransformUtility.RectangleContainsScreenPoint(clock.targetGraphic.rectTransform, position) ||
            RectTransformUtility.RectangleContainsScreenPoint(openShop.targetGraphic.rectTransform, position) ||
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)coins.transform.parent, position) ||
            RectTransformUtility.RectangleContainsScreenPoint(openSeeds.targetGraphic.rectTransform, position) ||
            RectTransformUtility.RectangleContainsScreenPoint(openFruits.targetGraphic.rectTransform, position);

        internal static string FormatGrowthTime(double seconds)
        {
            long minutes = (long)System.Math.Ceiling(seconds / 60);
            return seconds < 3600 ? $"{minutes} мин" : $"{minutes / 60} ч {minutes % 60} мин";
        }

        public void Guide(Field field, int hovered, double now)
        {
            tournament.ShowEntry(!WindowOpen);
            composter.ShowEntry(!WindowOpen);
            television.ShowEntry(!WindowOpen && !field.Guided);
            rewards.ShowEntry(!WindowOpen && !field.Guided);
            handbook.ShowEntry(!WindowOpen && !field.Guided);
            leagues.ShowEntry(!WindowOpen && !field.Guided);
            brush.gameObject.SetActive(!WindowOpen);
            clock.gameObject.SetActive(!WindowOpen);
            bool showingNotice = now < noticeUntil;
            hint.transform.parent.gameObject.SetActive(showingNotice || !WindowOpen && !field.Guided);
            if (showingNotice)
            {
                hint.text = notice;
                return;
            }
            if (WindowOpen) return;
            if (hovered >= 0 && field.IsLocked(hovered))
            {
                hint.text = PlotRequirement(hovered);
                return;
            }
            if (UsingClock)
            {
                if (!field.CanUseClock(hovered, now))
                    hint.text = $"Выберите растение · -{Field.ClockMinutes} мин";
                else
                {
                    double remaining = field.RemainingSeconds(hovered, now);
                    string effect = remaining <= Field.ClockSeconds ? "Созреет сразу" : $"-{Field.ClockMinutes} мин";
                    hint.text = $"{field.PlantedAt(hovered).Crop.Name} · {effect}";
                }
                return;
            }
            if (Crossing)
            {
                hint.text = BrushGuide(hovered, now);
                return;
            }
            if (hovered >= 0 && !field.IsEmpty(hovered))
            {
                var plant = field.PlantedAt(hovered);
                double remaining = field.RemainingSeconds(hovered, now);
                string action = remaining == 0 ? "Нажмите, чтобы собрать урожай" :
                    $"До созревания {FormatGrowthTime(remaining)}";
                if (field.CompostAt(hovered) != CompostKind.None)
                    action += field.CompostAt(hovered) == CompostKind.Seed ? "\nПерегной из семян" : "\nПерегной из плодов";
                else if (field.Composter.CanApply(hovered, now))
                    action += "\nНажмите, чтобы удобрить";
                hint.text = plant.Mutations.Count == 0 ? action : $"{plant.MutationNames}\n{action}";
                return;
            }
            if (field.Seeds > 0)
            {
                for (int i = 0; i < field.Count; i++)
                    if (field.CanPlant(i))
                    {
                        hint.text = "Нажмите на грядку, чтобы посадить";
                        return;
                    }
            }
            for (int i = 0; i < field.Count; i++)
                if (field.Progress(i, now) >= 1)
                {
                    hint.text = "Нажмите на растение, чтобы собрать";
                    return;
                }
            hint.text = field.CurrentTournament == null ? "Дождитесь созревания" : "Нажмите «Турнир», чтобы продолжить";
        }

        string BrushGuide(int hovered, double now)
        {
            if (hovered >= 0 && !state.IsEmpty(hovered))
            {
                var plant = state.PlantedAt(hovered);
                if (state.Progress(hovered, now) < 1) return "Дождитесь созревания растения";
                if (plant.Mutations.Count == 0) return "У этого растения нет мутаций";
                if (FirstParent >= 0 && plant.Crop != state.PlantedAt(FirstParent).Crop)
                    return "Нужны растения одного вида";
                if (!state.HasPartner(hovered, now)) return "Нет зрелой пары того же вида с мутацией";
                if (hovered != FirstParent) return $"{plant.Crop.Name} · {plant.MutationNames}";
            }
            if (FirstParent >= 0) return "Выберите второе растение того же вида";
            for (int i = 0; i < state.Count; i++)
                if (state.HasPartner(i, now)) return "Выберите первое растение с кисточкой";
            return "Нужны два зрелых растения\nодного вида с мутациями";
        }
    }
}
