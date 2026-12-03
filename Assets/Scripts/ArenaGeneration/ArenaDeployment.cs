using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    internal static class ArenaDeployment
    {
        private const float Separation = 0.16f;
        private static readonly RaycastHit[] SupportHits = new RaycastHit[12];
        private static readonly Collider[] ClearanceHits = new Collider[16];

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
                    var blue = lane.Point(-offset, BattleFighter.StandingHeight);
                    var red = lane.Point(offset, BattleFighter.StandingHeight);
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
                    var point = lane.Point(candidate, BattleFighter.StandingHeight);
                    var crowded = false;
                    for (var j = 0; j < positions.Count; j++)
                    {
                        if (j == i) continue;
                        var other = positions[j].Lane.Point(positions[j].Offset, BattleFighter.StandingHeight);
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
            IReadOnlyList<BattleLane> lanes, int count, System.Predicate<Vector3> isReserved = null)
        {
            Physics.SyncTransforms();
            var surfaces = new List<List<(BattleLane Lane, float Offset, float Lateral, Vector3 Point)>>();
            foreach (var lane in lanes)
            {
                if (!lane) continue;
                var candidates = new List<(BattleLane Lane, float Offset, float Lateral, Vector3 Point)>();
                var samples = Mathf.Clamp(Mathf.CeilToInt((lane.MaxDistance - lane.MinDistance) / 0.08f), 3, 40);
                var width = lane.MaxSide - lane.MinSide;
                var rows = width < 0.01f ? 0 : Mathf.Clamp(Mathf.CeilToInt(width / 0.12f), 2, 8);
                for (var row = 0; row <= rows; row++)
                for (var i = 0; i <= samples; i++)
                {
                    var offset = Mathf.Lerp(lane.MinDistance, lane.MaxDistance, (i + Random.value * 0.8f) / (samples + 1f));
                    var lateral = rows == 0 ? 0f : Mathf.Lerp(lane.MinSide, lane.MaxSide, row / (float)rows);
                    var point = lane.SurfacePoint(offset, lateral, BattleFighter.StandingHeight);
                    if (isReserved?.Invoke(point) != true && CanStand(point, lane))
                        candidates.Add((lane, offset, lateral, point));
                }
                if (candidates.Count > 0) surfaces.Add(candidates);
            }

            var best = new List<(BattleLane Lane, float Offset, float Lateral)>();
            var occupied = new List<Vector3>(count);
            var result = new List<(BattleLane Lane, float Offset, float Lateral)>(count);
            var cursors = new int[surfaces.Count];
            var usedSurfaces = new HashSet<BattleLane>();
            var bestCoverage = 0;
            var maxCoverage = Mathf.Min(count, surfaces.Count);
            for (var attempt = 0; attempt < 8; attempt++)
            {
                result.Clear();
                occupied.Clear();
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
                            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
                            var candidate = candidates[i];
                            if (occupied.Exists(point => (point - candidate.Point).sqrMagnitude < Separation * Separation))
                                continue;
                            occupied.Add(candidate.Point);
                            result.Add((candidate.Lane, candidate.Offset, candidate.Lateral));
                            break;
                        }
                    }
                    if (result.Count == before) break;
                }
                if (result.Count % 2 != 0) result.RemoveAt(result.Count - 1);
                if (result.Count < best.Count) continue;
                usedSurfaces.Clear();
                foreach (var position in result) usedSurfaces.Add(position.Lane);
                if (result.Count == best.Count && usedSurfaces.Count <= bestCoverage) continue;
                best.Clear();
                best.AddRange(result);
                bestCoverage = usedSurfaces.Count;
                if (best.Count == count && bestCoverage == maxCoverage) break;
            }
            Shuffle(best);
            return best;
        }

        public static bool CanUsePrepared(IReadOnlyList<(BattleLane Lane, float Offset, float Lateral)> positions)
        {
            Physics.SyncTransforms();
            var occupied = new List<Vector3>(positions.Count);
            foreach (var (lane, offset, lateral) in positions)
            {
                if (!lane || !lane.isActiveAndEnabled) return false;
                var point = lane.SurfacePoint(offset, lateral, BattleFighter.StandingHeight);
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

        private static bool CanStand(Vector3 center, BattleLane lane)
        {
            const float radius = BattleFighter.BodyRadius;
            var normal = lane.Normal;
            var halfSegment = BattleFighter.StandingHeight - radius;
            var bottom = center - normal * halfSegment;
            var top = center + normal * (halfSegment + 0.025f);
            var count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius - 0.006f, ClearanceHits,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == ClearanceHits.Length) return false;
            for (var i = 0; i < count; i++)
                if (!ClearanceHits[i].GetComponentInParent<BattleFighter>()) return false;

            return BattleFighter.HasFooting(center, lane, SupportHits);
        }
    }
}
