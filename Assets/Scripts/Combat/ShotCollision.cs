using UnityEngine;

namespace RoomBattle
{
    internal static class ShotCollision
    {
        private static readonly Collider[] MuzzleOverlaps = new Collider[48];
        public static bool IsMuzzleClear(BattleFighter fighter, Vector3 origin, float radius, RaycastHit[] hits)
        {
            var overlaps = MuzzleOverlaps;
            var count = Physics.OverlapSphereNonAlloc(origin, Mathf.Max(0.002f, radius), overlaps,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == overlaps.Length)
            {
                overlaps = Physics.OverlapSphere(origin, Mathf.Max(0.002f, radius),
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                count = overlaps.Length;
            }
            for (var i = 0; i < count; i++)
                if (overlaps[i] && !overlaps[i].transform.IsChildOf(fighter.transform)) return false;
            var chest = fighter.transform.position + fighter.Lane.Normal * 0.035f;
            return !TryFindContact(chest, origin - chest, radius, fighter.transform, hits, out _);
        }

        // Прицел, расчёт попаданий и трассеры используют одни направления.
        internal static Vector3 PelletDirection(Quaternion aim, WeaponType weapon, WeaponBalance.Profile p, int index, bool side, float spreadScale=1f)
        {
            if (p.rounds < 2 || p.spread <= 0f) return aim*Vector3.forward;
            float t = index/(float)(p.rounds-1);
            float sign = (index&1)==0 ? -1f : 1f;
            float a = index*2.399963f;
            Vector2 spread = weapon switch
            {
                WeaponType.AssaultRifle => new Vector2(.27f*Mathf.Sin(2.1f*index),-.94f*t),
                WeaponType.SubmachineGun => new Vector2(sign*(.28f+.72f*t),sign*(.09f+.73f*t)),
                WeaponType.Revolver => new Vector2(.38f*t,-t),
                WeaponType.Shotgun => new Vector2(.65f*sign,.44f*sign),
                WeaponType.SawedOff => side ? new Vector2(0,2*t-1) :
                    new Vector2(Mathf.Sin(a),Mathf.Cos(a))*Mathf.Sqrt(t),
                _ => new Vector2(Mathf.Sin(a),Mathf.Cos(a))*Mathf.Sqrt(t)
            };
            return aim*Quaternion.Euler(spread.y*p.spread*spreadScale,side?0:spread.x*p.spread*spreadScale,0)*Vector3.forward;
        }

        // При повороте лапы движется и дуло. Уточняем угол к выбранной точке от нового среза.
        internal static float AimAt(BattleFighter shooter,WeaponType type,Vector3 heading,
            Vector3 target,out Vector3 origin)
        {
            Vector3 axis=Vector3.Cross(heading,shooter.Lane.Normal);
            float pitch=0;
            origin=default;
            for (int pass=0;pass<4;pass++)
            {
                origin=shooter.MuzzleInDirection(heading,Mathf.Clamp(pitch,-70f,82f),type);
                pitch=Vector3.SignedAngle(heading,target-origin,axis);
            }
            return pitch;
        }

        // Отрицательный индекс даёт ось прицела без разброса.
        internal static bool TracePellet(Vector3 origin, Quaternion aim, WeaponType weapon,
            WeaponBalance.Profile p, int index, BattleFighter shooter, RaycastHit[] buffer,
            out RaycastHit hit, out Vector3 path, out bool wet, float spreadScale=1f)
        {
            path = (index < 0 ? aim*Vector3.forward : PelletDirection(aim,weapon,p,index,shooter.Lane.SideView,spreadScale))*p.range;
            wet = ClipWater(origin,ref path,shooter.WaterLevel);
            return TryFindContact(origin,path,0f,shooter.transform,buffer,out hit);
        }

        internal static int DirectDamage(WeaponBalance.Profile p, float distance)
        {
            float near = p.range * (p.spread > 0 ? .32f : .65f);
            float minimum = p.spread > 0 ? .52f : .84f;
            float t = Mathf.InverseLerp(near,p.range,distance);
            return Mathf.Max(1,Mathf.RoundToInt(p.damage * Mathf.Lerp(1f,minimum,t*t)));
        }

        // Оценка для неподвижной цели до разрушения укрытий и разлёта осколков.
        internal static int PredictedBlast(Vector3 point, WeaponBalance.Profile p, BattleFighter fighter,
            RaycastHit[] buffer)
        {
            int amount = BlastDamage(point,p.radius,p.ImpactPower,fighter,buffer,p.payload);
            if (p.payload == Payload.Echo)
                amount += BlastDamage(point,p.radius*WeaponBalance.EchoReach,
                    p.ImpactPower*WeaponBalance.EchoPower,fighter,buffer,p.payload);
            return amount;
        }

        // Объём бойца важен при прямом попадании. Для укрытий проверяем корпус и две высоты.
        public static int BlastDamage(Vector3 point, float radius, float damage, BattleFighter fighter,
            RaycastHit[] buffer, Payload payload = Payload.Classic)
        {
            Vector3 center = fighter.transform.position;
            Vector3 offset = point-center;
            float distance = Mathf.Max(0f,offset.magnitude-BattleFighter.BodyRadius);
            if (distance >= radius || radius <= 0f || damage <= 0f) return 0;
            float t = distance/radius;
            float power = payload == Payload.Ring ?
                Mathf.Clamp01(1f-Mathf.Abs(t-WeaponBalance.RingPeak)/WeaponBalance.RingBand) :
                1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.08f,1f,t));
            if (power <= 0f) return 0;
            if (distance > .008f)
            {
                int clear = 0;
                for (int i=-1;i<=1;i++)
                {
                    Vector3 from = center + Vector3.up*(i*BattleFighter.BodyHeight*.36f);
                    Vector3 ray = point-from;
                    if (!TryFindContact(from,ray.normalized*Mathf.Max(0f,ray.magnitude-.006f),
                        0f,fighter.transform,buffer,out _,ignoreFighters:true)) clear++;
                }
                power *= Mathf.Lerp(payload == Payload.Breaker ? .46f : .12f,1f,clear/3f);
            }
            return Mathf.RoundToInt(damage*power);
        }

        // Отсекаем подводную часть отрезка до запроса к физике. Ближнее укрытие
        // остаётся приоритетным. Одна высота и у прицела, и у реального попадания.
        internal static bool ClipWater(Vector3 from, ref Vector3 delta, float level)
        {
            if (from.y<level) { delta=Vector3.zero; return true; }
            if (from.y+delta.y>level || delta.y>=0f) return false;
            delta *= Mathf.Clamp01((level-from.y)/delta.y);
            return true;
        }

        public static bool TryFindContact(Vector3 origin, Vector3 displacement, float radius,
            Transform shooter, RaycastHit[] buffer, out RaycastHit contact, bool ignoreFighters = false,
            System.Collections.Generic.IReadOnlyList<Collider> ignoredColliders = null)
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
                if (!hit.collider || (shooter && hit.collider.transform.IsChildOf(shooter)) || hit.distance >= nearest)
                    continue;
                if (ignoreFighters && hit.collider.GetComponentInParent<BattleFighter>()) continue;
                var ignored = false;
                if (ignoredColliders != null)
                    for (var j = 0; j < ignoredColliders.Count; j++)
                        if (hit.collider == ignoredColliders[j]) { ignored = true; break; }
                if (ignored) continue;
                nearest = hit.distance;
                contact = hit;
            }
            return contact.collider != null;
        }
    }
}
