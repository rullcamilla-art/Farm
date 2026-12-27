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

        public string Id => id;
        public string DisplayName => displayName;
        public int Weight => weight;
        public int InheritanceChance => inheritanceChance;
        public int ExtraFruits => extraFruits;

        public Mutation(string id, string displayName, int weight, int inheritanceChance, int extraFruits)
        {
            this.id = id;
            this.displayName = displayName;
            this.weight = weight;
            this.inheritanceChance = inheritanceChance;
            this.extraFruits = extraFruits;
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
