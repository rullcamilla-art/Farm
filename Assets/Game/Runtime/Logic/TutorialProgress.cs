using System;

namespace Farm
{
    [Flags]
    internal enum TutorialProgress
    {
        None = 0,
        Started = 1 << 0,
        CarrotPlanted = 1 << 1,
        FruitSold = 1 << 2,
        PeaBought = 1 << 3,
        PeaPlanted = 1 << 4,
        IntroComplete = 1 << 5,
        Skipped = 1 << 6,
        Mutation = 1 << 7,
        Crossing = 1 << 8,
        BattleStorage = 1 << 9,
        Packing = 1 << 10,
        Planning = 1 << 11,
        BattleShop = 1 << 12,
        ComposterUnlocked = 1 << 13,
        ComposterOwned = 1 << 14,
        Guided = 1 << 15,
        BothCarrotsPlanted = 1 << 16,
        Graduated = 1 << 17,
        All = (1 << 18) - 1
    }
}
