using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        // Выбор, предпросмотр и подтверждение хода работают с одинаковой геометрией.
        private static bool TrickSupport(WeaponType type) => type is WeaponType.Aegis or WeaponType.Lantern
            or WeaponType.NineLives or WeaponType.Catnip or WeaponType.Rewind;

        private static int SupportValue(WeaponType type,BattleFighter f)
        {
            int lost=f.MaxHealth-f.Health;
            return type switch {
                WeaponType.Aegis=>f.Shield<32 ? 32-f.Shield+lost/2 : 0,
                WeaponType.NineLives=>f.ExtraLife ? 0 : 1+lost,
                WeaponType.Catnip=>f.Mint ? 0 : 1+Mathf.Min(lost,12)+(f.Frozen || f.IsSlowed ? 21 : 0),
                WeaponType.Rewind=>f.Recoverable+((f.ReturnPoint-f.transform.position).sqrMagnitude>.0025f ? 3 : 0),
                _=>lost+(f.Frozen || f.IsSlowed ? 21 : 0)
            };
        }

        private Vector3 BestSupportPoint(WeaponBalance.Profile p)
        {
            var origin=_active.transform.position;
            var point=origin;
            int value=0;
            foreach (var f in _fighters)
            {
                if (!Ready(f) || f.Team!=_active.Team || (f.transform.position-origin).sqrMagnitude>p.range*p.range) continue;
                int next=SupportValue(p.Type,f);
                if (next<=value) continue;
                if (p.Type==WeaponType.Rewind && !RewindSpot(f,out _,out _)) continue;
                value=next;
                point=f.transform.position;
            }
            return point;
        }

        private static bool Ready(BattleFighter f) => f && !f.Removed && f.Health>0 && !f.IsJumping;

        private static bool RewindSpot(BattleFighter f,out BattleLane ground,out Vector3 safe) =>
            f.FindLanding(f.ReturnPoint-Vector3.up*BattleFighter.StandingHeight,out ground,out safe) &&
            (safe-f.ReturnPoint).sqrMagnitude<.015f;

        private bool PlanTrick(WeaponBalance.Profile p,Vector3 focus)
        {
            var type=p.Type;
            var start=_cast.Origin;
            var lane=_active.Lane;
            _routeCount=0;
            _blocks=0;
            bool ally=TrickSupport(type);
            if (ally || type is WeaponType.Claws or WeaponType.Toaster)
            {
                var unit=_cast.Unit=ClosestToMark(focus,ally);
                if (!unit) return RejectRelic(ally ? "Выбери союзника" : "Укажи на врага");
                focus=_cast.End=unit.transform.position;
                _cast.Heading=FlatDirection(focus-start,lane,_active.Facing);
            }
            if (type is not (WeaponType.Yarn or WeaponType.ClockMouse or WeaponType.Surf or WeaponType.BoxBridge)
                && Vector3.Distance(start,focus)>p.range+.001f) return RejectRelic("Вне дальности");
            switch (type)
            {
                case WeaponType.Catnip:
                    if (_cast.Unit.Mint) return RejectRelic("Мята уже действует");
                    AddRelicHit(_cast.Unit,-Mathf.Min(12,_cast.Unit.MaxHealth-_cast.Unit.Health));
                    return true;
                case WeaponType.NineLives:
                    return !_cast.Unit.ExtraLife || RejectRelic("Жизнь уже есть");
                case WeaponType.Rewind:
                    if (!RewindSpot(_cast.Unit,out _cast.Ground,out _cast.Other))
                        return RejectRelic("Нет прежней опоры");
                    if (SupportValue(type,_cast.Unit)==0) return RejectRelic("Нечего возвращать");
                    AddRelicHit(_cast.Unit,-_cast.Unit.Recoverable);
                    return true;
                case WeaponType.Claws:
                    if (_active.Frozen) return RejectRelic("Лапы скованы");
                    if (!CanReachUnit(_cast.Unit)) return RejectRelic("Мешает укрытие");
                    var stop=focus-_cast.Heading*.097f;
                    if ((start-focus).sqrMagnitude<.0169f) stop=start;
                    if (!_active.FindLanding(stop-Vector3.up*.045f,out _cast.Ground,out _cast.Other) ||
                        (_cast.Other-focus).sqrMagnitude>.03f ||
                        !_active.CanDash(_cast.Other)) return RejectRelic("Нет места для рывка");
                    _cast.Angle=0f;
                    AddRelicHit(_cast.Unit,p.damage,_cast.Heading*1.1f+Vector3.up*1.45f);
                    return true;
                case WeaponType.RedDot:
                    foreach (var f in _fighters)
                    {
                        if (!Ready(f) || f.Team==_active.Team || f.Frozen) continue;
                        var delta=f.transform.position-focus;
                        if (delta.sqrMagnitude<=p.radius*p.radius &&
                            Vector3.ProjectOnPlane(delta,f.Lane.Normal).sqrMagnitude>.0025f &&
                            OpenLine(f.transform.position,focus+Vector3.up*.014f)) AddRelicHit(f,0);
                    }
                    return _castHits.Count>0 || RejectRelic("Смести точку к врагу");
                case WeaponType.BoxBridge:
                case WeaponType.IceWall:
                    return PlanBlocks(type,focus);
                case WeaponType.Yarn:
                case WeaponType.ClockMouse:
                    return TraceRunner(p);
                case WeaponType.SkipFish:
                case WeaponType.Toaster:
                case WeaponType.Volcano:
                    return PlanArcs(p,focus);
                case WeaponType.GiantPaw:
                case WeaponType.Sunbeam:
                    _cast.Angle=68f;
                    if (!SkyContact(focus,type==WeaponType.GiantPaw ? .072f : .012f,
                            out _cast.Origin,out _cast.End)) return RejectRelic("Под меткой вода");
                    ForecastBurst(p,_cast.End,type==WeaponType.Sunbeam ? 52 : p.damage);
                    return true;
                case WeaponType.GravityWell:
                case WeaponType.Nova:
                    if (focus.y<=_waterY) return RejectRelic("Выше воды");
                    if (type==WeaponType.Nova)
                    {
                        ForecastBurst(p,focus,p.damage);
                        return true;
                    }
                    foreach (var f in _fighters)
                    {
                        if (!Ready(f)) continue;
                        var delta=focus-f.transform.position;
                        if (delta.sqrMagnitude>p.radius*p.radius || !OpenLine(focus,f.transform.position)) continue;
                        var impulse=Vector3.ClampMagnitude(delta/.32f,2.1f)-Physics.gravity*.16f;
                        AddRelicHit(f,p.damage,impulse);
                    }
                    return _castHits.Count>0 || RejectRelic("Пустая область");
                case WeaponType.Surf:
                    _cast.Origin=start;
                    _cast.Origin.y=_waterY;
                    _cast.End=_cast.Origin+_cast.Heading*p.range;
                    _cast.Angle=3f;
                    foreach (var f in _fighters)
                    {
                        if (!Ready(f) || f==_active || f.transform.position.y>_waterY+p.radius) continue;
                        var delta=f.transform.position-_cast.Origin;
                        float t=Vector3.Dot(delta,_cast.Heading);
                        if (t<=0f || t>p.range || Mathf.Abs(Vector3.Dot(delta,
                            Vector3.Cross(_cast.Heading,Vector3.up)))>.22f) continue;
                        AddRelicHit(f,p.damage,_cast.Heading*1.95f+Vector3.up*1.53f);
                    }
                    return true;
                case WeaponType.Quake:
                    if (!FloorNear(focus,out _cast.Ground,out _cast.End)) return RejectRelic("Нужна земля");
                    foreach (var f in _fighters)
                    {
                        if (!Ready(f) || !BattleFighter.HasFooting(f.transform.position,f.Lane,_aimHits)) continue;
                        float distance=Vector3.Distance(f.transform.position,_cast.End);
                        if (distance>p.radius) continue;
                        int amount=Mathf.RoundToInt(Mathf.Lerp(p.damage,12f,distance/p.radius));
                        AddRelicHit(f,amount,FlatDirection(f.transform.position-_cast.End,lane,
                            _cast.Heading)*.48f+Vector3.up*1.83f);
                    }
                    return true;
                case WeaponType.ArcFence:
                    var across=lane.SideView ? lane.Tangent : Vector3.Cross(_cast.Heading,lane.Normal).normalized;
                    if (!FloorNear(focus-across*p.radius,out _cast.Ground,out _cast.End) ||
                        !FloorNear(focus+across*p.radius,out _cast.OtherGround,out _cast.Other) ||
                        Mathf.Abs(_cast.End.y-_cast.Other.y)>.25f || !OpenLine(_cast.End,_cast.Other))
                        return RejectRelic("Нужны две опоры");
                    foreach (var f in _fighters)
                        if (Ready(f) && WithinWire(f.transform.position,_cast.End,_cast.Other)) AddRelicHit(f,p.damage);
                    return true;
                case WeaponType.Waygates:
                    if (!HumanTurn || _gateEntry.HasValue)
                        return PlanGatePair(_gateEntry ?? start+_cast.Heading*.24f,focus,p.range);
                    if (!_active.FindLanding(focus,out _cast.Ground,out _cast.End)) return RejectRelic("Вход занят");
                    return (_cast.End-start).sqrMagnitude>.018f || RejectRelic("Вход слишком близко");
                default:
                    return RejectRelic("Выбери другую цель");
            }
        }

        private bool PlanGatePair(Vector3 entrance,Vector3 exit,float range)
        {
            if (!_active.FindLanding(entrance,out _cast.Ground,out _cast.Other)) return RejectRelic("Вход занят");
            if (!_active.FindLanding(exit,out _cast.OtherGround,out _cast.End)) return RejectRelic("Выход занят");
            if ((_cast.Other-_cast.End).sqrMagnitude<.0625f) return RejectRelic("Раздвинь врата");
            var origin=_active.transform.position;
            if ((_cast.Other-origin).sqrMagnitude>range*range || (_cast.End-origin).sqrMagnitude>range*range)
                return RejectRelic("Вне дальности");
            return true;
        }

        private bool FloorNear(Vector3 mark,out BattleLane ground,out Vector3 center) =>
            _active.FindLanding(mark,out ground,out center,false);

        private static bool WithinWire(Vector3 point,Vector3 a,Vector3 b)
        {
            var d=b-a;
            float t=Mathf.Clamp01(Vector3.Dot(point-a,d)/Mathf.Max(.0001f,d.sqrMagnitude));
            return (point-(a+t*d)).sqrMagnitude<=.068f*.068f;
        }

        private bool SkyContact(Vector3 focus,float width,out Vector3 high,out Vector3 point)
        {
            high=focus;
            high.y=Mathf.Max(focus.y+.68f,_active.Lane.transform.position.y+BattleLane.SideCeiling+.14f);
            var down=Vector3.down*(high.y-_waterY);
            bool ground=ShotCollision.TryFindContact(high,down,width,null,_aimHits,out var hit);
            point=ground ? hit.point+Vector3.up*.008f : high+down;
            return ground && point.y>_waterY;
        }

        private readonly Vector3[] _blockCenter=new Vector3[5], _blockSize=new Vector3[5];
        private int _blocks;

        private bool PlanBlocks(WeaponType type,Vector3 focus)
        {
            bool ice=type==WeaponType.IceWall;
            var lane=_active.Lane;
            var along=!ice || lane.SideView ? _cast.Heading : Vector3.Cross(_cast.Heading,lane.Normal).normalized;
            var up=lane.Normal;
            _cast.Rotation=Quaternion.LookRotation(Vector3.Cross(along,up),up);
            _cast.Ground=lane;
            _blocks=ice ? 3 : 5;
            float lastY=0f;
            for (int i=0;i<_blocks;i++)
            {
                Vector3 center, size;
                if (ice)
                {
                    if (!FloorNear(focus+along*((i-1)*.094f),out var ground,out var spot))
                        return RejectRelic("Нет основания");
                    if (i!=0 && Mathf.Abs(spot.y-lastY)>.112f) return RejectRelic("Слишком круто");
                    if (i==1) _cast.Ground=ground;
                    lastY=spot.y;
                    size=new Vector3(.094f,i==1 ? .268f : .19f,.128f);
                    center=spot+ground.Normal*(size.y*.5f-BattleFighter.StandingHeight+.001f);
                }
                else
                {
                    // Нижняя ступень отстоит от лап на радиус капсулы, подъём меньше шага.
                    size=new Vector3(.124f,.041f,.135f);
                    center=_cast.Origin+along*(.101f+i*size.x)-up*(BattleFighter.StandingHeight-.027f);
                    if (!lane.ContainsSurfacePoint(center+along*size.x*.47f)) return RejectRelic("За краем поля");
                }
                if (Physics.CheckBox(center+up*.006f,size*.48f-up.y*Vector3.up*.005f,
                        _cast.Rotation,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    return RejectRelic("Секция занята");
                _blockCenter[i]=center;
                _blockSize[i]=size;
            }
            _cast.End=_blockCenter[ice ? 1 : _blocks-1];
            return true;
        }

        private void ForecastBurst(WeaponBalance.Profile p,Vector3 point,int damage,int cap=0)
        {
            foreach (var f in _fighters)
            {
                if (!Ready(f)) continue;
                int value=ShotCollision.BlastDamage(point,p.radius,damage,f,_aimHits);
                if (value<=0) continue;
                int at=-1;
                for (int i=0;i<_castHits.Count;i++)
                    if (_castHits[i].Unit==f) { at=i; break; }
                if (at<0) AddRelicHit(f,value);
                else
                {
                    var h=_castHits[at];
                    h.Damage+=value;
                    if (cap>0) h.Damage=Mathf.Min(h.Damage,cap);
                    _castHits[at]=h;
                }
            }
        }
    }
}
