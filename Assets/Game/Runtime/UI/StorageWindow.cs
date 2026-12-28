using System;
using UnityEngine;
using UnityEngine.UI;

namespace Farm
{
    public sealed class StorageWindow : MonoBehaviour
    {
        [SerializeField] RectTransform panel;
        [SerializeField] Text title, empty, page;
        [SerializeField] Button close, previous, next, confirm;
        [SerializeField] StorageRow[] rows;
        [SerializeField] RectTransform details;
        [SerializeField] Text growth, fruits, seeds, chance, mutations;

        Action<int, Storage.Slot> plant;
        Storage storage;
        HarvestResult harvest;
        Text confirmLabel;
        string plantLabel;
        bool isSeed;
        int plot, selected;

        public void Bind(Action<int, Storage.Slot> onPlant)
        {
            plant = onPlant;
            confirmLabel = confirm.GetComponentInChildren<Text>(true);
            plantLabel = confirmLabel.text;
            close.onClick.AddListener(() => gameObject.SetActive(false));
            previous.onClick.AddListener(() => Select((selected / rows.Length - 1) * rows.Length));
            next.onClick.AddListener(() => Select((selected / rows.Length + 1) * rows.Length));
            confirm.onClick.AddListener(Confirm);
            for (int i = 0; i < rows.Length; i++)
            {
                int row = i;
                rows[i].Bind(() => Select(selected / rows.Length * rows.Length + row));
            }
        }

        public void Show(Storage items, bool showSeeds, int targetPlot = -1)
        {
            confirmLabel.text = plantLabel;
            harvest = null;
            storage = items;
            isSeed = showSeeds;
            plot = targetPlot;
            title.text = isSeed ? "Хранилище семян" : "Хранилище плодов";
            empty.text = isSeed ? "Семена появятся после сбора урожая." : "Здесь появятся собранные плоды.";
            gameObject.SetActive(true);
            Select(0);
        }

        public void ShowHarvest(HarvestResult result)
        {
            harvest = result;
            storage = null;
            title.text = result.IsCross ? "Скрещивание" : "Урожай собран";
            confirmLabel.text = "Хорошо";
            gameObject.SetActive(true);
            Select(0);
        }

        public void RefreshBalance()
        {
            if (gameObject.activeSelf && storage != null) Select(selected);
        }

        void Select(int index)
        {
            selected = index;
            int total = harvest != null ? harvest.Fruits.Count + harvest.Seeds.Count : storage.Slots.Count;
            int first = index / rows.Length * rows.Length;
            int count = Math.Min(rows.Length, total - first);
            bool showDetails = harvest == null && isSeed && count > 0;
            Layout(count, total > rows.Length, showDetails, harvest != null || (showDetails && plot >= 0));
            previous.interactable = first > 0;
            next.interactable = first + count < total;
            page.text = $"{first / rows.Length + 1} / {(total + rows.Length - 1) / rows.Length}";

            for (int i = 0; i < count; i++)
            {
                int item = first + i;
                if (harvest == null)
                    rows[i].Show(storage.Slots[item], isSeed, item == index);
                else
                {
                    int seed = item - harvest.Fruits.Count;
                    var reward = seed < 0 ? harvest.Fruits[item] : harvest.Seeds[seed];
                    rows[i].ShowReward(reward.Variety, seed >= 0, reward.Count, harvest.IsCross);
                }
            }

            if (!showDetails) return;
            var variety = storage.Slots[index].Variety;
            var crop = variety.Crop;
            growth.text = $"{crop.GrowthSeconds:0.##} сек.";
            fruits.text = variety.FruitYield.ToString();
            seeds.text = crop.SeedYield.ToString();
            chance.text = $"{crop.MutationChance}%";
            mutations.text = variety.Mutations.Count == 0 ? "Нет" : variety.MutationNames;
        }

        void Layout(int count, bool paging, bool showDetails, bool showConfirm)
        {
            empty.gameObject.SetActive(count == 0);
            for (int i = 0; i < rows.Length; i++)
                rows[i].gameObject.SetActive(i < count);
            previous.gameObject.SetActive(paging);
            next.gameObject.SetActive(paging);
            page.gameObject.SetActive(paging);
            details.gameObject.SetActive(showDetails);
            confirm.gameObject.SetActive(showConfirm);
            float listHeight = 88 + Math.Max(1, count) * 76;
            details.anchoredPosition = new Vector2(0, -listHeight);
            float height = listHeight + 20 + (showDetails ? 164 : 0) + (showConfirm ? 64 : 0);
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }

        void Confirm()
        {
            gameObject.SetActive(false);
            if (storage != null) plant(plot, storage.Slots[selected]);
        }
    }
}
