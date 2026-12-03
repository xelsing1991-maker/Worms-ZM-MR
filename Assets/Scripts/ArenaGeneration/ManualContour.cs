using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    internal sealed class ManualContour : MonoBehaviour
    {
        private Mesh _mesh;

        internal static bool CanAppend(IReadOnlyList<Vector3> points, Vector3 point)
        {
            var next = new Vector2(point.x, point.z);
            for (var i = 0; i < points.Count; i++)
            {
                var vertex = new Vector2(points[i].x, points[i].z);
                if ((next - vertex).sqrMagnitude < 0.0025f) return false;
                if (i + 2 >= points.Count) continue;
                var following = points[i + 1];
                var last = points[^1];
                if (Intersects(new Vector2(last.x, last.z), next, vertex,
                        new Vector2(following.x, following.z))) return false;
            }
            return true;
        }

        internal static bool CanClose(IReadOnlyList<Vector3> points)
        {
            if (points.Count < 3) return false;
            var first = new Vector2(points[0].x, points[0].z);
            var last = new Vector2(points[^1].x, points[^1].z);
            if ((first - last).sqrMagnitude < 0.0025f) return false;
            for (var i = 1; i < points.Count - 2; i++)
            {
                var a = new Vector2(points[i].x, points[i].z);
                var b = new Vector2(points[i + 1].x, points[i + 1].z);
                if (Intersects(first, last, a, b)) return false;
            }
            return true;
        }

        public static bool TryCreate(IReadOnlyList<Vector3> points, out BattleLane lane)
        {
            lane = null;
            if (points.Count < 3) return false;
            var polygon = new Vector2[points.Count];
            var origin = points[0];
            var min = Vector2.zero;
            var max = Vector2.zero;
            for (var i = 0; i < points.Count; i++)
            {
                var offset = points[i] - origin;
                polygon[i] = new Vector2(offset.x, offset.z);
                min = Vector2.Min(min, polygon[i]);
                max = Vector2.Max(max, polygon[i]);
            }
            for (var i = 0; i < polygon.Length; i++)
            {
                var next = (i + 1) % polygon.Length;
                if ((polygon[i] - polygon[next]).sqrMagnitude < 0.0025f) return false;
                for (var j = i + 2; j < polygon.Length; j++)
                {
                    var end = (j + 1) % polygon.Length;
                    if (end == i) continue;
                    if (Intersects(polygon[i], polygon[next], polygon[j], polygon[end])) return false;
                }
            }

            polygon = RemoveStraightVertices(polygon);
            var bestLength = 0f;
            var bestStart = Vector2.zero;
            var bestEnd = Vector2.zero;
            const int samples = 40;
            for (var axis = 0; axis < 2; axis++)
            for (var row = 1; row < 12; row++)
            {
                Vector2? start = null;
                for (var column = 0; column <= samples; column++)
                {
                    var point = new Vector2(
                        Mathf.Lerp(min.x, max.x, (axis == 0 ? column / (float)samples : row / 12f)),
                        Mathf.Lerp(min.y, max.y, (axis == 0 ? row / 12f : column / (float)samples)));
                    if (!HasStandingRoom(polygon, point)) { start = null; continue; }
                    start ??= point;
                    var length = Vector2.Distance(start.Value, point);
                    if (length <= bestLength) continue;
                    bestLength = length;
                    bestStart = start.Value;
                    bestEnd = point;
                }
            }
            if (bestLength < 0.35f) return false;
            var triangles = new global::Triangulator(polygon).Triangulate();
            if (triangles.Length != (polygon.Length - 2) * 3) return false;

            var center = ToWorld((bestStart + bestEnd) * 0.5f);
            lane = BattleLane.Create(center, ToWorld(bestEnd) - ToWorld(bestStart), Vector3.up,
                bestLength, "MANUAL_CONTOUR", outline: System.Array.ConvertAll(polygon, ToWorld), isManual: true);
            lane.GetComponent<Collider>().enabled = false;
            var surface = new GameObject("Manual polygon");
            surface.transform.position = origin;
            surface.transform.SetParent(lane.transform, true);
            var contour = surface.AddComponent<ManualContour>();
            var vertices = new Vector3[polygon.Length];
            for (var i = 0; i < polygon.Length; i++) vertices[i] = surface.transform.InverseTransformPoint(ToWorld(polygon[i]));
            for (var i = 0; i < triangles.Length; i += 3)
            {
                var a = vertices[triangles[i]];
                if (Vector3.Cross(vertices[triangles[i + 1]] - a, vertices[triangles[i + 2]] - a).y < 0f)
                    (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
            }
            contour._mesh = new Mesh { name = "Manual surface collider", vertices = vertices, triangles = triangles };
            contour._mesh.RecalculateBounds();
            surface.AddComponent<MeshCollider>().sharedMesh = contour._mesh;
            return true;

            Vector3 ToWorld(Vector2 point) => origin + new Vector3(point.x, 0f, point.y);
        }

        private static Vector2[] RemoveStraightVertices(Vector2[] polygon)
        {
            var vertices = new List<Vector2>(polygon);
            for (var i = vertices.Count - 1; i >= 0 && vertices.Count > 3; i--)
            {
                var previous = vertices[(i + vertices.Count - 1) % vertices.Count];
                var current = vertices[i];
                var next = vertices[(i + 1) % vertices.Count];
                if (Vector2.Dot(current - previous, next - current) <= 0f) continue;
                var span = next - previous;
                if (Mathf.Abs(Cross(span, current - previous)) <= 0.001f * span.magnitude)
                    vertices.RemoveAt(i);
            }
            return vertices.ToArray();
        }

        private static bool HasStandingRoom(Vector2[] polygon, Vector2 point)
        {
            if (!Contains(polygon, point)) return false;
            const float clearance = BattleFighter.BodyRadius + 0.005f;
            for (var i = 0; i < polygon.Length; i++)
            {
                var start = polygon[i];
                var edge = polygon[(i + 1) % polygon.Length] - start;
                var fraction = Mathf.Clamp01(Vector2.Dot(point - start, edge) / edge.sqrMagnitude);
                if ((point - (start + edge * fraction)).sqrMagnitude < clearance * clearance)
                    return false;
            }
            return true;
        }

        private static bool Contains(Vector2[] polygon, Vector2 point)
        {
            var inside = false;
            for (var i = 0; i < polygon.Length; i++)
            {
                var a = polygon[i];
                var b = polygon[(i + 1) % polygon.Length];
                if ((a.y > point.y) != (b.y > point.y) &&
                    point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        private static bool Intersects(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            if (Mathf.Max(a.x, b.x) < Mathf.Min(c.x, d.x) || Mathf.Max(c.x, d.x) < Mathf.Min(a.x, b.x) ||
                Mathf.Max(a.y, b.y) < Mathf.Min(c.y, d.y) || Mathf.Max(c.y, d.y) < Mathf.Min(a.y, b.y))
                return false;
            return Cross(b - a, c - a) * Cross(b - a, d - a) <= 0f &&
                   Cross(d - c, a - c) * Cross(d - c, b - c) <= 0f;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
        }
    }
}
