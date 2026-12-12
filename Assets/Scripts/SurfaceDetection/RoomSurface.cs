using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;

namespace RoomBattle
{
    internal static class RoomSurface
    {
        public static bool TryGet(MRUKAnchor anchor, out Rect rectangle, out float depth, out bool isPlane)
        {
            rectangle = default;
            depth = 0;
            isPlane = false;
            const MRUKAnchor.SceneLabels excluded = MRUKAnchor.SceneLabels.CEILING | MRUKAnchor.SceneLabels.WALL_FACE |
                MRUKAnchor.SceneLabels.INVISIBLE_WALL_FACE | MRUKAnchor.SceneLabels.INNER_WALL_FACE;
            if (!anchor || anchor.HasAnyLabel(excluded) || Vector3.Dot(anchor.transform.forward, Vector3.up) < 0.985f)
                return false;

            if (anchor.PlaneRect is Rect plane && IsPlayable(plane))
            {
                rectangle = plane;
                isPlane = true;
                return true;
            }

            if (anchor.VolumeBounds is not Bounds volume)
                return false;

            rectangle = Rect.MinMaxRect(volume.min.x, volume.min.y, volume.max.x, volume.max.y);
            depth = volume.max.z;
            return IsPlayable(rectangle);
        }

        // A furniture anchor need not point upward: choose its highest upward-facing box face.
        public static bool TryGetTopSurface(MRUKAnchor anchor, out Vector3[] outline)
        {
            outline = null;
            if (!anchor || anchor.HasAnyLabel(MRUKAnchor.SceneLabels.GLOBAL_MESH)) return false;
            if (TryGet(anchor, out var rect, out var depth, out var isPlane) && isPlane)
            {
                var boundary = ReadPlaneBoundary(anchor, out _);
                if (anchor.PlaneBoundary2D?.Count >= 3 && boundary == null) return false;
                boundary ??= new[] { rect.min, new Vector2(rect.xMax, rect.yMin), rect.max,
                    new Vector2(rect.xMin, rect.yMax) };
                outline = new Vector3[boundary.Length];
                for (var i = 0; i < boundary.Length; i++)
                    outline[i] = anchor.transform.TransformPoint(new Vector3(boundary[i].x, boundary[i].y, depth));
                return true;
            }
            const MRUKAnchor.SceneLabels excluded = MRUKAnchor.SceneLabels.CEILING | MRUKAnchor.SceneLabels.WALL_FACE |
                MRUKAnchor.SceneLabels.INVISIBLE_WALL_FACE | MRUKAnchor.SceneLabels.INNER_WALL_FACE;
            if (anchor.HasAnyLabel(excluded) || anchor.VolumeBounds is not Bounds bounds) return false;
            var axes = new[] { anchor.transform.TransformVector(Vector3.right),
                anchor.transform.TransformVector(Vector3.up), anchor.transform.TransformVector(Vector3.forward) };
            var top = 0;
            for (var i = 1; i < 3; i++)
                if (Mathf.Abs(Vector3.Dot(axes[i].normalized, Vector3.up)) >
                    Mathf.Abs(Vector3.Dot(axes[top].normalized, Vector3.up))) top = i;
            if (Mathf.Abs(Vector3.Dot(axes[top].normalized, Vector3.up)) < 0.94f) return false;
            var a = (top + 1) % 3;
            var b = (top + 2) % 3;
            var extent = bounds.extents;
            var right = axes[a] * extent[a];
            var forward = axes[b] * extent[b];
            if (Mathf.Min(right.magnitude, forward.magnitude) < 0.05f ||
                Mathf.Max(right.magnitude, forward.magnitude) < 0.08f) return false;
            var center = anchor.transform.TransformPoint(bounds.center) + axes[top] * extent[top] *
                Mathf.Sign(Vector3.Dot(axes[top], Vector3.up));
            outline = new[] { center - right - forward, center + right - forward,
                center + right + forward, center - right + forward };
            return true;
        }

        private static bool IsPlayable(Rect rectangle) =>
            Mathf.Max(rectangle.width, rectangle.height) >= 0.16f &&
            Mathf.Min(rectangle.width, rectangle.height) >= 0.10f;

