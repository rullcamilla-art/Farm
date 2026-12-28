using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Farm
{
    public sealed class ShopWindow : MonoBehaviour
    {
        [SerializeField] RectTransform panel;
        [SerializeField] Button buy, sell, close;
        [SerializeField] Text balance, message, empty;
        [SerializeField] ShopRow firstRow;
        readonly List<ShopRow> rows = new();
        Field field;
        Action refreshHud;
        bool buying;

        public void Bind(Field state, Action refresh)
        {
            field = state;
            refreshHud = refresh;
            rows.Add(firstRow);
            buy.onClick.AddListener(() => Show(true));
            sell.onClick.AddListener(() => Show(false));
            close.onClick.AddListener(() => gameObject.SetActive(false));
        }

        public void Open() => Show(field.Harvest == 0 || field.CanBuyBrush || field.Crops.Any(field.CanBuySeed));

        public void Show(bool purchase)
        {
            buying = purchase;
            gameObject.SetActive(true);
            SetTab(buy, buying);
            SetTab(sell, !buying);
            Refresh();
        }

        static void SetTab(Button tab, bool active)
        {
            tab.targetGraphic.color = active ? new Color32(48,88,45,255) : new Color32(230,206,157,255);
            tab.GetComponentInChildren<Text>().color = active ? new Color32(255,244,208,255) : new Color32(80,48,28,255);
        }

        public void Refresh()
        {
            balance.text = field.Coins.ToString();
            var fruits = field.FruitStorage.Slots;
            int count = buying ? field.Crops.Count + 1 : fruits.Count;
            empty.gameObject.SetActive(count == 0);
            float step = ((RectTransform)firstRow.transform).rect.height + 12;
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 206 + step * Math.Max(2, count));
            while (rows.Count < count)
            {
                var row = Instantiate(firstRow, panel);
                row.name = $"Row{rows.Count + 1}";
                ((RectTransform)row.transform).anchoredPosition =
                    ((RectTransform)firstRow.transform).anchoredPosition + Vector2.down * (rows.Count * step);
                rows.Add(row);
            }
            bool affordable = false;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                row.gameObject.SetActive(i < count);
                if (i >= count) continue;
                if (buying && i == field.Crops.Count)
                {
                    affordable |= field.CanBuyBrush;
                    row.ShowBrush(field, BuyBrush);
                }
                else if (buying)
                {
                    var crop = field.Crops[i];
                    int stock = field.SeedStorage.Slots.FirstOrDefault(s =>
                        s.Variety.Crop == crop && s.Variety.Mutations.Count == 0)?.Count ?? 0;
                    bool available = field.CanBuySeed(crop);
                    affordable |= available;
                    row.Show(crop, false, $"Обычных семян: {stock}", crop.SeedPrice,
                        "Купить", available, () => Trade(crop, null));
                }
                else
                {
                    var slot = fruits[i];
                    var fruit = slot.Variety;
                    string kind = fruit.IsGolden ? "Золотые плоды" : "Плоды";
                    row.Show(fruit.Crop, fruit.IsGolden, $"{kind} × {slot.Count}", fruit.SalePrice,
                        "Продать", true, () => Trade(null, slot));
                }
            }
            message.text = buying && !affordable ? "Не хватает монет. Продайте плоды." :
                count == 0 ? "" : buying ? "Цена за штуку" : "Цена за один плод";
        }

        void BuyBrush()
        {
            if (!field.TryBuyBrush()) return;
            refreshHud();
            Refresh();
            message.text = $"Куплена кисточка  •  -{Field.BrushPrice}";
        }

        void Trade(CropType crop, Storage.Slot fruit)
        {
            long before = field.Coins;
            bool success = buying ? field.TryBuySeed(crop) : field.TrySellFruit(fruit);
            refreshHud();
            Refresh();
            if (!success) return;
            message.text = buying ? $"Куплено семя  •  -{before - field.Coins}" :
                $"Плод продан  •  +{field.Coins - before}";
        }
    }
}
