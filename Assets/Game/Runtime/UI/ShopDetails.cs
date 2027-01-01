using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Farm
{
    public sealed class ShopDetails : MonoBehaviour
    {
        [SerializeField] Badge icon;
        [SerializeField] Text caption, stock, price, label, description;
        [SerializeField] Button trade;
        internal RectTransform TradeTarget => trade.interactable ? (RectTransform)trade.transform : null;

        Button mode, all, clear;
        Text unit;
        RectTransform coin;

        public void Bind(UnityAction onTrade, UnityAction toggle, UnityAction selectAll, UnityAction reset)
        {
            unit = transform.Find("Unit").GetComponent<Text>();
            coin = (RectTransform)transform.Find("Coin");
            mode = Option(transform, "Group", "Выбрать несколько", 0, 204, 306);
            all = Option(transform, "SelectAll", "Выбрать все", -79, 151, 148);
            clear = Option(transform, "Clear", "Сбросить", 79, 151, 148);
            mode.onClick.AddListener(toggle);
            all.onClick.AddListener(selectAll);
            clear.onClick.AddListener(reset);
            trade.onClick.AddListener(onTrade);
        }

        internal Button Option(Transform parent, string name, string text, float x, float y, float width)
        {
            var button = Instantiate(trade, parent);
            button.name = name;
            button.interactable = true;
            button.targetGraphic.color = new Color32(241, 213, 149, 255);
            var rect = (RectTransform)button.transform;
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, 42);
            var title = button.GetComponentInChildren<Text>(true);
            title.rectTransform.sizeDelta = new Vector2(width - 8, 40);
            title.color = new Color32(80, 48, 28, 255);
            title.fontSize = title.resizeTextMaxSize = width < 50 ? 26 : 19;
            title.text = text;
            return button;
        }

        public void SetMode(bool buying, bool group)
        {
            mode.GetComponentInChildren<Text>(true).text = group ? "По одному" : "Выбрать несколько";
            all.gameObject.SetActive(group && !buying);
            clear.gameObject.SetActive(group);
            ((RectTransform)clear.transform).anchoredPosition = new Vector2(buying ? 0 : 79, -151);
            icon.gameObject.SetActive(!group);
            icon.rectTransform.localScale = Vector3.one * (buying ? 1f : 1.55f);
            icon.rectTransform.anchoredPosition = new Vector2(0, buying ? -9 : -18);
            description.gameObject.SetActive(buying && !group);
            description.rectTransform.anchoredPosition = new Vector2(0, -126);
            caption.rectTransform.anchoredPosition = new Vector2(0, group ? -22 : buying ? -61 : -104);
            stock.rectTransform.anchoredPosition = new Vector2(0, group ? -74 : buying ? -98 : -142);
            unit.text = group ? "Итого" : "Цена за штуку";
        }

        public void ShowGroup(int amount, int available, long total, bool valid)
        {
            caption.text = "Групповая продажа";
            all.interactable = amount < available;
            clear.interactable = amount > 0;
            Show($"Выбрано {amount} из {available}", total, "Продать выбранное", valid);
        }

        internal void ShowPurchase(long amount, long total, bool valid)
        {
            caption.text = "Групповая покупка";
            clear.interactable = amount > 0;
            Show($"Выбрано товаров: {amount}", total, "Купить выбранное", valid);
        }

        public void ShowSeed(Field field, CropType crop)
        {
            unit.text = "Цена за штуку";
            int amount = field.SeedStorage.Slots.FirstOrDefault(s =>
                s.Variety.Crop == crop && s.Variety.Mutations.Count == 0)?.Count ?? 0;
            icon.SetKind(Badge.Kind.Crop);
            icon.SetProduce(crop);
            caption.text = crop.Name;
            description.text = $"Рост {FarmHud.FormatGrowthTime(crop.GrowthSeconds)}  ·  Плодов {crop.CropYield}\n+{crop.HarvestExperience} опыта за сбор";
            string action = field.Level < crop.UnlockLevel ? $"С уровня {crop.UnlockLevel}" : "Купить";
            Show($"Обычных семян: {amount}", field.ShopPrice(crop.SeedPrice), action, field.CanBuySeed(crop));
        }

        public void ShowFruit(Storage.Slot slot)
        {
            var fruit = slot.Variety;
            icon.SetKind(Badge.Kind.Crop);
            icon.SetProduce(fruit);
            caption.text = fruit.Crop.Name;
            string kind = fruit.IsGolden ? "Золотой плод" : "Обычный плод";
            Show($"{kind}  ·  В запасе {slot.Count}", fruit.SalePrice, "Продать", true);
        }

        public void ShowBrush(Field field)
        {
            unit.text = "Цена за штуку";
            icon.SetKind(Badge.Kind.Brush);
            caption.text = "Кисточка";
            description.text = "Для скрещивания растений\nодного вида с мутациями";
            Show($"В запасе: {field.Brushes}", field.ShopPrice(Field.BrushPrice), "Купить", field.CanBuyBrush);
        }

        public void ShowComposter(Field field)
        {
            var c = field.Composter;
            var tier = c.Next ?? c.Current;
            icon.SetKind(Badge.Kind.Composter);
            caption.text = "Компостер";
            description.text = $"Вес для старта: {tier.Capacity}\n" +
                (tier.AllPlots ? "Одна порция на все грядки" : "Одна порция на одну грядку");
            string action = c.Next == null ? "Макс. уровень" : field.Level < tier.Unlock ? $"С уровня {tier.Unlock}" :
                c.Level == 0 ? "Купить" : $"Улучшить до ур. {c.Level + 1}";
            Show($"Отсеков {tier.Slots}  ·  Цикл {FarmHud.FormatGrowthTime(tier.Seconds)}",
                field.ShopPrice(tier.Price), action, c.CanBuy);
            unit.text = c.Next == null ? "Уже куплен" : c.Level == 0 ? "Цена" : "Улучшение";
            if (c.Next == null) price.text = "";
            coin.gameObject.SetActive(c.Next != null);
        }

        public void ShowClock(Field field)
        {
            unit.text = "Цена за штуку";
            icon.SetKind(Badge.Kind.Clock);
            caption.text = "Часы";
            description.text = $"Сокращают время роста\nодного растения на {Field.ClockMinutes} мин";
            Show($"В запасе: {field.Clocks}", field.ShopPrice(Field.ClockPrice), "Купить", field.CanBuyClock);
        }

        void Show(string quantity, long cost, string action, bool available)
        {
            stock.text = quantity;
            coin.gameObject.SetActive(true);
            price.text = cost.ToString();
            float extra = Mathf.Clamp((price.text.Length - 5) * 14, 0, 94);
            unit.rectTransform.sizeDelta = new Vector2(174 - extra, 42);
            unit.rectTransform.anchoredPosition = new Vector2(-65 - extra/2, -246);
            price.rectTransform.anchoredPosition = new Vector2(119 - extra/2, -246);
            price.rectTransform.sizeDelta = new Vector2(74 + extra, 42);
            coin.anchoredPosition = new Vector2(58 - extra, -252);
            label.text = action;
            label.color = available ? new Color32(255,244,208,255) : new Color32(85,80,62,255);
            trade.interactable = available;
        }
    }
}
