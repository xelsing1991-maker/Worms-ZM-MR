using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    public sealed class BattleFighter : MonoBehaviour
    {
        internal const float BodyRadius = 0.035f;
        internal const float BodyHeight = 0.13f;
        internal const float StandingHeight = BodyHeight * 0.5f;
        private const float MaxJumpDrop = 0.85f;
        public BattleLane Lane { get; private set; }
        public int Team { get; private set; }
        public int Health { get; private set; } = 100;
        public string DisplayName { get; private set; }
        internal event System.Action<BattleFighter> FatalLanding;
        public Vector3 Facing => Lane.Tangent * _facing.x + Lane.transform.right * _facing.y;
        private Vector2 _facing;
        public Vector3 MuzzlePosition => MuzzleInDirection(Facing);
        internal Vector3 MuzzleInDirection(Vector3 heading) =>
            transform.position + Lane.Normal * 0.045f + heading * 0.035f;

        private float _distance;
        private float _lateral;
        private float _slowFactor = 1f;
        private int _slowTurns;
        private bool _slowUsedThisTurn;
        internal bool IsSlowed => _slowTurns > 0;
        private bool _jumping;
        public bool IsJumping => _jumping;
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
            fighter.Lane = lane;
            fighter.Team = team;
            fighter.DisplayName = displayName;
            fighter._distance = distance;
            fighter._lateral = lateral;
            fighter._facing = distance <= 0f ? Vector2.right : Vector2.left;
            fighter._model = WormModel.Create(go.transform, color, team);
            fighter.CreateHealthBar(color);
            fighter.ApplyPose(0f);
            return fighter;
        }

        public bool Move(float delta, float lateral = 0f) =>
            TryMoveBy(delta * _slowFactor, lateral * _slowFactor, faceTravel: true);

        internal void PushFromBlast(Vector3 blast, int damage)
        {
            if (Health <= 0 || !Lane || _jumping) return;
            var away = Vector3.ProjectOnPlane(transform.position - blast, Lane.Normal).normalized;
            var distance = Mathf.Min(0.14f, damage * 0.0025f);
            var steps = Mathf.Max(1, Mathf.CeilToInt(distance / 0.02f));
            var forward = Vector3.Dot(away, Lane.Tangent) * (distance / steps);
            var lateral = Vector3.Dot(away, Lane.transform.right) * (distance / steps);
            var start = transform.position;
            for (var i = 0; i < steps; i++)
                if (!TryMoveBy(forward, lateral, faceTravel: false)) break;
            _model.SlideFrom(transform.InverseTransformVector(start - transform.position));
        }

        private bool TryMoveBy(float delta, float lateral, bool faceTravel)
        {
            if (_jumping) return false;
            var next = Mathf.Clamp(_distance + delta, Lane.MinDistance, Lane.MaxDistance);
            var side = Mathf.Clamp(_lateral + lateral, Lane.MinSide, Lane.MaxSide);
            if (Mathf.Approximately(next, _distance) && Mathf.Approximately(side, _lateral)) return false;
            var destination = Lane.SurfacePoint(next, side, StandingHeight);
            if (!CanTravelTo(destination)) return false;
            if (faceTravel)
            {
                var travel = destination - transform.position;
                FaceTravel(travel);
                WalkDirection = travel.normalized;
                _walkIndicatorUntil = Time.unscaledTime + 0.10f;
                _movement = 1f;
            }
            _distance = next;
            _lateral = side;
            ApplyPose(0f);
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
            if (_jumping) return false;
            var direction = stick.sqrMagnitude >= 0.09f ? stick.normalized : Vector2.zero;
            var travel = Lane.Tangent * direction.x + Lane.transform.right * direction.y;
            var target = Mathf.Clamp(_distance + direction.x * 0.26f, Lane.MinDistance, Lane.MaxDistance);
            var targetSide = Mathf.Clamp(_lateral + direction.y * 0.26f, Lane.MinSide, Lane.MaxSide);
            var moved = new Vector2(target - _distance, targetSide - _lateral);
            if ((direction == Vector2.zero || moved.sqrMagnitude >= 0.0004f) && CanJumpTo(Lane, target, targetSide))
            {
                StartCoroutine(JumpRoutine(Lane, target, targetSide));
                return true;
            }
            return direction != Vector2.zero && TryJumpToNeighbor(travel, lanes);
        }

        private bool TryJumpToNeighbor(Vector3 travelDirection, IReadOnlyList<BattleLane> lanes)
        {
            var desired = transform.position + travelDirection * 0.26f;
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
                if (distance >= bestDistance || Vector3.Dot(flat, travelDirection) < 0.08f ||
                    displacement.y > 0.10f || displacement.y < -MaxJumpDrop || !CanJumpTo(lane, offset, side))
                    continue;
                best = lane;
                bestDistance = distance;
                bestOffset = offset;
                bestSide = side;
            }
            if (!best) return false;
            StartCoroutine(JumpRoutine(best, bestOffset, bestSide));
            return true;
        }

        private bool CanJumpTo(BattleLane targetLane, float target, float targetSide)
        {
            var destination = targetLane.SurfacePoint(target, targetSide, StandingHeight);
            if (!HasFooting(destination, targetLane, _movementHits)) return false;
            var start = transform.position;
            var previous = start;
            for (var sample = 1; sample <= 16; sample++)
            {
                var next = JumpPoint(start, destination, sample / 16f);
                if (!IsPathClear(previous, next)) return false;
                previous = next;
            }
            return true;
        }

        private bool CanTravelTo(Vector3 destination) =>
            IsPathClear(transform.position, destination) && HasFooting(destination, Lane, _movementHits);

        internal bool CanWalkTo(Vector3 destination)
        {
            var offset = destination - Lane.transform.position;
            var side = Vector3.Dot(offset, Lane.transform.right);
            var distance = Vector3.Dot(offset, Lane.Tangent);
            if (distance < Lane.MinDistance || distance > Lane.MaxDistance ||
                side < Lane.MinSide - 0.001f || side > Lane.MaxSide + 0.001f ||
                !IsPathClear(transform.position, destination)) return false;
            var steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(transform.position, destination) / 0.04f));
            for (var i = 1; i <= steps; i++)
                if (!HasFooting(Vector3.Lerp(transform.position, destination, i / (float)steps), Lane, _movementHits))
                    return false;
            return true;
        }

        private bool IsPathClear(Vector3 origin, Vector3 destination)
        {
            var displacement = destination - origin;
            var length = displacement.magnitude;
            if (length < 0.0001f) return true;

            var normal = Lane.Normal;
            var halfSegment = StandingHeight - BodyRadius;
            var bottom = origin - normal * halfSegment;
            var top = origin + normal * (halfSegment + 0.025f);
            var count = Physics.CapsuleCastNonAlloc(bottom, top, BodyRadius - 0.006f,
                displacement / length, _movementHits, length, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            if (count == _movementHits.Length) return false;
            for (var i = 0; i < count; i++)
                if (!_movementHits[i].collider.transform.IsChildOf(transform)) return false;
            return true;
        }

        internal static bool HasFooting(Vector3 center, BattleLane lane, RaycastHit[] hits)
        {
            var normal = lane.Normal;
            var foot = center - normal * StandingHeight;
            var forward = lane.Tangent * (BodyRadius * 0.8f);
            var side = lane.transform.right * (BodyRadius * 0.8f);
            return HasSupport(foot, lane, hits) &&
                   HasSupport(foot + forward, lane, hits) && HasSupport(foot - forward, lane, hits) &&
                   HasSupport(foot + side, lane, hits) && HasSupport(foot - side, lane, hits);
        }

        private static bool HasSupport(Vector3 foot, BattleLane lane, RaycastHit[] hits)
        {
            if (!lane.ContainsSurfacePoint(foot)) return false;
            var normal = lane.Normal;
            if (lane.MeshSupport)
                return lane.MeshSupport.Raycast(new Ray(foot + normal * 0.025f, -normal), out var meshHit, 0.055f) &&
                       Vector3.Dot(meshHit.normal, normal) > 0.9f;
            var count = Physics.RaycastNonAlloc(foot + normal * 0.025f, -normal, hits,
                0.055f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (!hit.collider.GetComponentInParent<BattleFighter>() && Vector3.Dot(hit.normal, normal) > 0.9f)
                    return true;
            }
            return false;
        }

        public void Damage(int amount)
        {
            var actualDamage = Mathf.Clamp(amount, 0, Health);
            if (actualDamage == 0) return;
            Health -= actualDamage;
            DamagePopup.Show(transform.position + Vector3.up * 0.23f, actualDamage, Health == 0);
            _model.Flinch();
            UpdateHealthBar();
            if (Health == 0) Destroy(gameObject);
        }

        internal void Heal(int amount)
        {
            if (Health <= 0) return;
            Health = Mathf.Min(100, Health + amount);
            UpdateHealthBar();
        }

        public void SetActive(bool active)
        {
            _model.SetActiveMarker(active);
        }

        private static Vector3 JumpPoint(Vector3 start, Vector3 target, float progress)
        {
            var drop = Mathf.Max(0f, start.y - target.y);
            var lift = 0.12f + 0.24f * drop;
            return Vector3.Lerp(start, target, progress) + Vector3.up * (lift * Mathf.Sin(progress * Mathf.PI));
        }

        private IEnumerator JumpRoutine(BattleLane targetLane, float target, float targetSide)
        {
            _jumping = true;
            var travel = targetLane.SurfacePoint(target, targetSide, StandingHeight) - transform.position;
            var duration = 0.55f + Mathf.Max(0f, -travel.y) * 0.35f;
            FaceTravel(travel);
            transform.rotation = Quaternion.LookRotation(Facing, Lane.Normal);
            for (var time = 0f; time < duration; time += Time.deltaTime)
            {
                transform.position = JumpPoint(Lane.SurfacePoint(_distance, _lateral, StandingHeight),
                    targetLane.SurfacePoint(target, targetSide, StandingHeight), time / duration);
                yield return null;
            }
            Lane = targetLane;
            transform.SetParent(Lane.transform.parent, true);
            FaceTravel(travel);
            _distance = target;
            _lateral = targetSide;
            ApplyPose(0f);
            _jumping = false;
            var landingDamage = Mathf.Max(0, Mathf.RoundToInt((-travel.y - 0.30f) * 50f));
            if (landingDamage > 0)
            {
                Damage(landingDamage);
                if (Health <= 0) FatalLanding?.Invoke(this);
            }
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

        private void ApplyPose(float jumpHeight)
        {
            transform.position = Lane.SurfacePoint(_distance, _lateral, StandingHeight + jumpHeight);
            transform.rotation = Quaternion.LookRotation(Facing, Lane.Normal);
        }

        private void LateUpdate()
        {
            _model.Animate(_movement, _jumping);
            _movement = Mathf.MoveTowards(_movement, 0f, Time.deltaTime * 4f);
            var camera = Camera.main;
            if (!camera) return;
            var away = _nameplate.position - camera.transform.position;
            if (away.sqrMagnitude > 0.0001f)
                _nameplate.rotation = Quaternion.LookRotation(away, camera.transform.up);
        }

        private void UpdateHealthBar()
        {
            var fraction = Mathf.Clamp01(Health / 100f);
            _healthFill.localScale = new Vector3(0.10f * fraction, 0.007f, 0.002f);
            _healthFill.localPosition = new Vector3(-0.05f * (1f - fraction), 0f, -0.003f);
        }

        private void CreateHealthBar(Color color)
        {
            _nameplate = new GameObject("Fighter nameplate").transform;
            _nameplate.SetParent(transform, false);
            _nameplate.localPosition = Vector3.up * 0.17f;
            var portrait = RoomBattleArt.AddPackSprite(_nameplate, Team == 0 ? "characters/blue" : "characters/red", 0.045f);
            portrait.transform.localPosition = new Vector3(-0.083f, 0.010f, -0.004f);
            var label = new GameObject("Fighter name").AddComponent<TextMesh>();
            label.transform.SetParent(_nameplate, false);
            label.transform.localPosition = new Vector3(0f, 0.018f, 0f);
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontSize = 48;
            label.characterSize = 0.004f;
            label.text = DisplayName;
            label.color = Color.white;

            var background = GameObject.CreatePrimitive(PrimitiveType.Cube);
            background.GetComponent<Collider>().enabled = false;
            Destroy(background.GetComponent<Collider>());
            background.name = "HealthBackground";
            background.transform.SetParent(_nameplate, false);
            background.transform.localScale = new Vector3(0.11f, 0.012f, 0.004f);
            background.GetComponent<Renderer>().material.color = new Color(0.08f, 0.08f, 0.08f);

            var fill = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fill.GetComponent<Collider>().enabled = false;
            Destroy(fill.GetComponent<Collider>());
            fill.name = "HealthFill";
            fill.transform.SetParent(_nameplate, false);
            fill.GetComponent<Renderer>().material.color = color;
            _healthFill = fill.transform;
            UpdateHealthBar();
        }
    }
}
