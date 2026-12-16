using UnityEngine;

namespace WaterWar.Client.Effects
{
    /// <summary>
    /// Pure hose math: spline sampling, parallel-transport frames and tube vertex/index generation.
    /// Every method writes into caller-provided arrays so the per-frame path allocates nothing.
    /// </summary>
    public static class HoseGeometry
    {
        const float MinSqrLength = 1e-12f;

        /// <summary>Round up to a multiple of the spline span count so every intermediate control point is sampled exactly.</summary>
        public static int AlignedSegments(int segments, int controlCount)
        {
            int spans = Mathf.Max(controlCount - 1, 1);
            return Mathf.Max(1, (segments + spans - 1) / spans) * spans;
        }

        public static int VertexCount(int rings, int sides) => rings * sides;

        public static int IndexCount(int rings, int sides) => (rings - 1) * sides * 6;

        /// <summary>
        /// Sample a centripetal Catmull-Rom spline through the control points; uneven control spacing causes no
        /// kinks or loops. The first and last sample equal the first and last control point exactly, and the ends
        /// use mirrored phantom points.
        /// </summary>
        public static void SampleSpline(Vector3[] control, int controlCount, Vector3[] points, int sampleCount)
        {
            int segments = controlCount - 1;
            for (int i = 0; i < sampleCount; i++)
            {
                if (i == sampleCount - 1)
                {
                    points[i] = control[controlCount - 1];
                    continue;
                }

                float u = (float)i / (sampleCount - 1) * segments;
                int s = Mathf.Min((int)u, segments - 1);
                float t = u - s;
                Vector3 p1 = control[s];
                Vector3 p2 = control[s + 1];
                Vector3 p0 = s > 0 ? control[s - 1] : 2f * p1 - p2;
                Vector3 p3 = s + 2 < controlCount ? control[s + 2] : 2f * p2 - p1;
                points[i] = CentripetalPoint(p0, p1, p2, p3, t);
            }
        }

        // Barry-Goldman evaluation with knot spacing sqrt(distance); t in 0..1 spans p1 to p2.
        static Vector3 CentripetalPoint(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t1 = Knot(p0, p1);
            float t2 = t1 + Knot(p1, p2);
            float t3 = t2 + Knot(p2, p3);
            float u = Mathf.Lerp(t1, t2, t);
            Vector3 a1 = (t1 - u) / t1 * p0 + u / t1 * p1;
            Vector3 a2 = (t2 - u) / (t2 - t1) * p1 + (u - t1) / (t2 - t1) * p2;
            Vector3 a3 = (t3 - u) / (t3 - t2) * p2 + (u - t2) / (t3 - t2) * p3;
            Vector3 b1 = (t2 - u) / t2 * a1 + u / t2 * a2;
            Vector3 b2 = (t3 - u) / (t3 - t1) * a2 + (u - t1) / (t3 - t1) * a3;
            return (t2 - u) / (t2 - t1) * b1 + (u - t1) / (t2 - t1) * b2;
        }

        static float Knot(Vector3 a, Vector3 b) => Mathf.Max(Mathf.Sqrt((b - a).magnitude), 1e-3f);

        /// <summary>
        /// Compute unit tangents and twist-free normals (parallel transport) along the sampled points.
        /// Coincident points reuse the previous tangent; the result never contains NaN.
        /// </summary>
        public static void ComputeFrames(Vector3[] points, int count, Vector3[] tangents, Vector3[] normals)
        {
            Vector3 previous = Vector3.forward;
            int firstValid = -1;
            for (int i = 0; i < count; i++)
            {
                Vector3 d = points[Mathf.Min(i + 1, count - 1)] - points[Mathf.Max(i - 1, 0)];
                if (d.sqrMagnitude > MinSqrLength)
                {
                    previous = d.normalized;
                    if (firstValid < 0)
                        firstValid = i;
                }
                tangents[i] = previous;
            }

            // Leading coincident points take the first real tangent, so the seed normal matches the visible curve.
            for (int i = 0; i < firstValid; i++)
                tangents[i] = tangents[firstValid];

            normals[0] = AnyPerpendicular(tangents[0]);
            for (int i = 1; i < count; i++)
            {
                Vector3 t = tangents[i];
                Vector3 n = normals[i - 1] - t * Vector3.Dot(normals[i - 1], t);
                normals[i] = n.sqrMagnitude > 1e-8f ? n.normalized : AnyPerpendicular(t);
            }
        }

