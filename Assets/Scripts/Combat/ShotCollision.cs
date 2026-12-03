using UnityEngine;

namespace RoomBattle
{
    internal static class ShotCollision
    {
        public static bool IsMuzzleClear(BattleFighter fighter, Vector3 origin, float radius, RaycastHit[] hits)
        {
            var chest = fighter.transform.position + fighter.Lane.Normal * 0.035f;
            return !TryFindContact(chest, origin - chest, radius, fighter.transform, hits, out _);
        }

        public static Vector3 PredictImpact(Vector3 origin, Vector3 velocity, Vector3 acceleration,
            float duration, float radius, Transform shooter, RaycastHit[] hits, out int count, Vector3[] points = null)
        {
            var previous = origin;
            var steps = (points?.Length ?? 70) - 1;
            count = 1;
            if (points != null) points[0] = origin;
            for (var i = 1; i <= steps; i++)
            {
                var time = duration * i / steps;
                var next = origin + velocity * time + acceleration * (0.5f * time * time);
                var collided = TryFindContact(previous, next - previous, radius, shooter, hits, out var contact);
                previous = collided ? contact.point : next;
                if (points != null) points[count] = previous;
                count++;
                if (collided) break;
            }
            return previous;
        }

        public static int BlastDamage(Vector3 point, float radius, float damage, BattleFighter fighter, RaycastHit[] buffer)
        {
            var displacement = point - fighter.transform.position;
            var distance = displacement.magnitude;
            if (distance >= radius) return 0;

            var amount = Mathf.Lerp(damage, 0f, distance / radius);
            if (distance > 0.005f && TryFindContact(fighter.transform.position,
                    displacement + displacement * (0.005f / distance), 0f, fighter.transform, buffer, out _,
                    ignoreFighters: true))
                amount *= 0.35f;
            return Mathf.CeilToInt(amount);
        }

        public static bool TryFindContact(Vector3 origin, Vector3 displacement, float radius,
            Transform shooter, RaycastHit[] buffer, out RaycastHit contact, bool ignoreFighters = false)
        {
            contact = default;
            var length = displacement.magnitude;
            if (length < 0.0001f) return false;

            var direction = displacement / length;
            var count = radius > 0f
                ? Physics.SphereCastNonAlloc(origin, radius, direction, buffer, length,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(origin, direction, buffer, length,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == buffer.Length)
            {
                buffer = radius > 0f
                    ? Physics.SphereCastAll(origin, radius, direction, length,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    : Physics.RaycastAll(origin, direction, length,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                count = buffer.Length;
            }

            var nearest = float.PositiveInfinity;
            for (var i = 0; i < count; i++)
            {
                var hit = buffer[i];
                if (!hit.collider || hit.collider.transform.IsChildOf(shooter) || hit.distance >= nearest)
                    continue;
                if (ignoreFighters && hit.collider.GetComponentInParent<BattleFighter>()) continue;
                nearest = hit.distance;
                contact = hit;
            }
            return contact.collider != null;
        }
    }
}
