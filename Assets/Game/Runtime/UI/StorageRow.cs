using UnityEngine;
using UnityEngine.UI;

namespace Farm
{
    public sealed class StorageRow : MonoBehaviour
    {
        [SerializeField] Button button;
        [SerializeField] GameObject seedIcon, fruitIcon, highlight;
        [SerializeField] Text caption, count;
        Button minus, plus, all;
        System.Action<int> setAmount;
        int amount, available;
        internal bool CanIncrease => amount < available;

        public void Bind(UnityEngine.Events.UnityAction select)
        {
            button.onClick.AddListener(select);
            // CatalogList grows by cloning its first row, including any existing controls.
            if (button.transform.Find("Minus")) BindAmounts();
        }

        void BindAmounts()
        {
            minus = button.transform.Find("Minus").GetComponent<Button>();
            plus = button.transform.Find("Plus").GetComponent<Button>();
            all = button.transform.Find("All").GetComponent<Button>();
            minus.onClick.AddListener(() => setAmount(amount - 1));
            plus.onClick.AddListener(() => setAmount(amount + 1));
            all.onClick.AddListener(() => setAmount(available));
        }

        public void ShowAmounts(ShopDetails details, Storage.Slot slot, System.Action<int> change)
        {
            var fruit = slot.Variety;
            string price = fruit.IsGolden ? $"Золотой · {fruit.SalePrice} мон." : $"{fruit.SalePrice} мон. за шт.";
            ShowAmounts(details, $"{fruit.Crop.Name}\n{price}", change);
            available = slot.Count;
        }

        internal void ShowPurchase(ShopDetails details, int price, System.Action<int> change) =>
            ShowAmounts(details, $"{caption.text}\n{price} мон. за шт.", change);

        void ShowAmounts(ShopDetails details, string description, System.Action<int> change)
        {
            if (!minus)
            {
                details.Option(button.transform, "Minus", "-", 28, 31, 40);
                details.Option(button.transform, "Plus", "+", 143, 31, 40);
                details.Option(button.transform, "All", "Все", 198, 31, 59);
                BindAmounts();
            }
            AmountLayout(true);
            setAmount = change;
            caption.fontSize = caption.resizeTextMaxSize = 18;
            caption.text = description;
        }

        internal void SetPurchaseAmount(int value, int maximum)
        {
            available = maximum;
            SetAmount(value, true);
        }

        public void SetAmount(int value, bool buying = false)
        {
            amount = value;
            count.text = buying ? amount.ToString() : $"{amount}/{available}";
            minus.interactable = amount > 0;
            plus.interactable = all.interactable = amount < available;
            SetSelected(amount > 0);
        }

        public void AmountLayout(bool group)
        {
            if (!minus) return;
            minus.gameObject.SetActive(group);
            plus.gameObject.SetActive(group);
            all.gameObject.SetActive(group);
            caption.rectTransform.anchoredPosition = new Vector2(group ? -82 : -18, 0);
            caption.rectTransform.sizeDelta = new Vector2(group ? 166 : 294, 62);
            count.rectTransform.anchoredPosition = new Vector2(group ? 85 : 169, 0);
            count.rectTransform.sizeDelta = new Vector2(group ? 72 : 94, 62);
            count.alignment = group ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight;
            count.fontSize = count.resizeTextMaxSize = group ? 20 : 25;
        }

        public void SetSelected(bool selected)
        {
            highlight.SetActive(selected);
            button.targetGraphic.color = selected ? new Color32(224, 240, 197, 255) : new Color32(255, 252, 235, 255);
        }

        public void Show(Storage.Slot slot, bool isSeed)
        {
            var variety = slot.Variety;
            Display(variety, isSeed, variety.Crop.Name, slot.Count, false);
        }

        public void ShowProduct(CropType crop, int level)
        {
            ShowProductIcon(crop.Name, Badge.Kind.Crop).SetProduce(crop);
            if (level < crop.UnlockLevel) count.text = $"Ур. {crop.UnlockLevel}";
        }

        public void ShowConsumable(string name, Badge.Kind kind, string status = "")
        {
            ShowProductIcon(name, kind);
            count.text = status;
        }

        Badge ShowProductIcon(string name, Badge.Kind kind)
        {
            button.enabled = true;
            seedIcon.SetActive(false);
            fruitIcon.SetActive(true);
            var icon = fruitIcon.GetComponent<Badge>();
            icon.SetKind(kind);
            caption.fontSize = caption.resizeTextMaxSize = 24;
            caption.text = name;
            count.text = "";
            return icon;
        }

        public void ShowReward(Variety variety, bool isSeed, int amount, bool crossed)
        {
            string seedLabel = crossed ? $"Семена · {variety.Crop.Name}" : "Семена";
            Display(variety, isSeed, isSeed ? seedLabel : variety.Crop.Name, amount, true);
            SetSelected(false);
            button.enabled = false;
        }

        void Display(Variety variety, bool isSeed, string name, int amount, bool reward)
        {
            button.enabled = true;
            string detail = isSeed ? variety.MutationNames : variety.IsGolden ? "Золотой плод" : "";
            caption.fontSize = detail.Length == 0 ? 24 : isSeed && variety.Mutations.Count > 1 ? 15 : 20;
            caption.resizeTextMinSize = 11;
            caption.resizeTextMaxSize = caption.fontSize;
            caption.text = detail.Length == 0 ? name : $"{name}\n{detail}";
            count.text = $"× {amount}";
            bool showSeed = reward && isSeed;
            seedIcon.SetActive(showSeed);
            fruitIcon.SetActive(!showSeed);
            if (showSeed)
            {
                seedIcon.GetComponent<Badge>().SetSeed(variety);
                return;
            }
            var icon = fruitIcon.GetComponent<Badge>();
            icon.SetKind(Badge.Kind.Crop);
            icon.SetProduce(variety);
        }
    }
}
