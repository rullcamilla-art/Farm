using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Farm
{
    public sealed class StorageWindow : MonoBehaviour
    {
        [SerializeField] RectTransform panel;
        [SerializeField] Text title, empty;
        [SerializeField] Button close, confirm;
        [SerializeField] CatalogList list;
        [SerializeField] RectTransform details;
        [SerializeField] Badge icon;
        [SerializeField] GameObject seedStats, fruitStats;
        [SerializeField] Text caption, growth, fruits, seeds, chance, mutations, quantity, price;

        Action<int, Storage.Slot> plant;
        Storage storage;
        Storage.Slot[] rows;
        Storage.Slot selected;
        Field field;
        Text confirmLabel;
        Text experience;
        string plantLabel;
        bool isSeed;
        int plot;
        bool harvestHasMutation;
        internal bool IsReceipt => gameObject.activeSelf && storage == null;
        internal bool IsPlanting => gameObject.activeSelf && storage != null && isSeed && plot >= 0;
        internal bool ShowsMutation => gameObject.activeSelf && (IsReceipt ? harvestHasMutation :
            isSeed && rows != null && rows.Any(row => row.Variety.Mutations.Count > 0));
        internal RectTransform ConfirmTarget => (RectTransform)confirm.transform;

        internal RectTransform PlantTarget(ProduceIcon crop)
        {
            if (selected?.Variety.Crop.Icon == crop) return ConfirmTarget;
            return rows == null ? null : list.VisibleRow(Array.FindIndex(rows, row => row.Variety.Crop.Icon == crop));
        }

        public void Bind(Action<int, Storage.Slot> onPlant, Field farm)
        {
            field = farm;
            plant = onPlant;
            experience = Instantiate(empty, panel);
            experience.name = "Experience";
            var rect = experience.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 0);
            rect.anchoredPosition = new Vector2(0, 89);
            experience.color = new Color32(48, 88, 45, 255);
            experience.fontStyle = FontStyle.Bold;
            experience.resizeTextForBestFit = true;
            experience.resizeTextMaxSize = 21;
            experience.resizeTextMinSize = 12;
            experience.alignment = TextAnchor.MiddleCenter;
            confirmLabel = confirm.GetComponentInChildren<Text>(true);
            plantLabel = confirmLabel.text;
            close.onClick.AddListener(() => gameObject.SetActive(false));
            confirm.onClick.AddListener(Confirm);
            list.Bind(Select);
        }

        public void Show(Storage items, bool showSeeds, int targetPlot = -1)
        {
            confirmLabel.text = plantLabel;
            experience.gameObject.SetActive(false);
            storage = items;
            isSeed = showSeeds;
            plot = targetPlot;
            title.text = isSeed ? "Хранилище семян" : "Хранилище плодов";
            empty.text = isSeed ? "Семена появятся после сбора урожая." : "Здесь появятся собранные плоды.";
            gameObject.SetActive(true);
            int count = storage.Slots.Count;
            bool planting = isSeed && plot >= 0 && count > 0;
            panel.sizeDelta = count == 0 ? new Vector2(554, 190) : new Vector2(924, 484);
            empty.gameObject.SetActive(count == 0);
            details.gameObject.SetActive(count > 0);
            details.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, planting ? 300 : 370);
            seedStats.SetActive(isSeed);
            fruitStats.SetActive(!isSeed);
            confirm.gameObject.SetActive(planting);
            ((RectTransform)confirm.transform).anchoredPosition = new Vector2(258, 26);
            ((RectTransform)confirm.transform).sizeDelta = new Vector2(354, 56);
            ((RectTransform)list.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 370);
            selected = null;
            RefreshBalance();
            list.ResetScroll();
        }

        public void ShowHarvest(HarvestResult result, string unlocked = "", string expansion = "")
        {
            storage = null;
            harvestHasMutation = result.Seeds.Any(slot => slot.Variety.Mutations.Count > 0);
            confirm.interactable = true;
            title.text = result.IsCross ? "Скрещивание" : "Урожай собран";
            confirmLabel.text = "Хорошо";
            gameObject.SetActive(true);
            int count = result.Fruits.Count + result.Seeds.Count;
            float height = Math.Min(5, count) * 76 - 10;
            bool levelUp = result.Level > result.PreviousLevel;
            experience.text = $"+{result.ExperienceGained} опыта";
            if (levelUp) experience.text += $"  ·  Уровень {result.Level}";
            if (unlocked.Length > 0) experience.text += $"\nВ магазине  ·  {unlocked}";
            if (expansion.Length > 0) experience.text += $"\n{expansion}";
            float space = result.ExperienceGained == 0 ? 0 : 36;
            if (unlocked.Length > 0) space += 28;
            if (expansion.Length > 0) space += 28;
            experience.gameObject.SetActive(space > 0);
            experience.rectTransform.sizeDelta = new Vector2(496, space);
            panel.sizeDelta = new Vector2(554, 186 + height + space);
            empty.gameObject.SetActive(false);
            details.gameObject.SetActive(false);
            confirm.gameObject.SetActive(true);
            ((RectTransform)confirm.transform).anchoredPosition = new Vector2(0, 26);
            ((RectTransform)confirm.transform).sizeDelta = new Vector2(500, 56);
            ((RectTransform)list.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            list.SetCount(count);
            for (int i = 0; i < count; i++)
            {
                int seed = i - result.Fruits.Count;
                var reward = seed < 0 ? result.Fruits[i] : result.Seeds[seed];
                list[i].ShowReward(reward.Variety, seed >= 0, reward.Count, result.IsCross);
            }
            list.ResetScroll();
        }

        public void RefreshBalance()
        {
            if (!gameObject.activeSelf || storage == null) return;
            rows = storage.Slots.OrderBy(s => s.Variety.Crop.UnlockLevel)
                .ThenBy(s => s.Variety.Crop.Icon)
                .ThenByDescending(s => s.Variety.Mutations.Count)
                .ThenBy(s => s.Variety.MutationNames, StringComparer.Ordinal)
                .ToArray();
            list.SetCount(rows.Length);
            for (int i = 0; i < rows.Length; i++) list[i].Show(rows[i], isSeed);
            if (rows.Length > 0) Select(Math.Max(0, Array.IndexOf(rows, selected)));
            else selected = null;
        }

        void Select(int index)
        {
            selected = rows[index];
            list.Highlight(index);
            var variety = selected.Variety;
            var crop = variety.Crop;
            icon.SetProduce(variety);
            caption.text = crop.Name;
            mutations.resizeTextMinSize = 11;
            mutations.text = variety.Mutations.Count == 0 ? "Нет" : variety.MutationNames;
            if (isSeed)
            {
                confirm.interactable = field.Available(selected) > 0;
                confirmLabel.text = plantLabel;
                growth.text = FarmHud.FormatGrowthTime(crop.GrowthSeconds);
                fruits.text = variety.FruitYield.ToString();
                seeds.text = variety.SeedYield.ToString();
                chance.text = $"{field.MutationChance(crop)}%";
            }
            else
            {
                quantity.text = selected.Count.ToString();
                price.text = variety.SalePrice.ToString();
            }
        }

        void Confirm()
        {
            gameObject.SetActive(false);
            if (storage != null && selected != null) plant(plot, selected);
        }
    }
}
