using UnityEngine;
using UnityEngine.UI;

namespace Farm
{
    public sealed class StorageRow : MonoBehaviour
    {
        [SerializeField] Button button;
        [SerializeField] GameObject seedIcon, fruitIcon, highlight;
        [SerializeField] Text caption, count;

        public void Bind(UnityEngine.Events.UnityAction select) => button.onClick.AddListener(select);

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

        public void ShowProduct(CropType crop)
        {
            button.enabled = true;
            seedIcon.SetActive(false);
            fruitIcon.SetActive(true);
            var icon = fruitIcon.GetComponent<Badge>();
            icon.SetKind(crop == null ? Badge.Kind.Brush : Badge.Kind.Crop);
            if (crop != null) icon.SetProduce(crop);
            caption.fontSize = caption.resizeTextMaxSize = 24;
            caption.text = crop?.Name ?? "Кисточка";
            count.text = "";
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
            caption.resizeTextMaxSize = caption.fontSize;
            caption.text = detail.Length == 0 ? name : $"{name}\n{detail}";
            count.text = $"× {amount}";
            bool showSeed = reward && isSeed;
            seedIcon.SetActive(showSeed);
            fruitIcon.SetActive(!showSeed);
            if (showSeed) return;
            var icon = fruitIcon.GetComponent<Badge>();
            icon.SetKind(Badge.Kind.Crop);
            icon.SetProduce(variety.Crop, variety.IsGolden);
        }
    }
}
