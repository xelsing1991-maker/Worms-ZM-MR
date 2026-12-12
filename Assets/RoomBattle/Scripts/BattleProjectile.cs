using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    public enum WeaponType { Rocket, Grenade, HeavyRocket, Sniper, Minigun, SawedOff, AssaultRifle, SubmachineGun, Revolver, Shotgun, Crossbow, SlimeGun, Banana, SuperBanana, ClusterGrenade, Dynamite, TimedBomb }

    public sealed class BattleProjectile : MonoBehaviour
    {
        private Action<Vector3, WeaponType> _finishedCallback;
        private Vector3 _planeNormal, _planeOrigin;
        private float _bornAt;
        private float _fuse;
        private bool _finished;
        private WeaponType _weapon;
        private Rigidbody _body;
        private SphereCollider _collider;
        private SpriteRenderer _sprite;
        private RocketSmoke _smoke;
        private static readonly Stack<BattleProjectile> Idle = new();
        internal static bool InFlight => Active.Count > 0;
        private static readonly List<BattleProjectile> Active = new();
        private Vector3 _wind;
        private Vector3 _previousPosition;
        private readonly RaycastHit[] _sweepHits = new RaycastHit[48];
        private readonly List<Collider> _ignoredColliders = new();
        private bool _placed;
        internal const float GrenadeBounce = 0.58f;
        internal const float GrenadeFriction = 0.35f;
        private static PhysicsMaterial _grenadeMaterial;

        public static float SpeedMultiplier(WeaponType weapon) => WeaponBalance.Get(weapon).speedMultiplier;
        public static float CollisionRadius(WeaponType weapon) => WeaponBalance.Get(weapon).collisionRadius;
        public static float BlastRadius(WeaponType weapon) => WeaponBalance.Get(weapon).radius;
        public static float BlastDamage(WeaponType weapon) => WeaponBalance.Get(weapon).damage;
        internal static bool IsTimedGrenade(WeaponType weapon) =>
            weapon == WeaponType.Grenade || weapon == WeaponType.ClusterGrenade;

        public static Collider Create(Vector3 position, Vector3 velocity, Vector3 wind, WeaponType weapon,
            BattleFighter shooter, float fuse, Action<Vector3, WeaponType> callback)
        {
            BattleProjectile projectile = null;
            while (Idle.Count > 0 && !projectile) projectile = Idle.Pop();
            if (!projectile)
            {
                var created = new GameObject("Projectile");
                created.SetActive(false);
                projectile = created.AddComponent<BattleProjectile>();
                projectile._collider = created.AddComponent<SphereCollider>();
                projectile._body = created.AddComponent<Rigidbody>();
                projectile._sprite = RoomBattleArt.AddBillboard(created.transform, RoomBattleArt.Icon.Rocket, 0.11f, 8);
            }
            var go = projectile.gameObject;
            go.name = $"Projectile_{weapon}";
            go.transform.SetPositionAndRotation(position, Quaternion.identity);
            projectile._planeNormal = shooter && shooter.Lane.SideView ? shooter.Lane.transform.right : Vector3.zero;
            projectile._planeOrigin = position;
            velocity = Vector3.ProjectOnPlane(velocity, projectile._planeNormal);
            projectile._previousPosition = position;
            var collider = projectile._collider;
            collider.enabled = true;
            collider.sharedMaterial = null;
            collider.radius = CollisionRadius(weapon);
            if (IsTimedGrenade(weapon))
            {
                if (!_grenadeMaterial)
                {
                    _grenadeMaterial = new PhysicsMaterial("GrenadeBounce")
                    {
                        bounciness = GrenadeBounce,
                        dynamicFriction = GrenadeFriction,
                        staticFriction = GrenadeFriction,
                        frictionCombine = PhysicsMaterialCombine.Average,
                        bounceCombine = PhysicsMaterialCombine.Maximum
                    };
                }
                collider.sharedMaterial = _grenadeMaterial;
            }
            var banana = weapon == WeaponType.Banana || weapon == WeaponType.SuperBanana;
            var profile = WeaponBalance.Get(weapon);
            projectile._sprite.sprite = banana || weapon == WeaponType.ClusterGrenade || profile.placed
                ? RoomBattleArt.GetResourceSprite("WeaponsPack/" + profile.icon) :
                RoomBattleArt.Get(weapon == WeaponType.Grenade ? RoomBattleArt.Icon.Grenade : RoomBattleArt.Icon.Rocket);
            projectile._sprite.transform.localScale = Vector3.one * (banana ? 0.10f : weapon == WeaponType.HeavyRocket ? 0.16f : 0.11f);
            var body = projectile._body;
            body.useGravity = profile.ballistic;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.solverIterations = 8;
            body.solverVelocityIterations = 4;
            body.mass = weapon == WeaponType.HeavyRocket ? 0.06f : 0.025f;
            if (profile.placed)
            {
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                body.isKinematic = true;
            }
            else
            {
                body.isKinematic = false;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }
            projectile._finished = false;
            projectile._weapon = weapon; projectile._finishedCallback = callback; projectile._bornAt = Time.time;
            projectile._fuse = fuse;
            projectile._placed = profile.placed;
            projectile._wind = body.useGravity ? wind : Vector3.zero;
            go.SetActive(true);
            Active.Add(projectile);
            if (!profile.placed)
            {
                body.linearVelocity = velocity * SpeedMultiplier(weapon);
                body.angularVelocity = Vector3.zero;
            }
            if (shooter)
                foreach (var shooterCollider in shooter.GetComponentsInChildren<Collider>())
                    if (shooterCollider.enabled)
                    {
                        Physics.IgnoreCollision(collider, shooterCollider);
                        projectile._ignoredColliders.Add(shooterCollider);
                    }
            BattleAudio.Launch(position, weapon);
            if (weapon == WeaponType.Rocket || weapon == WeaponType.HeavyRocket)
                projectile._smoke = RocketSmoke.Follow(go.transform);
            return collider;
        }

        internal static void IgnoreSibling(Collider first, Collider second)
        {
            if (!first || !second) return;
            Physics.IgnoreCollision(first, second);
            first.GetComponent<BattleProjectile>()._ignoredColliders.Add(second);
            second.GetComponent<BattleProjectile>()._ignoredColliders.Add(first);
        }

        private void FixedUpdate()
        {
            if (_finished || _placed) return;
            if (_planeNormal != Vector3.zero && !_body.IsSleeping())
            {
                var drift = Vector3.Dot(_body.position - _planeOrigin, _planeNormal);
                if (Mathf.Abs(drift) > 0.00001f) _body.position -= _planeNormal * drift;
                _body.linearVelocity = Vector3.ProjectOnPlane(_body.linearVelocity, _planeNormal);
            }
            if (!IsTimedGrenade(_weapon))
            {
                var current = _body.position;
                var path = current - _previousPosition;
                if (ShotCollision.TryFindContact(_previousPosition, path, _collider.radius,
                        transform, _sweepHits, out var contact, ignoredColliders: _ignoredColliders))
                {
                    Finish(contact.point);
                    return;
                }
                _previousPosition = current;
            }
            if (!_body.IsSleeping() && _wind.sqrMagnitude > 0f) _body.AddForce(_wind, ForceMode.Acceleration);
        }

        private void Update()
        {
            if (transform.childCount > 0) RoomBattleArt.FaceCamera(transform.GetChild(0), Vector3.up);
            if (!_finished && Time.time - _bornAt >= _fuse) Finish(transform.position);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!_placed && !IsTimedGrenade(_weapon) && collision.contactCount > 0)
                Finish(collision.GetContact(0).point);
        }

        private void Finish(Vector3 point)
        {
            if (_finished) return;
            DeactivateProjectile();
            BattleAudio.Explosion(point, _weapon);
            var effect = _weapon switch
            {
                WeaponType.HeavyRocket => "effects/explosion_large",
                WeaponType.Grenade or WeaponType.ClusterGrenade => "effects/explosion_small",
                _ => "effects/explosion_medium"
            };
            ShotFlash.Show(effect, point, _weapon == WeaponType.HeavyRocket ? 0.48f : 0.34f, 0.32f);
            var callback = _finishedCallback;
            _finishedCallback = null;
            try { callback?.Invoke(point, _weapon); }
            finally { ReturnToPool(); }
        }

        internal static void CancelAll()
        {
            for (var i = Active.Count - 1; i >= 0; i--)
            {
                var projectile = Active[i];
                if (!projectile) { Active.RemoveAt(i); continue; }
                projectile.DeactivateProjectile();
                projectile._finishedCallback = null;
                projectile.ReturnToPool();
            }
        }

        private void DeactivateProjectile()
        {
            _finished = true;
            Active.Remove(this);
            foreach (var ignored in _ignoredColliders)
            {
                if (!ignored) continue;
                var sibling = ignored.GetComponent<BattleProjectile>();
                if (sibling) sibling._ignoredColliders.Remove(_collider);
                if (ignored.enabled && ignored.gameObject.activeInHierarchy)
                    Physics.IgnoreCollision(_collider, ignored, false);
            }
            _ignoredColliders.Clear();
            _collider.enabled = false;
            if (!_body.isKinematic)
            {
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
                _body.Sleep();
            }
            if (_smoke) _smoke.Detach();
            _smoke = null;
        }

        private void ReturnToPool()
        {
            gameObject.SetActive(false);
            if (Idle.Count < 12) Idle.Push(this);
            else Destroy(gameObject);
        }
    }
}
