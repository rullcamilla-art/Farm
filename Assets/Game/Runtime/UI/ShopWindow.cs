using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Farm
{
    public sealed class ShopWindow : MonoBehaviour
    {
        [SerializeField] Button buy, sell, close;
        [SerializeField] Text balance, message, empty;
        [SerializeField] CatalogList list;
        [SerializeField] ShopDetails details;
        Field field;
        Action refreshHud;
        bool buying;
        int selected;

        public void Bind(Field state, Action refresh)
        {
            field = state;
            refreshHud = refresh;
            list.Bind(Select);
            details.Bind(Trade);
            buy.onClick.AddListener(() => Show(true));
            sell.onClick.AddListener(() => Show(false));
            close.onClick.AddListener(() => gameObject.SetActive(false));
        }

        public void Open() => Show(field.Harvest == 0 || field.CanBuyBrush || field.Crops.Any(field.CanBuySeed));
        public void OpenBrush() => Show(true, true);

        public void Show(bool purchase, bool brush = false)
        {
            buying = purchase;
            selected = brush ? field.Crops.Count : 0;
            gameObject.SetActive(true);
            SetTab(buy, buying);
            SetTab(sell, !buying);
            Refresh();
            list.ResetScroll(brush);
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
            details.gameObject.SetActive(count > 0);
            list.SetCount(count);
            message.text = "";
            for (int i = 0; i < count; i++)
            {
                if (buying) list[i].ShowProduct(i == field.Crops.Count ? null : field.Crops[i]);
                else list[i].Show(fruits[i], false);
            }
            if (count > 0) Select(Math.Min(selected, count - 1));
        }

        void Select(int index)
        {
            selected = index;
            list.Highlight(index);
            message.text = "";
            if (!buying)
            {
                details.ShowFruit(field.FruitStorage.Slots[index]);
                return;
            }
            if (index == field.Crops.Count) details.ShowBrush(field);
            else details.ShowSeed(field, field.Crops[index]);
            if (!field.CanBuyBrush && !field.Crops.Any(field.CanBuySeed))
                message.text = "Не хватает монет. Продайте плоды.";
        }

        void Trade()
        {
            bool brush = buying && selected == field.Crops.Count;
            long before = field.Coins;
            bool success = !buying ? field.TrySellFruit(field.FruitStorage.Slots[selected]) :
                brush ? field.TryBuyBrush() : field.TryBuySeed(field.Crops[selected]);
            refreshHud();
            Refresh();
            if (!success) return;
            message.text = !buying ? $"Плод продан  •  +{field.Coins - before}" :
                brush ? $"Куплена кисточка  •  -{Field.BrushPrice}" : $"Куплено семя  •  -{before - field.Coins}";
        }
    }
}
