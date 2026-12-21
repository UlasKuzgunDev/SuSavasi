using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace WaterWar.Tests.EditMode
{
    // The held pistol placement of the HQ kids and the hose grip anchor that depends on it.
    public class HqHeldPistolTests
    {
        const string EditorAssembly = ", Assembly-CSharp-Editor";

        static System.Type EditorType(string name)
        {
            var type = System.Type.GetType("WaterWar.Art.Editor." + name + EditorAssembly);
            Assert.IsNotNull(type, "Editor assembly not reachable: " + name);
            return type;
        }

        static T Static<T>(System.Type type, string member)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            var field = type.GetField(member, flags);
            if (field != null)
                return (T)field.GetValue(null);
            return (T)type.GetProperty(member, flags).GetValue(null);
        }

        [Test]
        public void GripButt_FollowsTheHeldPistolPlacement()
        {
            var creator = EditorType("LookDevCharacterHQCreator");
            var hose = EditorType("LookDevCharacterHQHoseCreator");
            var offset = Static<Vector3>(creator, "HeldPistolOffset");
            var rotation = Static<Quaternion>(creator, "HeldPistolRotation");
            var scale = Static<float>(creator, "HeldPistolScale");
            var butt = Static<Vector3>(hose, "PistolButtLocal");

            var expected = offset + rotation * (butt * scale);

            Assert.AreEqual(0f, (Static<Vector3>(hose, "GripButt") - expected).magnitude, 1e-6f);
        }

        [Test]
        public void SyncHeldPistol_CalledTwice_LeavesOneHeldPistolOnTheSocket()
        {
            var creator = EditorType("LookDevCharacterHQCreator");
            var sync = creator.GetMethod("SyncHeldPistol", BindingFlags.Public | BindingFlags.Static);
            var kid = new GameObject("TestKid");
            try
            {
                var socket = new GameObject("WeaponSocket").transform;
                socket.SetParent(kid.transform, false);
                var pistol = new GameObject("Pistol").transform;
                pistol.SetParent(socket, false);
                pistol.localPosition = new Vector3(1f, 2f, 3f);
                pistol.localScale = Vector3.one * 2f;

                bool first = (bool)sync.Invoke(null, new object[] { kid.transform });
                bool second = (bool)sync.Invoke(null, new object[] { kid.transform });

                Assert.IsTrue(first, "first call moves the pistol");
                Assert.IsFalse(second, "second call changes nothing");
                Assert.AreEqual(1, socket.childCount);
                Assert.AreEqual(Static<Vector3>(creator, "HeldPistolOffset"), socket.GetChild(0).localPosition);
                Assert.AreEqual(Vector3.one * Static<float>(creator, "HeldPistolScale"), socket.GetChild(0).localScale);
            }
            finally
            {
                Object.DestroyImmediate(kid);
            }
        }
    }
}
