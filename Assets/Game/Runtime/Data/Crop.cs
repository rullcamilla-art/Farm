using UnityEngine;

namespace Farm
{
    public enum ProduceIcon
    {
        Carrot, Cabbage, Radish, Tomato, Cucumber, Pumpkin, Corn, Pea,
        Strawberry, Raspberry, Watermelon, Grape, HotPepper, SweetPepper
    }

    [System.Serializable]
    public sealed class CropArt
    {
        public Texture2D poses;
        public float arc, turns;
        public int waves;

        // The 4x4 sheet starts at the lower left. Frames 0-13 form the attack.
        public const int LastAttack = 13, Gold = 14, Projectile = 15;
        public static Rect Frame(int index) => new Rect(index % 4 * .25f, index / 4 * .25f, .25f, .25f);
    }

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
        [SerializeField] CropArt art;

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
            if (icon != ProduceIcon.Carrot && icon != ProduceIcon.Cabbage && !art?.poses)
                throw new System.InvalidOperationException($"Missing battle artwork for {id}.");
            return new CropType(displayName, growthSeconds, seedYield, cropYield,
                mutationChance, icon, mutations ? mutations.Pool : null, seedPrice, fruitPrice,
                art: art?.poses ? art : null);
        }

        void OnValidate() => type = null;
    }
}
