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
        Button brush;
        TournamentWindow tournament;
        public bool InTournament => tournament && tournament.IsOpen;

        public void BindTournament(System.Collections.Generic.IReadOnlyDictionary<string, CropType> crops)
        {
            tournament = gameObject.AddComponent<TournamentWindow>();
            tournament.Bind(this, state, crops, hint.font);
        }
        Text brushLabel, brushCount;
        public bool Crossing { get; private set; }
        public int FirstParent { get; private set; } = -1;
        double noticeUntil;
        string notice;

        public void Bind(Field field, System.Action<int, Storage.Slot> plant)
        {
            state = field;
            harvestMarkers = new Badge[field.Count];
            brush = Instantiate(openSeeds, transform);
            brush.name = "Brush";
            var rect = (RectTransform)brush.transform;
            rect.SetAsFirstSibling();
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0);
            rect.anchoredPosition = new Vector2(-335, 46);
            rect.sizeDelta = new Vector2(214, 56);
            brushLabel = rect.Find("Label").GetComponent<Text>();
            brushLabel.rectTransform.anchoredPosition = new Vector2(-1, 1);
            brushLabel.rectTransform.sizeDelta = new Vector2(112, 42);
            brushCount = rect.Find("Count").GetComponent<Text>();
            brushCount.rectTransform.anchoredPosition = new Vector2(75, 1);
            brush.onClick.AddListener(ToggleBrush);
            SetCrossing(false);
            hint.resizeTextForBestFit = true;
            hint.resizeTextMaxSize = hint.fontSize;
            storage.Bind(plant);
            shop.Bind(state, Refresh);
            openShop.onClick.AddListener(() => SetCrossing(false));
            openSeeds.onClick.AddListener(() => SetCrossing(false));
            openFruits.onClick.AddListener(() => SetCrossing(false));
            openShop.onClick.AddListener(shop.Open);
            openSeeds.onClick.AddListener(() => storage.Show(state.SeedStorage, true));
            openFruits.onClick.AddListener(() => storage.Show(state.FruitStorage, false));
            Refresh();
        }

        void ToggleBrush()
        {
            if (WindowOpen) return;
            if (state.Brushes == 0)
            {
                shop.OpenBrush();
                return;
            }
            noticeUntil = 0;
            SetCrossing(!Crossing);
        }

        public void SetCrossing(bool active)
        {
            Crossing = active;
            FirstParent = -1;
            brush.GetComponent<Badge>().SetKind(active ? Badge.Kind.ActiveBrush : Badge.Kind.Brush);
            RefreshBrush();
        }

        public void SelectParent(int plot) => FirstParent = plot;

        public bool CanSelect(int plot, double now) => FirstParent < 0
            ? state.HasPartner(plot, now)
            : FirstParent == plot || state.CanCross(FirstParent, plot, now);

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
            RefreshBrush();
        }

        void RefreshBrush()
        {
            brushCount.text = state.Brushes.ToString();
            brushLabel.text = Crossing ? "Отмена" : state.Brushes > 0 ? "Скрестить" : "Купить";
        }

        public void ChooseSeed(int plot) => storage.Show(state.SeedStorage, true, plot);
        public void ShowHarvest(HarvestResult result) => storage.ShowHarvest(result);
        public void BalanceStatus(string message, bool error = false)
        {
            notice = message;
            noticeUntil = Time.realtimeSinceStartupAsDouble + (error ? 8 : 2);
            hint.transform.parent.SetAsLastSibling();
            hint.transform.parent.GetComponent<Badge>().raycastTarget = false;
            if (!error)
            {
                storage.RefreshBalance();
                if (shop.gameObject.activeSelf) shop.Refresh();
            }
        }
        public void CloseStorage()
        {
            SetCrossing(false);
            storage.gameObject.SetActive(false);
            shop.gameObject.SetActive(false);
        }

        bool WindowOpen => storage.gameObject.activeSelf || shop.gameObject.activeSelf;

        public bool BlocksField(Vector2 position) => WindowOpen || InTournament || tournament.Hit(position) ||
            RectTransformUtility.RectangleContainsScreenPoint(brush.targetGraphic.rectTransform, position) ||
            RectTransformUtility.RectangleContainsScreenPoint(openShop.targetGraphic.rectTransform, position) ||
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)coins.transform.parent, position) ||
            RectTransformUtility.RectangleContainsScreenPoint(openSeeds.targetGraphic.rectTransform, position) ||
            RectTransformUtility.RectangleContainsScreenPoint(openFruits.targetGraphic.rectTransform, position);

        public void Guide(Field field, int hovered, double now)
        {
            tournament.ShowEntry(!WindowOpen);
            brush.gameObject.SetActive(!WindowOpen);
            bool showingNotice = now < noticeUntil;
            hint.transform.parent.gameObject.SetActive(showingNotice || !WindowOpen);
            if (showingNotice)
            {
                hint.text = notice;
                return;
            }
            if (WindowOpen) return;
            if (Crossing)
            {
                hint.text = BrushGuide(hovered, now);
                return;
            }
            if (hovered >= 0 && !field.IsEmpty(hovered))
            {
                var plant = field.PlantedAt(hovered);
                string action = field.Progress(hovered, now) >= 1 ? "Нажмите, чтобы собрать урожай" : "Урожай ещё растёт";
                hint.text = plant.Mutations.Count == 0 ? action : $"{plant.MutationNames}\n{action}";
                return;
            }
            if (field.Seeds > 0)
            {
                for (int i = 0; i < field.Count; i++)
                    if (field.IsEmpty(i))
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
            hint.text = "Дождитесь созревания";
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