        public static Vector2[] ReadPlaneBoundary(MRUKAnchor anchor, out int[] triangles)
        {
            triangles = null;
            var boundary = anchor.PlaneBoundary2D;
            if (boundary == null || boundary.Count < 3) return null;
            var polygon = new List<Vector2>(boundary.Count);
            foreach (var point in boundary)
            {
                if (!float.IsFinite(point.x) || !float.IsFinite(point.y)) return null;
                if (polygon.Count == 0 || (point - polygon[^1]).sqrMagnitude > 0.000001f)
                    polygon.Add(point);
            }
            if (polygon.Count > 1 && (polygon[0] - polygon[^1]).sqrMagnitude <= 0.000001f)
                polygon.RemoveAt(polygon.Count - 1);
            if (polygon.Count < 3) return null;
            var points = polygon.ToArray();
            triangles = new global::Triangulator(points).Triangulate();
            return triangles.Length == (points.Length - 2) * 3 ? points : null;
        }

        public static IEnumerable<Vector3[]> FindHorizontalMeshPatches(MRUKAnchor anchor,
            IReadOnlyList<BattleLane> existingSurfaces)
        {
            var mesh = anchor.GlobalMesh;
            if (!mesh || !mesh.isReadable) yield break;
            var vertices = mesh.vertices;
            var topologyIds = new int[vertices.Length];
            var topologyByPosition = new Dictionary<Vector3Int, int>();
            for (var i = 0; i < vertices.Length; i++)
            {
                var position = vertices[i];
                var key = Vector3Int.RoundToInt(position * 1000f);
                if (!topologyByPosition.TryGetValue(key, out var id))
                    topologyByPosition.Add(key, id = topologyByPosition.Count);
                topologyIds[i] = id;
                vertices[i] = anchor.transform.TransformPoint(position);
            }
            var indices = mesh.triangles;
            var count = indices.Length / 3;
            var heights = new float[count];
            var visited = new bool[count];
            var neighbors = new Dictionary<(int A, int B), List<int>>();
            for (var face = 0; face < count; face++)
            {
                var index = face * 3;
                var a = vertices[indices[index]];
                var b = vertices[indices[index + 1]];
                var c = vertices[indices[index + 2]];
                var center = (a + b + c) / 3f;
                if (Vector3.Dot(Vector3.Cross(b - a, c - a).normalized, Vector3.up) < 0.985f ||
                    IsCoveredByExistingSurface(center, existingSurfaces))
                {
                    visited[face] = true;
                    continue;
                }
                heights[face] = center.y;
                for (var corner = 0; corner < 3; corner++)
                {
                    var edge = MeshEdge(topologyIds[indices[index + corner]], topologyIds[indices[index + (corner + 1) % 3]]);
                    if (!neighbors.TryGetValue(edge, out var faces))
                        neighbors.Add(edge, faces = new List<int>());
                    faces.Add(face);
                }
            }

            var queue = new Queue<int>();
            var patch = new List<Vector3>();
            for (var seed = 0; seed < count; seed++)
            {
                if (visited[seed]) continue;
                patch.Clear();
                visited[seed] = true;
                queue.Enqueue(seed);
                while (queue.Count > 0)
                {
                    var face = queue.Dequeue();
                    for (var corner = 0; corner < 3; corner++)
                    {
                        var index = face * 3;
                        var vertex = indices[index + corner];
                        patch.Add(vertices[vertex]);
                        var edge = MeshEdge(topologyIds[vertex], topologyIds[indices[index + (corner + 1) % 3]]);
                        foreach (var neighbor in neighbors[edge])
                        {
                            if (visited[neighbor] || Mathf.Abs(heights[neighbor] - heights[seed]) > 0.02f) continue;
                            visited[neighbor] = true;
                            queue.Enqueue(neighbor);
                        }
                    }
                }
                yield return patch.ToArray();
            }
        }

        private static (int A, int B) MeshEdge(int first, int second) =>
            first < second ? (first, second) : (second, first);

        private static bool IsCoveredByExistingSurface(Vector3 point, IReadOnlyList<BattleLane> surfaces)
        {
            foreach (var surface in surfaces)
                if (Mathf.Abs(Vector3.Dot(point - surface.transform.position, surface.Normal)) <= 0.035f &&
                    surface.ContainsSurfacePoint(point))
                    return true;
            return false;
        }
    }
}
