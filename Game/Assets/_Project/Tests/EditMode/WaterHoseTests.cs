using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using WaterWar.Client.Effects;

namespace WaterWar.Tests.EditMode
{
    public class WaterHoseTests
    {
        readonly System.Collections.Generic.List<Object> created = new System.Collections.Generic.List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created)
                if (o != null)
                    Object.DestroyImmediate(o);
            created.Clear();
        }

        GameObject Track(GameObject go)
        {
            created.Add(go);
            return go;
        }

        WaterHose NewHose(out GameObject go)
        {
            go = Track(new GameObject("hose", typeof(MeshFilter), typeof(MeshRenderer), typeof(WaterHose)));
            return go.GetComponent<WaterHose>();
        }

        GameObject NewPlayer(params string[] boneNames)
        {
            var root = Track(new GameObject("player"));
            foreach (var n in boneNames)
                new GameObject(n).transform.SetParent(root.transform, false);
            return root;
        }

        void TrackMesh(GameObject go)
        {
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            if (mesh != null)
                created.Add(mesh);
        }

        [Test]
        public void Rebuild_HidesRendererWhenAnAnchorIsMissing()
        {
            var hose = NewHose(out var go);
            hose.SetAnchors(new[] { go.transform, null });
            hose.Rebuild();
            Assert.IsFalse(go.GetComponent<MeshRenderer>().enabled);
        }

        [Test]
        public void Rebuild_BuildsMeshWithEndsAtTheAnchors()
        {
            var hose = NewHose(out var go);
            var anchors = new Transform[3];
            var positions = new[] { new Vector3(0, 1, -0.3f), new Vector3(0.3f, 0.6f, 0.1f), new Vector3(0.1f, 0.9f, 0.4f) };
            for (int i = 0; i < 3; i++)
            {
                anchors[i] = Track(new GameObject("a" + i)).transform;
                anchors[i].SetParent(go.transform);
                anchors[i].localPosition = positions[i];
            }
            hose.SetAnchors(anchors);
            hose.Rebuild();
            TrackMesh(go);

            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsTrue(go.GetComponent<MeshRenderer>().enabled);
            int rings = HoseGeometry.AlignedSegments(28, 3) + 1;
            Assert.AreEqual(rings * 6 + 2 * HoseGeometry.FittingVertexCount(6), mesh.vertexCount);

            var vertices = mesh.vertices;
            Vector3 start = Vector3.zero, end = Vector3.zero;
            for (int j = 0; j < 6; j++)
            {
                start += vertices[j] / 6f;
                end += vertices[(rings - 1) * 6 + j] / 6f;
            }
            Assert.Less(Vector3.Distance(positions[0], start), 1e-4f);
            Assert.Less(Vector3.Distance(positions[2], end), 1e-4f);
            Assert.AreEqual(hose.Radius, Vector3.Distance(vertices[0], start), 1e-4f);
        }

        [Test]
        public void Attach_CreatesAnchorsOnNamedBonesAndIsIdempotent()
        {
            var prefab = NewHose(out _);
            var root = NewPlayer("Chest", "Spine", "RightLowerArm", "WeaponSocket");

            var hose = WaterHose.Attach(prefab, root.transform);
            Assert.IsNotNull(hose);
            Assert.AreEqual(8, hose.Anchors.Length);
            string[] names = { "Chest", "Chest", "Spine", "Spine", "RightLowerArm", "WeaponSocket", "WeaponSocket", "WeaponSocket" };
            for (int i = 0; i < names.Length; i++)
                Assert.AreEqual(names[i], hose.Anchors[i].parent.name);
            Assert.AreSame(hose, WaterHose.Attach(prefab, root.transform));
        }

        [Test]
        public void Attach_WithAMissingBone_ReturnsNullAndLeavesNoAnchors()
        {
            var prefab = NewHose(out _);
            var root = NewPlayer("Chest", "Spine", "RightLowerArm");

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("not found"));
            Assert.IsNull(WaterHose.Attach(prefab, root.transform));
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                StringAssert.DoesNotStartWith("HoseAnchor", t.name);
        }

        [Test]
        public void Attach_WithTooFewAnchorSpecs_ReturnsNull()
        {
            var prefab = NewHose(out _);
            var so = new UnityEditor.SerializedObject(prefab);
            so.FindProperty("anchorSpecs").arraySize = 1;
            so.ApplyModifiedPropertiesWithoutUndo();
            var root = NewPlayer("Chest");

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("anchor specs"));
            Assert.IsNull(WaterHose.Attach(prefab, root.transform));
        }

        [Test]
        public void Attach_WithNullArguments_ReturnsNull()
        {
            var prefab = NewHose(out _);
            var root = NewPlayer("Chest", "Spine", "WeaponSocket");
            Assert.IsNull(WaterHose.Attach(null, root.transform));
            Assert.IsNull(WaterHose.Attach(prefab, null));
        }

        [Test]
        public void Rebuild_WithOddSegmentCount_StillPassesThroughTheMiddleAnchor()
        {
            var hose = NewHose(out var go);
            var so = new UnityEditor.SerializedObject(hose);
            so.FindProperty("segments").intValue = 13;
            so.ApplyModifiedPropertiesWithoutUndo();

            var anchors = new Transform[3];
            var positions = new[] { Vector3.zero, new Vector3(0.4f, 0.2f, 0.5f), new Vector3(0f, 0.1f, 1f) };
            for (int i = 0; i < 3; i++)
            {
                anchors[i] = Track(new GameObject("a" + i)).transform;
                anchors[i].SetParent(go.transform);
                anchors[i].localPosition = positions[i];
            }
            hose.SetAnchors(anchors);
            hose.Rebuild();
            TrackMesh(go);

            var vertices = go.GetComponent<MeshFilter>().sharedMesh.vertices;
            int middleRing = HoseGeometry.AlignedSegments(13, 3) / 2;
            Vector3 center = Vector3.zero;
            for (int j = 0; j < 6; j++)
                center += vertices[middleRing * 6 + j] / 6f;
            Assert.Less(Vector3.Distance(positions[1], center), 1e-4f);
        }
    }
}
