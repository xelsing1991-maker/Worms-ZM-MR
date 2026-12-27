using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;

namespace RoomBattle
{
    internal sealed class RoomCollision
    {
        private readonly List<GameObject> _parts = new();
        private readonly List<Mesh> _planeMeshes = new();
        private bool _visible;
        private bool _enabled = true;

        public void SetEnabled(bool enabled)
        {
            _enabled = enabled;
            foreach (var part in _parts)
                if (part) part.SetActive(enabled);
        }
        private Material _virtualMaterial, _depthMaterial;

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_parts.Count == 0) return;
            if (!visible && !_depthMaterial)
            {
                var depth = Resources.Load<Shader>("RoomDepth");
                if (depth && depth.isSupported) _depthMaterial = new Material(depth);
            }
            if (visible && !_virtualMaterial)
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader) _virtualMaterial = new Material(shader) { color = new Color(0.21f, 0.28f, 0.34f) };
            }
            var material = visible ? _virtualMaterial : _depthMaterial;
            foreach (var part in _parts)
            {
                if (!part) continue;
                var renderer = part.GetComponentInChildren<MeshRenderer>(true);
                if (!renderer && material)
                {
                    var meshCollider = part.GetComponent<MeshCollider>();
                    if (meshCollider)
                    {
                        part.AddComponent<MeshFilter>().sharedMesh = meshCollider.sharedMesh;
                        renderer = part.AddComponent<MeshRenderer>();
                    }
                    else
                    {
                        var box = part.GetComponent<BoxCollider>();
                        if (!box) continue;
                        var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        visual.name = "Virtual room surface";
                        visual.transform.SetParent(part.transform, false);
                        visual.transform.localPosition = box.center;
                        visual.transform.localScale = box.size;
                        var collider = visual.GetComponent<Collider>();
                        collider.enabled = false;
                        Object.Destroy(collider);
                        renderer = visual.GetComponent<MeshRenderer>();
                    }
                }
                if (!renderer) continue;
                renderer.enabled = material;
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        public void Dispose()
        {
            Rebuild(null);
            if (_virtualMaterial) Object.Destroy(_virtualMaterial);
            if (_depthMaterial) Object.Destroy(_depthMaterial);
        }

        public int Rebuild(MRUKRoom room, bool useGlobalMesh = false)
        {
            foreach (var part in _parts)
            {
                if (!part) continue;
                part.SetActive(false);
                Object.Destroy(part);
            }
            _parts.Clear();
            foreach (var mesh in _planeMeshes) Object.Destroy(mesh);
            _planeMeshes.Clear();
            if (!room) return 0;

            var hasPlayableAnchor = false;
            foreach (var anchor in room.Anchors)
            {
                if (!RoomSurface.TryGetTopSurface(anchor, out _)) continue;
                hasPlayableAnchor = true;
                break;
            }

            if (useGlobalMesh || !hasPlayableAnchor)
            {
                foreach (var anchor in room.Anchors)
                {
                    if (!anchor || !anchor.HasAnyLabel(MRUKAnchor.SceneLabels.GLOBAL_MESH)) continue;
                    var mesh = anchor.GlobalMesh;
                    if (!mesh || mesh.vertexCount < 3 || mesh.subMeshCount == 0 || mesh.GetIndexCount(0) < 3)
                        continue;
                    var part = new GameObject("Collision_SceneMesh");
                    part.transform.SetParent(anchor.transform, false);
                    part.AddComponent<MeshCollider>().sharedMesh = mesh;
                    _parts.Add(part);
                }
                if (_parts.Count > 0)
                {
                    Debug.Log($"ROOM_BATTLE_COLLISION: Scene Mesh ({_parts.Count})");
                    SetVisible(_visible);
                    SetEnabled(_enabled);
                    return _parts.Count;
                }
            }

            foreach (var anchor in room.Anchors)
            {
                if (!anchor) continue;
                if (RoomSurface.TryGet(anchor, out var playable, out _, out var isPlane) && isPlane)
                {
                    if (TryAddPlaneContour(anchor)) continue;
                    if (anchor.PlaneBoundary2D?.Count >= 3) continue;
                    const float thickness = 0.02f;
                    Add(anchor, new Vector3(playable.center.x, playable.center.y, -thickness * 0.5f),
                        new Vector3(playable.width, playable.height, thickness));
                }
                else if (anchor.VolumeBounds is Bounds volume &&
                    volume.size.x > 0.001f && volume.size.y > 0.001f && volume.size.z > 0.001f)
                {
                    Add(anchor, volume.center, volume.size);
                }
                else if (anchor.PlaneRect is Rect plane && plane.width > 0.001f && plane.height > 0.001f)
                {
                    if (TryAddPlaneContour(anchor)) continue;
                    const float thickness = 0.02f;
                    Add(anchor, new Vector3(plane.center.x, plane.center.y, -thickness * 0.5f),
                        new Vector3(plane.width, plane.height, thickness));
                }
            }
            Debug.Log($"ROOM_BATTLE_COLLISION: semantic anchors ({_parts.Count})");
            SetVisible(_visible);
            SetEnabled(_enabled);
            return _parts.Count;
        }

        private bool TryAddPlaneContour(MRUKAnchor anchor)
        {
            var polygon = RoomSurface.ReadPlaneBoundary(anchor, out var faces);
            if (polygon == null) return false;
            var count = polygon.Length;

            var vertices = new Vector3[count * 2];
            var triangles = new List<int>(faces.Length * 2 + count * 6);
            for (var i = 0; i < count; i++)
            {
                vertices[i] = new Vector3(polygon[i].x, polygon[i].y, 0f);
                vertices[i + count] = vertices[i] - Vector3.forward * 0.02f;
            }
            for (var i = 0; i < faces.Length; i += 3)
            {
                var a = faces[i];
                var b = faces[i + 1];
                var c = faces[i + 2];
                if (Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]).z < 0f)
                    (b, c) = (c, b);
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(a + count); triangles.Add(c + count); triangles.Add(b + count);
            }
            var signedArea = 0f;
            for (var i = 0; i < count; i++)
            {
                var next = (i + 1) % count;
                signedArea += polygon[i].x * polygon[next].y - polygon[i].y * polygon[next].x;
            }
            for (var i = 0; i < count; i++)
            {
                var a = i;
                var b = (i + 1) % count;
                if (signedArea < 0f) (a, b) = (b, a);
                triangles.Add(a); triangles.Add(a + count); triangles.Add(b);
                triangles.Add(b); triangles.Add(a + count); triangles.Add(b + count);
            }

            var mesh = new Mesh { name = "MRUK plane contour" };
            mesh.vertices = vertices;
            mesh.SetTriangles(triangles, 0);
            var part = new GameObject($"Collision_{anchor.Label}");
            part.transform.SetParent(anchor.transform, false);
            part.AddComponent<MeshCollider>().sharedMesh = mesh;
            _parts.Add(part);
            _planeMeshes.Add(mesh);
            return true;
        }

        private void Add(MRUKAnchor anchor, Vector3 center, Vector3 size)
        {
            var part = new GameObject($"Collision_{anchor.Label}");
            part.transform.SetParent(anchor.transform, false);
            var collider = part.AddComponent<BoxCollider>();
            collider.center = center;
            collider.size = size;
            _parts.Add(part);
        }
    }
}
