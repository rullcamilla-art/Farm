using UnityEngine;
using UnityEngine.UI;

namespace Farm
{
    public sealed class FarmHud : MonoBehaviour
    {
        [SerializeField] Text seeds;
        [SerializeField] Text harvest;
        [SerializeField] Text hint;
        [SerializeField] Button openSeeds;
        [SerializeField] Button openFruits;
        [SerializeField] StorageWindow storage;
        Field state;

        public void Bind(Field field, System.Action<int, Storage.Slot> plant)
        {
            state = field;
            storage.Bind(plant);
            openSeeds.onClick.AddListener(() => storage.Show(state.SeedStorage, true));
            openFruits.onClick.AddListener(() => storage.Show(state.FruitStorage, false));
            Refresh();
        }

        public void Refresh()
        {
            seeds.text = state.Seeds.ToString();
            harvest.text = state.Harvest.ToString();
        }

        public void ChooseSeed(int plot) => storage.Show(state.SeedStorage, true, plot);
        public void ShowHarvest(HarvestResult result) => storage.ShowHarvest(result);
        public void CloseStorage() => storage.gameObject.SetActive(false);

        public bool BlocksField(Vector2 position) => storage.gameObject.activeSelf ||
            RectTransformUtility.RectangleContainsScreenPoint(openSeeds.targetGraphic.rectTransform, position) ||
            RectTransformUtility.RectangleContainsScreenPoint(openFruits.targetGraphic.rectTransform, position);

        public void Guide(Field field, int hovered, double now)
        {
            hint.transform.parent.gameObject.SetActive(!storage.gameObject.activeSelf);
            if (storage.gameObject.activeSelf) return;
            if (hovered >= 0 && !field.IsEmpty(hovered))
            {
                hint.text = field.Progress(hovered, now) >= 1 ? "Нажмите, чтобы собрать урожай" : "Урожай ещё растёт";
                return;
            }
            if (field.Seeds > 0)
            {
                for (int i = 0; i < field.Count; i++)
                    if (field.IsEmpty(i))
                    {
                        hint.text = "Нажмите на грядку, чтобы посадить";
                        return;
                    }
            }
            for (int i = 0; i < field.Count; i++)
                if (field.Progress(i, now) >= 1)
                {
                    hint.text = "Нажмите на растение, чтобы собрать";
                    return;
                }
            hint.text = "Дождитесь созревания";
        }
    }
}
