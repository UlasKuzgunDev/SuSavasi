using System;
using System.Collections.Generic;
using UnityEngine;

namespace WaterWar.Client.Effects
{
    /// <summary>
    /// Client-only visual: a tube from the back tank to the pistol grip, rebuilt after animation each frame.
    /// Never put this on a NetworkObject prefab (decision #16); add it to a spawned player on the client with
    /// <see cref="Attach"/>. The curve passes through every anchor in order, so the hose never detaches from the
    /// tank or the grip.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    [DefaultExecutionOrder(100)]
    public class WaterHose : MonoBehaviour
    {
        public const int MinAnchors = 2;

        [Tooltip("Ordered from the tank outlet to the pistol grip.")]
        [SerializeField] Transform[] anchors;
        [SerializeField] float radius = 0.02f;
        [SerializeField, Range(3, 12)] int sides = 6;
        [SerializeField, Range(4, 32)] int segments = 28;
        [Tooltip("Collar where the hose meets the tank and the pistol. Radius is slightly wider than the hose.")]
        [SerializeField] float fittingRadius = 0.03f;
        [SerializeField] float fittingLength = 0.035f;

        [Tooltip("Used by Attach: one anchor per entry, ordered from the tank outlet to the pistol grip. Offsets are in bone-local space.")]
        [SerializeField] AnchorSpec[] anchorSpecs =
        {
            // The first and last two anchors set the exit direction of the hose at the collars.
            // Tank outlet: exact bottom center of the tank, leaving straight down.
            new AnchorSpec { bone = "Chest", localOffset = new Vector3(0f, -0.10f, -0.245f) },
            new AnchorSpec { bone = "Chest", localOffset = new Vector3(0f, -0.19f, -0.245f) },
            // Behind the hip, then the right flank outside the hip.
            new AnchorSpec { bone = "Spine", localOffset = new Vector3(0.18f, -0.11f, -0.27f) },
            new AnchorSpec { bone = "Spine", localOffset = new Vector3(0.34f, 0.10f, 0.10f) },
            // Outside the elbow, so the hose passes behind and beside the arm and follows it when it raises.
            new AnchorSpec { bone = "RightLowerArm", localOffset = new Vector3(0.18f, 0.10f, 0.12f) },
            // Pistol inlet: top of the decorative tank cap, entering from above and slightly behind.
            new AnchorSpec { bone = "WeaponSocket", localOffset = new Vector3(0.16f, 0.24f, 0f) },
            new AnchorSpec { bone = "WeaponSocket", localOffset = new Vector3(0.04f, 0.21f, 0.03f) },
            new AnchorSpec { bone = "WeaponSocket", localOffset = new Vector3(0f, 0.167f, 0.043f) },
        };

        MeshFilter meshFilter;
        MeshRenderer meshRenderer;
        Mesh mesh;
        Vector3[] control;
        Vector3[] points, tangents, normals, vertices, vertexNormals;
        int[] indices;
        int builtSides, builtSegments;

        public Transform[] Anchors => anchors;

        public float Radius => radius;
        public float FittingLength => fittingLength;
        public AnchorSpec[] AnchorSpecs => anchorSpecs;

        /// <summary>A hose anchor placed at <see cref="localOffset"/> in the local space of the named bone.</summary>
        [Serializable]
        public struct AnchorSpec
        {
            public string bone;
            public Vector3 localOffset;
        }

        public void SetAnchors(Transform[] newAnchors) => anchors = newAnchors;

        /// <summary>
        /// Instantiate the hose prefab under a spawned player and create its anchors on the bones named in the
        /// prefab's anchor specs. Client only; call once per player. Returns the existing hose if one is attached,
        /// or null (with a warning) when a bone is missing.
        /// </summary>
        public static WaterHose Attach(WaterHose prefab, Transform playerRoot)
        {
            if (prefab == null || playerRoot == null)
                return null;

            var existing = playerRoot.GetComponentInChildren<WaterHose>(true);
            if (existing != null)
                return existing;

            var specs = prefab.anchorSpecs;
            if (specs == null || specs.Length < MinAnchors)
            {
                Debug.LogWarning($"WaterHose.Attach: {prefab.name} needs at least {MinAnchors} anchor specs; hose not attached.", prefab);
                return null;
            }

            var bones = new Dictionary<string, Transform>();
            foreach (var t in playerRoot.GetComponentsInChildren<Transform>(true))
                bones[t.name] = t;

            var resolved = new Transform[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                if (!bones.TryGetValue(specs[i].bone, out resolved[i]))
                {
                    Debug.LogWarning($"WaterHose.Attach: bone '{specs[i].bone}' not found under {playerRoot.name}; hose not attached.", playerRoot);
                    return null;
                }
            }

            var created = new Transform[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                var anchor = new GameObject("HoseAnchor_" + i).transform;
                anchor.SetParent(resolved[i], false);
                anchor.localPosition = specs[i].localOffset;
                created[i] = anchor;
            }

            var hose = Instantiate(prefab, playerRoot);
            hose.name = prefab.name;
            hose.transform.localPosition = Vector3.zero;
            hose.transform.localRotation = Quaternion.identity;
            hose.anchors = created;
            return hose;
        }

