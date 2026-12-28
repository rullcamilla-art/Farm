using UnityEngine;
using UnityEngine.UI;

namespace Farm
{
    public sealed class ShopRow : MonoBehaviour
    {
        [SerializeField] Badge icon;
        [SerializeField] Text caption, stock, price, label;
        [SerializeField] Button trade;

        public void Show(CropType crop, bool golden, string quantity, long cost,
            string action, bool available, UnityEngine.Events.UnityAction onTrade)
        {
            icon.SetKind(Badge.Kind.Crop);
            icon.SetProduce(crop.Icon, golden);
            caption.text = crop.Name;
            Bind(quantity, cost, action, available, onTrade);
        }

        public void ShowBrush(Field field, UnityEngine.Events.UnityAction onTrade)
        {
            icon.SetKind(Badge.Kind.Brush);
            caption.text = "Кисточка";
            Bind($"В запасе: {field.Brushes}", Field.BrushPrice, "Купить", field.CanBuyBrush, onTrade);
        }

        void Bind(string quantity, long cost, string action, bool available, UnityEngine.Events.UnityAction onTrade)
        {
            stock.text = quantity;
            price.text = cost.ToString();
            label.text = action;
            label.color = available ? new Color32(255,244,208,255) : new Color32(85,80,62,255);
            trade.interactable = available;
            trade.onClick.RemoveAllListeners();
            trade.onClick.AddListener(onTrade);
        }
    }
}
