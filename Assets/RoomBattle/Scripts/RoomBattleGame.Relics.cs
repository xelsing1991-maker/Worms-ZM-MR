using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        // Один план для указателя, бота и подтверждения. Он не меняет ни карту, ни здоровье.
        private struct RelicPlan
        {
            public Vector3 Heading, Origin, End, Velocity, Other;
            public float Angle;
            public int Points, Reflections;
            public BattleFighter Unit;
            public BattleLane Ground, OtherGround;
            public Quaternion Rotation;
            public string Error;
        }

        private struct RelicHit
        {
            public BattleFighter Unit;
            public int Damage;
            public Vector3 Impulse;
        }

        private RelicPlan _cast;
        private BattleFighter _grab;
        private Vector3? _gateEntry;
        private bool PickingSecondPoint => _grab || _gateEntry.HasValue;

        private void CancelGrab()
        {
            if (!PickingSecondPoint) return;
            _grab=null;
            _gateEntry=null;
            _cursorOwner=null;
            _passUntil=0f;
            _nextAimPreview=_nextCombatHudUpdate=0f;
        }
        private readonly Vector3[] _castPath = new Vector3[36];
        private readonly List<RelicHit> _castHits = new(12);
        private static readonly Vector3 WallSize=new(.18f,.18f,.105f);

        private void AddRelicHit(BattleFighter unit,int damage,Vector3 velocity=default) =>
            _castHits.Add(new RelicHit { Unit=unit, Damage=damage, Impulse=velocity });

        private static Vector3 FlatDirection(Vector3 delta,BattleLane lane,Vector3 fallback)
        {
            var v=Vector3.ProjectOnPlane(delta,lane.Normal);
            if (v.sqrMagnitude<.00001f) return fallback;
            return lane.SideView ? lane.Tangent*Mathf.Sign(Vector3.Dot(v,lane.Tangent)) : v.normalized;
        }

        private BattleFighter ClosestToMark(Vector3 focus,bool ally=false,bool either=false)
        {
            BattleFighter best=null;
            float distance=.21f*.21f;
            foreach (var f in _fighters)
            {
                if (!f || f.Removed || f.Health<=0 || f.IsJumping || f==_active && !ally) continue;
                if (!either && (f.Team==_active.Team)!=ally) continue;
                float d=(focus-f.transform.position).sqrMagnitude;
                if (d>=distance) continue;
                best=f;
                distance=d;
            }
            return best;
        }

        private bool OpenLine(Vector3 from,Vector3 to) =>
            !ShotCollision.TryFindContact(from,to-from,0f,_active.transform,_aimHits,out _,ignoreFighters:true);

        private bool CanReachUnit(BattleFighter unit)
        {
            var a=_active.transform.position;
            var b=unit.transform.position;
            // Край площадки иногда закрывает середину капсулы, хотя голова кота видна.
            var lift=Vector3.up*(BattleFighter.StandingHeight*.81f);
            return OpenLine(a,b) || OpenLine(a+lift,b+lift);
        }

        private bool RejectRelic(string message)
        {
            _cast.Error=message;
            return false;
        }

        private bool PlanRelic(WeaponBalance.Profile p,Vector3 focus)
        {
            var start=_active.transform.position;
            var lane=_active.Lane;
            var type=p.Type;
            _cast=default;
            _castHits.Clear();
            _cast.End=focus;
            _cast.Heading=FlatDirection(focus-start,lane,_active.Facing);
            _cast.Angle=24f;
            _cast.Origin=start;
            if (p.Trick) return PlanTrick(p,focus);
            if (type is WeaponType.PhaseRay or WeaponType.Prism or WeaponType.Drill or
                WeaponType.Harpoon or WeaponType.Gust)
                return PlanTool(p,focus);

            bool throwing=type==WeaponType.GravityGlove && _grab;
            if (!throwing && type is WeaponType.Exchange or WeaponType.SoulBell or WeaponType.GravityGlove or
                    WeaponType.Hourglass or WeaponType.Reaper or WeaponType.Doll or WeaponType.Aegis)
            {
                _cast.Unit=ClosestToMark(focus,type==WeaponType.Aegis,type==WeaponType.Exchange);
                if (!_cast.Unit) return RejectRelic(type==WeaponType.Aegis ? "Выбери союзника" :
                    type==WeaponType.Exchange ? "Выбери другого кота" : "Укажи на врага");
                _cast.End=focus=_cast.Unit.transform.position;
                _cast.Heading=FlatDirection(focus-start,lane,_active.Facing);
            }

            if (type is WeaponType.Portal or WeaponType.Barricade or WeaponType.Mine or WeaponType.FireFlask)
            {
                if (!_active.FindLanding(focus,out _cast.Ground,out var safe,type!=WeaponType.FireFlask)) return RejectRelic("Нет свободной опоры");
                _cast.End=focus=type==WeaponType.Portal ? safe : safe-_cast.Ground.Normal*BattleFighter.StandingHeight;
            }
            if (!throwing && Vector3.Distance(start,focus)>p.range+.001f) return RejectRelic("Вне дальности");
            switch (type)
            {
                case WeaponType.Portal:
                    if ((start-focus).sqrMagnitude<.01f) return RejectRelic("Выбери точку дальше");
                    break;
                case WeaponType.Exchange:
                    if (!BattleFighter.HasFooting(focus,_cast.Unit.Lane,_aimHits) ||
                        !BattleFighter.HasFooting(start,lane,_aimHits)) return RejectRelic("Нет опоры для обмена");
                    break;
                case WeaponType.SoulBell:
                case WeaponType.Hourglass:
                case WeaponType.Reaper:
                    if (!CanReachUnit(_cast.Unit)) return RejectRelic("Мешает укрытие");
                    int hit=type==WeaponType.Reaper ? Mathf.RoundToInt(Mathf.Lerp(p.damage,20f,
                        _cast.Unit.Health/(float)_cast.Unit.MaxHealth)) : p.damage;
                    AddRelicHit(_cast.Unit,hit);
                    break;
                case WeaponType.Doll:
                    if (_active.Health<=10) return RejectRelic("Нужно больше 10 HP");
                    AddRelicHit(_cast.Unit,p.damage);
                    break;
                case WeaponType.Aegis:
                    if (_cast.Unit.Shield>=32) return RejectRelic("Щит уже полный");
                    break;
                case WeaponType.Lantern:
                    foreach (var f in _fighters)
                    {
                        if (!f || f.Team!=_active.Team || f.Removed || f.Health<=0 ||
                            (f.transform.position-focus).sqrMagnitude>p.radius*p.radius ||
                            f.Health==f.MaxHealth && !f.IsSlowed && !f.Frozen) continue;
                        AddRelicHit(f,-Mathf.Min(30,f.MaxHealth-f.Health));
                    }
                    if (_castHits.Count==0) return RejectRelic("Нужен раненый союзник");
                    break;
                case WeaponType.GravityGlove:
                case WeaponType.Jetpack:
                {
                    bool jet=type==WeaponType.Jetpack;
                    if (jet && _active.Frozen) return RejectRelic("Движение сковано");
                    var mover=jet ? _active : throwing ? _grab : _cast.Unit;
                    var from=mover.transform.position;
                    if (!jet)
                    {
                        if (mover.Removed || mover.Health<=0 || mover.IsJumping ||
                            Vector3.Distance(start,from)>p.range || !CanReachUnit(mover))
                            return RejectRelic("Захват недоступен");
                        if (!throwing) focus=from+_cast.Heading*.73f;
                        _cast.Unit=mover;
                    }
                    var flat=Vector3.ProjectOnPlane(focus-from,Vector3.up);
                    if (lane.SideView) flat=Vector3.Project(flat,lane.Tangent);
                    flat=Vector3.ClampMagnitude(flat,jet ? p.range : p.radius);
                    float time=jet ? .62f : .52f;
                    _cast.Velocity=flat/time+Vector3.up*(Mathf.Clamp(focus.y-from.y,-.32f,.32f)/time-
                        .5f*Physics.gravity.y*time);
                    _cast.Points=mover.TraceHurl(_cast.Velocity,_castPath);
                    _cast.End=_castPath[_cast.Points-1];
                    if (!jet) AddRelicHit(mover,p.damage,_cast.Velocity);
                    break;
                }
                case WeaponType.Feather:
                    foreach (var f in _fighters)
                    {
                        if (!f || f.Removed || f.Health<=0 ||
                            Vector3.ProjectOnPlane(f.transform.position-focus,Vector3.up).sqrMagnitude>p.radius*p.radius) continue;
                        AddRelicHit(f,0,Vector3.up*4.25f);
                    }
                    if (_castHits.Count==0) return RejectRelic("В столбе нет целей");
                    break;
                case WeaponType.Maul:
                    _cast.Angle=-18f;
                    foreach (var f in _fighters)
                    {
                        if (!f || f==_active || f.Removed || f.Health<=0) continue;
                        int amount=ShotCollision.BlastDamage(focus,p.radius,p.damage+(f.Frozen ? 18 : 0),f,_aimHits);
                        if (amount>0) AddRelicHit(f,amount,FlatDirection(f.transform.position-start,lane,_cast.Heading)*1.6f+
                            Vector3.up*2.15f);
                    }
                    break;
                case WeaponType.Barricade:
                    _cast.Rotation=Quaternion.LookRotation(lane.SideView ?
                        Vector3.Cross(lane.Tangent,lane.Normal) : _cast.Heading,_cast.Ground.Normal);
                    _cast.End+=_cast.Ground.Normal*(WallSize.y*.5f+.002f);
                    if (Physics.CheckBox(_cast.End+_cast.Ground.Normal*.012f,WallSize*.49f,_cast.Rotation,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) return RejectRelic("Мало места");
                    break;
                case WeaponType.Mine:
                case WeaponType.FireFlask:
                    _cast.End+=_cast.Ground.Normal*.034f;
                    if (!OpenLine(start,_cast.End)) return RejectRelic("Мешает укрытие");
                    if (type==WeaponType.Mine && (start-_cast.End).sqrMagnitude<.23f*.23f)
                        return RejectRelic("Слишком близко");
                    break;
            }
            return true;
        }

        private bool PlanTool(WeaponBalance.Profile p,Vector3 focus)
        {
            var lane=_active.Lane;
            var type=p.Type;
            var start=_active.transform.position;
            float pitch=ShotCollision.AimAt(_active,type,_cast.Heading,focus,out var origin);
            _cast.Angle=Mathf.Clamp(pitch,-70,82);
            _cast.Origin=origin;
            float r=_cast.Angle*Mathf.Deg2Rad;
            var direction=(_cast.Heading*Mathf.Cos(r)+lane.Normal*Mathf.Sin(r)).normalized;
            if (type is not (WeaponType.Drill or WeaponType.PhaseRay) &&
                !ShotCollision.IsMuzzleClear(_active,origin,.002f,_aimHits)) return RejectRelic("Ствол перекрыт");
            _castPath[0]=origin;
            _cast.Points=1;
            var path=direction*p.range;
            ShotCollision.ClipWater(origin,ref path,_waterY);
            if (type is WeaponType.PhaseRay or WeaponType.Drill)
            {
                // Проверяем только капсулы бойцов. Стены бурят или пробивают насквозь.
                var ray=new Ray(origin,direction);
                int max=type==WeaponType.Drill ? 1 : 3;
                for (int i=0;i<max;i++)
                {
                    float best=path.magnitude;
                    BattleFighter victim=null;
                    foreach (var f in _fighters)
                    {
                        if (!f || f==_active || f.Removed || f.Health<=0 ||
                            !f.Hitbox.Raycast(ray,out var contact,best)) continue;
                        bool used=false;
                        foreach (var earlier in _castHits) if (earlier.Unit==f) { used=true; break; }
                        if (used) continue;
                        best=contact.distance;
                        victim=f;
                    }
                    if (!victim) break;
                    AddRelicHit(victim,p.damage-9*i);
                    if (i==max-1) path=direction*best;
                }
                _cast.End=_castPath[_cast.Points++]=origin+path;
                return true;
            }
            if (type==WeaponType.Gust)
            {
                _cast.End=_castPath[_cast.Points++]=origin+path;
                foreach (var f in _fighters)
                {
                    if (!f || f==_active || f.Removed || f.Health<=0) continue;
                    Vector3 delta=f.transform.position-origin;
                    if (delta.magnitude>p.range || Vector3.Dot(delta.normalized,direction)<.8660254f ||
                        !OpenLine(origin,f.transform.position)) continue;
                    var force=FlatDirection(delta,lane,_cast.Heading)*Mathf.Lerp(2.82f,1.42f,delta.magnitude/p.range);
                    AddRelicHit(f,p.damage,force+Vector3.up*1.65f);
                }
                return true;
            }
            // Гарпун останавливается на первой преграде. Призма отражает луч до трёх раз.
            float remaining=p.range;
            for (int i=0;i<=3;i++)
            {
                path=direction*remaining;
                ShotCollision.ClipWater(origin,ref path,_waterY);
                bool hit=ShotCollision.TryFindContact(origin,path,0f,_active.transform,_aimHits,out var contact);
                _cast.End=_castPath[_cast.Points++]=hit ? contact.point : origin+path;
                if (!hit) break;
                var unit=contact.collider.GetComponentInParent<BattleFighter>();
                if (unit)
                {
                    _cast.Unit=unit;
                    if (type==WeaponType.Harpoon)
                    {
                        float speed=Mathf.Clamp((Vector3.Distance(start,unit.transform.position)-.11f)/.46f,0f,3.8f);
                        AddRelicHit(unit,p.damage,-_cast.Heading*speed+Vector3.up*2.21f);
                    }
                    else AddRelicHit(unit,p.damage+i*6);
                    break;
                }
                remaining-=contact.distance+.004f;
                if (type!=WeaponType.Prism || remaining<.01f || i==3) break;
                direction=Vector3.Reflect(direction,contact.normal).normalized;
                if (lane.SideView) direction=Vector3.ProjectOnPlane(direction,lane.transform.right).normalized;
                origin=contact.point+direction*.004f;
                _cast.Reflections++;
            }
            return type!=WeaponType.Harpoon || _cast.Unit || RejectRelic("Крюк не достаёт");
        }

        internal bool RateRelic(WeaponBalance.Profile p,ref Vector3 focus,out float score,out float angle,
            out Vector3 heading)
        {
            score=0f;
            angle=0f;
            var start=_active.transform.position;
            heading=FlatDirection(focus-start,_active.Lane,_active.Facing);
            float distance=Vector3.Distance(focus,start);
            switch (p.Type)
            {
                case WeaponType.Aegis: case WeaponType.Lantern:
                case WeaponType.NineLives: case WeaponType.Catnip: case WeaponType.Rewind:
                    focus=BestSupportPoint(p); break;
                case WeaponType.BoxBridge: focus=start+heading*p.range; break;
                case WeaponType.IceWall: focus=start+heading*.38f; break;
                case WeaponType.Waygates:
                    if (distance<1f) return false;
                    focus-=heading*.32f; break;
                case WeaponType.RedDot: focus-=heading*.28f; break;
                case WeaponType.Barricade: focus=start+heading*.29f; break;
                case WeaponType.Jetpack: case WeaponType.Portal:
                    focus=start+heading*Mathf.Clamp(distance-.33f,.2f,p.range*.78f); break;
                case WeaponType.Mine: case WeaponType.FireFlask:
                    focus=start+heading*Mathf.Clamp(distance-.12f,.29f,p.range*.86f); break;
            }
            if (!PlanRelic(p,focus)) return false;
            angle=_cast.Angle;
            heading=_cast.Heading;
            foreach (var h in _castHits)
            {
                bool ally=h.Unit.Team==_active.Team;
                float amount=h.Damage<0 ? -h.Damage : h.Unit.HealthLoss(h.Damage);
                if (h.Impulse!=Vector3.zero) amount+=p.Type==WeaponType.Feather ? 23f : 7f;
                if (h.Damage>=h.Unit.Health+h.Unit.Shield && !h.Unit.ExtraLife) amount+=14f;
                score+=ally && h.Damage>=0 ? -amount*1.8f : amount;
            }
            score+=p.Type switch {
                WeaponType.Aegis=>_cast.Unit.Health<=35 ? 33f : 12f,
                WeaponType.NineLives=>_cast.Unit.Health<=38 ? 38f : 11f,
                WeaponType.Catnip=>_cast.Unit.Frozen || _cast.Unit.IsSlowed ? 21f : 7f,
                WeaponType.BoxBridge or WeaponType.IceWall or WeaponType.Waygates=>4f,
                WeaponType.RedDot=>_castHits.Count*8f,
                WeaponType.Nova=>-Mathf.Max(6f,.46f*score),
                WeaponType.Exchange=>Mathf.Clamp((focus.y-start.y)*16f,1,16),
                WeaponType.Portal or WeaponType.Jetpack or WeaponType.Barricade=>5f,
                WeaponType.Mine=>distance<=1.35f ? 19f : 4f,
                WeaponType.FireFlask=>distance<=p.range && distance>.52f ? 21f : 0f,
                WeaponType.Hourglass=>12f, WeaponType.Doll=>-10f,
                WeaponType.SoulBell=>Mathf.Min(_active.MaxHealth-_active.Health,20),
                WeaponType.Drill=>2f, _=>0f
            };
            return score>0;
        }
    }
}
