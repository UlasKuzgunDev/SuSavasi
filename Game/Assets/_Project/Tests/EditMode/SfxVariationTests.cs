using NUnit.Framework;
using WaterWar.Client.Audio;

namespace WaterWar.Tests.EditMode
{
    public class SfxVariationTests
    {
        [Test]
        public void Limiter_SkipsBeyondLimit()
        {
            var limiter = new VoiceLimiter();
            Assert.IsTrue(limiter.TryAcquire("a", 2, 0f, 1f));
            Assert.IsTrue(limiter.TryAcquire("a", 2, 0.1f, 1f));
            Assert.IsFalse(limiter.TryAcquire("a", 2, 0.2f, 1f));
        }

        [Test]
        public void Limiter_FreesSlotAfterDuration()
        {
            var limiter = new VoiceLimiter();
            limiter.TryAcquire("a", 1, 0f, 1f);
            Assert.IsFalse(limiter.TryAcquire("a", 1, 0.5f, 1f));
            Assert.IsTrue(limiter.TryAcquire("a", 1, 1f, 1f));
        }

        [Test]
        public void Limiter_KeysAreIndependent()
        {
            var limiter = new VoiceLimiter();
            Assert.IsTrue(limiter.TryAcquire("a", 1, 0f, 1f));
            Assert.IsTrue(limiter.TryAcquire("b", 1, 0f, 1f));
            Assert.AreEqual(1, limiter.ActiveCount("a", 0.5f));
        }

        [Test]
        public void Limiter_ZeroLimitNeverPlays()
        {
            Assert.IsFalse(new VoiceLimiter().TryAcquire("a", 0, 0f, 1f));
        }

        [Test]
        public void PickIndex_EmptyReturnsMinusOne()
        {
            Assert.AreEqual(-1, new SfxVariation(() => 0.5f).PickIndex("k", 0));
        }

        [Test]
        public void PickIndex_SingleAlwaysZero()
        {
            var v = new SfxVariation(() => 0.99f);
            Assert.AreEqual(0, v.PickIndex("k", 1));
            Assert.AreEqual(0, v.PickIndex("k", 1));
        }

        [Test]
        public void PickIndex_StaysInRangeAndNeverRepeats()
        {
            var rng = new System.Random(1);
            var v = new SfxVariation(() => (float)rng.NextDouble());
            int last = -1;
            for (int i = 0; i < 500; i++)
            {
                int index = v.PickIndex("k", 3);
                Assert.That(index, Is.InRange(0, 2));
                Assert.AreNotEqual(last, index);
                last = index;
            }
        }

        [Test]
        public void PickIndex_ReachesEveryIndex()
        {
            var rng = new System.Random(2);
            var v = new SfxVariation(() => (float)rng.NextDouble());
            var seen = new bool[4];
            for (int i = 0; i < 200; i++)
                seen[v.PickIndex("k", 4)] = true;
            CollectionAssert.AreEqual(new[] { true, true, true, true }, seen);
        }

        [Test]
        public void Range_MapsRandomToBounds()
        {
            Assert.AreEqual(0.92f, new SfxVariation(() => 0f).Range(0.92f, 1.08f), 1e-5f);
            Assert.AreEqual(1.0f, new SfxVariation(() => 0.5f).Range(0.92f, 1.08f), 1e-5f);
            Assert.AreEqual(1.0f, new SfxVariation(() => 0.5f).Range(1.08f, 0.92f), 1e-5f);
        }

        [Test]
        public void PickIndex_KeysDoNotAffectEachOther()
        {
            // Always roll 0: without a previous pick the index is 0; with one it is 1.
            var v = new SfxVariation(() => 0f);
            Assert.AreEqual(0, v.PickIndex("a", 3));
            Assert.AreEqual(1, v.PickIndex("a", 3));
            Assert.AreEqual(0, v.PickIndex("b", 3));
        }

        [Test]
        public void Limiter_ZeroDurationNeverBlocks()
        {
            var limiter = new VoiceLimiter();
            Assert.IsTrue(limiter.TryAcquire("a", 1, 0f, 0f));
            Assert.IsTrue(limiter.TryAcquire("a", 1, 0f, 0f));
        }

        [Test]
        public void Limiter_NegativeLimitNeverPlays()
        {
            Assert.IsFalse(new VoiceLimiter().TryAcquire("a", -1, 0f, 1f));
        }

        [Test]
        public void Limiter_NegativeDurationTreatedAsZero()
        {
            var limiter = new VoiceLimiter();
            Assert.IsTrue(limiter.TryAcquire("a", 1, 1f, -5f));
            Assert.AreEqual(0, limiter.ActiveCount("a", 1f));
        }
    }
}
