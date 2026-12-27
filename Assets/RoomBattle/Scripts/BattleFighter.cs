using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    public sealed class BattleFighter : MonoBehaviour
    {
        internal const float JumpReach = 0.26f;
        internal const float SideJumpReach=.36f, SideJumpRise=.24f;
        internal const float ModelScale = 0.75f;
        internal const float BodyRadius = 0.035f * ModelScale;
        internal const float BodyHeight = 0.13f * ModelScale;
        internal const float StandingHeight = BodyHeight * 0.5f;
        internal const float MaxJumpDrop = 0.85f;
        public BattleLane Lane { get; private set; }
        public int Team { get; private set; }
        public int Health { get; private set; } = 100;
        public string DisplayName { get; private set; }
        internal enum Motion { Idle, Walking, Jumping, Falling, Knockback, Bouncing, Sliding, Landing, Recovering, Dead }
        internal Motion State { get; private set; }
        private System.Action<BattleFighter,int> _onDamage;
        private static Mesh _badgeQuad;
        private static Material _barMaterial;
        private MaterialPropertyBlock _barTint;
        private Renderer _fillRenderer;
        private CapsuleCollider _capsule;
        internal Collider Hitbox => _capsule;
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
            RememberTurn();
            UpdateHealthBar();
        }
        public Vector3 Facing => Lane.Tangent * _facing.x + Lane.transform.right * _facing.y;
        private Vector2 _facing;
        public Vector3 MuzzlePosition => MuzzleInDirection(Facing);
        internal Vector3 MuzzleInDirection(Vector3 heading, float angle=0, WeaponType weapon=WeaponType.Rocket) =>
            _model.Origin(heading,angle,weapon);

        private float _distance;
        private float _lateral;
        private float _nextGroundCheck;
        internal Vector3 FootNormal { get; private set; } = Vector3.up;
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
        internal bool Frozen { get; private set; }
        internal int Shield { get; private set; }
        private bool _frozenTurn, _mintTurn;
        internal bool Mint { get; private set; }
        internal bool ExtraLife { get; private set; }
        internal Vector3 ReturnPoint { get; private set; }
        private int _returnHealth;
        internal int Recoverable => Mathf.Clamp(_returnHealth-Health,0,30);

        internal void RememberTurn()
        {
            if (!Lane || Health<=0 || IsJumping) return;
            ReturnPoint=transform.position;
            _returnHealth=Health;
        }

        internal int GiveMint()
        {
            Mint=true;
            Cleanse();
            return Heal(12);
        }

        internal void GiveLife()
        {
            ExtraLife=true;
            UpdateCondition();
        }
        private SpriteRenderer _condition;
        private CombatMark _slowIcon;
        private int _shownHp=-1;
        private float _nextFlinch;

        internal void Freeze()
        {
            Frozen=true;
            UpdateCondition();
        }

        internal void Cleanse()
        {
            Frozen=_frozenTurn=_slowUsedThisTurn=false;
            _slowFactor=1f;
            _slowTurns=0;
            UpdateCondition();
        }

        internal void Protect(int strength)
        {
            Shield=strength;
            UpdateCondition();
        }

        private void UpdateCondition()
        {
            if (!_condition && !Frozen && Shield<=0 && !IsSlowed && !ExtraLife && !Mint) return;
            _barTint.SetFloat("_Ward",Shield/32f);
            _fillRenderer.SetPropertyBlock(_barTint);
            if (!_condition)
            {
                _condition=new GameObject("Состояние").AddComponent<SpriteRenderer>();
                _condition.transform.SetParent(_nameplate,false);
                _condition.transform.localScale=Vector3.one*.053f;
                _condition.sortingOrder=2;
            }
            _condition.transform.localPosition=new Vector3(_highlighted ? -.122f : -.092f,.007f,-.002f);
            _condition.enabled=Frozen || Shield>0 || IsSlowed || ExtraLife || Mint;
            _condition.sprite=Frozen ? CatArmory.Launcher(WeaponType.Hourglass) :
                IsSlowed ? CombatIcons.Get(_slowIcon) : CatArmory.Launcher(
                ExtraLife ? WeaponType.NineLives : Mint ? WeaponType.Catnip : WeaponType.Aegis);
        }
        private bool _jumping;
        private Coroutine _airMotion;
        private Vector3 _airVelocity;
        private float _airPeak;
        public bool IsJumping => _jumping || Time.time < _recoverUntil;
        private CatAvatar2D _model;
        internal CatCatalog.Cat Cat => _model.Cat;
        private float _movement;
        private float _walkIndicatorUntil;
        internal Vector3 WalkDirection { get; private set; }
        internal bool IsWalking => !_jumping && Time.unscaledTime < _walkIndicatorUntil;
        private TextMesh _healthNumber;
        private bool _highlighted;
        private Transform _nameplate;
        private readonly RaycastHit[] _movementHits = new RaycastHit[16];

        public static BattleFighter Create(BattleLane lane, float distance, int team, Color color, string displayName, float lateral = 0f, int cat = 0)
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
            fighter._model = CatAvatar2D.Create(go.transform,cat,fighter);
            fighter.CreateHealthBar(color);
            fighter.SetStandingPose(lane, lane.StandingPoint(distance, lateral));
            fighter._nextGroundCheck = Time.time + Mathf.Repeat(go.GetInstanceID() * 0.013f, 0.12f);
            return fighter;
        }

        public bool Move(float delta, float lateral = 0f)
        {
            float pace=_slowFactor*(Mint ? 1.65f : 1f);
            return !Frozen && TryMoveBy(delta*pace,lateral*pace);
        }

        internal void PushFromBlast(Vector3 blast, int damage, float lateral = 1f, float lift = 1f)
        {
            if (Removed || !Lane || damage <= 0) return;
            var flat = Vector3.ProjectOnPlane(transform.position - blast, Vector3.up);
            var away = flat.normalized;
            if (away.sqrMagnitude < 0.01f) away = Vector3.ProjectOnPlane(Facing, Vector3.up).normalized;
            if (Lane.SideView) away = Vector3.Project(away, Lane.Tangent).normalized;
            var strength = Mathf.InverseLerp(0f, 65f, damage);
            float up=Mathf.Min(3.15f,lift*Mathf.Lerp(.35f,2.1f,strength));
            float horizontal=lateral*Mathf.Lerp(.11f,1.26f,strength);
            if (lateral<0f)
            {
                // На ровной опоре вихрь собирает бойцов у центра, не перебрасывая через него.
                float airTime=2f*up/Mathf.Max(.1f,-Physics.gravity.y);
                horizontal=Mathf.Max(horizontal,-flat.magnitude/Mathf.Max(.06f,airTime));
            }
            var impulse=away*horizontal+Vector3.up*up;
            float peak=transform.position.y;
            if (_jumping && State!=Motion.Jumping)
            {
                peak=Mathf.Max(peak,_airPeak);
                impulse+=_airVelocity*(lateral<0 ? .18f : .52f);
                impulse.y=Mathf.Clamp(impulse.y,-3.6f,3.55f);
                impulse=Vector3.ClampMagnitude(impulse,4.1f);
            }
            StartAirMotion(FallRoutine(peak,impulse));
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
                if (Lane.SideView && RollOverSeam(step)) continue;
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
            _movement = Mathf.Clamp(travel.magnitude / Mathf.Max(.001f,Time.deltaTime*.28f),.42f,1f);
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

        // На наклонном коллайдере луч из центра лап может дать высоту внутри склона.
        // Подбираем опору по нижней сфере капсулы, проверяя весь путь и просвет над головой.
        private bool RollOverSeam(Vector3 step)
        {
            var start=transform.position;
            var up=Lane.Normal;
            var foot=start+step-up*StandingHeight;
            if(!Lane.ContainsSurfacePoint(foot)) return false;
            const float radius=BodyRadius-Skin;
            const float lift=StepHeight+Skin;
            var origin=foot+up*(lift+radius);
            int count=Physics.SphereCastNonAlloc(origin,radius,-up,_supportHits,lift+.04f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float nearest=float.MaxValue;
            Vector3 normal=up;
            for(int i=0;i<count;i++)
            {
                var hit=_supportHits[i];
                if(hit.distance<=0 || hit.distance>=nearest || !hit.collider || hit.rigidbody ||
                    hit.collider.GetComponentInParent<BattleFighter>() || Vector3.Dot(up,hit.normal)<.64f) continue;
                nearest=hit.distance;
                normal=hit.normal;
            }
            if(nearest==float.MaxValue) return false;
            float dy=lift-nearest+.001f;
            if(dy>StepHeight || !HasSupport(foot+up*dy,Lane,_movementHits)) return false;
            var across=start+up*(Mathf.Max(0,dy)+Skin);
            var end=start+step+up*dy;
            if(!HasClearance(end,Lane) || !IsPathClear(start,across) ||
                !IsPathClear(across,across+step) || !IsPathClear(across+step,end)) return false;
            SetStandingPose(Lane,end);
            FootNormal=normal;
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

        internal bool FindLanding(Vector3 focus,out BattleLane support,out Vector3 center,bool requireSpace=true)
        {
            return TryFindSupport(focus,.12f,BattleLane.SideCeiling+.28f,out support,out center) &&
                center.y>WaterLevel+StandingHeight && (!requireSpace || HasClearance(center,support));
        }

        internal void Warp(BattleLane lane,Vector3 center)
        {
            SetStandingPose(lane,center);
            _model.Land();
            CheckGroundNow();
        }

        private static Vector3 DashPoint(Vector3 start,Vector3 end,float t) =>
            Vector3.Lerp(start,end,t)+Vector3.up*(t*(1f-t)*.116f);

        internal bool CanDash(Vector3 destination)
        {
            var start=transform.position;
            var at=start;
            for (int i=1;i<=6;i++)
            {
                var point=DashPoint(start,destination,i/6f);
                if (!IsPathClear(at,point)) return false;
                at=point;
            }
            return true;
        }

        internal void Dash(BattleLane lane,Vector3 destination) => StartAirMotion(Rush(lane,destination));

        private IEnumerator Rush(BattleLane lane,Vector3 destination)
        {
            var start=transform.position;
            _jumping=true;
            State=Motion.Jumping;
            _model.PrepareJump();
            float duration=Mathf.Clamp(Vector3.Distance(start,destination)/3.7f,.083f,.195f);
            float progress=0f;
            while (progress<1f)
            {
                yield return null;
                if (Time.deltaTime<=0f) continue;
                progress=Mathf.Min(1f,progress+Time.deltaTime/duration);
                var next=DashPoint(start,destination,progress);
                if (!IsPathClear(transform.position,next))
                {
                    yield return FallRoutine(start.y);
                    yield break;
                }
                transform.position=next;
                Physics.SyncTransforms();
            }
            if (!lane || !HasFooting(destination,lane,_movementHits) || !HasClearance(destination,lane))
            {
                yield return FallRoutine(start.y);
                yield break;
            }
            _jumping=false;
            Warp(lane,destination);
        }

        internal void Hurl(Vector3 impulse)
        {
            if (Removed || !Lane) return;
            StartAirMotion(FallRoutine(transform.position.y,impulse));
        }

        // Ранец и перчатка используют ту же капсулу и ускорение, что и свободное падение.
        internal int TraceHurl(Vector3 impulse,Vector3[] points)
        {
            Vector3 start=transform.position;
            points[0]=start;
            for (int i=1;i<points.Length;i++)
            {
                float t=i*.035f;
                Vector3 point=start+impulse*t+Physics.gravity*(.5f*t*t);
                Vector3 delta=point-points[i-1];
                bool wet=ShotCollision.ClipWater(points[i-1],ref delta,WaterLevel);
                if (!IsPathClear(points[i-1],points[i-1]+delta,out var hit))
                {
                    points[i]=points[i-1]+delta.normalized*hit.distance;
                    return i+1;
                }
                points[i]=points[i-1]+delta;
                if (wet) return i+1;
            }
            return points.Length;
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
                if((standing-transform.position).sqrMagnitude<.0004f) FootNormal=hit.normal;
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

        internal void ApplySlow(float factor, int turns, CombatMark icon=CombatMark.Frost)
        {
            if (Health <= 0 || turns <= 0) return;
            if (factor<=_slowFactor) _slowIcon=icon;
            _slowFactor = Mathf.Min(_slowFactor, Mathf.Clamp01(factor));
            _slowTurns = Mathf.Max(_slowTurns, turns);
            UpdateCondition();
        }

        internal void StartCombatTurn()
        {
            _slowUsedThisTurn=IsSlowed;
            _frozenTurn=Frozen;
            _mintTurn=Mint;
        }

        internal void EndCombatTurn()
        {
            if (_mintTurn)
            {
                Mint=_mintTurn=false;
                UpdateCondition();
            }
            if (_frozenTurn)
            {
                Frozen=_frozenTurn=false;
                UpdateCondition();
            }
            if (!_slowUsedThisTurn) return;
            _slowUsedThisTurn = false;
            if (--_slowTurns <= 0)
            {
                _slowFactor = 1f;
                UpdateCondition();
            }
        }

        public bool Jump(Vector2 stick, IReadOnlyList<BattleLane> lanes)
        {
            if (!Lane || IsJumping || Frozen || Health <= 0) return false;
            if (Lane.SideView) stick.y = 0f;
            var direction = stick.sqrMagnitude >= 0.09f ? stick.normalized : Vector2.zero;
            var travel = Lane.Tangent * direction.x + Lane.transform.right * direction.y;
            float reach=Lane.SideView ? SideJumpReach : JumpReach;
            var target = Mathf.Clamp(_distance + direction.x * reach, Lane.MinDistance, Lane.MaxDistance);
            var targetSide = Mathf.Clamp(_lateral + direction.y * JumpReach, Lane.MinSide, Lane.MaxSide);
            var moved = new Vector2(target - _distance, targetSide - _lateral);
            if (direction != Vector2.zero && moved.magnitude < 0.20f && TryJumpToNeighbor(travel, lanes)) return true;
            if ((direction == Vector2.zero || moved.sqrMagnitude >= 0.0004f) &&
                CanJumpTo(Lane, target, targetSide,Lane.SideView ? .30f : MaxJumpDrop))
            {
                StartAirMotion(JumpRoutine(Lane, target, targetSide));
                return true;
            }
            if (direction==Vector2.zero) return false;
            if (Lane.SideView)
            {
                // На островах уступ бывает короче полной дуги. Ищем самую дальнюю
                // свободную опору впереди с той же проверкой капсулы, что на полном прыжке.
                for (int step=4;step>=1;step--)
                {
                    float near=_distance+direction.x*SideJumpReach*(step*.2f);
                    if (near<Lane.MinDistance || near>Lane.MaxDistance || !CanJumpTo(Lane,near,0f,.30f)) continue;
                    StartAirMotion(JumpRoutine(Lane,near,0f));
                    return true;
                }
                // Если безопасной ступени нет, остаётся сознательный прыжок с высоты.
                if (moved.sqrMagnitude>=.0004f && CanJumpTo(Lane,target,0f))
                {
                    StartAirMotion(JumpRoutine(Lane,target,0f));
                    return true;
                }
            }
            return TryJumpToNeighbor(travel,lanes);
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
            return TryFindSupport(desired, targetLane.SideView ? SideJumpRise : .18f, MaxJumpDrop, out landingLane, out destination) &&
                HasClearance(destination, landingLane) && destination.y > WaterLevel + StandingHeight;
        }

        private bool CanJumpTo(BattleLane targetLane, float target, float targetSide, float maxDrop=MaxJumpDrop)
        {
            if (!TryResolveLanding(targetLane, target, targetSide, out _, out var destination) ||
                transform.position.y-destination.y>maxDrop) return false;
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

        internal int HealthLoss(int damage) => Mathf.Clamp(damage-Shield,0,ExtraLife ? Mathf.Max(0,Health-1) : Health);

        public void Damage(int amount) => ReceiveHit(amount,CombatMark.Impact,true);

        internal void ReceiveHit(int amount,CombatMark source,bool bypassShield=false)
        {
            if (!bypassShield && Shield>0 && amount>0)
            {
                int stopped=Mathf.Min(amount,Shield);
                Shield-=stopped;
                amount-=stopped;
                ShotFlash.Show(CatArmory.Effect(WeaponType.Aegis),transform.position,.154f,.23f);
                if (Shield==0) BattleAudio.Trick(transform.position,WeaponType.IceWall,true);
                UpdateCondition();
            }
            // Утопление и убывание здоровья в финале обходят и щит, и спасение.
            if (ExtraLife && !bypassShield && Health>0 && amount>=Health)
            {
                ExtraLife=false;
                amount=Health-1;
                UpdateCondition();
                ShotFlash.Show(CatArmory.Effect(WeaponType.NineLives),transform.position,.23f,.58f,Payload.Lift);
                BattleAudio.Trick(transform.position,WeaponType.NineLives,true);
            }
            var actualDamage = Mathf.Clamp(amount, 0, Health);
            if (actualDamage == 0) return;
            Health -= actualDamage;
            // Живая реакция в кадре попадания. Короткая пауза не даёт очереди
            // запереть кота в первой позе. Снятие щита уже имеет отдельный эффект.
            bool heavy=actualDamage>=MaxHealth*.35f || Health==0;
            if (heavy || Time.time>=_nextFlinch)
            {
                _nextFlinch=Time.time+.135f;
                BattleAudio.Hit(transform.position);
                _model.Flinch(heavy);
            }
            DamagePopup.Show(_nameplate,-actualDamage,source,Health==0);
            UpdateHealthBar(_visibleHealth);
            _onDamage?.Invoke(this, actualDamage);
        }

        internal void RevealLoss()
        {
            _fromHealth = _visibleHealth;
        }

        internal void CountHealth(float progress)
        {
            var value = Mathf.RoundToInt(Mathf.Lerp(_fromHealth, Health, progress));
            if (value != _visibleHealth) UpdateHealthBar(value);
        }

        internal void Aim(float? angle, WeaponType weapon = WeaponType.Rocket, Vector3 heading=default) =>
            _model.Aim(angle,weapon,heading==default?Facing:heading);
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
            if (Health<=0 && !_jumping) return;
            if (Health>0) ShotFlash.Splash(new Vector3(transform.position.x,height,transform.position.z),.27f);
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

        internal int Heal(int amount)
        {
            if (Health <= 0 || amount<=0) return 0;
            int before=Health;
            Health = Mathf.Min(MaxHealth, Health + amount);
            if (Health>before) DamagePopup.Show(_nameplate,Health-before,CombatMark.Heal);
            _model.Cheer();
            UpdateHealthBar(Mathf.Max(_visibleHealth,Health));
            return Health-before;
        }

        public void SetActive(bool active)
        {
            _model.ClearAimPose();
            _highlighted = active;
            if (_condition) _condition.transform.localPosition=new Vector3(active ? -.122f : -.092f,.007f,-.002f);
            _barTint.SetFloat("_Active", active ? 1f : 0f);
            _fillRenderer.SetPropertyBlock(_barTint);
            _nameplate.GetComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder = active ? 22 : 20;
        }

        internal static Vector3 JumpPoint(Vector3 start, Vector3 target, float progress)
        {
            var drop = Mathf.Max(0f, start.y - target.y);
            var lift = 0.18f + 0.20f * drop + Mathf.Max(0f,target.y-start.y-.18f);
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
            // Скорость в конце дуги влияет только на звук, урон прыжка по-прежнему зависит от высоты.
            float contactSpeed=(JumpPoint(start,destination,.99f).y-destination.y)/(.01f*duration);
            BattleAudio.Contact(destination,contactSpeed);
            ApplyLandingDamage(start.y - destination.y);
            Physics.SyncTransforms();
        }

        private void ApplyLandingDamage(float drop, float speed = 0f)
        {
            State = Motion.Landing;
            _recoverUntil = Time.time + 0.16f;
            _model.Land();
            var height = Mathf.Max(drop, speed * speed / 19.62f);
            if (height > 0.30f) ReceiveHit(Mathf.RoundToInt((height - 0.30f) * 55f),CombatMark.Fall);
        }

        private IEnumerator FallRoutine(float startHeight, Vector3 velocity = default)
        {
            _jumping = true;
            _airPeak=startHeight;
            _airVelocity=velocity;
            State = velocity.y > 0f ? Motion.Knockback : Motion.Falling;
            var rebounds = 0;
            var fallStart = transform.position;
            var escapeDirection = Vector3.ProjectOnPlane(velocity, Vector3.up).normalized;
            if (escapeDirection.sqrMagnitude < 0.01f)
                escapeDirection = Vector3.ProjectOnPlane(Facing, Vector3.up).normalized;
            for (var elapsed = 0f; elapsed < 3f && Lane && !Removed; elapsed += Time.deltaTime)
            {
                var dt = Mathf.Min(Time.deltaTime, 0.05f);
                if (dt<=0f) { yield return null; continue; }
                _airPeak=startHeight=Mathf.Max(startHeight,transform.position.y);
                if (Lane.SideView) velocity = Vector3.ProjectOnPlane(velocity, Lane.transform.right);
                var travel=(velocity+Physics.gravity*(.5f*dt))*dt;
                velocity+=Physics.gravity*dt;
                _airVelocity=velocity;
                if (velocity.y < 0f && State == Motion.Knockback) State = Motion.Falling;
                var drop = Mathf.Max(0f,-travel.y);
                var foot = transform.position - Lane.Normal * StandingHeight;
                var landingFoot = foot + Vector3.ProjectOnPlane(travel,Lane.Normal);
                if (velocity.y <= 0f && TryFindSupport(landingFoot, Skin, drop + Skin, out var lane, out var destination) &&
                    HasClearance(destination, lane) && IsPathClear(transform.position, destination))
                {
                    SetStandingPose(lane, destination);
                    BattleAudio.Contact(destination,-velocity.y);
                    ApplyLandingDamage(startHeight - destination.y, -velocity.y);
                    if (rebounds == 0 && -velocity.y > 2.85f && Health > 0)
                    {
                        rebounds++;
                        velocity = new Vector3(velocity.x * 0.58f, -velocity.y * 0.24f, velocity.z * 0.58f);
                        State = Motion.Bouncing;
                        _airVelocity=velocity;
                        _airPeak=startHeight=destination.y;
                        yield return null;
                        continue;
                    }
                    _jumping = false;
                    Physics.SyncTransforms();
                    yield break;
                }
                var next = transform.position + travel;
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
                            BattleAudio.Contact(contact.point,impact,wall:true);
                            _airVelocity=velocity=Vector3.Reflect(velocity,contact.normal)*.45f;
                            State = Motion.Bouncing;
                            rebounds++;
                            if (impact > 1.65f) ReceiveHit(Mathf.RoundToInt(impact * 3f),CombatMark.Fall);
                            yield return null;
                            continue;
                        }
                    }
                    if (contact.normal.sqrMagnitude > 0.5f)
                        velocity -= contact.normal * Mathf.Min(0f, Vector3.Dot(velocity, contact.normal));
                    _airVelocity=velocity;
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
                    if (Lane.SideView)
                    {
                        float sign=Vector3.Dot(away,Lane.Tangent);
                        if(Mathf.Abs(sign)<.001f) sign=Vector3.Dot(escapeDirection,Lane.Tangent);
                        away=Lane.Tangent*Mathf.Sign(sign);
                    }
                    var sideways = Lane.SideView ? away : Vector3.Cross(Vector3.up, away);
                    var slid = false;
                    for (var i = 0; i < (Lane.SideView?2:4); i++)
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
                    if (Lane.SideView && i>1) break;
                    var direction = Lane.SideView ? Lane.Tangent*(i==0?1f:-1f) :
                        Quaternion.AngleAxis(i * 45f, Vector3.up) * Vector3.forward;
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
            else _model.PrepareJump();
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
        }

        // Все метки раскладываются в общей плоскости взгляда. Размер в мире зависит от глубины.
        internal void PlaceBadge(Transform eye,Rect[] occupied,ref int count,Rect dock=default)
        {
            var delta=transform.position-eye.position;
            float depth=Vector3.Dot(delta,eye.forward);
            if(depth<=.015f) return;
            float scale=Mathf.Clamp(depth/2.13f,.39f,1.72f)*(_highlighted ? 1.16f : 1f);
            float badge=_highlighted ? .202f : .149f;
            float status=_condition && _condition.enabled ? .055f : 0f;
            float width=(badge+status)*scale/depth, height=.076f*scale/depth;
            float x=Vector3.Dot(delta,eye.right)/depth;
            float foot=Vector3.Dot(delta,eye.up)/depth;
            float inset=.5f*status*scale/depth;
            var box=new Rect(x-width*.5f-inset,foot+.066f/depth,width,height);
            if (dock.width>0 && box.Overlaps(dock)) box.y=dock.yMax;
            float rest=box.y;
            // Сначала пробуем поднять метку. В тесной группе ищем свободное место сбоку.
            for(int pass=0;pass<3;pass++)
            {
                float y=box.y;
                for(int j=0;j<count;j++)
                    if(box.Overlaps(occupied[j])) y=Mathf.Max(y,occupied[j].yMax);
                if(y<=box.y) break;
                if(y>rest+height*2.15f)
                {
                    var left=box;
                    var right=box;
                    left.x-=width*.55f;
                    right.x+=width*.55f;
                    bool freeLeft=true,freeRight=true;
                    for(int j=0;j<count && (freeLeft||freeRight);j++)
                    {
                        freeLeft &= !left.Overlaps(occupied[j]);
                        freeRight &= !right.Overlaps(occupied[j]);
                    }
                    if(freeLeft) { box=left; break; }
                    if(freeRight) { box=right; break; }
                }
                box.y=y;
            }
            occupied[count++]=box;
            _nameplate.localScale=Vector3.one*scale;
            var offset=eye.up*(box.center.y-foot)+eye.right*(box.center.x+inset-x);
            _nameplate.SetPositionAndRotation(transform.position+offset*depth,eye.rotation);
        }

        private void UpdateHealthBar(int value = -1)
        {
            _visibleHealth = value < 0 ? Health : value;
            // Число меняется сразу вместе с HUD. Янтарная полоса уходит на этапе подсчёта.
            float fraction = Mathf.Clamp01(Health / (float)Mathf.Max(1,MaxHealth));
            if (_shownHp!=Health)
            {
                _shownHp=Health;
                _healthNumber.text=Health.ToString();
            }
            _barTint.SetFloat("_Before",_visibleHealth/(float)Mathf.Max(1,MaxHealth));
            _healthNumber.color = fraction <= 0.25f ? new Color(1f, 0.68f, 0.49f) : Color.white;
            _barTint.SetFloat("_Fraction",fraction);
            _fillRenderer.SetPropertyBlock(_barTint);
        }

        private void CreateHealthBar(Color color)
        {
            _nameplate = new GameObject("Crew badge",typeof(UnityEngine.Rendering.SortingGroup)).transform;
            _nameplate.SetParent(transform,false);
            _nameplate.GetComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder = 20;
            if (!_barMaterial) _barMaterial = new Material(Resources.Load<Shader>("CrewBadge"));
            if (!_badgeQuad)
            {
                _badgeQuad = new Mesh {
                    name = "Crew badge",
                    vertices = new[] { new Vector3(-.10f,-.036f), new Vector3(-.10f,.036f),
                        new Vector3(.10f,.036f), new Vector3(.10f,-.036f) },
                    uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                    triangles = new[] { 0,1,2, 0,2,3 }
                };
                _badgeQuad.UploadMeshData(true);
            }
            _nameplate.gameObject.AddComponent<MeshFilter>().sharedMesh = _badgeQuad;
            _fillRenderer = _nameplate.gameObject.AddComponent<MeshRenderer>();
            _fillRenderer.sharedMaterial = _barMaterial;
            _fillRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _fillRenderer.receiveShadows = false;
            _barTint = new MaterialPropertyBlock();
            _barTint.SetVector("_Team", color);
            _healthNumber = new GameObject("HP").AddComponent<TextMesh>();
            _healthNumber.transform.SetParent(_nameplate,false);
            _healthNumber.transform.localPosition = new Vector3(0,.0105f,-.001f);
            _healthNumber.anchor = TextAnchor.MiddleCenter;
            _healthNumber.alignment = TextAlignment.Center;
            _healthNumber.fontStyle = FontStyle.Bold;
            _healthNumber.fontSize = 72;
            _healthNumber.characterSize = .0068f;
            _healthNumber.GetComponent<Renderer>().sortingOrder = 1;
            UpdateHealthBar();
        }
    }
}
