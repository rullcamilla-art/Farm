using NUnit.Framework;

namespace Farm.Tests
{
    public class FieldTests
    {
        [Test]
        public void StartsWithOneRipeCropAndNoFreeSeeds()
        {
            var field = new Field(16, 5, 2, 1, 5);
            Assert.AreEqual(16, field.Count);
            for (int i = 0; i < field.Count; i++)
                Assert.AreEqual(i != 5, field.IsEmpty(i));
            Assert.IsFalse(field.TryUse(6, 0));
            Assert.IsTrue(field.TryUse(5, 0));
            Assert.AreEqual(2, field.Seeds);
            Assert.AreEqual(1, field.Harvest);
            Assert.IsTrue(field.IsEmpty(5));
        }

        [Test]
        public void StaggeredPlantsHaveSeparateTimersAndCannotBeHarvestedEarly()
        {
            var field = new Field(16, 5, 2, 1, 5);
            field.TryUse(5, 0);
            Assert.IsTrue(field.TryUse(0, 1));
            Assert.IsTrue(field.TryUse(15, 2));
            Assert.IsFalse(field.TryUse(1, 3));
            Assert.IsFalse(field.TryUse(0, 5.999));
            Assert.AreEqual(0, field.Seeds);
            Assert.IsTrue(field.TryUse(0, 6));
            Assert.IsFalse(field.TryUse(15, 6));
            Assert.IsTrue(field.TryUse(15, 7));
            Assert.AreEqual(4, field.Seeds);
            Assert.AreEqual(3, field.Harvest);
        }

        [Test]
        public void GrowthAndYieldFollowConfiguration()
        {
            var field = new Field(1, 2, 3, 4, 0);
            field.TryUse(0, 0);
            field.TryUse(0, 0);
            Assert.AreEqual(0.5, field.Progress(0, 1));
            Assert.IsTrue(field.TryUse(0, 2));
            Assert.AreEqual(5, field.Seeds);
            Assert.AreEqual(8, field.Harvest);
        }
    }
}