        /// <summary>Write ring vertices and outward normals; ring i has <paramref name="sides"/> vertices.</summary>
        public static void BuildTube(Vector3[] points, Vector3[] tangents, Vector3[] normals, int rings, float radius,
            int sides, Vector3[] vertices, Vector3[] vertexNormals)
        {
            for (int i = 0; i < rings; i++)
            {
                Vector3 n = normals[i];
                Vector3 b = Vector3.Cross(tangents[i], n);
                for (int j = 0; j < sides; j++)
                {
                    float angle = 2f * Mathf.PI * j / sides;
                    Vector3 outward = n * Mathf.Cos(angle) + b * Mathf.Sin(angle);
                    int index = i * sides + j;
                    vertices[index] = points[i] + outward * radius;
                    vertexNormals[index] = outward;
                }
            }
        }

        /// <summary>Write triangle indices (front faces point outward) for a capless tube.</summary>
        public static void FillIndices(int rings, int sides, int[] indices)
        {
            int k = 0;
            for (int i = 0; i < rings - 1; i++)
            {
                for (int j = 0; j < sides; j++)
                {
                    int a = i * sides + j;
                    int b = i * sides + (j + 1) % sides;
                    int c = (i + 1) * sides + j;
                    int d = (i + 1) * sides + (j + 1) % sides;
                    indices[k++] = a;
                    indices[k++] = b;
                    indices[k++] = c;
                    indices[k++] = b;
                    indices[k++] = d;
                    indices[k++] = c;
                }
            }
        }

        public static int FittingVertexCount(int sides) => 3 * sides + 1;

        public static int FittingIndexCount(int sides) => sides * 9;

        /// <summary>
        /// Write a short capped collar: its base ring sits at <paramref name="origin"/>, it extends along
        /// <paramref name="axis"/>, and the far end has a flat cap. The base is open so it sits flush on a surface.
        /// </summary>
        public static void BuildFitting(Vector3 origin, Vector3 axis, float radius, float length, int sides,
            Vector3[] vertices, Vector3[] vertexNormals, int offset)
        {
            Vector3 a = axis.sqrMagnitude > MinSqrLength ? axis.normalized : Vector3.down;
            Vector3 n = AnyPerpendicular(a);
            Vector3 b = Vector3.Cross(a, n);
            Vector3 end = origin + a * length;
            for (int j = 0; j < sides; j++)
            {
                float angle = 2f * Mathf.PI * j / sides;
                Vector3 outward = n * Mathf.Cos(angle) + b * Mathf.Sin(angle);
                vertices[offset + j] = origin + outward * radius;
                vertexNormals[offset + j] = outward;
                vertices[offset + sides + j] = end + outward * radius;
                vertexNormals[offset + sides + j] = outward;
                vertices[offset + 2 * sides + j] = end + outward * radius;
                vertexNormals[offset + 2 * sides + j] = a;
            }
            vertices[offset + 3 * sides] = end;
            vertexNormals[offset + 3 * sides] = a;
        }

        /// <summary>Write front-outward triangle indices for a fitting built by <see cref="BuildFitting"/>.</summary>
        public static void FillFittingIndices(int sides, int vertexOffset, int[] indices, int indexOffset)
        {
            int k = indexOffset;
            for (int j = 0; j < sides; j++)
            {
                int j2 = (j + 1) % sides;
                int a = vertexOffset + j, b = vertexOffset + j2;
                int c = vertexOffset + sides + j, d = vertexOffset + sides + j2;
                indices[k++] = a; indices[k++] = b; indices[k++] = c;
                indices[k++] = b; indices[k++] = d; indices[k++] = c;
            }
            int center = vertexOffset + 3 * sides;
            for (int j = 0; j < sides; j++)
            {
                indices[k++] = vertexOffset + 2 * sides + j;
                indices[k++] = vertexOffset + 2 * sides + (j + 1) % sides;
                indices[k++] = center;
            }
        }

        static Vector3 AnyPerpendicular(Vector3 t)
        {
            Vector3 reference = Mathf.Abs(t.y) < 0.9f ? Vector3.up : Vector3.right;
            return Vector3.Cross(t, reference).normalized;
        }
    }
}
