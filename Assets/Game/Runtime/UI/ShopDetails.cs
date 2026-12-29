using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Farm
{
    public sealed class ShopDetails : MonoBehaviour
    {
        [SerializeField] Badge icon;
        [SerializeField] Text caption, stock, price, label, description;
        [SerializeField] Button trade;

        public void Bind(UnityEngine.Events.UnityAction onTrade) => trade.onClick.AddListener(onTrade);

        public void ShowSeed(Field field, CropType crop)
        {
            int amount = field.SeedStorage.Slots.FirstOrDefault(s =>
                s.Variety.Crop == crop && s.Variety.Mutations.Count == 0)?.Count ?? 0;
            icon.SetKind(Badge.Kind.Crop);
            icon.SetProduce(crop);
            caption.text = crop.Name;
            description.text = $"Время роста: {crop.GrowthSeconds:0.##} сек.\nПлодов за сбор: {crop.CropYield}";
            Show($"Обычных семян: {amount}", crop.SeedPrice, "Купить", field.CanBuySeed(crop));
        }

        public void ShowFruit(Storage.Slot slot)
        {
            var fruit = slot.Variety;
            icon.SetKind(Badge.Kind.Crop);
            icon.SetProduce(fruit.Crop, fruit.IsGolden);
            caption.text = fruit.Crop.Name;
            description.text = fruit.IsGolden ? "Золотой плод" : "Обычный плод";
            Show($"В хранилище: {slot.Count}", fruit.SalePrice, "Продать", true);
        }

        public void ShowBrush(Field field)
        {
            icon.SetKind(Badge.Kind.Brush);
            caption.text = "Кисточка";
            description.text = "Для скрещивания растений\nодного вида с мутациями";
            Show($"В запасе: {field.Brushes}", Field.BrushPrice, "Купить", field.CanBuyBrush);
        }

        void Show(string quantity, long cost, string action, bool available)
        {
            stock.text = quantity;
            price.text = cost.ToString();
            label.text = action;
            label.color = available ? new Color32(255,244,208,255) : new Color32(85,80,62,255);
            trade.interactable = available;
        }
    }
}
