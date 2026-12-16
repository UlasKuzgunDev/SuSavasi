using NUnit.Framework;
using UnityEngine;
using WaterWar.Gameplay.Player;

namespace WaterWar.Tests.EditMode
{
    public class LocalPlayerTests
    {
        GameObject a, b;
        int changedCount;

        void OnChanged() => changedCount++;

        [SetUp]
        public void SetUp()
        {
            LocalPlayer.ResetState();
            a = new GameObject("A");
            b = new GameObject("B");
            changedCount = 0;
            LocalPlayer.Changed += OnChanged;
        }

        [TearDown]
        public void TearDown()
        {
            LocalPlayer.ResetState();
            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
        }

        [Test]
        public void Set_ExposesTargetAndReaderAndRaisesChanged()
        {
            var reader = a.AddComponent<PlayerInputReader>();

            LocalPlayer.Set(a.transform, reader);

            Assert.AreSame(a.transform, LocalPlayer.Target);
            Assert.AreSame(reader, LocalPlayer.Reader);
            Assert.AreEqual(1, changedCount);
        }

        [Test]
        public void Clear_WithDifferentTarget_DoesNothing()
        {
            LocalPlayer.Set(a.transform, null);
            changedCount = 0;

            LocalPlayer.Clear(b.transform);

            Assert.AreSame(a.transform, LocalPlayer.Target);
            Assert.AreEqual(0, changedCount);
        }

        [Test]
        public void Clear_WithSameTarget_ClearsAndRaisesChanged()
        {
            LocalPlayer.Set(a.transform, null);
            changedCount = 0;

            LocalPlayer.Clear(a.transform);

            Assert.IsTrue(LocalPlayer.Target == null);
            Assert.IsNull(LocalPlayer.Reader);
            Assert.AreEqual(1, changedCount);
        }

        [Test]
        public void Clear_WhenRegisteredTargetDestroyed_ClearsAndRaisesOnce()
        {
            var go = new GameObject("Destroyed");
            LocalPlayer.Set(go.transform, null);
            changedCount = 0;
            Object.DestroyImmediate(go);

            LocalPlayer.Clear(b.transform);

            Assert.IsTrue(LocalPlayer.Target == null);
            Assert.AreEqual(1, changedCount);
        }

        [Test]
        public void Set_Null_Clears()
        {
            LocalPlayer.Set(a.transform, null);
            changedCount = 0;

            LocalPlayer.Set(null, null);

            Assert.IsTrue(LocalPlayer.Target == null);
            Assert.AreEqual(1, changedCount);
        }
    }
}
