using System;
using UnityEngine;

namespace Farm
{
    [Serializable]
    public sealed class Mutation
    {
        [SerializeField] string id;
        [SerializeField] string displayName;
        [SerializeField, Min(1)] int weight;
        [SerializeField, Range(0, 100)] int inheritanceChance;
        [SerializeField, Min(0)] int extraFruits;
        [SerializeField, Min(1)] int saleMultiplier = 1;
        [SerializeField] Color32 bedColor;

        public string Id => id;
        public string DisplayName => displayName;
        public int Weight => weight;
        public int InheritanceChance => inheritanceChance;
        public int ExtraFruits => extraFruits;
        public int SaleMultiplier => saleMultiplier;
        public Color32 BedColor => bedColor.a == 0 ? DefaultColor(id) : bedColor;

        internal static readonly Color32 Purple = new(185, 87, 255, 255);
        internal static readonly Color32 Gold = new(255, 202, 25, 255);

        // Also used for older tables without a color column and the built-in crop data.
        internal static Color32 DefaultColor(string mutationId)
        {
            if (mutationId == "fertility") return Purple;
            if (mutationId == "gold_rush") return Gold;
            uint hash = 0;
            foreach (char c in mutationId) hash = unchecked(hash * 31 + c);
            return Color.HSVToRGB(hash % 360 / 360f, .8f, 1);
        }

        public Mutation(string id, string displayName, int weight, int inheritanceChance, int extraFruits,
            int saleMultiplier = 1, Color32 bedColor = default)
        {
            this.id = id;
            this.displayName = displayName;
            this.weight = weight;
            this.inheritanceChance = inheritanceChance;
            this.extraFruits = extraFruits;
            this.saleMultiplier = saleMultiplier;
            this.bedColor = bedColor;
        }
    }

    [CreateAssetMenu(menuName = "Farm/Mutation Table")]
    public sealed class MutationTable : ScriptableObject
    {
        [SerializeField] Mutation[] entries;
        MutationPool pool;
        public MutationPool Pool => pool ??= new MutationPool(entries);

        void OnValidate() => pool = null;
    }
}
