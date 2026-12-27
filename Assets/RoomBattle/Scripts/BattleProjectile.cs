using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    public enum WeaponType
    {
        Rocket, Grenade, HeavyRocket, Sniper, Minigun, SawedOff, AssaultRifle, SubmachineGun, Revolver, Shotgun, Crossbow, SlimeGun, Banana, SuperBanana, ClusterGrenade, Dynamite, TimedBomb,
        CometPulse, CometVortex, CometFrost, CometLift, CometFan, CometEcho, CometBreaker, CometRing, CometArc, CometBloom,
        SpringPulse, SpringVortex, SpringFrost, SpringLift, SpringFan, SpringEcho, SpringBreaker, SpringRing, SpringArc, SpringBloom,
        StickyPulse, StickyVortex, StickyFrost, StickyLift, StickyFan, StickyEcho, StickyBreaker, StickyRing, StickyArc, StickyBloom,
        FalconPulse, FalconVortex, FalconFrost, FalconLift, FalconFan, FalconEcho, FalconBreaker, FalconRing, FalconArc, FalconBloom,
        GliderPulse, GliderVortex, GliderFrost, GliderLift, GliderFan, GliderEcho, GliderBreaker, GliderRing, GliderArc, GliderBloom,
        ReturnPulse, ReturnVortex, ReturnFrost, ReturnLift, ReturnFan, ReturnEcho, ReturnBreaker, ReturnRing, ReturnArc, ReturnBloom,
        HopperPulse, HopperVortex, HopperFrost, HopperLift, HopperFan, HopperEcho, HopperBreaker, HopperRing, HopperArc, HopperBloom,
        MagnetPulse, MagnetVortex, MagnetFrost, MagnetLift, MagnetFan, MagnetEcho, MagnetBreaker, MagnetRing, MagnetArc, MagnetBloom,
        SnowPulse, SnowVortex, SnowFrost, SnowLift, SnowFan, SnowEcho, SnowBreaker, SnowRing, SnowArc, SnowBloom,
        DivePulse, DiveVortex, DiveFrost, DiveLift, DiveFan, DiveEcho, DiveBreaker, DiveRing, DiveArc, DiveBloom,
        WavePulse, WaveVortex, WaveFrost, WaveLift, WaveFan, WaveEcho, WaveBreaker, WaveRing, WaveArc, WaveBloom,
        MirrorPulse, MirrorVortex, MirrorFrost, MirrorLift, MirrorFan, MirrorEcho, MirrorBreaker, MirrorRing, MirrorArc, MirrorBloom,
        BubblePulse, BubbleVortex, BubbleFrost, BubbleLift, BubbleFan, BubbleEcho, BubbleBreaker, BubbleRing, BubbleArc, BubbleBloom,
        SkaterPulse, SkaterVortex, SkaterFrost, SkaterLift, SkaterFan, SkaterEcho, SkaterBreaker, SkaterRing, SkaterArc, SkaterBloom,
        SalutePulse, SaluteVortex, SaluteFrost, SaluteLift, SaluteFan, SaluteEcho, SaluteBreaker, SaluteRing, SaluteArc, SaluteBloom,
        Portal, Exchange, SoulBell, Lantern, GravityGlove, Hourglass, Reaper, Doll, Aegis, Feather,
        PhaseRay, Prism, Harpoon, Gust, Maul, Drill, Jetpack, Barricade, Mine, FireFlask,
        Yarn, ClockMouse, GiantPaw, SkipFish, Claws, RedDot, Catnip, BoxBridge, NineLives, Toaster,
        GravityWell, Quake, Surf, Sunbeam, ArcFence, Volcano, IceWall, Rewind, Nova, Waygates,
    }

    public sealed class BattleProjectile : MonoBehaviour
    {
        private Action<Vector3, WeaponType> _finishedCallback;
        private WeaponFlight _flight;
        private float _fuse;
        private bool _finished;
        private WeaponType _weapon;
        private Rigidbody _body;
        private SphereCollider _collider;
        private SpriteRenderer _sprite, _charge;
        private RocketSmoke _smoke;
        private TrailRenderer _ribbon;
        private float _size;
        private bool _announced, _countdown;
        private static readonly Stack<BattleProjectile> Idle = new();
        internal static bool InFlight => Active.Count > 0;
        private static readonly List<BattleProjectile> Active = new();
        internal static int Count => Active.Count;
        internal static Transform Tracked => Active.Count>0 && Active[0] && !Active[0]._placed && !Active[0]._scripted ? Active[0].transform : null;
        // Залпы, осколки и отложенные взрывы не принимают команду основного снаряда.
        internal static string FlightCommand
        {
            get
            {
                if (Active.Count!=1) return null;
                var shot=Active[0];
                if (!shot || shot._finished || shot._scripted || shot._fragment) return null;
                return shot._flight.FlightCommand;
            }
        }

        internal static int FuseTenths
        {
            get
            {
                if (Active.Count!=1 || !Active[0]) return -1;
                var shot=Active[0];
                if (!shot._countdown || shot._scripted || shot._fragment ||
                    shot._kind==FlightKind.Sticky && !shot._flight.Attached) return -1;
                return Mathf.CeilToInt(shot._flight.Remaining*10f);
            }
        }

        internal static void CommandFlight(Vector3 shooter)
        {
            if (FlightCommand==null) return;
            var shot=Active[0];
            shot._flight.Command(shooter);
            ShotFlash.Seal(WeaponBalance.Get(shot._weapon),shot._flight.Position,.176f,.24f);
            if (shot._flight.Remaining>0f) BattleAudio.Bounce(shot._flight.Position,shot._kind);
        }

        internal static bool IsNear(Vector3 point,float radius)
        {
            foreach (var p in Active)
                if (p && p._sprite.enabled && (p._body.position-point).sqrMagnitude < radius*radius) return true;
            return false;
        }
        private readonly RaycastHit[] _sweepHits = new RaycastHit[48];
        private readonly List<Collider> _ignoredColliders = new();
        private bool _placed, _scripted, _fragment;
        private Vector3 _from, _to, _rocketDirection;
        private float _delay, _duration, _nextTrail;
        private FlightKind _kind;
        private Payload _payload;
        internal const float GrenadeBounce = 0.58f;
        internal const float GrenadeFriction = 0.35f;

        public static float SpeedMultiplier(WeaponType weapon) => WeaponBalance.Get(weapon).speedMultiplier;
        public static float CollisionRadius(WeaponType weapon) => WeaponBalance.Get(weapon).collisionRadius;
        public static float BlastRadius(WeaponType weapon) => WeaponBalance.Get(weapon).radius;
        public static float BlastDamage(WeaponType weapon) => WeaponBalance.Get(weapon).damage;
        internal static bool IsTimedGrenade(WeaponType weapon) =>
            weapon == WeaponType.Grenade || weapon == WeaponType.ClusterGrenade;

        public static Collider Create(Vector3 position, Vector3 velocity, Vector3 wind, WeaponType weapon,
            BattleFighter shooter, float fuse, Action<Vector3, WeaponType> callback,
            IReadOnlyList<BattleFighter> fighters = null, Sprite shell = null, bool scripted = false,
            BattleFighter marked=null)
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
            var collider = projectile._collider;
            collider.enabled = !scripted;
            collider.radius = CollisionRadius(weapon);
            var banana = weapon == WeaponType.Banana || weapon == WeaponType.SuperBanana;
            var profile = WeaponBalance.Get(weapon);
            // В полёте виден выбранный боеприпас. Большое изображение пусковой установки остаётся у кота.
            projectile._scripted = scripted;
            projectile._announced=false;
            projectile._delay=0f;
            projectile._countdown=!shell && (profile.placed || IsTimedGrenade(weapon) || profile.flight==FlightKind.Sticky);
            projectile._sprite.color=Color.white;
            projectile._fragment = shell != null;
            projectile._kind = profile.flight;
            projectile._payload=profile.payload;
            projectile._rocketDirection = velocity;
            projectile._nextTrail = .055f;
            projectile._sprite.enabled = true;
            projectile._sprite.sprite = shell ? shell :
                profile.flight==FlightKind.Salute ? CatArmory.Cataclysm(profile.payload) : profile.flight!=FlightKind.Classic
                ? CatArmory.Shot(profile.flight)
                : banana || weapon==WeaponType.Grenade || weapon==WeaponType.ClusterGrenade || profile.placed
                    ? CatArmory.Launcher(weapon)
                    : weapon==WeaponType.HeavyRocket ? RoomBattleArt.GetResourceSprite("WeaponsPack/special/rocket")
                    : RoomBattleArt.GetPackSprite("weapons/rocket");
            projectile._sprite.transform.localScale=Vector3.one*(banana?.10f:weapon==WeaponType.HeavyRocket?.215f:
                profile.flight==FlightKind.Classic?.11f:profile.flight==FlightKind.Salute?.114f:Mathf.Clamp(profile.collisionRadius*3.1f,.066f,.11f));
            projectile._size=projectile._sprite.transform.localScale.x;
            if (projectile._charge) projectile._charge.enabled=false;
            if (!shell && profile.flight is not (FlightKind.Classic or FlightKind.Salute))
            {
                if (!projectile._charge)
                    projectile._charge=RoomBattleArt.AddBillboard(go.transform,RoomBattleArt.Icon.Rocket,.04f,9);
                projectile._charge.sprite=CombatIcons.Get(CombatIcons.Damage(profile));
                projectile._charge.enabled=!scripted;
            }
            var body = projectile._body;
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.position = position;
            projectile._finished = false;
            projectile._weapon = weapon;
            projectile._finishedCallback = callback;
            projectile._flight = WeaponFlight.Launch(position,velocity,wind,weapon,shooter,fuse,fighters,marked);
            projectile._fuse = fuse;
            projectile._placed = profile.placed;
            go.SetActive(true);
            projectile.PrepareTrail(profile);
            Active.Add(projectile);
            var hitbox = shooter ? shooter.Hitbox : null;
            if (!scripted && hitbox && hitbox.enabled)
            {
                Physics.IgnoreCollision(collider, hitbox);
                projectile._ignoredColliders.Add(hitbox);
            }
            if (!scripted && !shell) BattleAudio.Launch(position, weapon);
            if (weapon == WeaponType.Rocket || weapon == WeaponType.HeavyRocket)
                projectile._smoke = RocketSmoke.Follow(go.transform);
            return collider;
        }

        // Повторно используем ленту вместе со снарядом. На осколках остаётся только спрайт.
        private void PrepareTrail(WeaponBalance.Profile profile)
        {
            bool visible=ShotFlash.Intensity>0f && !_fragment && _kind!=FlightKind.Classic;
            if (_ribbon)
            {
                _ribbon.emitting=false;
                _ribbon.Clear();
                _ribbon.enabled=visible;
            }
            if (!visible) return;
            if (!_ribbon)
            {
                _ribbon=gameObject.AddComponent<TrailRenderer>();
                _ribbon.sharedMaterial=_sprite.sharedMaterial;
                _ribbon.sortingOrder=7;
                _ribbon.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                _ribbon.receiveShadows=false;
                _ribbon.minVertexDistance=.015f;
                _ribbon.numCornerVertices=1;
                _ribbon.numCapVertices=1;
                _ribbon.endWidth=0f;
            }
            bool comet=_kind is FlightKind.Comet or FlightKind.Salute;
            _ribbon.time=comet ? .19f : _kind is FlightKind.Wave or FlightKind.Return ? .24f : .115f;
            _ribbon.startWidth=_size*(comet ? .87f : .38f);
            var tint=CombatIcons.Tint(profile.payload);
            Color warm=Color.Lerp(tint,Color.white,.45f);
            warm.a=.88f*ShotFlash.Intensity;
            _ribbon.startColor=warm;
            tint.a=.035f;
            _ribbon.endColor=tint;
            _ribbon.emitting=!_scripted;
        }

        // Подготовленный удар не сталкивается с соседними зарядами. Общий пул
        // отвечает за паузу, отмену при сбросе и ожидание последнего попадания.
        internal static void Strike(Vector3 start, Vector3 end, float delay, float duration,
            WeaponType weapon, Action<Vector3,WeaponType> callback, bool splash=false)
        {
            var shot = Create(start,Vector3.zero,Vector3.zero,weapon,null,delay+duration,
                callback,scripted:true).GetComponent<BattleProjectile>();
            shot._from=start;
            shot._rocketDirection=end-start;
            shot._to=end;
            shot._delay=delay;
            shot._duration=Mathf.Max(.01f,duration);
            shot._sprite.enabled=delay<=0;
            if (start==end)
            {
                shot._sprite.sprite=CombatIcons.Get(CombatIcons.Damage(WeaponBalance.Get(weapon)));
                shot._sprite.color=new Color(1f,1f,1f,.86f);
            }
            shot._flight.Splash=splash;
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
            if (_finished) return;
            if (_scripted)
            {
                _flight.Age+=Time.fixedDeltaTime;
                if (_flight.Age < _delay) return;
                if (!_announced && _from!=_to)
                {
                    _announced=true;
                    if (_ribbon && _ribbon.enabled) _ribbon.emitting=true;
                    var p=WeaponBalance.Get(_weapon);
                    if (!_flight.Splash)
                    {
                        bool drill=_kind==FlightKind.Skater;
                        bool storm=_kind==FlightKind.Salute;
                        Vector3 point=drill ? _to+Vector3.up*.045f : _to+Vector3.ClampMagnitude(_from-_to,storm ? .88f : .72f);
                        ShotFlash.Seal(p,point,storm ? .335f : .21f,_duration*1.17f,storm);
                        if (drill)
                            ShotFlash.Show(RoomBattleArt.GetResourceSprite("WeaponsPack/effects/rocks"),_to,.18f,.31f);
                    }
                }
                _sprite.enabled=true;
                float t=(_flight.Age-_delay)/_duration;
                if (t>=1f) { Finish(_to); return; }
                float progress=_kind==FlightKind.Glider ? t : t*(.32f+.68f*t);
                _body.MovePosition(Vector3.Lerp(_from,_to,progress));
                return;
            }
            int contacts = _flight.Contacts;
            if (_flight.Step(Time.fixedDeltaTime,transform,_sweepHits,_ignoredColliders))
            {
                Finish(_flight.Position);
                return;
            }
            // Только реальный снаряд. Расчёт прицела и выбор хода ИИ остаются бесшумными.
            if (!_fragment && contacts<3 && _flight.Contacts>contacts)
                BattleAudio.Bounce(_flight.Position,_kind);
            if (_weapon==WeaponType.Rocket || _weapon==WeaponType.HeavyRocket || _kind is FlightKind.Dive or FlightKind.Falcon)
                _rocketDirection=_flight.Position-_body.position;
            if (_kind==FlightKind.Snow) _collider.radius=_flight.Radius;
            if (!_placed) _body.MovePosition(_flight.Position);
        }

        private void Update()
        {
            if (!_sprite.enabled) return;
            RoomBattleArt.FaceCamera(_sprite.transform, Vector3.up);
            var upright=_sprite.transform.rotation;
            bool missile=_weapon is WeaponType.Rocket or WeaponType.HeavyRocket;
            if (missile || !_fragment && _kind is FlightKind.Dive or FlightKind.Falcon or FlightKind.Comet)
            {
                var local=_sprite.transform.InverseTransformDirection(_rocketDirection);
                float turn=Mathf.Atan2(local.y,local.x)*Mathf.Rad2Deg-(missile ? 27f : 0f);
                _sprite.transform.localRotation*=Quaternion.Euler(0,0,turn);
            }
            float age=_flight.Age-_delay;
            float spin=_kind switch {
                FlightKind.Return=>580f, FlightKind.Mirror=>-264f, FlightKind.Snow=>432f,
                FlightKind.Salute when _from!=_to=>_payload switch {
                    Payload.Vortex=>-352f, Payload.Ring=>224f, Payload.Echo=>-145f,
                    Payload.Fan=>172f, _=>0f
                },
                FlightKind.Bubble=>-53f, FlightKind.Sticky=>_flight.Attached ? 0f : 153f,
                _ when _fragment=>530f,
                _ when IsTimedGrenade(_weapon) || _weapon is WeaponType.Banana or WeaponType.SuperBanana=>-253f,
                _=>0f
            };
            if (_kind==FlightKind.Salute && _from!=_to && spin==0f)
            {
                var v=_sprite.transform.InverseTransformDirection(_to-_from);
                _sprite.transform.localRotation*=Quaternion.Euler(0,0,Mathf.Atan2(v.x,-v.y)*Mathf.Rad2Deg);
            }
            if (spin!=0f) _sprite.transform.localRotation*=Quaternion.Euler(0,0,spin*age);
            if (_kind==FlightKind.Snow)
                _sprite.transform.localScale=Vector3.one*(_flight.Radius*3.1f);
            else if (_countdown && (_kind!=FlightKind.Sticky || _flight.Attached))
            {
                float urgent=1f-Mathf.Clamp01(_flight.Remaining/1.2f);
                float pulse=.5f+.5f*Mathf.Cos(15f*_flight.Remaining);
                _sprite.transform.localScale=Vector3.one*(_size*(1f+.24f*urgent*pulse));
                _sprite.color=Color.Lerp(Color.white,new Color(1f,.32f,.22f),urgent*(.55f+.45f*pulse));
            }
            else if (_scripted)
                _sprite.transform.localScale=Vector3.one*(_size*Mathf.Lerp(.54f,1.52f,age/_duration));
            else if (_kind==FlightKind.Spring || _kind==FlightKind.Bubble)
            {
                float squeeze=.15f*Mathf.Sin(age*(_kind==FlightKind.Spring ? 22f : 8f));
                _sprite.transform.localScale=new Vector3(1f+squeeze,1f-squeeze,1f)*_size;
            }
            if (_charge && !_fragment && _kind is not (FlightKind.Classic or FlightKind.Salute) && (!_scripted || _from!=_to))
            {
                _charge.enabled=true;
                float size=_sprite.transform.localScale.x;
                _charge.transform.SetPositionAndRotation(transform.position+upright*new Vector3(.35f,-.29f,0)*size,upright);
                _charge.transform.localScale=Vector3.one*(size*.41f);
            }
            if (_kind==FlightKind.Classic || _flight.Age<_nextTrail || (_scripted && _from==_to)) return;
            _nextTrail=_flight.Age+.085f;
            if (_kind is FlightKind.Salute or FlightKind.Comet)
            {
                ShotFlash.Show(CombatIcons.Get(CombatMark.Spark),transform.position,.116f,.145f);
                return;
            }
            var trail = _kind switch {
                FlightKind.Falcon => "flash",
                FlightKind.Snow => "ice_shards", FlightKind.Skater => "rocks",
                FlightKind.Magnet => "electricity", _ => null
            };
            if (trail!=null)
                ShotFlash.Show(RoomBattleArt.GetResourceSprite("WeaponsPack/effects/"+trail),transform.position,.075f,.15f);
        }

        private void Finish(Vector3 point)
        {
            if (_finished) return;
            DeactivateProjectile();
            var profile = WeaponBalance.Get(_weapon);
            bool repeat=profile.payload==Payload.Echo && _scripted && _from==_to;
            if (!_flight.Splash) BattleAudio.Explosion(point,_weapon,_fragment,repeat);
            var effect = _weapon switch
            {
                WeaponType.HeavyRocket => "effects/explosion_large",
                WeaponType.Grenade or WeaponType.ClusterGrenade => "effects/explosion_small",
                _ => "effects/explosion_medium"
            };
            if (!_flight.Splash && _kind==FlightKind.Classic)
            {
                float size=_fragment ? .18f : Mathf.Clamp(profile.radius*.85f,.26f,.58f);
                ShotFlash.Show(effect,point,size,_fragment ? .21f : .32f);
            }
            if (!_flight.Splash && profile.payload!=Payload.Classic && profile.payload!=Payload.Ring)
            {
                float scale=profile.payload switch
                {
                    Payload.Vortex => 1.65f,
                    Payload.Lift => .88f,
                    Payload.Echo => repeat ? WeaponBalance.EchoReach : .85f,
                    _ => 1.35f
                };
                ShotFlash.Show(CombatIcons.Burst(profile.payload),point,profile.radius*scale,
                    profile.payload==Payload.Echo && !repeat ? .26f : .38f,profile.payload);
            }
            if (_flight.Splash) ShotFlash.Splash(point,.34f);
            else if (profile.payload==Payload.Classic && _fuse > 1.15f)
            {
                ShotFlash.Show("effects/smoke_cloud",point+Vector3.up*0.045f,0.30f,0.78f);
                ShotFlash.Show(RoomBattleArt.GetResourceSprite("WeaponsPack/effects/dirt_splash"),point,0.38f,0.39f);
            }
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
            if (_ribbon) { _ribbon.emitting=false; _ribbon.Clear(); }
            _collider.enabled = false;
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
