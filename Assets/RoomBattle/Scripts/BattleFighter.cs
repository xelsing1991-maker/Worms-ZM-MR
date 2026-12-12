using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    public sealed class BattleFighter : MonoBehaviour
    {
        internal const float JumpReach = 0.26f;
        internal const float ModelScale = 0.75f;
        internal const float BodyRadius = 0.035f * ModelScale;
        internal const float BodyHeight = 0.13f * ModelScale;
        internal const float StandingHeight = BodyHeight * 0.5f;
        private const float MaxJumpDrop = 0.85f;
        public BattleLane Lane { get; private set; }
        public int Team { get; private set; }
        public int Health { get; private set; } = 100;
        public string DisplayName { get; private set; }
        internal enum Motion { Idle, Walking, Jumping, Falling, Knockback, Bouncing, Sliding, Landing, Recovering, Dead }
        internal Motion State { get; private set; }
        private System.Action<BattleFighter,int> _onDamage;
        private const float BarWidth = 0.145f;
        private static Material _barMaterial;
        private MaterialPropertyBlock _barTint;
        private Renderer _fillRenderer;
        private CapsuleCollider _capsule;
        private int _visibleHealth, _fromHealth;
        private float _recoverUntil, _impactLock;
        internal int MaxHealth { get; private set; } = 100;
        internal bool Pending => _visibleHealth != Health;
        internal int Score;
        internal float WaterLevel = float.NegativeInfinity;
        internal bool Removed => !gameObject.activeSelf;
        internal void Configure(int hp, System.Action<BattleFighter,int> onDamage)
        {
            _onDamage = onDamage;
            MaxHealth = Health = hp;
            UpdateHealthBar();
        }
        public Vector3 Facing => Lane.Tangent * _facing.x + Lane.transform.right * _facing.y;
        private Vector2 _facing;
        public Vector3 MuzzlePosition => MuzzleInDirection(Facing);
        internal Vector3 MuzzleInDirection(Vector3 heading) =>
            transform.position + Lane.Normal * (0.045f * ModelScale) + heading * BodyRadius;

        private float _distance;
        private float _lateral;
        private float _nextGroundCheck;
        private const float Skin = 0.003f;
        private const float StepHeight = 0.06f;
        private IReadOnlyList<BattleLane> _arena;
        private readonly RaycastHit[] _supportHits = new RaycastHit[64];
        private readonly Collider[] _clearance = new Collider[64];
        internal void SetArena(IReadOnlyList<BattleLane> lanes) => _arena = lanes;
        private float _slowFactor = 1f;
        private int _slowTurns;
        private bool _slowUsedThisTurn;
        internal bool IsSlowed => _slowTurns > 0;
        private bool _jumping;
        private Coroutine _airMotion;
        public bool IsJumping => _jumping || Time.time < _recoverUntil;
        private WormModel _model;
        private float _movement;
        private float _walkIndicatorUntil;
        internal Vector3 WalkDirection { get; private set; }
        internal bool IsWalking => !_jumping && Time.unscaledTime < _walkIndicatorUntil;
        private Transform _healthFill;
        private Transform _nameplate;
        private readonly RaycastHit[] _movementHits = new RaycastHit[16];

        public static BattleFighter Create(BattleLane lane, float distance, int team, Color color, string displayName, float lateral = 0f)
        {
            var go = new GameObject(displayName);
            go.transform.SetParent(lane.transform.parent, false);
            var collider = go.AddComponent<CapsuleCollider>();
            collider.radius = BodyRadius;
            collider.height = BodyHeight;
            var fighter = go.AddComponent<BattleFighter>();
            fighter._capsule = collider;
            fighter.Lane = lane;
            fighter.Team = team;
            fighter.DisplayName = displayName;
            fighter._distance = distance;
            fighter._lateral = lateral;
            fighter._facing = distance <= 0f ? Vector2.right : Vector2.left;
            fighter._model = WormModel.Create(go.transform, color, team);
            fighter._model.transform.localScale = Vector3.one * ModelScale;
            fighter.CreateHealthBar(color);
            fighter.SetStandingPose(lane, lane.StandingPoint(distance, lateral));
            fighter._nextGroundCheck = Time.time + Mathf.Repeat(go.GetInstanceID() * 0.013f, 0.12f);
            return fighter;
        }

        public bool Move(float delta, float lateral = 0f) =>
            TryMoveBy(delta * _slowFactor, lateral * _slowFactor);

        internal void PushFromBlast(Vector3 blast, int damage)
        {
            if (Removed || !Lane || damage <= 0) return;
            var away = Vector3.ProjectOnPlane(transform.position - blast, Vector3.up).normalized;
            if (away.sqrMagnitude < 0.01f) away = Vector3.ProjectOnPlane(Facing, Vector3.up).normalized;
            if (Lane.SideView) away = Vector3.Project(away, Lane.Tangent).normalized;
            var strength = Mathf.InverseLerp(0f, 65f, damage);
            var impulse = away * Mathf.Lerp(0.15f, 1.15f, strength) +
                Vector3.up * Mathf.Lerp(0.55f, 2.15f, strength);
            StartAirMotion(FallRoutine(transform.position.y, impulse));
        }

        private void StartAirMotion(IEnumerator motion)
        {
            if (_airMotion != null) StopCoroutine(_airMotion);
            _airMotion = StartCoroutine(motion);
        }

        private bool TryMoveBy(float delta, float lateral)
        {
            if (IsJumping || Health <= 0 || !Lane) return false;
            if (Lane.SideView) lateral = 0f;
            var requested = Lane.Tangent * delta + Lane.transform.right * lateral;
            var distance = requested.magnitude;
            if (distance < 0.000001f) return false;
            if (!HasClearance(transform.position, Lane)) RecoverOverlap();
            var start = transform.position;
            var steps = Mathf.Clamp(Mathf.CeilToInt(distance / 0.015f), 1, 32);
            var step = requested / steps;
            for (var i = 0; i < steps; i++)
            {
                if (TryGroundStep(step)) continue;
                if (TryWalkOffLedge(step)) break;
                if (!IsPathClear(transform.position, transform.position + step, out var hit))
                {
                    if (Mathf.Abs(hit.normal.y) < 0.55f && TryStepOverLip(step)) continue;
                    var slide = Vector3.ProjectOnPlane(step, hit.normal);
                    slide = Vector3.ProjectOnPlane(slide, Lane.Normal);
                    if (Vector3.Dot(slide, step) > 0.00000001f && TryGroundStep(slide)) continue;
                }
                break;
            }
            var travel = transform.position - start;
            if (travel.sqrMagnitude < 0.00000001f) return false;
            FaceTravel(travel);
            WalkDirection = travel.normalized;
            _walkIndicatorUntil = Time.unscaledTime + 0.10f;
            _movement = 1f;
            transform.rotation = Quaternion.LookRotation(Facing, Lane.Normal);
            Physics.SyncTransforms();
            return true;
        }

        private bool RecoverOverlap()
        {
            var capsule = _capsule;
            var candidate = transform.position;
            for (var attempt = 0; attempt < 4; attempt++)
            {
                var half = StandingHeight - BodyRadius;
                var count = Physics.OverlapCapsuleNonAlloc(candidate - Lane.Normal * half,
                    candidate + Lane.Normal * half, BodyRadius, _clearance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (count == _clearance.Length) return false;
                var changed = false;
                for (var i = 0; i < count; i++)
                {
                    var other = _clearance[i];
                    if (!other || other.transform.IsChildOf(transform)) continue;
                    if (!Physics.ComputePenetration(capsule, candidate, transform.rotation,
                            other, other.transform.position, other.transform.rotation, out var direction, out var depth)) continue;
                    candidate += Vector3.ClampMagnitude(direction * (depth + Skin), 0.025f);
                    changed = true;
                }
                if (!changed) break;
            }
            if ((candidate - transform.position).sqrMagnitude > 0.08f * 0.08f ||
                !TryFindSupport(candidate - Lane.Normal * StandingHeight, StepHeight, 0.08f,
                    out var lane, out var center) || !HasClearance(center, lane)) return false;
            SetStandingPose(lane, center);
            Physics.SyncTransforms();
            return true;
        }

        private bool TryGroundStep(Vector3 step)
        {
            var start = transform.position;
            var foot = start - Lane.Normal * StandingHeight;
            if (!TryFindSupport(foot + step, StepHeight, 0.08f, out var lane, out var destination)) return false;
            var rise = Vector3.Dot(destination - start, Vector3.up);
            // Raise before crossing a small step; descend only after crossing its edge.
            var corner = rise > 0f ? start + Vector3.up * rise : destination - Vector3.up * rise;
            if (!IsPathClear(start, corner) || !IsPathClear(corner, destination) || !HasClearance(destination, lane))
                return false;
            SetStandingPose(lane, destination);
            return true;
        }

        private bool TryStepOverLip(Vector3 step)
        {
            var start = transform.position;
            var foot = start - Lane.Normal * StandingHeight;
            var ahead = foot + step.normalized * (BodyRadius + step.magnitude);
            if (!TryFindSupport(ahead, StepHeight, 0f, out var lane, out var destination)) return false;
            var rise = destination.y - start.y;
            if (rise < Skin || rise > StepHeight || !HasClearance(destination, lane)) return false;
            var raised = start + Vector3.up * (rise + Skin);
            var across = destination + Vector3.up * Skin;
            if (!IsPathClear(start, raised) || !IsPathClear(raised, across) ||
                !IsPathClear(across, destination)) return false;
            SetStandingPose(lane, destination);
            return true;
        }

        private bool TryWalkOffLedge(Vector3 step)
        {
            var start = transform.position;
            var foot = start - Lane.Normal * StandingHeight;
            var edge = foot + step;
            if (HasSupport(edge, Lane, _supportHits)) return false;
            var beyond = foot + step.normalized * (BodyRadius + Skin);
            if (TryFindSupport(beyond, 0f, 0.08f, out _, out var lower))
            {
                if (start.y - lower.y < 0.025f)
                    return TryGroundStep(beyond - foot);
            }
            var departure = beyond + (start - foot);
            if (!IsPathClear(start, departure) || !HasClearance(departure, Lane)) return false;
            transform.position = departure;
            StartAirMotion(FallRoutine(start.y, step.normalized * 0.12f));
            return true;
        }

        private void SetStandingPose(BattleLane lane, Vector3 center)
        {
            var heading = Lane ? Facing : lane.Tangent;
            Lane = lane;
            transform.SetParent(lane.transform.parent, true);
            var offset = center - lane.transform.position;
            _distance = Vector3.Dot(offset, lane.Tangent);
            _lateral = Vector3.Dot(offset, lane.transform.right);
            transform.position = center;
            FaceTravel(heading);
            transform.rotation = Quaternion.LookRotation(Facing, Lane.Normal);
        }

        private bool TryFindSupport(Vector3 desiredFoot, float rise, float drop,
            out BattleLane lane, out Vector3 center)
        {
            lane = null;
            center = default;
            var rayStart = desiredFoot + Vector3.up * (rise + Skin);
            var hits = _supportHits;
            var count = Physics.RaycastNonAlloc(rayStart, Vector3.down, hits, rise + drop + Skin * 2f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == hits.Length)
            {
                hits = Physics.RaycastAll(rayStart, Vector3.down, rise + drop + Skin * 2f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }
            var nearest = float.PositiveInfinity;
            for (var i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (!hit.collider || hit.collider.attachedRigidbody || hit.distance >= nearest || hit.normal.y < 0.72f ||
                    hit.collider.GetComponentInParent<BattleFighter>()) continue;
                BattleLane support = null;
                var planeDistance = float.PositiveInfinity;
                var surfaces = _arena;
                var surfacesCount = surfaces?.Count ?? 1;
                for (var j = 0; j < surfacesCount; j++)
                {
                    var candidate = surfaces == null ? Lane : surfaces[j];
                    if (!candidate || !candidate.isActiveAndEnabled || !candidate.ContainsSurfacePoint(hit.point)) continue;
                    var height = Vector3.Dot(hit.point - candidate.transform.position, candidate.Normal);
                    if (height < -0.035f || height >= planeDistance) continue;
                    planeDistance = height;
                    support = candidate;
                }
                if (!support) continue;
                var standing = hit.point + support.Normal * StandingHeight;
                if (!HasFooting(standing, support, _movementHits)) continue;
                nearest = hit.distance;
                lane = support;
                center = standing;
            }
            return lane;
        }

        private bool HasClearance(Vector3 center, BattleLane lane)
        {
            var half = StandingHeight - BodyRadius;
            var hits = _clearance;
            var count = Physics.OverlapCapsuleNonAlloc(center - lane.Normal * half,
                center + lane.Normal * half, BodyRadius - Skin, hits,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == hits.Length)
            {
                hits = Physics.OverlapCapsule(center - lane.Normal * half, center + lane.Normal * half,
                    BodyRadius - Skin, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }
            for (var i = 0; i < count; i++)
                if (hits[i] && !hits[i].transform.IsChildOf(transform)) return false;
            return true;
        }

        internal void ApplySlow(float factor, int turns)
        {
            if (Health <= 0 || turns <= 0) return;
            _slowFactor = Mathf.Min(_slowFactor, Mathf.Clamp01(factor));
            _slowTurns = Mathf.Max(_slowTurns, turns);
        }

        internal void StartCombatTurn() => _slowUsedThisTurn = IsSlowed;

        internal void EndCombatTurn()
        {
            if (!_slowUsedThisTurn) return;
            _slowUsedThisTurn = false;
            if (--_slowTurns <= 0) _slowFactor = 1f;
        }

        public bool Jump(Vector2 stick, IReadOnlyList<BattleLane> lanes)
        {
            if (IsJumping || Health <= 0) return false;
            if (Lane.SideView) stick.y = 0f;
            var direction = stick.sqrMagnitude >= 0.09f ? stick.normalized : Vector2.zero;
            var travel = Lane.Tangent * direction.x + Lane.transform.right * direction.y;
            var target = Mathf.Clamp(_distance + direction.x * JumpReach, Lane.MinDistance, Lane.MaxDistance);
            var targetSide = Mathf.Clamp(_lateral + direction.y * JumpReach, Lane.MinSide, Lane.MaxSide);
            var moved = new Vector2(target - _distance, targetSide - _lateral);
            if (direction != Vector2.zero && moved.magnitude < 0.20f && TryJumpToNeighbor(travel, lanes)) return true;
            if ((direction == Vector2.zero || moved.sqrMagnitude >= 0.0004f) && CanJumpTo(Lane, target, targetSide))
            {
                StartAirMotion(JumpRoutine(Lane, target, targetSide));
                return true;
            }
            return direction != Vector2.zero && TryJumpToNeighbor(travel, lanes);
        }

        private bool TryJumpToNeighbor(Vector3 travelDirection, IReadOnlyList<BattleLane> lanes)
        {
            var desired = transform.position + travelDirection * JumpReach;
            BattleLane best = null;
            var bestDistance = 0.42f;
            var bestOffset = 0f;
            var bestSide = 0f;
            foreach (var lane in lanes)
            {
                if (!lane || lane == Lane) continue;
                var offset = Vector3.Dot(desired - lane.transform.position, lane.Tangent);
                offset = Mathf.Clamp(offset, lane.MinDistance, lane.MaxDistance);
                var side = Mathf.Clamp(Vector3.Dot(desired - lane.transform.position, lane.transform.right),
                    lane.MinSide, lane.MaxSide);
                var displacement = lane.SurfacePoint(offset, side, StandingHeight) - transform.position;
                var flat = Vector3.ProjectOnPlane(displacement, Vector3.up);
                var distance = flat.magnitude;
                var error = Vector3.ProjectOnPlane(lane.SurfacePoint(offset,side,0f) - desired,Vector3.up).magnitude;
                if (distance > 0.42f || error >= bestDistance || Vector3.Dot(flat, travelDirection) < 0.02f ||
                    displacement.y > 0.18f || displacement.y < -MaxJumpDrop || !CanJumpTo(lane, offset, side))
                    continue;
                best = lane;
                bestDistance = error;
                bestOffset = offset;
                bestSide = side;
            }
            if (!best) return false;
            StartAirMotion(JumpRoutine(best, bestOffset, bestSide));
            return true;
        }

        private bool TryResolveLanding(BattleLane targetLane, float target, float targetSide,
            out BattleLane landingLane, out Vector3 destination)
        {
            var desired = targetLane.SurfacePoint(target, targetSide, 0f);
            desired.y = (transform.position - Lane.Normal * StandingHeight).y;
            return TryFindSupport(desired, 0.18f, MaxJumpDrop, out landingLane, out destination) &&
                HasClearance(destination, landingLane) && (Team == 0 || (destination.y > WaterLevel + StandingHeight && transform.position.y - destination.y < 0.30f));
        }

        private bool CanJumpTo(BattleLane targetLane, float target, float targetSide)
        {
            if (!TryResolveLanding(targetLane, target, targetSide, out _, out var destination)) return false;
            var start = transform.position;
            var previous = start;
            for (var sample = 1; sample <= 20; sample++)
            {
                var next = JumpPoint(start, destination, sample / 20f);
                if (!IsPathClear(previous, next)) return false;
                previous = next;
            }
            return true;
        }

        internal bool CanWalkTo(Vector3 destination)
        {
            if (!Lane || _jumping) return false;
            var previous = transform.position;
            var steps = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(previous, destination) / 0.02f), 1, 256);
            var start = previous;
            for (var i = 1; i <= steps; i++)
            {
                var desired = Vector3.Lerp(start, destination, i / (float)steps);
                desired.y = previous.y;
                if (!TryFindSupport(desired - Lane.Normal * StandingHeight, StepHeight, 0.08f,
                        out var lane, out var next) || next.y <= WaterLevel + StandingHeight || !HasClearance(next, lane)) return false;
                var rise = next.y - previous.y;
                var corner = rise > 0f ? previous + Vector3.up * rise : next - Vector3.up * rise;
                if (!IsPathClear(previous, corner) || !IsPathClear(corner, next)) return false;
                previous = next;
            }
            return true;
        }

        private bool IsPathClear(Vector3 origin, Vector3 destination) => IsPathClear(origin, destination, out _);

        private bool IsPathClear(Vector3 origin, Vector3 destination, out RaycastHit contact)
        {
            contact = default;
            var displacement = destination - origin;
            var length = displacement.magnitude;
            if (length < 0.000001f) return true;
            var normal = Lane.Normal;
            var halfSegment = StandingHeight - BodyRadius;
            var hits = _movementHits;
            var count = Physics.CapsuleCastNonAlloc(origin - normal * halfSegment, origin + normal * halfSegment,
                BodyRadius - Skin, displacement / length, hits, length,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == hits.Length)
            {
                hits = Physics.CapsuleCastAll(origin - normal * halfSegment, origin + normal * halfSegment,
                    BodyRadius - Skin, displacement / length, length,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }
            var nearest = float.PositiveInfinity;
            for (var i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (!hit.collider || hit.collider.transform.IsChildOf(transform) || hit.distance >= nearest) continue;
                if (hit.distance <= Skin && hit.normal.sqrMagnitude > 0.5f &&
                    Vector3.Dot(displacement, hit.normal) >= -0.000001f) continue;
                nearest = hit.distance;
                contact = hit;
            }
            return !contact.collider;
        }

        internal static bool HasFooting(Vector3 center, BattleLane lane, RaycastHit[] hits)
        {
            var normal = lane.Normal;
            var foot = center - normal * StandingHeight;
            var forward = lane.Tangent * (BodyRadius * 0.8f);
            var side = lane.transform.right * (BodyRadius * 0.8f);
            if (!HasSupport(foot, lane, hits)) return false;
            var supported = 0;
            if (HasSupport(foot + forward, lane, hits)) supported++;
            if (HasSupport(foot - forward, lane, hits)) supported++;
            if (HasSupport(foot + side, lane, hits)) supported++;
            if (HasSupport(foot - side, lane, hits)) supported++;
            return supported >= 2;
        }

        private static bool HasSupport(Vector3 foot, BattleLane lane, RaycastHit[] hits)
        {
            if (!lane.ContainsSurfacePoint(foot)) return false;
            var normal = lane.Normal;
            var count = Physics.RaycastNonAlloc(foot + normal * 0.025f, -normal, hits,
                0.055f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == hits.Length)
            {
                hits = Physics.RaycastAll(foot + normal * 0.025f, -normal, 0.055f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }
            for (var i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.collider && !hit.collider.attachedRigidbody && !hit.collider.GetComponentInParent<BattleFighter>() && Vector3.Dot(hit.normal, normal) > 0.72f)
                    return true;
            }
            return false;
        }

        public void Damage(int amount)
        {
            var actualDamage = Mathf.Clamp(amount, 0, Health);
            if (actualDamage == 0) return;
            Health -= actualDamage;
            _onDamage?.Invoke(this, actualDamage);
        }

        internal void RevealLoss()
        {
            _fromHealth = _visibleHealth;
            if (!Pending) return;
            DamagePopup.Show(transform.position + Vector3.up * 0.23f, _fromHealth - Health, Health == 0);
            _model.Flinch();
        }

        internal void CountHealth(float progress)
        {
            var value = Mathf.RoundToInt(Mathf.Lerp(_fromHealth, Health, progress));
            if (value != _visibleHealth) UpdateHealthBar(value);
        }

        internal void React(bool victory = false) => _model.React(victory);
        internal void Defeat()
        {
            State = Motion.Dead;
            SetActive(false);
            _model.Defeat();
        }

        internal void RemoveFromBattle()
        {
            ShotFlash.Show("effects/debris", transform.position, 0.18f, 0.3f);
            _capsule.enabled = false;
            gameObject.SetActive(false);
        }

        internal void Submerge(float height)
        {
            if (_jumping)
            {
                if (_airMotion != null) StopCoroutine(_airMotion);
                _jumping = false;
                var p = transform.position;
                p.y = height;
                transform.position = p;
                _recoverUntil = 0f;
            }
            Damage(Health);
        }

        internal void ResolveStall()
        {
            if (_jumping && _airMotion != null) StopCoroutine(_airMotion);
            _jumping = false;
            _recoverUntil = 0f;
            if (Lane && TryFindSupport(transform.position - Lane.Normal * StandingHeight, Skin, 5f,
                out var support, out var safe) && HasClearance(safe, support) && IsPathClear(transform.position, safe))
            {
                var drop = transform.position.y - safe.y;
                SetStandingPose(support, safe);
                ApplyLandingDamage(drop);
            }
            else Damage(Health);
        }

        internal void Heal(int amount)
        {
            if (Health <= 0 || Pending) return;
            Health = Mathf.Min(MaxHealth, Health + amount);
            _model.Cheer();
            UpdateHealthBar();
        }

        public void SetActive(bool active)
        {
            _model.SetActiveMarker(active);
        }

        internal static Vector3 JumpPoint(Vector3 start, Vector3 target, float progress)
        {
            var drop = Mathf.Max(0f, start.y - target.y);
            var lift = 0.18f + 0.20f * drop;
            // Сначала поднять капсулу над кромкой, затем выйти на горизонтальную часть дуги.
            var across = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 0.82f, progress));
            var point = Vector3.Lerp(start, target, across);
            point.y = Mathf.Lerp(start.y, target.y, progress) + lift * Mathf.Sin(progress * Mathf.PI);
            return point;
        }

        private IEnumerator JumpRoutine(BattleLane targetLane, float target, float targetSide)
        {
            if (!TryResolveLanding(targetLane, target, targetSide, out var landingLane, out var destination)) yield break;
            _jumping = true;
            var start = transform.position;
            var travel = destination - start;
            var duration = 0.55f + Mathf.Max(0f, -travel.y) * 0.35f;
            State = Motion.Jumping;
            if (Vector3.Dot(travel, Facing) >= 0f) FaceTravel(travel);
            transform.rotation = Quaternion.LookRotation(Facing, Lane.Normal);
            _model.PrepareJump();
            yield return new WaitForSeconds(0.085f);
            for (var time = 0f; time < duration; time += Time.deltaTime)
            {
                var next = JumpPoint(start, destination, Mathf.Clamp01(time / duration));
                if (!IsPathClear(transform.position, next))
                {
                    yield return FallRoutine(start.y);
                    yield break;
                }
                transform.position = next;
                Physics.SyncTransforms();
                yield return null;
            }
            if (!landingLane || !HasFooting(destination, landingLane, _movementHits) ||
                !IsPathClear(transform.position, destination) || !HasClearance(destination, landingLane))
            {
                yield return FallRoutine(start.y);
                yield break;
            }
            SetStandingPose(landingLane, destination);
            _jumping = false;
            ApplyLandingDamage(start.y - destination.y);
            Physics.SyncTransforms();
        }

        private void ApplyLandingDamage(float drop, float speed = 0f)
        {
            State = Motion.Landing;
            _recoverUntil = Time.time + 0.16f;
            _model.Land();
            var height = Mathf.Max(drop, speed * speed / 19.62f);
            if (height > 0.30f) Damage(Mathf.RoundToInt((height - 0.30f) * 55f));
        }

        private IEnumerator FallRoutine(float startHeight, Vector3 velocity = default)
        {
            _jumping = true;
            State = velocity.y > 0f ? Motion.Knockback : Motion.Falling;
            var rebounds = 0;
            var fallStart = transform.position;
            var escapeDirection = Vector3.ProjectOnPlane(velocity, Vector3.up).normalized;
            if (escapeDirection.sqrMagnitude < 0.01f)
                escapeDirection = Vector3.ProjectOnPlane(Facing, Vector3.up).normalized;
            for (var elapsed = 0f; elapsed < 3f && Lane && !Removed; elapsed += Time.deltaTime)
            {
                var dt = Mathf.Min(Time.deltaTime, 0.05f);
                startHeight = Mathf.Max(startHeight, transform.position.y);
                if (Lane.SideView) velocity = Vector3.ProjectOnPlane(velocity, Lane.transform.right);
                velocity += Physics.gravity * dt;
                if (velocity.y < 0f && State == Motion.Knockback) State = Motion.Falling;
                var drop = Mathf.Max(0f, -velocity.y * dt);
                var foot = transform.position - Lane.Normal * StandingHeight;
                if (velocity.y <= 0f && TryFindSupport(foot, Skin, drop + Skin, out var lane, out var destination) &&
                    HasClearance(destination, lane) && IsPathClear(transform.position, destination))
                {
                    SetStandingPose(lane, destination);
                    ApplyLandingDamage(startHeight - destination.y, -velocity.y);
                    if (rebounds == 0 && -velocity.y > 2.85f && Health > 0)
                    {
                        rebounds++;
                        velocity = new Vector3(velocity.x * 0.58f, -velocity.y * 0.24f, velocity.z * 0.58f);
                        State = Motion.Bouncing;
                        startHeight = destination.y;
                        yield return null;
                        continue;
                    }
                    _jumping = false;
                    Physics.SyncTransforms();
                    yield break;
                }
                var next = transform.position + velocity * dt;
                if (!IsPathClear(transform.position, next, out var contact))
                {
                    var impact = -Vector3.Dot(velocity, contact.normal);
                    if (impact > 1.05f && Time.time >= _impactLock)
                    {
                        _impactLock = Time.time + 0.24f;
                        var other = contact.collider.GetComponentInParent<BattleFighter>();
                        if (other && !other.IsJumping && other.Health > 0 && other._impactLock <= Time.time)
                        {
                            other._impactLock = _impactLock;
                            other.PushFromBlast(transform.position, Mathf.Clamp((int)(impact * 10), 8, 36));
                        }
                        if (Mathf.Abs(contact.normal.y) < 0.45f && rebounds < 2)
                        {
                            velocity = Vector3.Reflect(velocity, contact.normal) * 0.45f;
                            State = Motion.Bouncing;
                            rebounds++;
                            if (impact > 1.65f) Damage(Mathf.RoundToInt(impact * 3f));
                            yield return null;
                            continue;
                        }
                    }
                    if (contact.normal.sqrMagnitude > 0.5f)
                        velocity -= contact.normal * Mathf.Min(0f, Vector3.Dot(velocity, contact.normal));
                    if (contact.normal.y < 0.72f)
                    {
                        State = Motion.Sliding;
                        var slide = transform.position + velocity * dt;
                        if (IsPathClear(transform.position, slide) && HasClearance(slide, Lane))
                        {
                            transform.position = slide;
                            Physics.SyncTransforms();
                        }
                        yield return null;
                        continue;
                    }
                    // Slide off capsule tops and ledges instead of remaining suspended on them.
                    var away = Vector3.ProjectOnPlane(contact.normal, Vector3.up).normalized;
                    if (away.sqrMagnitude < 0.01f) away = escapeDirection;
                    if (Lane.SideView) away = Lane.Tangent;
                    var sideways = Lane.SideView ? away : Vector3.Cross(Vector3.up, away);
                    var slid = false;
                    for (var i = 0; i < 4; i++)
                    {
                        var direction = i < 2 ? away : sideways;
                        if (i % 2 != 0) direction = -direction;
                        var candidate = transform.position + direction * 0.025f;
                        if (!IsPathClear(transform.position, candidate) || !HasClearance(candidate, Lane)) continue;
                        transform.position = candidate;
                        escapeDirection = direction;
                        Physics.SyncTransforms();
                        slid = true;
                        break;
                    }
                    if (!slid && RecoverOverlap() && HasFooting(transform.position, Lane, _movementHits))
                    {
                        _jumping = false;
                        ApplyLandingDamage(startHeight - transform.position.y);
                        yield break;
                    }
                    velocity.y = Mathf.Max(velocity.y, -0.5f);
                    yield return null;
                    continue;
                }
                transform.position = next;
                Physics.SyncTransforms();
                yield return null;
            }
            _jumping = false;
            if (Health > 0 && Lane && (fallStart - transform.position).sqrMagnitude <= 0.12f * 0.12f)
            {
                // Check nearby footing before declaring a wedged capsule out of the arena.
                for (var i = 0; i < 8; i++)
                {
                    var direction = Quaternion.AngleAxis(i * 45f, Vector3.up) * Vector3.forward;
                    var foot = transform.position - Lane.Normal * StandingHeight + direction * 0.08f;
                    if (!TryFindSupport(foot, StepHeight, 0.20f, out var lane, out var safe) ||
                        !HasClearance(safe, lane) || !IsPathClear(transform.position, safe)) continue;
                    SetStandingPose(lane, safe);
                    ApplyLandingDamage(startHeight - safe.y);
                    Physics.SyncTransforms();
                    yield break;
                }
            }
            ResolveStall();
        }

        private void FaceTravel(Vector3 travel)
        {
            var direction = new Vector2(Vector3.Dot(travel, Lane.Tangent),
                Vector3.Dot(travel, Lane.transform.right));
            if (direction.sqrMagnitude > 0.00000001f) _facing = direction.normalized;
        }

        internal void PlayAttack(Vector3 heading, bool recoil)
        {
            FaceTravel(heading);
            transform.rotation = Quaternion.LookRotation(Facing, Lane.Normal);
            if (recoil) _model.Recoil();
        }

        internal void CheckGroundNow() => _nextGroundCheck = 0f;

        private void LateUpdate()
        {
            if (Lane && Lane.SideView)
            {
                var depth = Vector3.Dot(transform.position - Lane.transform.position, Lane.transform.right);
                if (Mathf.Abs(depth) > 0.00001f) transform.position -= Lane.transform.right * depth;
            }
            if (Lane && Health > 0 && !_jumping && Time.time >= _nextGroundCheck)
            {
                _nextGroundCheck = Time.time + 0.12f;
                var foot = transform.position - Lane.Normal * StandingHeight;
                if (TryFindSupport(foot, Skin, 0.035f, out var support, out var standing) &&
                    HasClearance(standing, support) && IsPathClear(transform.position, standing))
                {
                    if ((standing - transform.position).sqrMagnitude > 0.00000001f || support != Lane)
                    {
                        SetStandingPose(support, standing);
                        Physics.SyncTransforms();
                    }
                }
                else if (!HasFooting(transform.position, Lane, _movementHits))
                    StartAirMotion(FallRoutine(transform.position.y));
            }
            if (!_jumping && State != Motion.Dead)
                State = Time.time < _recoverUntil - 0.08f ? Motion.Landing :
                    IsJumping ? Motion.Recovering : IsWalking ? Motion.Walking : Motion.Idle;
            _model.Animate(_movement, State);
            _movement = Mathf.MoveTowards(_movement, 0f, Time.deltaTime * 4f);
            var camera = RoomBattleArt.View;
            if (!camera) return;
            var away = _nameplate.position - camera.transform.position;
            if (away.sqrMagnitude < 0.0001f) return;
            _nameplate.rotation = Quaternion.LookRotation(away, camera.transform.up);
            // Компенсируем расстояние, ограничивая перекрытие соседних бойцов.
            float scale = Mathf.Clamp(away.magnitude / 2.2f, 0.78f, 1.65f);
            _nameplate.localScale = Vector3.one * scale;
        }

        private void UpdateHealthBar(int value = -1)
        {
            _visibleHealth = value < 0 ? Health : value;
            float fraction = Mathf.Clamp01(_visibleHealth / (float)Mathf.Max(1,MaxHealth));
            _fillRenderer.enabled = fraction > 0f;
            _healthFill.localScale = new Vector3(BarWidth * fraction, 0.021f, 1f);
            _healthFill.localPosition = new Vector3(BarWidth * (fraction - 1f) * 0.5f, 0f, -0.002f);
            var tint = fraction <= 0.25f ? new Color(1f,0.16f,0.12f) :
                fraction <= 0.5f ? new Color(1f,0.75f,0.05f) : new Color(0.22f,1f,0.32f);
            _barTint.SetColor("_Color",tint);
            _fillRenderer.SetPropertyBlock(_barTint);
        }

        private void CreateHealthBar(Color color)
        {
            _nameplate = new GameObject("Fighter nameplate").transform;
            _nameplate.SetParent(transform,false);
            _nameplate.localPosition = Vector3.up * 0.104f;
            var label = new GameObject("Fighter name").AddComponent<TextMesh>();
            label.transform.SetParent(_nameplate,false);
            label.transform.localPosition = new Vector3(0f,0.035f,0f);
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontSize = 48;
            label.characterSize = 0.0045f;
            label.text = DisplayName;
            label.color = Color.Lerp(color,Color.white,0.3f);

            if (!_barMaterial) _barMaterial = new Material(Shader.Find("Sprites/Default"));
            _barTint = new MaterialPropertyBlock();
            var background = BarPart("HealthBackground",10);
            background.transform.localScale = new Vector3(BarWidth+0.012f,0.033f,1f);
            _barTint.SetColor("_Color",new Color(0.025f,0.03f,0.055f,0.96f));
            background.SetPropertyBlock(_barTint);
            _fillRenderer = BarPart("HealthFill",11);
            _healthFill = _fillRenderer.transform;
            UpdateHealthBar();

            Renderer BarPart(string partName,int order)
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Quad);
                part.name = partName;
                part.transform.SetParent(_nameplate,false);
                var collider = part.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                var renderer = part.GetComponent<Renderer>();
                renderer.sharedMaterial = _barMaterial;
                renderer.sortingOrder = order;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                return renderer;
            }
        }
    }
}
