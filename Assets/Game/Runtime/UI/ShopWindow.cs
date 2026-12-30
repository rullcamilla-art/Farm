using System;
using System.Collections.Generic;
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
        CropType[] products;
        Action refreshHud;
        readonly Dictionary<Storage.Slot, int> amounts = new();
        bool buying, group;
        int selected;

        public void Bind(Field state, Action refresh)
        {
            field = state;
            refreshHud = refresh;
            list.Bind(Select);
            details.Bind(Trade, ToggleGroup, () => SelectAll(true), () => SelectAll(false));
            buy.onClick.AddListener(() => Show(true));
            sell.onClick.AddListener(() => Show(false));
            close.onClick.AddListener(() => gameObject.SetActive(false));
        }

        int BrushIndex => field.Crops.Count;
        int ClockIndex => BrushIndex + 1;
        int ComposterIndex => ClockIndex + 1;

        public void Open() => Show(field.Harvest == 0 || field.CanBuyClock || field.CanBuyBrush || field.Crops.Any(field.CanBuySeed));
        public void OpenBrush() => Show(true, true);
        public void OpenClock() => ShowCatalog(true, ClockIndex);
        public void OpenComposter() => ShowCatalog(true, ComposterIndex);

        public void Show(bool purchase, bool brush = false) => ShowCatalog(purchase, brush ? BrushIndex : 0);

        void ShowCatalog(bool purchase, int index)
        {
            buying = purchase;
            group = false;
            amounts.Clear();
            products = null;
            selected = index;
            gameObject.SetActive(true);
            SetTab(buy, buying);
            SetTab(sell, !buying);
            Refresh();
            list.ResetScroll(purchase && index >= BrushIndex);
        }

        static void SetTab(Button tab, bool active)
        {
            tab.targetGraphic.color = active ? new Color32(48,88,45,255) : new Color32(230,206,157,255);
            tab.GetComponentInChildren<Text>().color = active ? new Color32(255,244,208,255) : new Color32(80,48,28,255);
        }

        public void Refresh()
        {
            balance.text = field.Coins.ToString();
            if (buying)
            {
                var previous = products != null && selected < products.Length ? products[selected] : null;
                products = field.Crops.OrderBy(c => c.UnlockLevel).ToArray();
                if (previous != null) selected = Array.IndexOf(products, previous);
            }
            var fruits = field.FruitStorage.Slots;
            int count = buying ? ComposterIndex + (field.Composter.Rules == null ? 0 : 1) : fruits.Count;
            empty.gameObject.SetActive(count == 0);
            details.gameObject.SetActive(count > 0);
            details.SetMode(buying, group);
            list.SetCount(count);
            message.text = "";
            for (int i = 0; i < count; i++)
            {
                if (group)
                {
                    var slot = fruits[i];
                    list[i].Show(slot, false);
                    list[i].ShowAmounts(details, slot, value => SetAmount(slot, value));
                    continue;
                }
                list[i].AmountLayout(false);
                if (!buying) list[i].Show(fruits[i], false);
                else if (i == ComposterIndex)
                {
                    var c = field.Composter;
                    string status = c.Next == null ? "Макс." : c.Next.Unlock > field.Level ? $"Ур. {c.Next.Unlock}" :
                        c.Level == 0 ? "" : $"Ур. {c.Level} → {c.Level + 1}";
                    list[i].ShowConsumable("Компостер", Badge.Kind.Composter, status);
                }
                else if (i == ClockIndex) list[i].ShowConsumable("Часы", Badge.Kind.Clock);
                else if (i == BrushIndex) list[i].ShowConsumable("Кисточка", Badge.Kind.Brush);
                else list[i].ShowProduct(products[i], field.Level);
            }
            if (group) RefreshGroup();
            else if (count > 0) Select(Math.Min(selected, count - 1));
        }

        void ToggleGroup()
        {
            group = !group;
            amounts.Clear();
            Refresh();
        }

        void SelectAll(bool select)
        {
            amounts.Clear();
            if (select)
                foreach (var slot in field.FruitStorage.Slots) amounts.Add(slot, slot.Count);
            RefreshGroup();
        }

        void SetAmount(Storage.Slot slot, int value)
        {
            if (value <= 0) amounts.Remove(slot);
            else amounts[slot] = Math.Min(value, slot.Count);
            RefreshGroup();
        }

        void RefreshGroup()
        {
            var fruits = field.FruitStorage.Slots;
            for (int i = 0; i < fruits.Count; i++)
                list[i].SetAmount(amounts.GetValueOrDefault(fruits[i]));
            bool valid = field.TrySaleTotal(amounts, out long total);
            details.ShowGroup(amounts.Values.Sum(), field.Harvest, total, valid);
            message.text = amounts.Count > 0 && !valid ? "Не удалось рассчитать сумму. Уменьшите количество плодов." : "";
        }

        void Select(int index)
        {
            selected = index;
            if (group)
            {
                var slot = field.FruitStorage.Slots[index];
                SetAmount(slot, amounts.ContainsKey(slot) ? 0 : 1);
                return;
            }
            list.Highlight(index);
            message.text = "";
            if (!buying)
            {
                details.ShowFruit(field.FruitStorage.Slots[index]);
                return;
            }
            long price;
            if (index == ComposterIndex)
            {
                var c = field.Composter;
                details.ShowComposter(field);
                if (c.Next == null) return;
                if (field.Level < c.Next.Unlock)
                {
                    message.text = $"Нужен уровень фермы {c.Next.Unlock}. Собирайте урожай, чтобы получить опыт.";
                    return;
                }
                price = c.Next.Price;
            }
            else if (index == ClockIndex)
            {
                details.ShowClock(field);
                price = Field.ClockPrice;
            }
            else if (index == BrushIndex)
            {
                details.ShowBrush(field);
                price = Field.BrushPrice;
            }
            else
            {
                var crop = products[index];
                details.ShowSeed(field, crop);
                if (field.Level < crop.UnlockLevel)
                {
                    message.text = "Собирайте урожай, чтобы повысить уровень фермы.";
                    return;
                }
                price = crop.SeedPrice;
            }
            if (field.Coins < price)
                message.text = "Не хватает монет. Продайте плоды.";
        }

        void Trade()
        {
            if (group)
            {
                long coins = field.Coins;
                if (!field.TrySellFruits(amounts)) { RefreshGroup(); return; }
                int sold = amounts.Values.Sum();
                amounts.Clear();
                refreshHud();
                Refresh();
                message.text = $"Продано плодов: {sold}  •  +{field.Coins - coins}";
                return;
            }
            bool brush = buying && selected == BrushIndex;
            bool clock = buying && selected == ClockIndex;
            bool composter = buying && selected == ComposterIndex;
            long before = field.Coins;
            bool success = !buying ? field.TrySellFruit(field.FruitStorage.Slots[selected]) :
                composter ? field.TryBuyComposter() : clock ? field.TryBuyClock() :
                brush ? field.TryBuyBrush() : field.TryBuySeed(products[selected]);
            refreshHud();
            Refresh();
            if (!success) return;
            message.text = !buying ? $"Плод продан  •  +{field.Coins - before}" :
                composter ? $"Компостер на ферме  ·  Ур. {field.Composter.Level}  ·  -{before - field.Coins}" :
                clock ? $"Куплены часы  •  -{Field.ClockPrice}" :
                brush ? $"Куплена кисточка  •  -{Field.BrushPrice}" : $"Куплено семя  •  -{before - field.Coins}";
        }
    }
}
