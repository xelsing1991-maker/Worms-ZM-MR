using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    internal static class ArenaDeployment
    {
        private const float Separation = 0.16f;
        private static readonly RaycastHit[] SupportHits = new RaycastHit[12];
        private static readonly Collider[] ClearanceHits = new Collider[16];

        public static void MeasureAvailableArea(IReadOnlyList<BattleLane> lanes)
        {
            Physics.SyncTransforms();
            foreach (var lane in lanes)
            {
                var length = lane.MaxDistance - lane.MinDistance;
                var width = lane.MaxSide - lane.MinSide;
                var columns = Mathf.Clamp(Mathf.CeilToInt(length / 0.25f), 2, 24);
                var rows = Mathf.Clamp(Mathf.CeilToInt(width / 0.25f), 2, 24);
                var inside = 0;
                var clear = 0;
                for (var x = 0; x < columns; x++)
                for (var y = 0; y < rows; y++)
                {
                    var offset = Mathf.Lerp(lane.MinDistance, lane.MaxDistance, (x + 0.5f) / columns);
                    var lateral = Mathf.Lerp(lane.MinSide, lane.MaxSide, (y + 0.5f) / rows);
                    if (!lane.ContainsSurfacePoint(lane.SurfacePoint(offset, lateral, 0f))) continue;
                    inside++;
                    if (CanStand(lane.StandingPoint(offset, lateral), lane)) clear++;
                }
                lane.AvailableArea = inside == 0 ? 0f : lane.PlayableArea * clear / inside;
            }
        }

        public static List<(BattleLane Lane, float Offset)> FindPairs(IReadOnlyList<BattleLane> lanes, int limit)
        {
            Physics.SyncTransforms();
            var result = new List<(BattleLane Lane, float Offset)>(limit);
            var occupied = new List<Vector3>(limit * 2);
            for (var row = 0; row < limit; row++)
            {
                foreach (var lane in lanes)
                {
                    if (!lane) continue;
                    var offset = lane.Length * 0.36f - row * Separation;
                    if (offset < Separation * 0.5f) continue;
                    var blue = lane.StandingPoint(-offset);
                    var red = lane.StandingPoint(offset);
                    if (occupied.Exists(point => (point - blue).sqrMagnitude < Separation * Separation ||
                                                 (point - red).sqrMagnitude < Separation * Separation))
                        continue;
                    if (!CanStand(blue, lane) || !CanStand(red, lane))
                        continue;
                    result.Add((lane, offset));
                    occupied.Add(blue);
                    occupied.Add(red);
                    if (result.Count == limit) return result;
                }
            }
            return result;
        }

        public static List<(BattleLane Lane, float Offset)> Scatter(IReadOnlyList<(BattleLane Lane, float Offset)> pairs)
        {
            var positions = new List<(BattleLane Lane, float Offset)>(pairs.Count * 2);
            foreach (var (lane, offset) in pairs)
            {
                var side = Random.value < 0.5f ? -offset : offset;
                positions.Add((lane, -side));
                positions.Add((lane, side));
            }
            for (var i = 0; i < positions.Count; i++)
            {
                var (lane, offset) = positions[i];
                var edge = lane.Length * 0.43f;
                for (var attempt = 0; attempt < 8; attempt++)
                {
                    var candidate = Mathf.Clamp(offset + Random.Range(-0.13f, 0.13f), -edge, edge);
                    if (Mathf.Sign(candidate) != Mathf.Sign(offset)) continue;
                    var point = lane.StandingPoint(candidate);
                    var crowded = false;
                    for (var j = 0; j < positions.Count; j++)
                    {
                        if (j == i) continue;
                        var other = positions[j].Lane.StandingPoint(positions[j].Offset);
                        if ((other - point).sqrMagnitude >= Separation * Separation) continue;
                        crowded = true;
                        break;
                    }
                    if (crowded || !CanStand(point, lane)) continue;
                    positions[i] = (lane, candidate);
                    break;
                }
            }
            return positions;
        }

        public static List<(BattleLane Lane, float Offset, float Lateral)> FindRandomPositions(
            IReadOnlyList<BattleLane> lanes, int count, System.Predicate<Vector3> isReserved = null, int teams = 2, bool preferWalking = true)
        {
            Physics.SyncTransforms();
            var surfaces = new List<List<(BattleLane Lane, float Offset, float Lateral, Vector3 Point)>>();
            var tiers = new Dictionary<int,List<(BattleLane Lane, float Offset, float Lateral, Vector3 Point)>>();
            foreach (var lane in lanes)
            {
                if (!lane) continue;
                var sampleBudget = Mathf.Clamp(count * 10, 48, 640);
                var spacing = Mathf.Max(0.12f, Mathf.Sqrt(Mathf.Max(0.01f, lane.PlayableArea) / sampleBudget));
                var samples = lane.SideView ? Mathf.CeilToInt(lane.Length/0.042f) : Mathf.Clamp(Mathf.CeilToInt((lane.MaxDistance - lane.MinDistance) / spacing), 3, 96);
                var width = lane.MaxSide - lane.MinSide;
                var rows = width < 0.01f ? 0 : Mathf.Clamp(Mathf.CeilToInt(width / spacing), 2, 64);
                for (var row = 0; row <= rows; row++)
                for (var i = 0; i <= samples; i++)
                {
                    var offset = Mathf.Lerp(lane.MinDistance, lane.MaxDistance, (i + Random.value * 0.8f) / (samples + 1f));
                    var lateral = rows == 0 ? 0f : Mathf.Lerp(lane.MinSide, lane.MaxSide, row / (float)rows);
                    var point = lane.StandingPoint(offset, lateral);
                    if (isReserved?.Invoke(point) != true && CanStand(point, lane))
                    {
                        var tier = Mathf.RoundToInt(point.y / 0.075f);
                        if (!tiers.TryGetValue(tier, out var group)) tiers[tier] = group = new();
                        group.Add((lane, offset, lateral, point));
                    }
                }
            }
            surfaces.AddRange(tiers.Values);

            var best = new List<(BattleLane Lane, float Offset, float Lateral)>();
            var occupied = new List<Vector3>(count);
            var result = new List<(BattleLane Lane, float Offset, float Lateral)>(count);
            var cursors = new int[surfaces.Count];
            var usedSurfaces = new HashSet<int>();
            bool expansive = lanes.Count>0 && (lanes[0].SideView ? lanes.Count>2 :
                lanes[0].IsProcedural && lanes[0].PlayableArea>32f);
            var bestCoverage = 0;
            var bestWalkable = -1;
            var walkable = new Dictionary<Vector3,bool>();
            var bestSpacing = -1f;
            for (var attempt = 0; attempt < 8; attempt++)
            {
                result.Clear();
                occupied.Clear();
                // Сначала пробуем разнести стартовые группы, затем ослабляем
                // только дистанцию на тесных площадках до исходного минимума.
                var spacingLimit = expansive && attempt<5 ? 1.15f : attempt < 2 ? 0.42f : attempt < 5 ? 0.28f : Separation;
                System.Array.Clear(cursors, 0, cursors.Length);
                Shuffle(surfaces);
                for (var round = 0; round < count && result.Count < count; round++)
                {
                    var before = result.Count;
                    for (var surface = 0; surface < surfaces.Count && result.Count < count; surface++)
                    {
                        var candidates = surfaces[surface];
                        while (cursors[surface] < candidates.Count)
                        {
                            var i = cursors[surface]++;
                            var j = Random.Range(i, candidates.Count);
                            if (expansive && occupied.Count%teams!=0)
                            {
                                // В каждом районе есть по одному бойцу каждой команды.
                                var anchor=occupied[occupied.Count-occupied.Count%teams];
                                float bestDistance=float.PositiveInfinity;
                                for (int k=i;k<candidates.Count;k++)
                                {
                                    var p=candidates[k].Point;
                                    float distance=(p-anchor).magnitude;
                                    if (distance<spacingLimit || distance>4.5f) continue;
                                    bool crowded=false;
                                    foreach (var other in occupied)
                                        if ((p-other).sqrMagnitude<spacingLimit*spacingLimit) { crowded=true; break; }
                                    if (crowded || Mathf.Abs(distance-2.4f)>=bestDistance) continue;
                                    bestDistance=Mathf.Abs(distance-2.4f);
                                    j=k;
                                }
                                if (float.IsInfinity(bestDistance) && attempt<7)
                                {
                                    cursors[surface]--;
                                    break;
                                }
                            }
                            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
                            var candidate = candidates[i];
                            if (occupied.Exists(point => (point - candidate.Point).sqrMagnitude < spacingLimit * spacingLimit))
                                continue;
                            // Сначала расставляем на площадках с пешим выходом. Узкие вершины
                            // с одним прыжком оставляем для переполненных арен.
                            if (candidate.Lane.SideView && preferWalking)
                            {
                                if (!walkable.TryGetValue(candidate.Point,out bool walks))
                                    walkable[candidate.Point]=walks=HasExit(candidate.Lane,candidate.Offset,candidate.Lateral,candidate.Point,walkOnly:true);
                                if (!walks && attempt<6) continue;
                            }
                            if (!HasExit(candidate.Lane, candidate.Offset, candidate.Lateral, candidate.Point))
                            {
                                candidates[i] = candidates[^1];
                                candidates.RemoveAt(candidates.Count - 1);
                                cursors[surface]--;
                                continue;
                            }
                            occupied.Add(candidate.Point);
                            result.Add((candidate.Lane, candidate.Offset, candidate.Lateral));
                            break;
                        }
                    }
                    if (result.Count == before) break;
                }
                while (result.Count % teams != 0) result.RemoveAt(result.Count - 1);
                if (result.Count < best.Count) continue;
                usedSurfaces.Clear();
                foreach (var position in result) usedSurfaces.Add(Mathf.RoundToInt(position.Lane.StandingPoint(position.Offset,position.Lateral).y / 0.075f));
                var spacingScore = 0f;
                for (var k = 0; k < result.Count; k++)
                {
                    var nearest = 0.64f;
                    for (var j = 0; j < result.Count; j++)
                        if (j != k) nearest = Mathf.Min(nearest, (occupied[j]-occupied[k]).sqrMagnitude);
                    spacingScore += Mathf.Sqrt(nearest);
                }
                int exits=0;
                for(int k=0;k<result.Count;k++) if(walkable.TryGetValue(occupied[k],out bool walks) && walks) exits++;
                if(result.Count==best.Count && (exits<bestWalkable || exits==bestWalkable &&
                    (usedSurfaces.Count<bestCoverage || usedSurfaces.Count==bestCoverage && spacingScore<=bestSpacing))) continue;
                bestWalkable=exits;
                best.Clear();
                best.AddRange(result);
                bestCoverage = usedSurfaces.Count;
                bestSpacing = spacingScore;
            }
            // Раздача змейкой компенсирует преимущество верхних позиций.
            if (!expansive) Shuffle(best);
            var heights = new Dictionary<(BattleLane,float,float),float>();
            foreach (var p in best) heights[p] = p.Lane.StandingPoint(p.Offset,p.Lateral).y;
            if (!expansive) best.Sort((a,b) => heights[b].CompareTo(heights[a]));
            else
            {
                var byHeight=Comparer<(BattleLane Lane,float Offset,float Lateral)>.Create(
                    (a,b)=>heights[b].CompareTo(heights[a]));
                for (int k=0;k<best.Count;k+=teams) best.Sort(k,teams,byHeight);
            }
            var reverse = Random.value < 0.5f;
            for (var k = 0; k < best.Count; k += teams)
            {
                if (reverse) best.Reverse(k,teams);
                reverse = !reverse;
            }
            return best;
        }

        internal static bool Ready(IReadOnlyList<(BattleLane Lane, float Offset, float Lateral)> positions, int teams)
        {
            if (positions.Count < teams || positions.Count % teams != 0 || !CanUsePrepared(positions)) return false;
            foreach (var (lane, offset, side) in positions)
                if (!HasExit(lane, offset, side, lane.StandingPoint(offset,side), positions)) return false;
            return true;
        }

        private static bool HasExit(BattleLane lane, float offset, float side, Vector3 center,
            IReadOnlyList<(BattleLane Lane, float Offset, float Lateral)> occupied = null,bool walkOnly=false)
        {
            for (var i = 0; i < 8; i++)
            {
                var a = i * Mathf.PI / 4f;
                if (lane.SideView && i != 0 && i != 4) continue;
                var forward = Mathf.Cos(a) * 0.03f;
                var lateral = lane.SideView ? 0f : Mathf.Sin(a) * 0.03f;
                var previous = center;
                int exitSteps = lane.SideView ? (walkOnly ? 4 : 3) : 4;
                for (var step = 1; step <= exitSteps; step++)
                {
                    var x = offset + step * forward;
                    var y = side + step * lateral;
                    if (x < lane.MinDistance || x > lane.MaxDistance || y < lane.MinSide || y > lane.MaxSide) break;
                    var next = lane.StandingPoint(x,y);
                    if (Mathf.Abs(next.y - previous.y) > 0.05f || !CanStand(next,lane)) break;
                    var movement = next - previous;
                    var half = lane.Normal * (BattleFighter.StandingHeight - BattleFighter.BodyRadius);
                    if (Physics.CapsuleCast(previous-half,previous+half,BattleFighter.BodyRadius-0.003f,
                        movement.normalized,movement.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) break;
                    if (Crowded(next)) break;
                    if (step == exitSteps) return true;
                    previous = next;
                }
            }
            if (lane.SideView && !walkOnly)
            {
                for (int step=5;step>=1;step--)
                for (int sign=-1;sign<=1;sign+=2)
                {
                    float target=offset+sign*BattleFighter.SideJumpReach*(step*.2f);
                    if (target<lane.MinDistance || target>lane.MaxDistance) continue;
                    var landing=lane.StandingPoint(target,0f);
                    float rise=landing.y-center.y;
                    if (rise>BattleFighter.SideJumpRise || rise< -.30f || Crowded(landing) || !CanStand(landing,lane)) continue;
                    if (!ArenaQuality.Passage(center,landing,true)) continue;
                    bool clear=true;
                    if (occupied!=null)
                        for (int k=1;k<10;k++)
                            if (Crowded(BattleFighter.JumpPoint(center,landing,k/10f))) { clear=false; break; }
                    if (clear) return true;
                }
            }
            return false;

            bool Crowded(Vector3 point)
            {
                if (occupied==null) return false;
                foreach (var other in occupied)
                {
                    if (other.Lane==lane && other.Offset==offset && other.Lateral==side) continue;
                    var delta=other.Lane.StandingPoint(other.Offset,other.Lateral)-point;
                    if (Mathf.Abs(delta.y)<BattleFighter.BodyHeight &&
                        delta.x*delta.x+delta.z*delta.z<4f*BattleFighter.BodyRadius*BattleFighter.BodyRadius)
                        return true;
                }
                return false;
            }
        }

        public static bool CanUsePrepared(IReadOnlyList<(BattleLane Lane, float Offset, float Lateral)> positions)
        {
            Physics.SyncTransforms();
            var occupied = new List<Vector3>(positions.Count);
            foreach (var (lane, offset, lateral) in positions)
            {
                if (!lane || !lane.isActiveAndEnabled || offset < lane.MinDistance || offset > lane.MaxDistance ||
                    lateral < lane.MinSide || lateral > lane.MaxSide ||
                    !lane.ContainsSurfacePoint(lane.SurfacePoint(offset,lateral,0f))) return false;
                var point = lane.StandingPoint(offset, lateral);
                if (!CanStand(point, lane) ||
                    occupied.Exists(other => (other - point).sqrMagnitude < Separation * Separation))
                    return false;
                occupied.Add(point);
            }
            return true;
        }

        private static void Shuffle<T>(List<T> items)
        {
            for (var i = items.Count - 1; i > 0; i--)
            {
                var j = Random.Range(0, i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }

        internal static bool CanStand(Vector3 center, BattleLane lane)
        {
            const float radius = BattleFighter.BodyRadius;
            var normal = lane.Normal;
            var halfSegment = BattleFighter.StandingHeight - radius;
            var bottom = center - normal * halfSegment;
            var top = center + normal * (halfSegment + 0.025f);
            var count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius - 0.003f, ClearanceHits,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == ClearanceHits.Length) return false;
            for (var i = 0; i < count; i++)
                if (!ClearanceHits[i].GetComponentInParent<BattleFighter>()) return false;

            return BattleFighter.HasFooting(center, lane, SupportHits);
        }
    }
}
