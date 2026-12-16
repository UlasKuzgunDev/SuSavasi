using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;
using WaterWar.Gameplay.Player;

namespace WaterWar.Tests.EditMode
{
    public class ButtonPressLatchTests
    {
        [Test]
        public void Consume_WithoutPress_ReturnsFalse()
        {
            Assert.IsFalse(new ButtonPressLatch().Consume());
        }

        [Test]
        public void Consume_AfterOnePress_ReturnsTrueThenFalse()
        {
            var latch = new ButtonPressLatch();
            latch.RegisterPress();
            Assert.IsTrue(latch.Consume());
            Assert.IsFalse(latch.Consume());
        }

        [Test]
        public void Consume_AfterManyPresses_ReturnsTrueOnce()
        {
            var latch = new ButtonPressLatch();
            latch.RegisterPress();
            latch.RegisterPress();
            latch.RegisterPress();
            Assert.IsTrue(latch.Consume());
            Assert.IsFalse(latch.Consume());
        }

        [Test]
        public void Consume_PressAfterConsume_ReturnsTrueAgain()
        {
            var latch = new ButtonPressLatch();
            latch.RegisterPress();
            latch.Consume();
            latch.RegisterPress();
            Assert.IsTrue(latch.Consume());
        }

        [Test]
        public void Consume_AfterClear_ReturnsFalse()
        {
            var latch = new ButtonPressLatch();
            latch.RegisterPress();
            latch.Clear();
            Assert.IsFalse(latch.Consume());
        }

        [TestCase("Player/Move")]
        [TestCase("Player/Look")]
        [TestCase("Player/Jump")]
        [TestCase("Player/Sprint")]
        [TestCase("Player/Aim")]
        public void InputActionsAsset_HasAction(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            Assert.IsNotNull(asset);
            Assert.IsNotNull(asset.FindAction(path), path);
        }
    }
}
