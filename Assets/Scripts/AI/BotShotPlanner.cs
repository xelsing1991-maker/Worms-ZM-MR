using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    internal sealed class BotShotPlanner
    {
        internal const float MinAngle = -30f;
        internal const float MaxAngle = 82f;
        private int _angles;
        private int _speeds;
        private float _friendlyPenalty;
        private readonly RaycastHit[] _hits = new RaycastHit[24];
        private readonly List<Vector3> _headings = new();
        private int _candidate;
        private float _bestScore;
        public float Angle { get; private set; }
        public float Speed { get; private set; }
        public Vector3 Heading { get; private set; }
        public WeaponType Weapon { get; private set; }
        public bool HasShot => _bestScore > 0f;

        public void Reset(int difficulty)
        {
            _candidate = 0;
            _bestScore = 0f;
            _angles = difficulty == 0 ? 8 : difficulty == 1 ? 16 : 27;
            _speeds = difficulty == 0 ? 5 : difficulty == 1 ? 10 : 16;
            _friendlyPenalty = difficulty == 0 ? 0.85f : difficulty == 1 ? 1.25f : 1.75f;
        }

        public bool Step(BattleFighter shooter, IReadOnlyList<BattleFighter> fighters, Vector3 wind, bool heavyAvailable)
        {
            if (_candidate == 0)
            {
                _headings.Clear();
                foreach (var fighter in fighters)
                {
                    if (!fighter || fighter.Health <= 0 || fighter.Team == shooter.Team) continue;
                    var delta = fighter.transform.position - shooter.transform.position;
                    var flat = Vector3.ProjectOnPlane(delta, shooter.Lane.Normal);
                    if (flat.sqrMagnitude < 0.0001f) continue;
                    var heading = flat.normalized;
                    if (!_headings.Exists(other => Vector3.Dot(other, heading) > 0.998f))
                        _headings.Add(heading);
                }
                if (_headings.Count == 0) _headings.Add(shooter.Facing);
            }
            var gridSize = _angles * _speeds;
            var total = gridSize * _headings.Count * (heavyAvailable ? 2 : 1);
            for (var budget = 0; budget < 4 && _candidate < total; budget++, _candidate++)
            {
                var shotIndex = _candidate / _headings.Count;
                var heading = _headings[_candidate % _headings.Count];
                var weapon = shotIndex < gridSize ? WeaponType.Rocket : WeaponType.HeavyRocket;
                var index = shotIndex % gridSize;
                var angle = Mathf.Lerp(MinAngle, MaxAngle, (index / _speeds) / (float)(_angles - 1));
                var profile = WeaponBalance.Get(weapon);
                var speed = Mathf.Lerp(profile.minSpeed, profile.maxSpeed, (index % _speeds) / (float)(_speeds - 1));
                var origin = shooter.MuzzleInDirection(heading);
                if (!ShotCollision.IsMuzzleClear(shooter, origin, profile.collisionRadius, _hits)) continue;
                var radians = angle * Mathf.Deg2Rad;
                var direction = (heading * Mathf.Cos(radians) + shooter.Lane.Normal * Mathf.Sin(radians)).normalized;
                var velocity = direction * (speed * profile.speedMultiplier);
                var point = ShotCollision.PredictImpact(origin, velocity, WeaponBalance.Acceleration(weapon, wind),
                    profile.fuse, profile.collisionRadius, shooter.transform, _hits, out _);
                var radius = BattleProjectile.BlastRadius(weapon);
                var score = weapon == WeaponType.HeavyRocket ? -8f : 0f;
                foreach (var fighter in fighters)
                {
                    if (!fighter || fighter.Health <= 0) continue;
                    var damage = Mathf.Min(fighter.Health,
                        ShotCollision.BlastDamage(point, radius, profile.damage, fighter, _hits));
                    score += fighter.Team == shooter.Team ? -_friendlyPenalty * damage : damage;
                }
                if (score <= _bestScore) continue;
                _bestScore = score;
                Angle = angle;
                Speed = speed;
                Weapon = weapon;
                Heading = heading;
            }
            return _candidate >= total;
        }

    }
}
