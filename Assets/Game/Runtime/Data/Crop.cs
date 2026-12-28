using UnityEngine;

namespace Farm
{
    public enum ProduceIcon { Carrot, Cabbage }

    [CreateAssetMenu(menuName = "Farm/Crop")]
    public sealed class Crop : ScriptableObject
    {
        [SerializeField] string id;
        [SerializeField] string displayName;
        [Header("Резерв на случай ошибки в таблицах")]
        [SerializeField, Min(0.1f)] float growthSeconds;
        [SerializeField, Min(1)] int seedYield;
        [SerializeField, Min(1)] int cropYield;
        [SerializeField, Range(0, 100)] int mutationChance;
        [SerializeField, Min(1)] int seedPrice;
        [SerializeField, Min(1)] int fruitPrice;
        [SerializeField] MutationTable mutations;
        [Header("Внешний вид")]
        [SerializeField] CropView model;
        [SerializeField] ProduceIcon icon;

        public string Id => id;
        public string DisplayName => displayName;
        public float GrowthSeconds => growthSeconds;
        public int SeedYield => seedYield;
        public int CropYield => cropYield;
        public CropView Model => model;
        CropType type;
        public CropType Type => type ??= CreateType();

        public CropType CreateType()
        {
            if (mutationChance > 0 && !mutations)
                throw new System.InvalidOperationException($"Missing mutation table for {name}.");
            return new CropType(displayName, growthSeconds, seedYield, cropYield,
                mutationChance, icon, mutations ? mutations.Pool : null, seedPrice, fruitPrice);
        }

        void OnValidate() => type = null;
    }
}
