using UnityEngine;

namespace Farm
{
    [CreateAssetMenu(menuName = "Farm/Crop")]
    public sealed class Crop : ScriptableObject
    {
        [SerializeField] string displayName;
        [SerializeField, Min(0.1f)] float growthSeconds;
        [SerializeField, Min(1)] int seedYield;
        [SerializeField, Min(1)] int cropYield;
        [SerializeField] CropView model;

        public string DisplayName => displayName;
        public float GrowthSeconds => growthSeconds;
        public int SeedYield => seedYield;
        public int CropYield => cropYield;
        public CropView Model => model;
    }
}
