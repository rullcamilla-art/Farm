using System;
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
            confirm.onClick.AddListener(Confirm);
            list.Bind(Select);
        }

        public void Show(Storage items, bool showSeeds, int targetPlot = -1)
        {
            confirmLabel.text = plantLabel;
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
            selected = 0;
            RefreshBalance();
            list.ResetScroll();
        }

        public void ShowHarvest(HarvestResult result)
        {
            storage = null;
            title.text = result.IsCross ? "Скрещивание" : "Урожай собран";
            confirmLabel.text = "Хорошо";
            gameObject.SetActive(true);
            int count = result.Fruits.Count + result.Seeds.Count;
            float height = Math.Min(5, count) * 76 - 10;
            panel.sizeDelta = new Vector2(554, 186 + height);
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
            int count = storage.Slots.Count;
            list.SetCount(count);
            for (int i = 0; i < count; i++) list[i].Show(storage.Slots[i], isSeed);
            if (count > 0) Select(Math.Min(selected, count - 1));
        }

        void Select(int index)
        {
            selected = index;
            list.Highlight(index);
            var slot = storage.Slots[index];
            var variety = slot.Variety;
            var crop = variety.Crop;
            icon.SetProduce(crop, variety.IsGolden);
            caption.text = crop.Name;
            mutations.text = variety.Mutations.Count == 0 ? "Нет" : variety.MutationNames;
            if (isSeed)
            {
                growth.text = $"{crop.GrowthSeconds:0.##} сек.";
                fruits.text = variety.FruitYield.ToString();
                seeds.text = crop.SeedYield.ToString();
                chance.text = $"{crop.MutationChance}%";
            }
            else
            {
                quantity.text = slot.Count.ToString();
                price.text = variety.SalePrice.ToString();
            }
        }

        void Confirm()
        {
            gameObject.SetActive(false);
            if (storage != null) plant(plot, storage.Slots[selected]);
        }
    }
}
