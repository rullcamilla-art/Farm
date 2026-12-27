using UnityEngine;

namespace Farm
{
    public enum ProduceIcon { Carrot, Cabbage }

    [CreateAssetMenu(menuName = "Farm/Crop")]
    public sealed class Crop : ScriptableObject
    {
        [SerializeField] string displayName;
        [SerializeField, Min(0.1f)] float growthSeconds;
        [SerializeField, Min(1)] int seedYield;
        [SerializeField, Min(1)] int cropYield;
        [SerializeField, Range(0, 100)] int mutationChance;
        [SerializeField] MutationTable mutations;
        [SerializeField] CropView model;
        [SerializeField] ProduceIcon icon;

        public string DisplayName => displayName;
        public float GrowthSeconds => growthSeconds;
        public int SeedYield => seedYield;
        public int CropYield => cropYield;
        public CropView Model => model;
        CropType type;
        public CropType Type
        {
            get
            {
                if (mutationChance > 0 && !mutations)
                    throw new System.InvalidOperationException($"Missing mutation table for {name}.");
                return type ??= new CropType(displayName, growthSeconds, seedYield, cropYield,
                    mutationChance, icon, mutations ? mutations.Pool : null);
            }
        }

        void OnValidate() => type = null;
    }
}
