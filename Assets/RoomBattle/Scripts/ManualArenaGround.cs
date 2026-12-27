using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    internal sealed class ManualArenaGround : MonoBehaviour
    {
        private int Resolution { get; set; }
        private Mesh _mesh;
        private Texture2D _texture;
        private Material _material;
        private Color32[] _grass;
        private Color32[] _surface;
        private Vector2 _min;
        private Vector2 _size;
        private BattleLane _lane;
        private bool _damaged, _dirty;
        private int _rows;

        internal void Initialize(BattleLane lane, float width, IReadOnlyList<Vector3> outline)
        {
            _lane = lane;
            Resolution = width <= 0.2f && lane.IsProcedural ? 64 : 256;
            _rows=Resolution==64 ? 512 : Resolution;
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
            _texture = new Texture2D(Resolution, _rows, TextureFormat.RGBA32, true)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            _material = new Material(shader) { mainTexture = _texture, renderQueue = 2490 };
            GetComponent<MeshRenderer>().sharedMaterial = _material;
            _grass = new Color32[Resolution * _rows];
            _surface = new Color32[_grass.Length];
            for (var y = 0; y < _rows; y++)
            for (var x = 0; x < Resolution; x++)
            {
                var noise = Mathf.PerlinNoise(x * _size.x * 5f / Resolution, y * _size.y * 5f / _rows);
                var grain = Mathf.PerlinNoise(x * 0.73f, y * 0.67f);
                _grass[y * Resolution + x] = Color.Lerp(new Color(0.20f, 0.35f, 0.10f),
                    new Color(0.49f, 0.63f, 0.23f), noise * 0.75f + grain * 0.25f);
            }
            _damaged = true;
            ResetDamage();
        }

        internal void TintIsland(Color color)
        {
            if (!_texture) return;
            for (int i=0;i<_grass.Length;i++)
            {
                float light = .74f + _grass[i].g / 530f;
                _grass[i] = new Color(color.r*light,color.g*light,color.b*light,1f);
            }
            _damaged = true;
            ResetDamage();
        }

        internal void Cut(Rect hole)
        {
            if (!_texture) return;
            var x0 = Mathf.Clamp(Mathf.RoundToInt((hole.xMin + 0.5f) * Resolution), 0, Resolution);
            var x1 = Mathf.Clamp(Mathf.RoundToInt((hole.xMax + 0.5f) * Resolution), 0, Resolution);
            var y0 = Mathf.Clamp(Mathf.RoundToInt((hole.yMin + 0.5f) * _rows), 0, _rows);
            var y1 = Mathf.Clamp(Mathf.RoundToInt((hole.yMax + 0.5f) * _rows), 0, _rows);
            if(x0>=x1 || y0>=y1) return;
            for (var y = y0; y < y1; y++)
            for (var x = x0; x < x1; x++)
            {
                int i=y*Resolution+x;
                if (_surface[i].a==0) continue;
                _surface[i].a=0;
                _dirty=_damaged=true;
            }
        }

        internal void FlushCuts()
        {
            if (_dirty) Upload();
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
            _dirty=false;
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
