using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    public sealed class BattleLane : MonoBehaviour
    {
        public Vector3 Tangent => transform.forward;
        public Vector3 Normal => transform.up;
        public float Length { get; private set; }
        public float PlayableArea { get; private set; }
        internal float AvailableArea { get; set; }
        internal bool SideView { get; set; }
        internal const float SideCeiling = 2.2f;
        internal float SidePeak { get; set; }
        internal bool IsProcedural { get; private set; }
        internal bool IsManual { get; private set; }
        public float Width => _rightEdge - _leftEdge;
        private float _leftEdge, _rightEdge;
        private Vector2[] _contour;
        public float MinDistance { get; private set; }
        public float MaxDistance { get; private set; }
        public float MinSide => SideView ? 0f : Mathf.Min(0f, _leftEdge + BattleFighter.BodyRadius);
        public float MaxSide => SideView ? 0f : Mathf.Max(0f, _rightEdge - BattleFighter.BodyRadius);
        public Vector3 SurfacePoint(float distance, float lateral, float height) =>
            Point(distance, height) + transform.right * lateral;
        private static readonly RaycastHit[] GroundHits = new RaycastHit[32];

        internal ArenaRelief Relief { get; set; }
        internal Texture GroundTexture => _manualGround
            ? _manualGround.GetComponent<MeshRenderer>().sharedMaterial.mainTexture : null;
        internal void ClearRelief()
        {
            Relief?.Dispose();
            Relief = null;
        }

        internal Vector3 GroundPoint(float distance, float lateral)
        {
            var point = SurfacePoint(distance, lateral, 0f);
            if (SideView && Physics.Raycast(point+Normal*SideCeiling,-Normal,out var top,SideCeiling+0.001f,1<<10,
                    QueryTriggerInteraction.Ignore)) return top.point;
            if (Relief != null && Relief.TryTop(point, GroundHits, out var surface)) return surface;
            var ray = new Ray(point + Normal * 0.04f, -Normal);
            if (MeshSupport && MeshSupport.enabled)
                return MeshSupport.Raycast(ray, out var meshHit, 0.08f) ? meshHit.point : point;
            var count = Physics.RaycastNonAlloc(ray, GroundHits, 0.08f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var nearest = float.PositiveInfinity;
            for (var i = 0; i < count; i++)
            {
                var hit = GroundHits[i];
                if (!hit.collider || hit.distance >= nearest || Vector3.Dot(hit.normal, Normal) < 0.72f ||
                    hit.collider.GetComponentInParent<BattleFighter>()) continue;
                nearest = hit.distance;
                point = hit.point;
            }
            return point;
        }

        internal Vector3 StandingPoint(float distance, float lateral = 0f) =>
            GroundPoint(distance, lateral) + Normal * BattleFighter.StandingHeight;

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
            if (visible && MeshSupport && !_manualGround && !_virtualPatch)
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

        private Transform _body;
        private Material _cliff;
        private readonly List<BoxCollider> _pieces = new();
        private BoxCollider _original;

        internal void ResetGroundDamage()
        {
            Relief?.Restore();
            _manualGround?.ResetDamage();
            if (!_original) return;
            foreach (var piece in _pieces)
                if (piece && piece != _original) { piece.gameObject.SetActive(false); Destroy(piece.gameObject); }
            _pieces.Clear();
            _original.enabled = true;
            if (_body) _body.gameObject.SetActive(true);
            _pieces.Add(_original);
        }

        internal void MarkGroundBlast(Vector3 point, float radius)
        {
            Relief?.Cut(point, radius);
            if (!IsProcedural || !_original) return;
            var center = transform.InverseTransformPoint(point);
            var height = center.y * transform.localScale.y;
            var cut = radius * 0.39f;
            if (Mathf.Abs(height) >= cut) return;
            cut = Mathf.Sqrt(cut * cut - height * height);
            if (cut < 0.025f) return;
            var dx = cut / Width;
            var dz = cut / Length;
            if (Mathf.Abs(center.x) > 0.5f + dx || Mathf.Abs(center.z) > 0.5f + dz) return;
            // Если даже края кратера перекрывают всю ширину острова, нужен один разрез.
            bool through = dx * 0.68f >= 0.5f + Mathf.Abs(center.x);
            for (var row = through ? 0 : -1; row <= (through ? 0 : 1); row++)
            {
                var extent = row == 0 ? dx : dx * 0.68f;
                var halfLength = through ? dz : dz / 3f;
                var hole = Rect.MinMaxRect(center.x - extent, center.z + (2 * row - 1) * halfLength,
                    center.x + extent, center.z + (2 * row + 1) * halfLength);
                bool touched = false;
                for (var i = _pieces.Count - 1; i >= 0; i--)
                {
                    var box = _pieces[i];
                    var p = box == _original ? box.center : box.transform.localPosition;
                    var size = box == _original ? box.size : box.transform.localScale;
                    var x0 = p.x - size.x * 0.5f;
                    var x1 = p.x + size.x * 0.5f;
                    var z0 = p.z - size.z * 0.5f;
                    var z1 = p.z + size.z * 0.5f;
                    // Соседние грани могут различаться на несколько единиц младшего разряда.
                    const float seam = 0.000001f;
                    if (x1 <= hole.xMin + seam || x0 >= hole.xMax - seam ||
                        z1 <= hole.yMin + seam || z0 >= hole.yMax - seam) continue;
                    touched = true;
                    _pieces.RemoveAt(i);
                    if (box == _original)
                    {
                        box.enabled = false;
                        if (_body) _body.gameObject.SetActive(false);
                    }
                    else { box.gameObject.SetActive(false); Destroy(box.gameObject); }
                    AddPiece(x0, x1, z0, hole.yMin);
                    AddPiece(x0, x1, hole.yMax, z1);
                    var bottom = Mathf.Max(z0, hole.yMin);
                    var top = Mathf.Min(z1, hole.yMax);
                    AddPiece(x0, hole.xMin, bottom, top);
                    AddPiece(hole.xMax, x1, bottom, top);
                }
                if (touched) _manualGround.Cut(hole);
            }
            _manualGround.FlushCuts();
        }

        private void AddPiece(float x0, float x1, float z0, float z1)
        {
            if ((x1 - x0) * Width < 0.001f || (z1 - z0) * Length < 0.001f) return;
            var part = new GameObject("Ground segment");
            part.transform.SetParent(transform, false);
            var depth = _original.size.y;
            part.transform.localPosition = new Vector3((x0 + x1) / 2f, -depth / 2f, (z0 + z1) / 2f);
            part.transform.localScale = new Vector3(x1 - x0, depth, z1 - z0);
            _pieces.Add(part.AddComponent<BoxCollider>());
            if (!_body) return;
            var side = Instantiate(_body, part.transform, false);
            side.localPosition = Vector3.down * (.25f/depth);
            side.localScale = new Vector3(1f,Mathf.Max(.01f,depth-.5f)/depth,1f);
            side.gameObject.SetActive(true);
        }

        private Color PreviewColor(float opacity) => IsManual
            ? new Color(0.18f, 1f, 0.53f, opacity)
            : new Color(0.08f, 0.72f, 1f, opacity);

        public static BattleLane Create(Vector3 center, Vector3 tangent, Vector3 normal, float length,
            string label, float width = 0.025f, IReadOnlyList<Vector3> outline = null, bool isManual = false,
            Vector3[] meshPatch = null, bool procedural = false, float thickness = 0.008f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = $"BattleLane_{label}";
            var lane = go.AddComponent<BattleLane>();
            lane.IsManual = isManual;
            lane.IsProcedural = procedural;
            lane.Length = Mathf.Max(0.08f, length);
            lane.PlayableArea = Mathf.Max(0f, length * width);
            if (outline != null && outline.Count >= 3)
            {
                var area = Vector3.zero;
                for (var i = 0; i < outline.Count; i++)
                    area += Vector3.Cross(outline[i] - center, outline[(i + 1) % outline.Count] - center);
                lane.PlayableArea = Mathf.Abs(Vector3.Dot(area, normal.normalized)) * 0.5f;
            }
            else if (meshPatch != null)
            {
                lane.PlayableArea = 0f;
                for (var i = 0; i + 2 < meshPatch.Length; i += 3)
                    lane.PlayableArea += Vector3.Cross(meshPatch[i + 1] - meshPatch[i],
                        meshPatch[i + 2] - meshPatch[i]).magnitude * 0.5f;
            }
            lane.AvailableArea = lane.PlayableArea;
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
            if (isManual && hasOutline) lane.CreateContourSupport(outline);
            if (isManual && !hasOutline)
            {
                var box = go.GetComponent<BoxCollider>();
                var depth = Mathf.Max(0.008f, thickness) / 0.008f;
                box.center = Vector3.down * (depth * 0.5f);
                box.size = new Vector3(1f, depth, 1f);
                if (procedural) { lane._original = box; lane._pieces.Add(box); }
                if (procedural && depth > 1f) lane.CreateTerraceSides(depth);
            }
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

        internal void TintIsland(int biome)
        {
            if (!_body || !_manualGround) return;
            var (ground, rock) = biome switch {
                1 => (new Color(.98f,.7f,.36f), new Color(.56f,.27f,.18f)),
                2 => (new Color(.82f,.95f,1f), new Color(.18f,.45f,.68f)),
                3 => (new Color(.54f,.36f,.51f), new Color(.22f,.16f,.31f)),
                _ => (new Color(.53f,.78f,.28f), new Color(.36f,.22f,.17f))
            };
            _manualGround.TintIsland(ground);
            _cliff.SetVector("_Rock",rock);
            _cliff.SetVector("_Turf",ground);
        }

        private void CreateTerraceSides(float depth)
        {
            var side = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _body = side.transform;
            side.name = "Terrace body";
            side.transform.SetParent(transform, false);
            side.transform.localPosition = Vector3.down * (depth * 0.5f + 0.25f);
            side.transform.localScale = new Vector3(1f, Mathf.Max(0.01f, depth - 0.5f), 1f);
            var collider = side.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            _cliff=new Material(Resources.Load<Shader>("Cliff"));
            var renderer=side.GetComponent<Renderer>();
            renderer.sharedMaterial=_cliff;
            renderer.receiveShadows=false;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void CreateContourSupport(IReadOnlyList<Vector3> outline)
        {
            var count = outline.Count;
            var vertices = new Vector3[count * 2];
            var polygon = new Vector2[count];
            for (var i = 0; i < count; i++)
            {
                vertices[i] = transform.InverseTransformPoint(outline[i]);
                vertices[i + count] = transform.InverseTransformPoint(outline[i] - Normal * 0.008f);
                var delta = outline[i] - transform.position;
                polygon[i] = new Vector2(Vector3.Dot(delta, transform.right), Vector3.Dot(delta, Tangent));
            }
            var faces = new global::Triangulator(polygon).Triangulate();
            var triangles = new List<int>(faces.Length * 2 + count * 6);
            for (var i = 0; i < faces.Length; i += 3)
            {
                var a = faces[i]; var b = faces[i + 1]; var c = faces[i + 2];
                if (Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]).y < 0f) (b, c) = (c, b);
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(a + count); triangles.Add(c + count); triangles.Add(b + count);
            }
            var area = 0f;
            for (var i = 0; i < count; i++)
            {
                var j = (i + 1) % count;
                area += polygon[i].x * polygon[j].y - polygon[j].x * polygon[i].y;
            }
            for (var i = 0; i < count; i++)
            {
                var a = i; var b = (i + 1) % count;
                if (area > 0f) (a, b) = (b, a);
                triangles.Add(a); triangles.Add(a + count); triangles.Add(b);
                triangles.Add(b); triangles.Add(a + count); triangles.Add(b + count);
            }
            _supportMesh = new Mesh { name = "Manual contour collision", vertices = vertices };
            _supportMesh.SetTriangles(triangles, 0);
            _supportMesh.RecalculateBounds();
            MeshSupport = gameObject.AddComponent<MeshCollider>();
            MeshSupport.sharedMesh = _supportMesh;
            GetComponent<BoxCollider>().enabled = false;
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

        internal Vector3[] CopyOutline()
        {
            if (_contour == null) return null;
            var outline = new Vector3[_contour.Length];
            for (var i = 0; i < outline.Length; i++)
                outline[i] = SurfacePoint(_contour[i].y, _contour[i].x, 0f);
            return outline;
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
                var supported = MeshSupport && Relief == null ? MeshSupport.Raycast(ray, out var hit, 0.05f) :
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
            ClearRelief();
            if (_cliff) Destroy(_cliff);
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
