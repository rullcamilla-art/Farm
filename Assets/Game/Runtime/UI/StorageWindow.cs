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

        public void ShowHarvest(HarvestResult result, string unlocked = "")
        {
            storage = null;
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
            float space = result.ExperienceGained == 0 ? 0 : unlocked.Length > 0 ? 64 : 36;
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
                int available = field.Available(selected);
                confirm.interactable = available > 0;
                confirmLabel.text = available == 0 ? "В мешочке турнира" : plantLabel;
                if (available < selected.Count)
                {
                    caption.resizeTextMaxSize = caption.fontSize;
                    caption.resizeTextMinSize = 12;
                    caption.resizeTextForBestFit = true;
                    caption.text += $" · доступно {available} из {selected.Count}";
                }
                growth.text = FarmHud.FormatGrowthTime(crop.GrowthSeconds);
                fruits.text = variety.FruitYield.ToString();
                seeds.text = variety.SeedYield.ToString();
                chance.text = $"{crop.MutationChance}%";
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
