using NUnit.Framework;
using WaterWar.Gameplay.Player;

namespace WaterWar.Tests.EditMode
{
    public class FireGateTests
    {
        [Test]
        public void Enabled_HeldOrTapped_Fires()
        {
            var gate = new FireGate();
            Assert.IsTrue(gate.Allow(true, true, false));
            Assert.IsTrue(gate.Allow(true, false, true));
            Assert.IsFalse(gate.Allow(true, false, false));
        }

        [Test]
        public void Disabled_NeverFires()
        {
            var gate = new FireGate();
            Assert.IsFalse(gate.Allow(false, true, true));
        }

        [Test]
        public void RelockClick_DoesNotFire_UntilReleasedOnce()
        {
            var gate = new FireGate();
            Assert.IsFalse(gate.Allow(false, true, true)); // imleç açık, tık
            Assert.IsFalse(gate.Allow(true, true, false)); // kilitlendi, tuş hâlâ basılı
            Assert.IsFalse(gate.Allow(true, true, false));
            Assert.IsFalse(gate.Allow(true, false, false)); // bırakıldı
            Assert.IsTrue(gate.Allow(true, true, false)); // yeni basış ateş eder
        }

        [Test]
        public void ShortRelockClick_ReleasedBeforeSample_DoesNotFire()
        {
            var gate = new FireGate();
            gate.Suppress();
            Assert.IsFalse(gate.Allow(true, false, true));
            Assert.IsTrue(gate.Allow(true, false, true));
        }

        [Test]
        public void Reset_ClearsSuppression()
        {
            var gate = new FireGate();
            gate.Suppress();
            gate.Reset();
            Assert.IsTrue(gate.Allow(true, true, false));
        }
    }
}
