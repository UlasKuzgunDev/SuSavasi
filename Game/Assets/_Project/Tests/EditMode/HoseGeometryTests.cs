using NUnit.Framework;
using UnityEngine;
using WaterWar.Client.Effects;

namespace WaterWar.Tests.EditMode
{
    public class HoseGeometryTests
    {
        const int Rings = 15;

        static Vector3[] Sample(Vector3[] control, int count = Rings)
        {
            var points = new Vector3[count];
            HoseGeometry.SampleSpline(control, control.Length, points, count);
            return points;
        }

        static void AssertFinite(Vector3 v)
        {
            Assert.IsFalse(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z), v.ToString());
            Assert.IsFalse(float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z), v.ToString());
        }

        [Test]
        public void SampleSpline_EndpointsEqualFirstAndLastControlPointExactly()
        {
            var control = new[] { new Vector3(0, 1, -0.3f), new Vector3(0.3f, 0.6f, 0.1f), new Vector3(0.1f, 0.9f, 0.4f) };
            var points = Sample(control);
            Assert.AreEqual(control[0], points[0]);
            Assert.AreEqual(control[2], points[Rings - 1]);
        }

        [Test]
        public void SampleSpline_PassesThroughMiddleControlPoint()
        {
            var control = new[] { Vector3.zero, new Vector3(1, 2, 3), new Vector3(4, 0, 1) };
            // 3 control points, 3 samples: the middle sample lands exactly on the middle point.
            var points = Sample(control, 3);
            Assert.AreEqual(0f, Vector3.Distance(control[1], points[1]), 1e-5f);
        }

        [Test]
        public void SampleSpline_IsContinuous()
        {
            var control = new[] { new Vector3(0, 1, -0.3f), new Vector3(0.34f, 0.6f, 0.1f), new Vector3(0.1f, 0.9f, 0.4f) };
            var points = Sample(control, 60);
            float chord = Vector3.Distance(control[0], control[1]) + Vector3.Distance(control[1], control[2]);
            for (int i = 1; i < points.Length; i++)
                Assert.Less(Vector3.Distance(points[i - 1], points[i]), chord / 10f);
        }

        [Test]
        public void SampleSpline_UnevenSpacingStaysNearEachSegmentAndNeverBacktracks()
        {
            // 5 cm span next to a 50 cm span, then another 5 cm span, with a sharp turn in between.
            var control = new[]
            {
                new Vector3(0f, 0f, 0f), new Vector3(0f, -0.05f, 0f), new Vector3(0.5f, -0.1f, 0f),
                new Vector3(0.5f, 0.0f, 0.05f), new Vector3(0.5f, 0.45f, 0.1f),
            };
            int spans = control.Length - 1;
            int perSpan = 20;
            var points = Sample(control, spans * perSpan + 1);

            for (int s = 0; s < spans; s++)
            {
                Vector3 a = control[s], b = control[s + 1];
                float span = Vector3.Distance(a, b);
                Vector3 direction = (b - a).normalized;
                float previousAlong = float.MinValue;
                for (int k = 0; k <= perSpan; k++)
                {
                    Vector3 p = points[s * perSpan + k];
                    Vector3 fromA = p - a;
                    float along = Vector3.Dot(fromA, direction);
                    float sideways = (fromA - direction * along).magnitude;
                    Assert.Less(sideways, 0.6f * span + 0.02f, $"span {s} sample {k} strays from its segment");
                    Assert.Greater(along, -0.5f * span - 0.02f, $"span {s} sample {k} overshoots backwards");
                    Assert.Less(along, 1.5f * span + 0.02f, $"span {s} sample {k} overshoots forwards");
                    if (k > 0)
                        Assert.GreaterOrEqual(along, previousAlong - 0.01f, $"span {s} sample {k} backtracks");
                    previousAlong = along;
                }
            }
        }

        [Test]
        public void SampleSpline_CoincidentAndCollinearControlPointsStayFinite()
        {
            var coincident = Sample(new[] { Vector3.one, Vector3.one, Vector3.one });
            var collinear = Sample(new[] { Vector3.zero, Vector3.right, Vector3.right * 2f });
            foreach (var p in coincident) AssertFinite(p);
            foreach (var p in collinear) AssertFinite(p);
        }

        [Test]
        public void SampleSpline_TwoControlPointsIsAStraightLine()
        {
            var points = Sample(new[] { Vector3.zero, new Vector3(0, 0, 2) }, 5);
            for (int i = 0; i < 5; i++)
                Assert.AreEqual(0.5f * i, points[i].z, 1e-5f);
        }

        [Test]
        public void AlignedSegments_RoundsUpToAMultipleOfTheSpanCount()
        {
            Assert.AreEqual(14, HoseGeometry.AlignedSegments(14, 3));
            Assert.AreEqual(14, HoseGeometry.AlignedSegments(13, 3));
            Assert.AreEqual(16, HoseGeometry.AlignedSegments(15, 3));
            Assert.AreEqual(5, HoseGeometry.AlignedSegments(5, 2));
            Assert.AreEqual(1, HoseGeometry.AlignedSegments(1, 2));
        }

        [Test]
        public void SampleSpline_AlignedSamplesHitIntermediateControlPoints()
        {
            var control = new[] { Vector3.zero, new Vector3(1, 2, 3), new Vector3(4, 0, 1), new Vector3(5, 5, 5) };
            int segments = HoseGeometry.AlignedSegments(13, control.Length);
            var points = Sample(control, segments + 1);
            Assert.AreEqual(0f, Vector3.Distance(control[1], points[segments / 3]), 1e-4f);
            Assert.AreEqual(0f, Vector3.Distance(control[2], points[2 * segments / 3]), 1e-4f);
        }

        [Test]
        public void ComputeFrames_LeadingCoincidentPointsUseTheFirstRealTangent()
        {
            var points = new[] { Vector3.zero, Vector3.zero, Vector3.zero, Vector3.right, Vector3.right * 2f, Vector3.right * 3f };
            var tangents = new Vector3[6];
            var normals = new Vector3[6];
            HoseGeometry.ComputeFrames(points, 6, tangents, normals);
            for (int i = 0; i < 6; i++)
                Assert.AreEqual(1f, Vector3.Dot(tangents[i], Vector3.right), 1e-4f);
        }

        [Test]
        public void BuildFitting_PlacesBaseAtOriginAndFarEndAlongTheAxis()
        {
            const int sides = 6;
            var vertices = new Vector3[HoseGeometry.FittingVertexCount(sides)];
            var normals = new Vector3[vertices.Length];
            var origin = new Vector3(1f, 2f, 3f);
            HoseGeometry.BuildFitting(origin, new Vector3(0, -2f, 0), 0.03f, 0.035f, sides, vertices, normals, 0);

            Vector3 baseCenter = Vector3.zero, farCenter = Vector3.zero;
            for (int j = 0; j < sides; j++)
            {
                baseCenter += vertices[j] / sides;
                farCenter += vertices[sides + j] / sides;
                Assert.AreEqual(0.03f, Vector3.Distance(vertices[j], origin), 1e-5f);
            }
            Assert.Less(Vector3.Distance(baseCenter, origin), 1e-5f);
            Assert.Less(Vector3.Distance(farCenter, origin + Vector3.down * 0.035f), 1e-5f);
        }

        [Test]
        public void FillFittingIndices_StayInRangeAndFaceOutward()
        {
            const int sides = 6;
            var vertices = new Vector3[HoseGeometry.FittingVertexCount(sides) + 10];
            var normals = new Vector3[vertices.Length];
            HoseGeometry.BuildFitting(Vector3.zero, Vector3.forward, 0.03f, 0.035f, sides, vertices, normals, 10);
            var indices = new int[HoseGeometry.FittingIndexCount(sides)];
            HoseGeometry.FillFittingIndices(sides, 10, indices, 0);

            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                Assert.That(a, Is.InRange(10, vertices.Length - 1));
                Assert.That(b, Is.InRange(10, vertices.Length - 1));
                Assert.That(c, Is.InRange(10, vertices.Length - 1));
                Vector3 faceNormal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                Assert.Greater(Vector3.Dot(faceNormal, normals[a] + normals[b] + normals[c]), 0f);
            }
        }

        [Test]
        public void BuildFitting_ZeroAxisStaysFinite()
        {
            var vertices = new Vector3[HoseGeometry.FittingVertexCount(6)];
            var normals = new Vector3[vertices.Length];
            HoseGeometry.BuildFitting(Vector3.zero, Vector3.zero, 0.03f, 0.035f, 6, vertices, normals, 0);
            foreach (var v in vertices) AssertFinite(v);
        }

        [Test]
        public void Counts_MatchRingsAndSides()
        {
            Assert.AreEqual(15 * 6, HoseGeometry.VertexCount(15, 6));
            Assert.AreEqual(14 * 6 * 6, HoseGeometry.IndexCount(15, 6));
        }

        [Test]
        public void FillIndices_StaysInRangeAndFacesOutward()
        {
            const int sides = 6;
            var points = Sample(new[] { Vector3.zero, new Vector3(0, 0, 1) }, Rings);
            var tangents = new Vector3[Rings];
            var normals = new Vector3[Rings];
            HoseGeometry.ComputeFrames(points, Rings, tangents, normals);
            var vertices = new Vector3[HoseGeometry.VertexCount(Rings, sides)];
            var vertexNormals = new Vector3[vertices.Length];
            HoseGeometry.BuildTube(points, tangents, normals, Rings, 0.02f, sides, vertices, vertexNormals);
            var indices = new int[HoseGeometry.IndexCount(Rings, sides)];
            HoseGeometry.FillIndices(Rings, sides, indices);

            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                Assert.That(a, Is.InRange(0, vertices.Length - 1));
                Assert.That(b, Is.InRange(0, vertices.Length - 1));
                Assert.That(c, Is.InRange(0, vertices.Length - 1));
                Vector3 faceNormal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                Assert.Greater(Vector3.Dot(faceNormal, vertexNormals[a]), 0f);
            }
        }

        [Test]
        public void BuildTube_VerticesSitOnTheRadiusAroundTheCenterline()
        {
            const int sides = 6;
            var points = Sample(new[] { Vector3.zero, new Vector3(0.3f, 0.2f, 1f), new Vector3(0, 0.5f, 2f) });
            var tangents = new Vector3[Rings];
            var normals = new Vector3[Rings];
            HoseGeometry.ComputeFrames(points, Rings, tangents, normals);
            var vertices = new Vector3[HoseGeometry.VertexCount(Rings, sides)];
            var vertexNormals = new Vector3[vertices.Length];
            HoseGeometry.BuildTube(points, tangents, normals, Rings, 0.02f, sides, vertices, vertexNormals);

            for (int i = 0; i < Rings; i++)
                for (int j = 0; j < sides; j++)
                {
                    Vector3 offset = vertices[i * sides + j] - points[i];
                    Assert.AreEqual(0.02f, offset.magnitude, 1e-5f);
                    Assert.AreEqual(0f, Vector3.Dot(offset, tangents[i]), 1e-5f);
                }
        }

        [Test]
        public void ComputeFrames_NormalsAreUnitAndPerpendicularToTangents()
        {
            var points = Sample(new[] { new Vector3(0, 1, -0.3f), new Vector3(0.34f, 0.6f, 0.1f), new Vector3(0.1f, 0.9f, 0.4f) });
            var tangents = new Vector3[Rings];
            var normals = new Vector3[Rings];
            HoseGeometry.ComputeFrames(points, Rings, tangents, normals);
            for (int i = 0; i < Rings; i++)
            {
                Assert.AreEqual(1f, tangents[i].magnitude, 1e-4f);
                Assert.AreEqual(1f, normals[i].magnitude, 1e-4f);
                Assert.AreEqual(0f, Vector3.Dot(tangents[i], normals[i]), 1e-4f);
            }
        }

        [Test]
        public void ComputeFrames_DoNotTwistOnAGentleCurve()
        {
            var points = Sample(new[] { new Vector3(0, 0, 0), new Vector3(0.1f, 0.05f, 0.5f), new Vector3(0, 0.1f, 1f) }, 40);
            var tangents = new Vector3[40];
            var normals = new Vector3[40];
            HoseGeometry.ComputeFrames(points, 40, tangents, normals);
            for (int i = 1; i < 40; i++)
                Assert.Greater(Vector3.Dot(normals[i - 1], normals[i]), 0.99f);
        }

        [Test]
        public void ComputeFrames_VerticalSegmentStaysFinite()
        {
            var points = Sample(new[] { Vector3.zero, Vector3.up }, 8);
            var tangents = new Vector3[8];
            var normals = new Vector3[8];
            HoseGeometry.ComputeFrames(points, 8, tangents, normals);
            for (int i = 0; i < 8; i++)
            {
                AssertFinite(tangents[i]);
                AssertFinite(normals[i]);
                Assert.AreEqual(1f, normals[i].magnitude, 1e-4f);
            }
        }

        [Test]
        public void ComputeFrames_CoincidentPointsNeverProduceNaN()
        {
            var points = new Vector3[8];
            for (int i = 0; i < 8; i++) points[i] = Vector3.one;
            var tangents = new Vector3[8];
            var normals = new Vector3[8];
            HoseGeometry.ComputeFrames(points, 8, tangents, normals);
            for (int i = 0; i < 8; i++)
            {
                AssertFinite(tangents[i]);
                AssertFinite(normals[i]);
            }
        }
    }
}
