using UnityEngine;
using UnityEngine.UI;

namespace Farm
{
    public sealed class FarmHud : MonoBehaviour
    {
        [SerializeField] Text seeds;
        [SerializeField] Text harvest;
        [SerializeField] Text hint;
        [SerializeField] Text cropName;

        public void Refresh(Field field, Crop crop)
        {
            seeds.text = field.Seeds.ToString();
            harvest.text = field.Harvest.ToString();
            cropName.text = crop.DisplayName;
        }

        public void Guide(Field field, int hovered, double now)
        {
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
