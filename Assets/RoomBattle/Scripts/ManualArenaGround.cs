using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    internal sealed class ManualArenaGround : MonoBehaviour
    {
        private const int Resolution = 256;
        private Mesh _mesh;
        private Texture2D _texture;
        private Material _material;
        private Color32[] _grass;
        private Color32[] _surface;
        private Vector2 _min;
        private Vector2 _size;
        private BattleLane _lane;
        private bool _damaged;

        internal void Initialize(BattleLane lane, float width, IReadOnlyList<Vector3> outline)
        {
            _lane = lane;
            var half = new Vector2(width, lane.Length) * 0.5f;
            var polygon = outline == null
                ? new[] { -half, new Vector2(-half.x, half.y), half, new Vector2(half.x, -half.y) }
                : new Vector2[outline.Count];
            if (outline != null)
                for (var i = 0; i < polygon.Length; i++) polygon[i] = ToPlane(outline[i]);

            _min = polygon[0];
            var max = _min;
            foreach (var point in polygon)
            {
                _min = Vector2.Min(_min, point);
                max = Vector2.Max(max, point);
            }
            _size = max - _min;
            var vertices = new Vector3[polygon.Length];
            var uv = new Vector2[polygon.Length];
            var colors = new Color32[polygon.Length];
            for (var i = 0; i < polygon.Length; i++)
            {
                var point = polygon[i];
                var world = lane.transform.position + lane.transform.right * point.x +
                    lane.Tangent * point.y + lane.Normal * 0.002f;
                vertices[i] = transform.InverseTransformPoint(world);
                uv[i] = new Vector2((point.x - _min.x) / _size.x, (point.y - _min.y) / _size.y);
                colors[i] = new Color32(255, 255, 255, 255);
            }
            _mesh = new Mesh { name = "Manual arena ground", vertices = vertices, uv = uv, colors32 = colors,
                triangles = new global::Triangulator(polygon).Triangulate() };
            _mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            var shader = Shader.Find("Sprites/Default");
            if (!shader) return;
            _texture = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, true)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            _material = new Material(shader) { mainTexture = _texture, renderQueue = 2490 };
            GetComponent<MeshRenderer>().sharedMaterial = _material;
            _grass = new Color32[Resolution * Resolution];
            _surface = new Color32[_grass.Length];
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                var noise = Mathf.PerlinNoise(x * _size.x * 5f / Resolution, y * _size.y * 5f / Resolution);
                var grain = Mathf.PerlinNoise(x * 0.73f, y * 0.67f);
                _grass[y * Resolution + x] = Color.Lerp(new Color(0.20f, 0.35f, 0.10f),
                    new Color(0.49f, 0.63f, 0.23f), noise * 0.75f + grain * 0.25f);
            }
            _damaged = true;
            ResetDamage();
        }

        internal void MarkBlast(Vector3 worldPoint, float radius)
        {
            if (!_texture) return;
            var height = Vector3.Dot(worldPoint - _lane.transform.position, _lane.Normal);
            radius *= 0.7f;
            if (Mathf.Abs(height) >= radius) return;
            radius = Mathf.Sqrt(radius * radius - height * height);
            var center = ToPlane(worldPoint) - _min;
            var pixel = new Vector2(_size.x / Resolution, _size.y / Resolution);
            var minX = Mathf.Max(0, Mathf.FloorToInt((center.x - radius) / pixel.x));
            var maxX = Mathf.Min(Resolution - 1, Mathf.CeilToInt((center.x + radius) / pixel.x));
            var minY = Mathf.Max(0, Mathf.FloorToInt((center.y - radius) / pixel.y));
            var maxY = Mathf.Min(Resolution - 1, Mathf.CeilToInt((center.y + radius) / pixel.y));
            var changed = false;
            for (var y = minY; y <= maxY; y++)
            for (var x = minX; x <= maxX; x++)
            {
                var delta = new Vector2((x + 0.5f) * pixel.x, (y + 0.5f) * pixel.y) - center;
                var edge = Mathf.PerlinNoise(x * 0.32f, y * 0.32f) * 0.20f + 0.8f;
                var depth = 1f - delta.magnitude / (radius * edge);
                if (depth <= 0f) continue;
                var index = y * Resolution + x;
                var soil = Color.Lerp(new Color(0.39f, 0.25f, 0.13f), new Color(0.16f, 0.10f, 0.06f), depth);
                var mark = (Color32)Color.Lerp(_grass[index], soil, Mathf.Clamp01(depth * 6f));
                if (mark.g >= _surface[index].g) continue;
                _surface[index] = mark;
                changed = true;
            }
            if (!changed) return;
            _damaged = true;
            Upload();
        }

        internal void ResetDamage()
        {
            if (!_damaged || !_texture) return;
            System.Array.Copy(_grass, _surface, _grass.Length);
            _damaged = false;
            Upload();
        }

        private Vector2 ToPlane(Vector3 point)
        {
            var offset = point - _lane.transform.position;
            return new Vector2(Vector3.Dot(offset, _lane.transform.right), Vector3.Dot(offset, _lane.Tangent));
        }

        private void Upload()
        {
            _texture.SetPixels32(_surface);
            _texture.Apply();
        }

        private void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
            if (_material) Destroy(_material);
            if (_texture) Destroy(_texture);
        }
    }
}
