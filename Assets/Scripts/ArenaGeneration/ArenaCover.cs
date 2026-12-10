using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    internal sealed class ArenaCover
    {
        private readonly List<(GameObject Object, int Health)> _obstacles = new();
        private readonly List<int> _remaining = new();
        public int Count => _obstacles.Count;

        private ArenaObjectCatalog.Entry NextType()
        {
            if (_remaining.Count == 0)
            {
                for (var i = 0; i < ArenaObjectCatalog.Entries.Length; i++) _remaining.Add(i);
                for (var i = _remaining.Count - 1; i > 0; i--)
                {
                    var other = Random.Range(0, i + 1);
                    (_remaining[i], _remaining[other]) = (_remaining[other], _remaining[i]);
                }
            }
            var last = _remaining.Count - 1;
            var index = _remaining[last];
            _remaining.RemoveAt(last);
            return ArenaObjectCatalog.Entries[index];
        }

        public void Populate(IReadOnlyList<BattleLane> lanes, IReadOnlyList<Vector3> reserved = null)
        {
            Physics.SyncTransforms();
            foreach (var lane in lanes)
            {
                if (!lane || lane.Length < 0.25f || lane.Width < 0.09f) continue;
                var area = Mathf.Max(0f, lane.MaxDistance - lane.MinDistance) * lane.Width;
                var count = Mathf.Clamp(Mathf.CeilToInt(area * 2.4f), 1, lane.IsManual ? 32 : 10);
                var placed = 0;
                for (var attempt = 0; attempt < count * 16 && placed < count; attempt++)
                {
                    var type = NextType();
                    var sprite = type.Sprite;
                    if (!sprite) continue;
                    var width = Mathf.Min(type.Width * Random.Range(0.8f, 1.15f), lane.Width * 0.7f);
                    var height = width * sprite.bounds.size.y / sprite.bounds.size.x;
                    var depth = Mathf.Clamp(width * 0.32f, 0.035f, 0.14f);
                    var size = new Vector3(width, height, depth);
                    var halfSize = size * 0.5f;
                    var foot = lane.SurfacePoint(Random.Range(lane.MinDistance, lane.MaxDistance),
                        Random.Range(lane.MinSide, lane.MaxSide), 0f);
                    var center = foot + lane.Normal * (halfSize.y + 0.006f);
                    var rotation = lane.transform.rotation;
                    var camera = Camera.main;
                    if (camera)
                    {
                        var towardCamera = Vector3.ProjectOnPlane(camera.transform.position - center, lane.Normal);
                        if (towardCamera.sqrMagnitude > 0.001f)
                            rotation = Quaternion.LookRotation(towardCamera.normalized, lane.Normal);
                    }
                    var objectRight = rotation * Vector3.right;
                    var objectForward = rotation * Vector3.forward;
                    var footprint = new Vector3(
                        Mathf.Abs(Vector3.Dot(objectRight, lane.transform.right)) * halfSize.x +
                        Mathf.Abs(Vector3.Dot(objectForward, lane.transform.right)) * halfSize.z,
                        halfSize.y,
                        Mathf.Abs(Vector3.Dot(objectRight, lane.Tangent)) * halfSize.x +
                        Mathf.Abs(Vector3.Dot(objectForward, lane.Tangent)) * halfSize.z);
                    if (!lane.HasSupportedFootprint(foot, footprint.x + 0.012f, footprint.z + 0.012f)) continue;
                    if (IntersectsReservedSpawn(lane, center, footprint, reserved)) continue;
                    if (Physics.CheckBox(center, halfSize + Vector3.one * 0.004f, rotation,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;

                    var obstacle = new GameObject(System.IO.Path.GetFileName(type.Path));
                    obstacle.transform.SetParent(lane.transform.parent, false);
                    obstacle.transform.SetPositionAndRotation(center,
                        rotation * Quaternion.Euler(0f, Random.value < 0.5f ? 0f : 180f, 0f));
                    obstacle.transform.localScale = size;
                    var face = new GameObject("Object artwork");
                    face.transform.SetParent(obstacle.transform, false);
                    var renderer = face.AddComponent<SpriteRenderer>();
                    renderer.sprite = sprite;
                    face.transform.localScale = new Vector3(1f / sprite.bounds.size.x,
                        1f / sprite.bounds.size.y, 1f);
                    foreach (var rect in type.Collision)
                    {
                        var collider = obstacle.AddComponent<BoxCollider>();
                        collider.center = new Vector3(rect.center.x, rect.center.y, 0f);
                        collider.size = new Vector3(rect.width, rect.height, 1f);
                    }
                    _obstacles.Add((obstacle, type.Health));
                    placed++;
                    Physics.SyncTransforms();
                }
            }
        }

        private static bool IntersectsReservedSpawn(BattleLane lane, Vector3 center, Vector3 halfSize,
            IReadOnlyList<Vector3> reserved)
        {
            if (reserved == null) return false;
            foreach (var point in reserved)
            {
                var delta = point - center;
                if (Mathf.Abs(Vector3.Dot(delta, lane.Normal)) < halfSize.y + BattleFighter.StandingHeight &&
                    Mathf.Abs(Vector3.Dot(delta, lane.Tangent)) < halfSize.z + BattleFighter.BodyRadius + 0.035f &&
                    Mathf.Abs(Vector3.Dot(delta, lane.transform.right)) < halfSize.x + BattleFighter.BodyRadius + 0.035f)
                    return true;
            }
            return false;
        }

        public void ApplyBlast(Vector3 point, float radius, float damage)
        {
            if (radius <= 0f || damage <= 0f) return;
            for (var i = _obstacles.Count - 1; i >= 0; i--)
            {
                var (obstacle, health) = _obstacles[i];
                if (!obstacle) { _obstacles.RemoveAt(i); continue; }
                var distance = float.PositiveInfinity;
                foreach (var collider in obstacle.GetComponents<Collider>())
                    if (collider.enabled)
                        distance = Mathf.Min(distance, Vector3.Distance(collider.ClosestPoint(point), point));
                if (distance >= radius) continue;
                health -= Mathf.CeilToInt(Mathf.Lerp(damage, Mathf.Min(damage, 5f), distance / radius));
                if (health > 0) { _obstacles[i] = (obstacle, health); continue; }
                ShotFlash.Show("effects/debris", obstacle.transform.position,
                    Mathf.Max(obstacle.transform.localScale.x, 0.08f), 0.3f);
                Remove(obstacle);
                _obstacles.RemoveAt(i);
            }
        }

        public void SetCollisionEnabled(bool enabled)
        {
            foreach (var (obstacle, _) in _obstacles)
                if (obstacle)
                    foreach (var collider in obstacle.GetComponents<Collider>()) collider.enabled = enabled;
        }

        public void Clear()
        {
            foreach (var (obstacle, _) in _obstacles)
                if (obstacle) Remove(obstacle);
            _obstacles.Clear();
        }

        private static void Remove(GameObject obstacle)
        {
            obstacle.SetActive(false);
            Object.Destroy(obstacle);
        }
    }
}
