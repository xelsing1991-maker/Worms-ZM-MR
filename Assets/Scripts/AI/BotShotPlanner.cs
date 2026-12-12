using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    internal sealed class BotShotPlanner
    {
        internal const float MinAngle = -70f;
        internal const float MaxAngle = 82f;
        private int _angles;
        private int _speeds;
        private float _friendlyPenalty;
        private readonly RaycastHit[] _hits = new RaycastHit[24];
        private readonly List<Vector3> _headings = new();
        private readonly List<BattleFighter> _targets = new();
        private int _candidate, _direct;
        private static readonly WeaponType[] Types = (WeaponType[])System.Enum.GetValues(typeof(WeaponType));
        private readonly List<WeaponType> _projectiles = new();
        private float _bestScore;
        public float Angle { get; private set; }
        public float Speed { get; private set; }
        public Vector3 Heading { get; private set; }
        public WeaponType Weapon { get; private set; }
        public bool HasShot => _bestScore > 0f;

        public void Reset(int difficulty)
        {
            _candidate = _direct = 0;
            _bestScore = 0f;
            _angles = difficulty == 0 ? 8 : difficulty == 1 ? 16 : 27;
            _speeds = difficulty == 0 ? 5 : difficulty == 1 ? 10 : 16;
            _friendlyPenalty = difficulty == 0 ? 0.85f : difficulty == 1 ? 1.25f : 1.75f;
        }

        public bool Step(BattleFighter shooter, IReadOnlyList<BattleFighter> fighters, Vector3 wind, RoomBattleGame game)
        {
            if (_candidate == 0 && _direct == 0)
            {
                _projectiles.Clear();
                foreach (var type in Types)
                {
                    var p = WeaponBalance.Get(type);
                    if (game.CanEquip(type) && !p.placed && !p.hitscan) _projectiles.Add(type);
                }
                _headings.Clear();
                _targets.Clear();
                foreach (var fighter in fighters)
                    if (fighter && fighter.Health > 0 && fighter.Team != shooter.Team) _targets.Add(fighter);
                _targets.Sort((a, b) => (a.transform.position - shooter.transform.position).sqrMagnitude.CompareTo(
                    (b.transform.position - shooter.transform.position).sqrMagnitude));
                foreach (var fighter in _targets)
                {
                    var delta = fighter.transform.position - shooter.transform.position;
                    var flat = Vector3.ProjectOnPlane(delta, shooter.Lane.Normal);
                    if (flat.sqrMagnitude < 0.0001f) continue;
                    var heading = flat.normalized;
                    if (!_headings.Exists(other => Vector3.Dot(other, heading) > 0.998f))
                        _headings.Add(heading);
                    if (_headings.Count >= 4) break;
                }
                if (_headings.Count == 0) _headings.Add(shooter.Facing);
            }
            // Распределяем перебор прямых действий по кадрам.
            var directCount = Mathf.Min(6, _targets.Count) * Types.Length;
            for (var n = 0; n < 6 && _direct < directCount; n++, _direct++)
            {
                var target = _targets[_direct / Types.Length];
                var type = Types[_direct % Types.Length];
                var p = WeaponBalance.Get(type);
                if (!game.CanEquip(type) || (!p.hitscan && !p.placed)) continue;
                var delta = target.transform.position - shooter.transform.position;
                var heading = Vector3.ProjectOnPlane(delta, shooter.Lane.Normal).normalized;
                if (heading.sqrMagnitude < 0.1f) continue;
                var origin = shooter.MuzzleInDirection(heading);
                var path = target.transform.position - origin;
                float score, angle;
                if (p.placed)
                {
                    if (!game.TryFindPlacement(heading, p.collisionRadius, out var point)) continue;
                    score = Evaluate(shooter, fighters, point, p);
                    angle = 0f;
                }
                else
                {
                    if (path.sqrMagnitude > p.range * p.range ||
                        !ShotCollision.IsMuzzleClear(shooter, origin, p.collisionRadius, _hits) ||
                        !ShotCollision.TryFindContact(origin, path, 0f, shooter.transform, _hits, out var hit) ||
                        hit.collider.GetComponentInParent<BattleFighter>() != target) continue;
                    angle = Vector3.SignedAngle(heading, path, Vector3.Cross(heading, shooter.Lane.Normal));
                    var accuracy = Mathf.Clamp01(0.035f / (0.001f + path.magnitude * p.spread * Mathf.Deg2Rad));
                    score = Mathf.Min(target.Health, p.damage * Mathf.Max(1, p.rounds) * accuracy) - 2f;
                }
                if (angle < MinAngle || angle > MaxAngle || score <= _bestScore) continue;
                _bestScore = score;
                Angle = angle;
                Speed = 0f;
                Weapon = type;
                Heading = heading;
            }
            if (_direct < directCount) return false;
            var gridSize = _angles * _speeds;
            var total = gridSize * _headings.Count * _projectiles.Count;
            for (var budget = 0; budget < 3 && _candidate < total; budget++, _candidate++)
            {
                var shotIndex = _candidate / _headings.Count;
                var heading = _headings[_candidate % _headings.Count];
                var weapon = _projectiles[shotIndex % _projectiles.Count];
                var index = shotIndex / _projectiles.Count;
                // Чередуем углы и мощность, чтобы ограниченный бюджет не ушёл на один край сетки.
                var angleIndex = (index * 5 + _angles / 2) % _angles;
                var speedIndex = (index * 3 + index / _angles) % _speeds;
                var angle = Mathf.Lerp(MinAngle, MaxAngle, angleIndex / (float)(_angles - 1));
                var profile = WeaponBalance.Get(weapon);
                var speed = Mathf.Lerp(profile.minSpeed, profile.maxSpeed, (speedIndex == 0 ? _speeds - 1 : speedIndex - 1) / (float)(_speeds - 1));
                var origin = shooter.MuzzleInDirection(heading);
                if (!ShotCollision.IsMuzzleClear(shooter, origin, profile.collisionRadius, _hits)) continue;
                var radians = angle * Mathf.Deg2Rad;
                var direction = (heading * Mathf.Cos(radians) + shooter.Lane.Normal * Mathf.Sin(radians)).normalized;
                var velocity = direction * (speed * profile.speedMultiplier);
                var timed = BattleProjectile.IsTimedGrenade(weapon);
                var point = timed ? game.PredictGrenade(origin, velocity, profile.collisionRadius, weapon) :
                    ShotCollision.PredictImpact(origin, velocity, WeaponBalance.Acceleration(weapon, wind),
                        profile.fuse, profile.collisionRadius, shooter.transform, _hits, out _);
                var score = Evaluate(shooter, fighters, point, profile);
                if (score <= _bestScore) continue;
                _bestScore = score;
                Angle = angle;
                Speed = speed;
                Weapon = weapon;
                Heading = heading;
            }
            return _candidate >= total || (_candidate > 90 && _bestScore >= 45f) ||
                _candidate >= _angles * 24;
        }

        private float Evaluate(BattleFighter shooter, IReadOnlyList<BattleFighter> fighters,
            Vector3 point, WeaponBalance.Profile profile)
        {
            var score = profile.ammo < 0 ? 0f : -3f;
            foreach (var fighter in fighters)
            {
                if (!fighter || fighter.Health <= 0) continue;
                var damage = Mathf.Min(fighter.Health,
                    ShotCollision.BlastDamage(point, profile.radius, profile.damage, fighter, _hits));
                score += fighter.Team == shooter.Team ? -_friendlyPenalty * damage : damage;
            }
            return score;
        }

    }
}
