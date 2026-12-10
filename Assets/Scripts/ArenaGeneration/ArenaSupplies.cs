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

        public void Populate(IReadOnlyList<BattleLane> lanes, bool animateDrop = true, IReadOnlyList<Vector3> reserved = null)
        {
            Physics.SyncTransforms();
            var dropPlaced = false;
            foreach (var lane in lanes)
            {
                if (!lane || Random.value < 0.35f) continue;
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
            }
        }

        private bool TryFindPickupPosition(BattleLane lane, IReadOnlyList<Vector3> reserved, out Vector3 center)
        {
            for (var attempt = 0; attempt < 6; attempt++)
            {
                var point = lane.SurfacePoint(Random.Range(lane.MinDistance, lane.MaxDistance),
                    Random.Range(lane.MinSide, lane.MaxSide), 0f);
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
                canopy.AddComponent<SpriteRenderer>().sprite = parachute;
                canopy.AddComponent<SupplyMarker>();
            }
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (!_descending) return;
            _descent = Mathf.Min(1f, _descent + deltaTime / 2.2f);
            _descending.transform.localPosition = Vector3.Lerp(_launch, _landing, _descent);
            if (_descent < 1f) return;
            Object.Destroy(_canopy.gameObject);
            _descending = null;
            _canopy = null;
        }

        public int Collect(BattleFighter fighter)
        {
            var ammo = 0;
            for (var i = _items.Count - 1; i >= 0; i--)
            {
                var (item, medical, _) = _items[i];
                if (!item) { _items.RemoveAt(i); continue; }
                if (item == _descending) continue;
                if ((item.transform.position - fighter.transform.position).sqrMagnitude > 0.065f * 0.065f ||
                    (medical && fighter.Health >= 100)) continue;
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
                if (!item || !medical || item == _descending || lane != fighter.Lane) continue;
                var delta = Vector3.ProjectOnPlane(item.transform.position - fighter.transform.position, lane.Normal);
                var distance = delta.magnitude;
                if (distance >= best || !fighter.CanWalkTo(fighter.transform.position + delta)) continue;
                best = distance;
                offset = new Vector2(Vector3.Dot(delta, lane.Tangent), Vector3.Dot(delta, lane.transform.right));
            }
            return best < maxDistance;
        }

        public void Clear()
        {
            foreach (var (item, _, _) in _items)
                if (item) { item.SetActive(false); Object.Destroy(item); }
            _items.Clear();
            _descending = null;
            _canopy = null;
        }
    }

    internal sealed class SupplyMarker : MonoBehaviour
    {
        private void LateUpdate() => RoomBattleArt.FaceCamera(transform, Vector3.up);
    }
}
