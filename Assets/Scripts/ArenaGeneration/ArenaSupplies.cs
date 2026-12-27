using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    internal sealed class ArenaSupplies
    {
        private readonly List<(GameObject Item, bool Medical, BattleLane Lane)> _items = new();
        private GameObject _descending;
        private Transform _canopy;
        private Vector3 _landing;
        private Vector3 _launch;
        private float _descent;
        private readonly HashSet<GameObject> _sinking = new();
        private readonly Dictionary<GameObject, Vector3> _falling = new();
        private readonly RaycastHit[] _hits = new RaycastHit[24];
        internal bool Moving => _descending || _falling.Count > 0;
        internal void DropOne(IReadOnlyList<BattleLane> lanes, float water)
        {
            if (Moving || _items.Count >= 12) return;
            Populate(lanes, single: true, water: water);
        }

        internal void CheckSupport(float water)
        {
            for (var i = _items.Count - 1; i >= 0; i--)
            {
                var (item, medical, lane) = _items[i];
                if (!item || item == _descending) continue;
                var origin = item.transform.position;
                var count = Physics.RaycastNonAlloc(origin, Vector3.down, _hits, Mathf.Max(0f, origin.y - water),
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                var distance = float.PositiveInfinity;
                Vector3 target = default;
                for (var j = 0; j < count; j++)
                {
                    var hit = _hits[j];
                    if (hit.distance >= distance || hit.normal.y < 0.72f ||
                        hit.collider.GetComponentInParent<BattleFighter>() || hit.collider.attachedRigidbody) continue;
                    target = hit.point + Vector3.up * 0.028f;
                    distance = hit.distance;
                }
                if (float.IsInfinity(distance))
                {
                    if (!float.IsInfinity(water) && origin.y > water)
                    {
                        _sinking.Add(item);
                        _falling[item] = new Vector3(origin.x, water, origin.z);
                        continue;
                    }
                    _falling.Remove(item);
                    _sinking.Remove(item);
                    item.SetActive(false);
                    Object.Destroy(item);
                    _items.RemoveAt(i);
                }
                else if (distance > 0.038f)
                {
                    _falling[item] = target;
                    _items[i] = (item, medical, lane);
                }
            }
        }

        public void Populate(IReadOnlyList<BattleLane> lanes, bool animateDrop = true, IReadOnlyList<Vector3> reserved = null, bool single = false, float water = float.NegativeInfinity)
        {
            Physics.SyncTransforms();
            var dropPlaced = false;
            foreach (var lane in lanes)
            {
                if (!lane || lane.transform.position.y <= water) continue;
                if (!single && Random.value > (lane.SideView ? Mathf.Min(0.65f,8f/lanes.Count) : 0.65f)) continue;
                if (!TryFindPickupPosition(lane, reserved, out var center)) continue;

                var medical = Random.value < 0.5f;
                var item = GameObject.CreatePrimitive(medical ? PrimitiveType.Sphere : PrimitiveType.Cube);
                item.name = medical ? "Аптечка" : "Боеприпасы";
                var collider = item.GetComponent<Collider>();
                collider.enabled = false;
                Object.Destroy(collider);
                item.transform.SetParent(lane.transform.parent, false);
                item.transform.SetPositionAndRotation(center, lane.transform.rotation);
                item.transform.localScale = Vector3.one * 0.045f;
                var tint = new MaterialPropertyBlock();
                var color = medical ? Color.green : new Color(1f, 0.72f, 0.1f);
                tint.SetColor("_Color", color);
                tint.SetColor("_BaseColor", color);
                item.GetComponent<Renderer>().SetPropertyBlock(tint);
                var marker = RoomBattleArt.AddPackSprite(item.transform, medical ? "props/medkit" : "props/ammo", 1.1f, 2);
                if (marker.sprite) item.GetComponent<Renderer>().enabled = false;
                marker.transform.localPosition = Vector3.up * 0.25f;
                marker.gameObject.AddComponent<SupplyMarker>();
                _items.Add((item, medical, lane));
                if (animateDrop && !dropPlaced)
                    dropPlaced = TryBeginDrop(item, center, lane.Normal);
                if (single)
                {
                    if (dropPlaced) return;
                    _items.RemoveAt(_items.Count - 1);
                    Object.Destroy(item);
                }
            }
        }

        private bool TryFindPickupPosition(BattleLane lane, IReadOnlyList<Vector3> reserved, out Vector3 center)
        {
            for (var attempt = 0; attempt < 6; attempt++)
            {
                var point = lane.GroundPoint(Random.Range(lane.MinDistance, lane.MaxDistance),
                    Random.Range(lane.MinSide, lane.MaxSide));
                var candidate = point + lane.Normal * 0.028f;
                var crowded = _items.Exists(item => item.Item && (item.Item.transform.position - candidate).sqrMagnitude < 0.0036f);
                if (reserved != null)
                    foreach (var spawn in reserved)
                        if ((spawn - candidate).sqrMagnitude < 0.0081f) { crowded = true; break; }
                if (crowded || !lane.HasSupportedFootprint(point, 0.022f, 0.022f) ||
                    Physics.CheckSphere(candidate, 0.023f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;
                center = candidate;
                return true;
            }
            center = default;
            return false;
        }

        public bool IsNearPickup(Vector3 position) =>
            _items.Exists(item => item.Item && (item.Item.transform.position - position).sqrMagnitude < 0.0081f);

        private bool TryBeginDrop(GameObject item, Vector3 center, Vector3 normal)
        {
            const float height = 0.32f;
            var envelopeCenter = center + normal * 0.05f;
            var envelope = new Vector3(0.054f, 0.07f, 0.054f);
            var rotation = item.transform.rotation;
            if (Physics.CheckBox(envelopeCenter, envelope, rotation, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) ||
                Physics.BoxCast(envelopeCenter, envelope, normal, rotation, height,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;

            _descending = item;
            _landing = item.transform.localPosition;
            item.transform.position = center + normal * height;
            _launch = item.transform.localPosition;
            _descent = 0f;
            var canopy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            canopy.name = "Купол парашюта";
            var collider = canopy.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
            _canopy = canopy.transform;
            _canopy.SetParent(item.transform, false);
            _canopy.localPosition = Vector3.up * 2f;
            _canopy.localScale = new Vector3(2.1f, 0.65f, 2.1f);
            var parachute = RoomBattleArt.GetPackSprite("props/parachute");
            if (parachute)
            {
                canopy.GetComponent<Renderer>().enabled = false;
                _canopy.localScale = Vector3.one * 2.1f;
                RoomBattleArt.AddPackSprite(_canopy, "props/parachute", 1f);
                canopy.AddComponent<SupplyMarker>();
            }
            return true;
        }

        public void Tick(float deltaTime, float water)
        {
            if (_falling.Count > 0)
                for (var i = _items.Count - 1; i >= 0; i--)
                {
                    var item = _items[i].Item;
                    if (!item || !_falling.TryGetValue(item, out var end)) continue;
                    item.transform.position = Vector3.MoveTowards(item.transform.position, end, deltaTime * 0.85f);
                    if (item.transform.position != end) continue;
                    _falling.Remove(item);
                    if (!_sinking.Remove(item)) continue;
                    item.SetActive(false);
                    Object.Destroy(item);
                    _items.RemoveAt(i);
                }
            if (!_descending) return;
            _descent = Mathf.Min(1f, _descent + deltaTime / 2.2f);
            _descending.transform.localPosition = Vector3.Lerp(_launch, _landing, _descent);
            if (_descent < 1f) return;
            Object.Destroy(_canopy.gameObject);
            _descending = null;
            _canopy = null;
            CheckSupport(water);
        }

        public int Collect(BattleFighter fighter)
        {
            var ammo = 0;
            for (var i = _items.Count - 1; i >= 0; i--)
            {
                var (item, medical, _) = _items[i];
                if (!item) { _items.RemoveAt(i); continue; }
                if (item == _descending || _falling.ContainsKey(item)) continue;
                if ((item.transform.position - fighter.transform.position).sqrMagnitude > 0.065f * 0.065f ||
                    (medical && fighter.Health >= fighter.MaxHealth)) continue;
                BattleAudio.Pickup(item.transform.position,medical);
                if (medical) fighter.Heal(25);
                else ammo++;
                item.SetActive(false);
                Object.Destroy(item);
                _items.RemoveAt(i);
            }
            return ammo;
        }

        public bool TryFindMedicalOffset(BattleFighter fighter, float maxDistance, out Vector2 offset)
        {
            offset = Vector2.zero;
            var best = maxDistance;
            foreach (var (item, medical, lane) in _items)
            {
                if (!item || !medical || item == _descending || _falling.ContainsKey(item) || !lane) continue;
                if (Mathf.Abs(item.transform.position.y - fighter.transform.position.y) > 0.09f) continue;
                var delta = Vector3.ProjectOnPlane(item.transform.position - fighter.transform.position, fighter.Lane.Normal);
                var distance = delta.magnitude;
                if (distance >= best || !fighter.CanWalkTo(fighter.transform.position + delta)) continue;
                best = distance;
                offset = new Vector2(Vector3.Dot(delta, fighter.Lane.Tangent), Vector3.Dot(delta, fighter.Lane.transform.right));
            }
            return best < maxDistance;
        }

        public void Clear()
        {
            foreach (var (item, _, _) in _items)
                if (item) { item.SetActive(false); Object.Destroy(item); }
            _items.Clear();
            _falling.Clear();
            _sinking.Clear();
            _descending = null;
            _canopy = null;
        }
    }

    internal sealed class SupplyMarker : MonoBehaviour
    {
        private void LateUpdate() => RoomBattleArt.FaceCamera(transform, Vector3.up);
    }
}
