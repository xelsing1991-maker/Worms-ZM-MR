using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    // Один интегратор для прицела, выбора бота и FixedUpdate. Все скорости в игровых единицах Unity.
    internal struct WeaponFlight
    {
        internal Vector3 Position;
        internal float Age;
        private Vector3 _v, _a, _plane, _axis;
        internal BattleFighter Lock;
        private Transform _anchor;
        private Vector3 _attachment;
        private float _end, _water;
        private IReadOnlyList<BattleFighter> _ringTargets;
        private int _team;
        internal float Remaining => Mathf.Max(0f,_end-Age);
        internal bool Attached => _rest;
        internal bool Splash;
        internal float Radius => _profile.collisionRadius *
            (_profile.flight==FlightKind.Snow ? Mathf.Lerp(1f,1.68f,Age) : 1f);
        private int _contacts;
        internal int Contacts => _contacts;
        private bool _rest, _turned, _timed, _commanded;
        private WeaponBalance.Profile _profile;

        internal static WeaponFlight Launch(Vector3 origin, Vector3 velocity, Vector3 wind,
            WeaponType weapon, BattleFighter shooter, float fuse, IReadOnlyList<BattleFighter> fighters,
            BattleFighter marked=null)
        {
            var p = WeaponBalance.Get(weapon);
            Vector3 plane = shooter && shooter.Lane.SideView ? shooter.Lane.transform.right : Vector3.zero;
            var state = new WeaponFlight {
                Position = origin, _v = Vector3.ProjectOnPlane(velocity,plane) * p.speedMultiplier,
                _a = Vector3.ProjectOnPlane(WeaponBalance.Acceleration(weapon,wind),plane),
                _plane = plane, _profile = p, _water = shooter ? shooter.WaterLevel : float.NegativeInfinity, _end = fuse, _rest = p.placed,
                _timed = BattleProjectile.IsTimedGrenade(weapon)
            };
            state._axis = state._v.normalized;
            if (p.payload==Payload.Ring && shooter)
            {
                state._ringTargets=fighters;
                state._team=shooter.Team;
            }
            if (p.flight != FlightKind.Magnet || !shooter || fighters == null) return state;
            // Захват одного бойца. При потере цели летим по инерции без перенацеливания.
            float best = float.NegativeInfinity;
            for (int i=0;i<fighters.Count;i++)
            {
                var other = fighters[i];
                if (!other || other==shooter || other.Removed || other.Health <= 0) continue;
                bool ally = other.Team == shooter.Team;
                if (ally && (p.payload!=Payload.Bloom || other.Health>=other.MaxHealth)) continue;
                if (other==marked) { state.Lock=other; break; }
                var delta = other.transform.position-origin;
                float alignment = Vector3.Dot(state._axis,delta.normalized);
                float score = alignment - .045f*delta.magnitude + (ally ? .16f : 0f);
                if (alignment < .72f || score <= best) continue;
                best = score;
                state.Lock = other;
            }
            return state;
        }

        internal string FlightCommand
        {
            get
            {
                if (_commanded || Remaining<=0f || _profile==null) return null;
                if (_profile.Type==WeaponType.Dynamite) return Age>=.65f ? _profile.FlightCommand : null;
                if (_profile.Type==WeaponType.ClusterGrenade) return _profile.FlightCommand;
                if (_rest && _profile.flight!=FlightKind.Sticky) return null;
                if (_profile.flight==FlightKind.Magnet && (!Lock || Lock.Removed || Lock.Health<=0)) return null;
                if (_profile.flight==FlightKind.Dive && _turned) return null;
                return _profile.FlightCommand;
            }
        }

        // Разовое повторное нажатие. Без команды интегратор полностью совпадает с прицелом.
        internal void Command(Vector3 shooter)
        {
            _commanded=true;
            switch (_profile.flight)
            {
                case FlightKind.Classic:
                    if (_profile.Type!=WeaponType.HeavyRocket) { _end=Age; return; }
                    _v=Vector3.down*Mathf.Max(4.55f,_v.magnitude);
                    break;
                case FlightKind.Sticky:
                case FlightKind.Bubble:
                    _end=Age;
                    return;
                case FlightKind.Spring:
                    _v=Vector3.ProjectOnPlane(_v,Vector3.up)*.92f+Vector3.up*3.65f;
                    break;
                case FlightKind.Falcon:
                    _v+=_axis*5.15f;
                    break;
                case FlightKind.Return:
                    // Возвращаем к месту, где стрелок находится сейчас, включая отступление.
                    var delta=shooter-Position;
                    float t=Mathf.Clamp(delta.magnitude/5.6f,.12f,.8f);
                    _v=delta/t-_a*(.5f*t);
                    break;
                case FlightKind.Hopper:
                    _v=-Vector3.ProjectOnPlane(_v,Vector3.up)+Vector3.up*2.35f;
                    break;
                case FlightKind.Magnet:
                    _v=(Lock.transform.position-Position).normalized*Mathf.Clamp(_v.magnitude+3.4f,5.8f,9f);
                    break;
                case FlightKind.Snow:
                    _v=Vector3.down*4.4f;
                    break;
                case FlightKind.Dive:
                    Dive();
                    break;
                case FlightKind.Wave:
                    _v=_axis*Mathf.Max(2.5f,_v.magnitude);
                    break;
                case FlightKind.Mirror:
                    // Зеркало наклоняется в плоскости выстрела даже на объёмной арене.
                    var axis=Vector3.Cross(_axis,Vector3.up);
                    if (axis.sqrMagnitude<.0001f) axis=_plane==Vector3.zero ? Vector3.right : _plane;
                    _v=Quaternion.AngleAxis(_v.y>0f ? -65f : 65f,axis)*_v;
                    break;
            }
            _v=Vector3.ProjectOnPlane(_v,_plane);
        }

        private void Dive()
        {
            _turned=true;
            _v=_v*.38f+Vector3.down*2.7f;
            _v.y=Mathf.Min(_v.y,-2.7f);
        }

        private Vector3 Acceleration()
        {
            Vector3 a = _a - _v * _profile.drag;
            switch (_profile.flight)
            {
                case FlightKind.Falcon:
                    if (Age < .63f) a += _axis * 8.6f;
                    break;
                case FlightKind.Snow:
                    a+=Vector3.down*(Mathf.Min(Age,1f)*3.2f);
                    break;
                case FlightKind.Return:
                    if (!_commanded) a -= _axis * (6f+Age*1.6f);
                    break;
                case FlightKind.Magnet:
                    if (Lock && !Lock.Removed && Lock.Health>0 && Age > .055f)
                        a += Vector3.ClampMagnitude((Lock.transform.position-Position).normalized*5f-_v,2.1f)*5.5f;
                    break;
                case FlightKind.Dive:
                    if (!_turned && _v.y <= 0f) Dive();
                    break;
                case FlightKind.Wave:
                    if (!_commanded) a += Vector3.ProjectOnPlane(Vector3.up,_axis).normalized * (24f*Mathf.Cos(Age*15f));
                    break;
                case FlightKind.Bubble:
                    a += Vector3.up*(1.9f*Mathf.Sin(10f*Age));
                    break;
            }
            return Vector3.ProjectOnPlane(a,_plane);
        }

        // Кольцо срабатывает на входе противника в область пикового урона.
        // Решаем пересечение отрезка со сферой, чтобы быстрый снаряд не проскакивал обод.
        private bool TryRingFuse(Vector3 path,RaycastHit[] hits)
        {
            float length=path.magnitude;
            if (length<.00001f) return false;
            var direction=path/length;
            float radius=_profile.RingDistance;
            float nearest=length;
            bool found=false;
            for (int i=0;i<_ringTargets.Count;i++)
            {
                var target=_ringTargets[i];
                if (!target || target.Removed || target.Health<=0 || target.Team==_team) continue;
                var offset=target.transform.position-Position;
                float along=Vector3.Dot(offset,direction);
                if (along<=0 || along>radius+nearest) continue;
                float chord=radius*radius-(offset.sqrMagnitude-along*along);
                if (chord<=0) continue;
                float distance=Mathf.Max(0,along-Mathf.Sqrt(chord));
                if (distance>nearest) continue;
                var toTarget=offset-direction*distance;
                if (ShotCollision.TryFindContact(Position+direction*distance,toTarget,0,null,hits,out _,
                        ignoreFighters:true)) continue;
                nearest=distance;
                found=true;
            }
            if (found) Position+=direction*nearest;
            return found;
        }

        internal bool Step(float step, Transform owner, RaycastHit[] hits, IReadOnlyList<Collider> ignored = null)
        {
            float dt = Mathf.Min(step,_end-Age);
            var kind = _profile.flight;
            if (_rest)
            {
                if (_anchor) Position=_anchor.TransformPoint(_attachment);
                Age+=dt;
                if (Position.y<=_water) { Splash=true; return true; }
                return Age>=_end-.00001f;
            }
            var a = Acceleration();
            Age += dt;
            for (int n=0;n<3 && dt>.00001f;n++)
            {
                var delta = (_v+a*(.5f*dt))*dt;
                // Время до отскока считаем по полному шагу, даже если вода ограничила дальность проверки.
                var fullStep = delta;
                bool wet = ShotCollision.ClipWater(Position,ref delta,_water);
                float radius=Radius;
                bool contact=ShotCollision.TryFindContact(Position,delta,radius,owner,hits,
                    out var hit,ignoredColliders:ignored);
                if (_ringTargets!=null && TryRingFuse(contact ? delta.normalized*hit.distance : delta,hits))
                    return true;
                if (!contact)
                {
                    Position += delta;
                    if (wet) { Splash=true; return true; }
                    _v += a*dt;
                    break;
                }
                if (kind == FlightKind.Sticky)
                {
                    Position = hit.point + hit.normal*_profile.collisionRadius;
                    var host=hit.collider.GetComponentInParent<BattleFighter>();
                    if (host)
                    {
                        _anchor=host.transform;
                        _attachment=_anchor.InverseTransformPoint(Position);
                    }
                    _rest = true;
                    _end = Mathf.Min(_end,Age+WeaponBalance.StickyDelay);
                    break;
                }
                bool canBounce = _timed || kind is FlightKind.Spring or FlightKind.Hopper or FlightKind.Mirror;
                if (!canBounce || (!_timed && hit.collider.GetComponentInParent<BattleFighter>()) ||
                    (kind == FlightKind.Mirror && _contacts>=3) || (kind == FlightKind.Hopper && _contacts>=4))
                {
                    Position = hit.point;
                    return true;
                }
                _contacts++;
                float elapsed = dt*Mathf.Clamp01(hit.distance/fullStep.magnitude);
                Vector3 normal = Vector3.ProjectOnPlane(hit.normal,_plane).normalized;
                if (normal.sqrMagnitude < .01f) { Position = hit.point; return true; }
                Position += delta.normalized*hit.distance + normal*.001f;
                var incoming = _v + a*elapsed;
                float speed = Mathf.Max(0,-Vector3.Dot(incoming,normal));
                var slide = Vector3.ProjectOnPlane(incoming,normal);
                switch (kind)
                {
                    case FlightKind.Spring:
                        _v = slide*.93f + normal*(speed*.84f);
                        break;
                    case FlightKind.Mirror:
                        _v = Vector3.Reflect(incoming,normal)*.96f;
                        break;
                    case FlightKind.Hopper:
                        _v = slide*.86f + normal*Mathf.Max(1.25f,2.9f-.38f*_contacts);
                        break;
                    default:
                        float bounce = speed > .42f ? BattleProjectile.GrenadeBounce : 0f;
                        _v = Vector3.MoveTowards(slide,Vector3.zero,BattleProjectile.GrenadeFriction*speed*(1+bounce))
                            + normal*(speed*bounce);
                        break;
                }
                if (normal.y>.65f && _v.sqrMagnitude<.012f) { _rest = true; break; }
                dt -= Mathf.Max(.0001f,elapsed);
            }
            return Age >= _end-.00001f || Position.y < -50f;
        }

        internal Vector3 Predict(Transform shooter, RaycastHit[] hits, out int count, Vector3[] points = null)
        {
            count = 1;
            if (points != null) points[0] = Position;
            int stride = 1;
            float dt = Time.fixedDeltaTime;
            int steps = Mathf.CeilToInt(_end/dt)+1;
            for (int i=1;i<=steps;i++)
            {
                bool ended = Step(dt,shooter,hits) || _rest;
                if (points != null && (ended || i%stride == 0))
                {
                    if (count == points.Length)
                    {
                        int kept = 1;
                        for (int j=2;j<count;j+=2) points[kept++] = points[j];
                        count = kept;
                        stride *= 2;
                    }
                    points[count++] = Position;
                }
                if (ended) break;
            }
            return Position;
        }
    }
}
