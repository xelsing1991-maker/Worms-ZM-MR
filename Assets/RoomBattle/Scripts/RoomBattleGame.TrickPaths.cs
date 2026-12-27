using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        // Дуги рисуются теми же шагами, которыми летит боевой снаряд. При запуске каждого
        // очередного шага заново проверяем живой коллайдер, воду и разрушившиеся опоры.
        private const float ArcStep=.025f;
        private sealed class ThrowPath
        {
            public readonly Vector3[] Points=new Vector3[88];
            public readonly int[] Skips=new int[3];
            public int Count, Bounces;
            public bool Water;
            public Vector3 Velocity;
            public float Spacing, Delay;
            public Vector3 Last=>Points[Count-1];

            public void Start(Vector3 at,Vector3 velocity,float step,float delay)
            {
                Count=1;
                Points[0]=at;
                Bounces=0;
                Water=false;
                Velocity=velocity;
                Spacing=step;
                Delay=delay;
            }
        }

        private readonly ThrowPath[] _routes={ new(),new(),new(),new(),new() };
        private int _routeCount;

        private bool TraceRunner(WeaponBalance.Profile p)
        {
            bool mouse=p.Type==WeaponType.ClockMouse;
            var route=_routes[0];
            var head=_cast.Heading;
            _cast.Angle=0f;
            _routeCount=1;
            const float stride=.048f;
            route.Start(_cast.Origin,Vector3.zero,mouse ? .028f : .033f,0f);
            int steps=Mathf.FloorToInt(p.range/stride);
            for (int i=1;i<=steps;i++)
            {
                var prev=route.Last;
                var next=prev+head*stride;
                bool grounded=FloorNear(next-Vector3.up*.046f,out _,out var floor);
                bool up=grounded && floor.y-prev.y>.077f;
                bool gap=!grounded || prev.y-floor.y>.145f;
                if (up || gap || !OpenLine(prev,floor))
                {
                    if (!mouse || up) break;
                    int hop=0;
                    for (int reach=2;reach<=6 && i+reach-1<=steps;reach++)
                    {
                        if (!FloorNear(prev+head*(stride*reach)-Vector3.up*.04f,out _,out var landing)
                            || Mathf.Abs(landing.y-prev.y)>.145f) continue;
                        var peak=(landing+prev)*.5f+Vector3.up*.125f;
                        if (!OpenLine(prev,peak) || !OpenLine(peak,landing)) continue;
                        hop=reach;
                        floor=landing;
                        break;
                    }
                    if (hop==0) break;
                    for (int k=1;k<hop;k++)
                    {
                        float t=k/(float)hop;
                        route.Points[route.Count++]=Vector3.Lerp(prev,floor,t)+Vector3.up*(t*(1f-t)*.50f);
                    }
                    i+=hop-1;
                }
                route.Points[route.Count++]=floor;
                bool done=false;
                foreach (var f in _fighters)
                {
                    if (!Ready(f) || f.Team==_active.Team ||
                        (f.transform.position-floor).sqrMagnitude>.079f*.079f) continue;
                    if (mouse) { done=true; break; }
                    bool duplicate=false;
                    foreach (var h in _castHits) if (h.Unit==f) { duplicate=true; break; }
                    if (duplicate) continue;
                    AddRelicHit(f,p.damage+6*_castHits.Count);
                    if (_castHits.Count==3) { done=true; break; }
                }
                if (done) break;
            }
            if (route.Count<2) return RejectRelic("Нет прохода");
            _cast.End=route.Last;
            if (mouse) ForecastBurst(p,route.Last,p.damage);
            return true;
        }

        private bool PlanArcs(WeaponBalance.Profile p,Vector3 focus)
        {
            var type=p.Type;
            if (type==WeaponType.Volcano)
            {
                if (!FloorNear(focus,out _cast.Ground,out var vent)) return RejectRelic("Нужна земля");
                _cast.End=vent;
                // При выстреле из-под лап бомбы сначала выходят из жерла. Пропускаем капсулу
                // у самого выхода, сохраняя препятствия над ней, иначе весь веер схлопнется.
                var mouth=vent+Vector3.up*.121f;
                if (!OpenLine(vent,mouth)) return RejectRelic("Низкий потолок");
                var axis=_active.Lane.Tangent;
                _cast.Angle=68f;
                for (int i=0;i<5;i++)
                {
                    int slot=((i+1)/2)*(i%2==0 ? -1 : 1);
                    var v=Vector3.up*(3.25f-.17f*Mathf.Abs(slot))+axis*(slot*.59f);
                    AddArc(p,mouth,v,i*.107f);
                }
                return true;
            }
            bool fish=type==WeaponType.SkipFish;
            _cast.Angle=fish ? 10f : 56f;
            var origin=_active.MuzzleInDirection(_cast.Heading,_cast.Angle,type);
            if (!ShotCollision.IsMuzzleClear(_active,origin,.012f,_aimHits)) return RejectRelic("Ствол закрыт");
            _cast.Origin=origin;
            if (fish)
            {
                float distance=Vector3.ProjectOnPlane(focus-origin,Vector3.up).magnitude;
                float t=Mathf.Clamp(distance/3.55f,.15f,1.08f);
                var v=VelocityTo(origin,focus,t,type);
                v.y=Mathf.Clamp(v.y,-2.05f,2.15f);
                if (Vector3.Dot(v,_cast.Heading)<.36f) return RejectRelic("Цель слишком близко");
                _cast.Angle=Mathf.Atan2(v.y,Vector3.ProjectOnPlane(v,Vector3.up).magnitude)*Mathf.Rad2Deg;
                AddArc(p,origin,v,0f);
                _cast.End=_routes[0].Last;
                _cast.Reflections=_routes[0].Bounces;
                return true;
            }
            BattleFighter second=null;
            float best=float.MaxValue;
            foreach (var f in _fighters)
            {
                if (!Ready(f) || f.Team==_active.Team || f==_cast.Unit ||
                    (_active.transform.position-f.transform.position).sqrMagnitude>p.range*p.range) continue;
                float d=(f.transform.position-focus).sqrMagnitude;
                if (d>=best) continue;
                second=f;
                best=d;
            }
            AddArc(p,origin,VelocityTo(origin,focus,.57f,type),0f);
            if (second) AddArc(p,origin,VelocityTo(origin,second.transform.position,.71f,type),.133f);
            _cast.End=_routes[0].Last;
            return true;
        }

        private Vector3 ArcGravity(WeaponType type) =>
            Physics.gravity+_wind*(type==WeaponType.SkipFish ? .21f : type==WeaponType.Toaster ? .36f : .09f);

        private Vector3 VelocityTo(Vector3 from,Vector3 to,float t,WeaponType type) =>
            (to-from)/t-ArcGravity(type)*(.5f*t);

        private void AddArc(WeaponBalance.Profile p,Vector3 origin,Vector3 velocity,float delay)
        {
            var route=_routes[_routeCount++];
            route.Start(origin,velocity,ArcStep,delay);
            int jumps=0;
            var at=origin;
            while (route.Count<route.Points.Length)
            {
                int previous=jumps;
                bool stop=StepArc(p.Type,ref at,ref velocity,ref jumps,out bool splash);
                if (previous!=jumps) route.Skips[route.Bounces++]=route.Count;
                route.Points[route.Count++]=at;
                route.Water=splash;
                if (stop) break;
            }
            if (!route.Water)
                ForecastBurst(p,route.Last,p.damage+route.Bounces*7,p.Type==WeaponType.Toaster ? p.damage : 54);
        }

        private bool StepArc(WeaponType type,ref Vector3 at,ref Vector3 velocity,ref int jumps,out bool splash)
        {
            var g=ArcGravity(type);
            var step=(velocity+g*(.5f*ArcStep))*ArcStep;
            bool water=ShotCollision.ClipWater(at,ref step,_waterY+.011f);
            var source=type==WeaponType.Volcano ? null : _active.transform;
            bool hit=ShotCollision.TryFindContact(at,step,.012f,source,_aimHits,out var contact);
            splash=water && !hit;
            float travelled=hit ? contact.distance : step.magnitude;
            float dt=Mathf.Clamp(travelled/Mathf.Max(.01f,velocity.magnitude),0f,ArcStep);
            at+=step.normalized*travelled;
            velocity+=g*(hit || water ? dt : ArcStep);
            if (!hit && !water) return false;
            if (type!=WeaponType.SkipFish) return true;
            var normal=hit ? contact.normal : Vector3.up;
            bool skip=jumps<3 && normal.y>.46f && Vector3.Dot(velocity,normal)<-.09f &&
                (!hit || !contact.collider.GetComponentInParent<BattleFighter>());
            if (!skip) { splash=false; return true; }
            velocity=Vector3.Reflect(velocity,normal)*.84f;
            velocity.y=Mathf.Clamp(velocity.y,1.07f,2.22f);
            at+=normal*.0025f;
            jumps++;
            splash=false;
            return false;
        }
    }
}
