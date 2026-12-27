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

        public void Show(Storage.Slot slot, bool isSeed, bool selected)
        {
            var variety = slot.Variety;
            Display(variety, isSeed, variety.Crop.Name, slot.Count);
            highlight.SetActive(isSeed && selected);
            button.enabled = isSeed;
        }

        public void ShowReward(Variety variety, bool isSeed, int amount)
        {
            Display(variety, isSeed, isSeed ? "Семена" : variety.Crop.Name, amount);
            highlight.SetActive(false);
            button.enabled = false;
        }

        void Display(Variety variety, bool isSeed, string name, int amount)
        {
            string detail = isSeed ? variety.MutationNames : "";
            caption.fontSize = detail.Length == 0 ? 24 : 20;
            caption.resizeTextMaxSize = caption.fontSize;
            caption.text = detail.Length == 0 ? name : $"{name}\n{detail}";
            count.text = $"× {amount}";
            seedIcon.SetActive(isSeed);
            fruitIcon.SetActive(!isSeed);
            if (!isSeed) fruitIcon.GetComponent<Badge>().SetProduce(variety.Crop.Icon);
        }
    }
}