        void Awake()
        {
            meshFilter = GetComponent<MeshFilter>();
            meshRenderer = GetComponent<MeshRenderer>();
        }

        void OnDestroy()
        {
            if (mesh != null)
                Destroy(mesh);
        }

        void LateUpdate() => Rebuild();

        /// <summary>Rebuild the tube now; hide the renderer when an anchor is missing.</summary>
        public void Rebuild()
        {
            if (meshRenderer == null)
                Awake();

            if (!HasAllAnchors())
            {
                meshRenderer.enabled = false;
                return;
            }

            EnsureBuffers();

            // Work in this transform's space so the mesh follows the owner without per-vertex world conversion.
            for (int i = 0; i < anchors.Length; i++)
                control[i] = transform.InverseTransformPoint(anchors[i].position);

            int rings = HoseGeometry.AlignedSegments(segments, anchors.Length) + 1;
            HoseGeometry.SampleSpline(control, anchors.Length, points, rings);
            HoseGeometry.ComputeFrames(points, rings, tangents, normals);
            HoseGeometry.BuildTube(points, tangents, normals, rings, radius, sides, vertices, vertexNormals);

            // Collars follow the hose direction at each end: the first two and last two control points define it.
            int last = anchors.Length - 1;
            int fittingStart = HoseGeometry.VertexCount(rings, sides);
            HoseGeometry.BuildFitting(control[0], control[1] - control[0], fittingRadius, fittingLength, sides,
                vertices, vertexNormals, fittingStart);
            HoseGeometry.BuildFitting(control[last], control[last - 1] - control[last], fittingRadius, fittingLength,
                sides, vertices, vertexNormals, fittingStart + HoseGeometry.FittingVertexCount(sides));

            mesh.SetVertices(vertices);
            mesh.SetNormals(vertexNormals);
            mesh.RecalculateBounds();
            meshRenderer.enabled = true;
        }

        bool HasAllAnchors()
        {
            if (anchors == null || anchors.Length < MinAnchors)
                return false;
            foreach (var anchor in anchors)
                if (anchor == null)
                    return false;
            return true;
        }

        void EnsureBuffers()
        {
            if (mesh != null && control.Length == anchors.Length && builtSides == sides && builtSegments == HoseGeometry.AlignedSegments(segments, anchors.Length))
                return;

            int rings = HoseGeometry.AlignedSegments(segments, anchors.Length) + 1;
            int hoseIndexCount = HoseGeometry.IndexCount(rings, sides);
            int fittingVertices = HoseGeometry.FittingVertexCount(sides);
            int vertexCount = HoseGeometry.VertexCount(rings, sides) + 2 * fittingVertices;
            control = new Vector3[anchors.Length];
            points = new Vector3[rings];
            tangents = new Vector3[rings];
            normals = new Vector3[rings];
            vertices = new Vector3[vertexCount];
            vertexNormals = new Vector3[vertexCount];
            indices = new int[hoseIndexCount + 2 * HoseGeometry.FittingIndexCount(sides)];
            HoseGeometry.FillIndices(rings, sides, indices);
            int firstFitting = HoseGeometry.VertexCount(rings, sides);
            HoseGeometry.FillFittingIndices(sides, firstFitting, indices, hoseIndexCount);
            HoseGeometry.FillFittingIndices(sides, firstFitting + fittingVertices, indices,
                hoseIndexCount + HoseGeometry.FittingIndexCount(sides));

            if (mesh == null)
            {
                mesh = new Mesh { name = "WaterHoseMesh" };
                mesh.MarkDynamic();
            }
            else
            {
                mesh.Clear();
            }

            mesh.SetVertices(vertices);
            mesh.SetIndices(indices, MeshTopology.Triangles, 0);
            meshFilter.sharedMesh = mesh;
            builtSides = sides;
            builtSegments = HoseGeometry.AlignedSegments(segments, anchors.Length);
        }
    }
}
