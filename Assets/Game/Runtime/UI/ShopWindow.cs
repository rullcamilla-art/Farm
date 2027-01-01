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
        Purchase order;
        bool buying, group;
        int selected;
        internal RectTransform CloseTarget => (RectTransform)close.transform;
        internal RectTransform SaleTarget => buying ? (RectTransform)sell.transform : details.TradeTarget;
        internal RectTransform PurchaseTarget(ProduceIcon icon)
        {
            if (!buying) return (RectTransform)buy.transform;
            if (products == null) return null;
            int index = Array.FindIndex(products, crop => crop.Icon == icon);
            return index == selected ? details.TradeTarget : list.VisibleRow(index);
        }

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
            // A balance reload may change prices, unlocks and catalog order.
            order = new Purchase();
            if (buying)
            {
                var previous = products != null && selected < products.Length ? products[selected] : null;
                products = field.Crops.OrderBy(c => c.UnlockLevel).ToArray();
                if (previous != null) selected = Array.IndexOf(products, previous);
            }
            var fruits = field.FruitStorage.Slots;
            int count = buying ? ComposterIndex + (group || field.Composter.Rules == null ? 0 : 1) : fruits.Count;
            empty.gameObject.SetActive(count == 0);
            details.gameObject.SetActive(count > 0);
            details.SetMode(buying, group);
            list.SetCount(count);
            message.text = "";
            for (int i = 0; i < count; i++)
            {
                if (group && !buying)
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
                if (group && Unlocked(i))
                {
                    int index = i;
                    list[i].ShowPurchase(details, UnitPrice(i), value => SetPurchaseAmount(index, value));
                }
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
            if (buying)
            {
                order = new Purchase();
                RefreshPurchase();
                return;
            }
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
            if (buying) { RefreshPurchase(); return; }
            var fruits = field.FruitStorage.Slots;
            for (int i = 0; i < fruits.Count; i++)
                list[i].SetAmount(amounts.GetValueOrDefault(fruits[i]));
            bool valid = field.TrySaleTotal(amounts, out long total);
            details.ShowGroup(amounts.Values.Sum(), field.Harvest, total, valid);
            message.text = amounts.Count > 0 && !valid ? "Не удалось рассчитать сумму. Уменьшите количество плодов." : "";
        }

        bool Unlocked(int index) => index >= BrushIndex || products[index].UnlockLevel <= field.Level;

        int UnitPrice(int index) => index == ClockIndex ? field.ShopPrice(Field.ClockPrice) :
            index == BrushIndex ? field.ShopPrice(Field.BrushPrice) : field.ShopPrice(products[index].SeedPrice);

        int PurchaseAmount(int index) => index == ClockIndex ? order.Clocks :
            index == BrushIndex ? order.Brushes : order.Seeds.GetValueOrDefault(products[index]);

        void SetPurchaseAmount(int index, int value)
        {
            if (!Unlocked(index)) return;
            if (index == ClockIndex) order.Clocks = value;
            else if (index == BrushIndex) order.Brushes = value;
            else if (value == 0) order.Seeds.Remove(products[index]);
            else order.Seeds[products[index]] = value;
            RefreshPurchase();
        }

        void RefreshPurchase()
        {
            bool valid = field.TryPurchaseTotal(order, out long total);
            long remaining = field.Coins - total;
            long seedSpace = int.MaxValue - field.Seeds - order.SeedCount;
            for (int i = 0; i <= ClockIndex; i++)
            {
                if (!Unlocked(i)) { list[i].SetSelected(false); continue; }
                int amount = PurchaseAmount(i);
                long capacity = i == ClockIndex ? int.MaxValue - field.Clocks :
                    i == BrushIndex ? int.MaxValue - field.Brushes : seedSpace + amount;
                long extra = Math.Max(0, remaining) / UnitPrice(i);
                list[i].SetPurchaseAmount(amount, (int)Math.Min(capacity, amount + extra));
            }
            details.ShowPurchase(order.Count, total, valid);
            message.text = remaining < 0 || field.Coins == 0 ? "Не хватает монет. Продайте плоды." :
                $"После покупки останется монет: {remaining}";
        }

        void Select(int index)
        {
            if (group && buying)
            {
                if (Unlocked(index) && (PurchaseAmount(index) > 0 || list[index].CanIncrease))
                    SetPurchaseAmount(index, PurchaseAmount(index) > 0 ? 0 : 1);
                return;
            }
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
                price = field.ShopPrice(c.Next.Price);
            }
            else if (index == ClockIndex)
            {
                details.ShowClock(field);
                price = field.ShopPrice(Field.ClockPrice);
            }
            else if (index == BrushIndex)
            {
                details.ShowBrush(field);
                price = field.ShopPrice(Field.BrushPrice);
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
                price = field.ShopPrice(crop.SeedPrice);
            }
            if (field.Coins < price)
                message.text = "Не хватает монет. Продайте плоды.";
            else if (field.CurrentLeague?.Discount > 0)
                message.text = $"Скидка лиги {field.CurrentLeague.Discount}% учтена в цене.";
        }

        void Trade()
        {
            if (group)
            {
                long coins = field.Coins;
                if (buying)
                {
                    if (!field.TryBuy(order)) { RefreshPurchase(); return; }
                    long bought = order.Count;
                    refreshHud();
                    Refresh();
                    message.text = $"Куплено товаров: {bought}  •  -{coins - field.Coins}";
                    return;
                }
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
                clock ? $"Куплены часы  •  -{field.ShopPrice(Field.ClockPrice)}" :
                brush ? $"Куплена кисточка  •  -{field.ShopPrice(Field.BrushPrice)}" : $"Куплено семя  •  -{before - field.Coins}";
        }
    }
}
