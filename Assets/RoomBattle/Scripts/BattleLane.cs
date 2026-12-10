using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    public sealed class BattleLane : MonoBehaviour
    {
        public Vector3 Tangent => transform.forward;
        public Vector3 Normal => transform.up;
        public float Length { get; private set; }
        internal bool IsManual { get; private set; }
        public float Width => _rightEdge - _leftEdge;
        private float _leftEdge, _rightEdge;
        private Vector2[] _contour;
        public float MinDistance { get; private set; }
        public float MaxDistance { get; private set; }
        public float MinSide => Mathf.Min(0f, _leftEdge + BattleFighter.BodyRadius);
        public float MaxSide => Mathf.Max(0f, _rightEdge - BattleFighter.BodyRadius);
        public Vector3 SurfacePoint(float distance, float lateral, float height) =>
            Point(distance, height) + transform.right * lateral;
        private GameObject _preview;
        private Mesh _previewMesh;
        private Mesh _supportMesh;
        internal MeshCollider MeshSupport { get; private set; }
        private Material _previewMaterial;
        private ManualArenaGround _manualGround;
        private bool _playingOnManualGround;
        private bool _virtualGround;
        private GameObject _virtualPatch;
        private Material _virtualMaterial;

        internal void SetVirtualGround(bool visible)
        {
            _virtualGround = visible;
            if (visible && !_manualGround && !MeshSupport)
            {
                var ground = new GameObject("Virtual arena ground");
                ground.transform.SetParent(transform, false);
                ground.AddComponent<MeshFilter>();
                ground.AddComponent<MeshRenderer>();
                _manualGround = ground.AddComponent<ManualArenaGround>();
                List<Vector3> outline = null;
                if (_contour != null)
                {
                    outline = new List<Vector3>(_contour.Length);
                    foreach (var point in _contour) outline.Add(SurfacePoint(point.y, point.x, 0f));
                }
                _manualGround.Initialize(this, Width, outline);
            }
            if (visible && MeshSupport && !_virtualPatch)
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader)
                {
                    _virtualPatch = new GameObject("Virtual scanned ground");
                    _virtualPatch.transform.SetParent(transform, false);
                    _virtualPatch.transform.position += Normal * 0.002f;
                    _virtualPatch.AddComponent<MeshFilter>().sharedMesh = _supportMesh;
                    _virtualMaterial = new Material(shader) { color = new Color(0.3f, 0.42f, 0.18f) };
                    _virtualPatch.AddComponent<MeshRenderer>().sharedMaterial = _virtualMaterial;
                }
            }
            if (_manualGround) _manualGround.gameObject.SetActive((visible && IsManual) || (_playingOnManualGround && IsManual) || _virtualGround);
            if (_virtualPatch) _virtualPatch.SetActive(visible);
        }

        internal void ShowManualGround(bool visible)
        {
            _playingOnManualGround = visible;
            if (_manualGround) _manualGround.gameObject.SetActive((visible && IsManual) || _virtualGround);
        }

        internal void ResetGroundDamage() => _manualGround?.ResetDamage();
        internal void MarkGroundBlast(Vector3 point, float radius) => _manualGround?.MarkBlast(point, radius);

        private Color PreviewColor(float opacity) => IsManual
            ? new Color(0.18f, 1f, 0.53f, opacity)
            : new Color(0.08f, 0.72f, 1f, opacity);

        public static BattleLane Create(Vector3 center, Vector3 tangent, Vector3 normal, float length,
            string label, float width = 0.025f, IReadOnlyList<Vector3> outline = null, bool isManual = false,
            Vector3[] meshPatch = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = $"BattleLane_{label}";
            var lane = go.AddComponent<BattleLane>();
            lane.IsManual = isManual;
            lane.Length = Mathf.Max(0.08f, length);
            lane.MaxDistance = isManual ? lane.Length * 0.5f - BattleFighter.BodyRadius : lane.Length * 0.46f;
            lane.MinDistance = -lane.MaxDistance;
            lane._leftEdge = -width * 0.5f;
            lane._rightEdge = width * 0.5f;
            go.transform.position = center;
            go.transform.rotation = Quaternion.LookRotation(tangent, normal);
            var hasOutline = outline != null && outline.Count >= 3;
            if (hasOutline) lane.SetContourBounds(outline);
            go.transform.localScale = new Vector3(width, 0.008f, lane.Length);
            var renderer = go.GetComponent<Renderer>();
            renderer.enabled = meshPatch == null && !hasOutline && width <= 0.025f;
            if (meshPatch != null)
                lane.CreateMeshSurface(meshPatch);
            else if (renderer.enabled)
                renderer.material.color = new Color(0.1f, 1f, 0.55f, 0.85f);
            else if (hasOutline)
                lane.CreateContourPreview(outline);
            else
                lane.CreatePreview(width, lane.Length, isManual ? lane.Length : length + 0.10f);
            if (isManual && !hasOutline) go.GetComponent<BoxCollider>().center = Vector3.down * 0.5f;
            if (isManual)
            {
                var ground = new GameObject("Manual arena ground");
                ground.transform.SetParent(go.transform, false);
                _ = ground.AddComponent<MeshFilter>();
                _ = ground.AddComponent<MeshRenderer>();
                lane._manualGround = ground.AddComponent<ManualArenaGround>();
                lane._manualGround.Initialize(lane, width, outline);
            }
            return lane;
        }

        private void CreateMeshSurface(Vector3[] patch)
        {
            var vertices = new Vector3[patch.Length];
            var indices = new int[patch.Length];
            for (var i = 0; i < patch.Length; i++)
            {
                vertices[i] = transform.InverseTransformPoint(patch[i]);
                indices[i] = i;
            }
            _supportMesh = new Mesh { name = "Scanned horizontal patch" };
            if (vertices.Length > ushort.MaxValue) _supportMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            _supportMesh.vertices = vertices;
            _supportMesh.triangles = indices;
            _supportMesh.RecalculateBounds();
            MeshSupport = gameObject.AddComponent<MeshCollider>();
            MeshSupport.sharedMesh = _supportMesh;

            var shader = Shader.Find("Sprites/Default");
            if (!shader) return;
            _preview = new GameObject("Scanned mesh patch preview");
            _preview.transform.SetParent(transform, false);
            _preview.transform.position += Normal * 0.003f;
            _previewMaterial = new Material(shader) { color = PreviewColor(0.25f) };
            _preview.AddComponent<MeshFilter>().sharedMesh = _supportMesh;
            _preview.AddComponent<MeshRenderer>().sharedMaterial = _previewMaterial;
        }

        private void SetContourBounds(IReadOnlyList<Vector3> outline)
        {
            _leftEdge = _rightEdge = 0f;
            _contour = new Vector2[outline.Count];
            var minDistance = 0f;
            var maxDistance = 0f;
            for (var i = 0; i < outline.Count; i++)
            {
                var displacement = outline[i] - transform.position;
                var side = Vector3.Dot(displacement, transform.right);
                var distance = Vector3.Dot(displacement, Tangent);
                _contour[i] = new Vector2(side, distance);
                _leftEdge = Mathf.Min(_leftEdge, side);
                _rightEdge = Mathf.Max(_rightEdge, side);
                minDistance = Mathf.Min(minDistance, distance);
                maxDistance = Mathf.Max(maxDistance, distance);
            }
            MinDistance = Mathf.Min(0f, minDistance + BattleFighter.BodyRadius);
            MaxDistance = Mathf.Max(0f, maxDistance - BattleFighter.BodyRadius);
        }

        internal bool ContainsSurfacePoint(Vector3 point)
        {
            var displacement = point - transform.position;
            var side = Vector3.Dot(displacement, transform.right);
            var distance = Vector3.Dot(displacement, Tangent);
            if (_contour == null)
                return side >= _leftEdge && side <= _rightEdge && Mathf.Abs(distance) <= Length * 0.5f;
            var inside = false;
            for (var i = 0; i < _contour.Length; i++)
            {
                var a = _contour[i];
                var b = _contour[(i + 1) % _contour.Length];
                if ((a.y > distance) != (b.y > distance) &&
                    side < a.x + (b.x - a.x) * (distance - a.y) / (b.y - a.y))
                    inside = !inside;
            }
            return inside;
        }

        internal bool HasSupportedFootprint(Vector3 center, float halfWidth, float halfLength)
        {
            var right = transform.right * halfWidth;
            var forward = Tangent * halfLength;
            var normal = Normal;
            for (var side = -1; side <= 1; side++)
            for (var along = -1; along <= 1; along++)
            {
                var point = center + right * side + forward * along;
                if (!ContainsSurfacePoint(point)) return false;
                var ray = new Ray(point + normal * 0.02f, -normal);
                var supported = MeshSupport ? MeshSupport.Raycast(ray, out var hit, 0.05f) :
                    Physics.Raycast(ray, out hit, 0.05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (!supported ||
                    Vector3.Dot(hit.normal, normal) < 0.9f ||
                    hit.collider.GetComponentInParent<BattleFighter>()) return false;
            }
            return true;
        }

        public void ShowPreview(bool visible)
        {
            if (_preview) _preview.SetActive(visible);
            if (_manualGround) _manualGround.gameObject.SetActive((visible && IsManual) || (_playingOnManualGround && IsManual) || _virtualGround);
        }

        private void CreateContourPreview(IReadOnlyList<Vector3> points)
        {
            var shader = Shader.Find("Sprites/Default");
            if (!shader) return;
            _preview = new GameObject("Surface contour preview");
            _preview.transform.SetParent(transform, false);
            _previewMaterial = new Material(shader);
            var line = _preview.AddComponent<LineRenderer>();
            line.sharedMaterial = _previewMaterial;
            line.useWorldSpace = false;
            line.loop = true;
            line.startWidth = line.endWidth = 0.005f;
            line.startColor = line.endColor = PreviewColor(0.85f);
            line.positionCount = points.Count;
            var vertices = new Vector3[points.Count];
            var polygon = new Vector2[points.Count];
            var colors = new Color[points.Count];
            for (var i = 0; i < points.Count; i++)
            {
                line.SetPosition(i, _preview.transform.InverseTransformPoint(points[i] + Normal * 0.009f));
                vertices[i] = _preview.transform.InverseTransformPoint(points[i] + Normal * 0.004f);
                polygon[i] = new Vector2(vertices[i].x, vertices[i].z);
                colors[i] = PreviewColor(0.16f);
            }
            var triangles = new global::Triangulator(polygon).Triangulate();
            if (triangles.Length != (points.Count - 2) * 3) return;
            _previewMesh = new Mesh { name = "Surface contour fill", vertices = vertices, colors = colors, triangles = triangles };
            _previewMesh.RecalculateBounds();
            _preview.AddComponent<MeshFilter>().sharedMesh = _previewMesh;
            _preview.AddComponent<MeshRenderer>().sharedMaterial = _previewMaterial;
        }

        private void CreatePreview(float width, float colliderLength, float length)
        {
            var shader = Shader.Find("Sprites/Default");
            if (!shader) return;
            _preview = new GameObject("Surface grid");
            _preview.transform.SetParent(transform, false);
            _preview.transform.localScale = new Vector3(1f / width, 125f, 1f / colliderLength);

            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var indices = new List<int>();
            var halfWidth = width * 0.5f;
            var halfLength = length * 0.5f;

            void Strip(float x0, float z0, float x1, float z1, float opacity)
            {
                var first = vertices.Count;
                vertices.Add(new Vector3(x0, 0.009f, z0));
                vertices.Add(new Vector3(x0, 0.009f, z1));
                vertices.Add(new Vector3(x1, 0.009f, z1));
                vertices.Add(new Vector3(x1, 0.009f, z0));
                for (var i = 0; i < 4; i++) colors.Add(PreviewColor(opacity));
                indices.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }

            var columns = Mathf.Clamp(Mathf.CeilToInt(width / 0.12f), 1, 48);
            var rows = Mathf.Clamp(Mathf.CeilToInt(length / 0.12f), 1, 48);
            for (var x = 0; x <= columns; x++)
            {
                var edge = x == 0 || x == columns;
                var center = Mathf.Lerp(-halfWidth, halfWidth, (float)x / columns);
                var thickness = edge ? 0.004f : 0.0015f;
                Strip(center - thickness, -halfLength, center + thickness, halfLength, edge ? 0.9f : 0.35f);
            }
            for (var z = 0; z <= rows; z++)
            {
                var edge = z == 0 || z == rows;
                var center = Mathf.Lerp(-halfLength, halfLength, (float)z / rows);
                var thickness = edge ? 0.004f : 0.0015f;
                Strip(-halfWidth, center - thickness, halfWidth, center + thickness, edge ? 0.9f : 0.35f);
            }
            _previewMesh = new Mesh { name = "Room surface grid" };
            _previewMesh.SetVertices(vertices);
            _previewMesh.SetColors(colors);
            _previewMesh.SetTriangles(indices, 0);
            _preview.AddComponent<MeshFilter>().sharedMesh = _previewMesh;
            _previewMaterial = new Material(shader);
            _preview.AddComponent<MeshRenderer>().sharedMaterial = _previewMaterial;
        }

        private void OnDestroy()
        {
            if (_virtualMaterial) Destroy(_virtualMaterial);
            if (_supportMesh) Destroy(_supportMesh);
            if (_previewMesh) Destroy(_previewMesh);
            if (_previewMaterial) Destroy(_previewMaterial);
        }

        public Vector3 Point(float distance, float height = 0f)
        {
            var along = IsManual && _contour != null ? distance : Mathf.Clamp(distance, -Length * 0.5f, Length * 0.5f);
            return transform.position + Tangent * along + Normal * height;
        }
    }
}
