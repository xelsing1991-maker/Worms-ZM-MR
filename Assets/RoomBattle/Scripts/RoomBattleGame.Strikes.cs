using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        private struct StrikePoint
        {
            public Vector3 From, To;
            public float Delay, Duration;
            public bool Water;
        }

        private readonly StrikePoint[] _salvo = new StrikePoint[7];
        private Vector3 _shotHeading, _cursor, _lastPointer, _lastCursor;
        private BattleFighter _cursorOwner, _magnetLock, _manualLock;
        private bool _pinPointer;
        private float _entryAngle, _strikeWidth=1f, _drillHeight, _shotFuse;
        private int _sweepDirection;

        private void ResetShotOptions()
        {
            _manualLock=_sighted=null;
            _assistRotation=null;
            _entryAngle=_drillHeight=_shotFuse=0f;
            _sweepDirection=0;
            _strikeWidth=1f;
        }

        private string StrikeOptions(WeaponBalance.Profile p)
        {
            string key=_desktop ? "Shift" : "Л. хват";
            return p.flight switch {
                FlightKind.Comet=>_entryAngle==0f && !LeftGrip ? key+" ↔ угол" : $"Вход  {_entryAngle:+0;-0;0}°",
                FlightKind.Skater=>_drillHeight==0f && !LeftGrip ? key+" ↕ подрыв" :
                    $"Взрыв  {_drillHeight*100f:+0;-0;0} см",
                FlightKind.Glider when LeftGrip || _strikeWidth!=1f || _sweepDirection!=0=>
                    $"{(_sweepDirection<0 ? "←" : _sweepDirection>0 ? "→" : "↔")}  Шаг {_strikeWidth*100:0}%",
                FlightKind.Salute when LeftGrip || _strikeWidth!=1f || _entryAngle!=0f=>
                    $"{_entryAngle:+0;-0;0}°   ·   Шаг {_strikeWidth*100:0}%",
                _=>key+" ↕ ширина"
            };
        }

        private void AdjustStrike(WeaponBalance.Profile p,Vector2 input)
        {
            float rate=Mathf.Min(Time.deltaTime,.05f)*(_fineAim ? .24f : 1f);
            if (p.strikes>1) _strikeWidth=Mathf.Clamp(_strikeWidth+input.y*rate,.55f,1.52f);
            if (p.flight==FlightKind.Glider && Mathf.Abs(input.x)>.47f)
                _sweepDirection=input.x<0f ? -1 : 1;
            if (p.flight==FlightKind.Skater)
                _drillHeight=Mathf.Clamp(_drillHeight+input.y*rate*.36f,-.15f,.34f);
            if (p.flight is FlightKind.Comet or FlightKind.Salute)
            {
                float limit=p.strikes==1 ? 41f : 23f;
                _entryAngle=Mathf.Clamp(_entryAngle+input.x*rate*57f,-limit,limit);
            }
            _idleAimRefresh=0f;
        }
        private readonly LineRenderer[] _guides = new LineRenderer[22];
        private int _guideCount;
        private readonly LineRenderer[] _tracers = new LineRenderer[20];
        private readonly float[] _tracerEnds = new float[20];
        private int _tracerCount;

        // Одна и та же точка на старте и при переборе целей. Красная точка
        // должна оказаться в стороне от кота, иначе ему некуда бежать.
        private Vector3 MarkPoint(WeaponBalance.Profile p,BattleFighter target)
        {
            var point=target.transform.position;
            var back=FlatDirection(_active.transform.position-point,_active.Lane,-_active.Facing);
            if (p.payload==Payload.Ring) return point+back*p.RingDistance;
            if (p.Type==WeaponType.RedDot) return point+back*.23f+Vector3.up*.053f;
            if (p.Type==WeaponType.Waygates && _gateEntry.HasValue) return point+back*.19f;
            return point;
        }

        private float AimPenalty(WeaponBalance.Profile p,Vector3 point)
        {
            if (p.Special)
            {
                if (!PlanRelic(p,point)) return 4000f;
                if (p.Type is WeaponType.Exchange or WeaponType.ArcFence or WeaponType.Drill) return 0f;
                bool enemy=false;
                foreach (var hit in _castHits)
                {
                    if (hit.Unit.Team==_active.Team) return 500f;
                    enemy=true;
                }
                return enemy ? 0f : 96f;
            }
            if (!PlanStrike(p,point)) return 4000f;
            int risk=0;
            bool connects=false;
            foreach (var fighter in _fighters)
            {
                if (!fighter || fighter.Removed || fighter.Health<=0) continue;
                bool own=fighter.Team==_active.Team;
                if (connects && !own) continue;
                int total=0;
                for (int i=0;i<p.strikes;i++)
                {
                    if (_salvo[i].Water) continue;
                    total+=ShotCollision.PredictedBlast(_salvo[i].To,p,fighter,_aimHits);
                    if (!own && total>0) break;
                }
                if (total==0) continue;
                if (own && p.payload!=Payload.Bloom)
                    risk+=100+fighter.HealthLoss(p.TargetLimit>0 ? Mathf.Min(total,p.TargetLimit) : total);
                else if (!own || fighter.Health<fighter.MaxHealth) connects=true;
            }
            // Перекрытый верхней плитой удар не выигрывает у открытой цели.
            return (connects ? 0f : 300f)+risk;
        }

        private void SelectStrikeFocus(WeaponBalance.Profile p)
        {
            if (_cursorOwner==_active) return;
            _cursorOwner=_active;
            var caster=_active.transform.position;
            float ahead=p.Type switch {
                WeaponType.Waygates=>.24f, WeaponType.IceWall=>.39f, WeaponType.BoxBridge=>.66f,
                WeaponType.Portal or WeaponType.Jetpack=>.48f, WeaponType.Barricade=>.28f,
                WeaponType.Mine=>.41f, WeaponType.FireFlask=>.52f, _=>0f
            };
            _cursor=caster+_active.Facing*.55f;
            if (TrickSupport(p.Type)) _cursor=BestSupportPoint(p);
            else if (ahead>0f)
            {
                _cursor=caster+_active.Facing*ahead;
                if (!PlanRelic(p,_cursor))
                {
                    var behind=caster-_active.Facing*ahead;
                    if (PlanRelic(p,behind)) _cursor=behind;
                }
            }
            else
            {
                float best=float.MaxValue;
                foreach (var target in _fighters)
                {
                    if (!Ready(target)) continue;
                    bool ally=target.Team==_active.Team;
                    if (ally && (p.payload!=Payload.Bloom || target.Health>=target.MaxHealth)) continue;
                    float cost=(target.transform.position-caster).sqrMagnitude;
                    if (ally) cost*=.1f;
                    if (cost>=best) continue;
                    var aim=MarkPoint(p,target);
                    if (p.Type==WeaponType.Maul) aim=caster+Vector3.ClampMagnitude(aim-caster,.28f);
                    cost+=AimPenalty(p,aim);
                    if (cost>=best) continue;
                    best=cost;
                    _cursor=aim;
                }
            }
            // Луч, которым закрыли арсенал, не должен тут же сбить выбранную цель.
            _pinPointer=TryStrikePointer(out _lastPointer);
        }

        private void NextHomingTarget(WeaponBalance.Profile p)
        {
            int at=_fighters.IndexOf(_manualLock ? _manualLock : _magnetLock);
            for (int step=1;step<=_fighters.Count;step++)
            {
                var f=_fighters[(at+step)%_fighters.Count];
                if (!Ready(f) || f==_active ||
                    f.Team==_active.Team && (p.payload!=Payload.Bloom || f.Health==f.MaxHealth)) continue;
                _manualLock=f;
                _aimHeading=FlatDirection(f.transform.position-_active.transform.position,_active.Lane,_active.Facing);
                _nextAimPreview=_nextCombatHudUpdate=0f;
                _passUntil=0f;
                BattleAudio.Tick();
                PulseController(.25f,.095f,.035f);
                return;
            }
        }

        private void NextMarkedTarget(WeaponBalance.Profile p)
        {
            bool friends=TrickSupport(p.Type);
            bool Eligible(BattleFighter f)
            {
                if (!f || f.Removed || f.Health<=0) return false;
                if (f.Team!=_active.Team) return !friends;
                if (friends) return SupportValue(p.Type,f)>0;
                if (p.Type==WeaponType.Exchange) return f!=_active;
                return p.payload==Payload.Bloom && f.Health<f.MaxHealth;
            }
            int current=-1;
            float best=float.MaxValue;
            for (int i=0;i<_fighters.Count;i++)
            {
                var f=_fighters[i];
                if (!Eligible(f)) continue;
                float d=(_cursor-MarkPoint(p,f)).sqrMagnitude;
                if (d>=best) continue;
                best=d;
                current=i;
            }
            for (int step=1;step<=_fighters.Count;step++)
            {
                var f=_fighters[(current+step)%_fighters.Count];
                if (!Eligible(f)) continue;
                var point=MarkPoint(p,f);
                if (p.Special && !PlanRelic(p,point)) continue;
                if (!p.Special && !PlanStrike(p,point)) continue;
                _cursor=point;
                _pinPointer=TryStrikePointer(out _lastPointer);
                _nextAimPreview=_nextCombatHudUpdate=0f;
                BattleAudio.Tick();
                break;
            }
        }

        private bool TryStrikePointer(out Vector3 target)
        {
            target=default;
            if (_desktop && (Application.isBatchMode || Input.GetMouseButton(2) ||
                Input.mousePosition.x<0 || Input.mousePosition.x>=Screen.width ||
                Input.mousePosition.y<0 || Input.mousePosition.y>=Screen.height)) return false;
            if (!TryGetControllerTip(out var tip) || !TryGetRightControllerRotation(out var rotation)) return false;
            // Уложенный внизу лоток временно сдвигает только камеру монитора.
            // Исключаем обратное движение камеры из жеста наведения.
            if (_desktop && _drawerLift>0f) tip+=_desktop.transform.up*_drawerLift;
            var ray = new Ray(tip,rotation*Vector3.forward);
            var lane = _active.Lane;
            if (!lane.SideView && Physics.Raycast(ray,out var hit,12f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                target=hit.point;
                return true;
            }
            var plane = new Plane(lane.SideView ? lane.transform.right : lane.Normal,_active.transform.position);
            if (!plane.Raycast(ray,out var distance) || distance>12f) return false;
            target=ray.GetPoint(distance);
            return true;
        }

        private void AimStrike(WeaponBalance.Profile p, Vector2 stick)
        {
            SelectStrikeFocus(p);
            if (!_grab && (_desktop ? Input.GetKeyDown(KeyCode.R) : Press(OVRInput.Button.Three)))
                NextMarkedTarget(p);
            var lane = _active.Lane;
            var input = new Vector2(AimAxis(stick.x),AimAxis(stick.y));
            bool fine=RightGrip;
            if (fine!=_fineAim) _nextCombatHudUpdate=_nextAimPreview=0;
            _fineAim=fine;
            bool pointed=TryStrikePointer(out var pointer);
            if (!p.Special && LeftGrip)
            {
                if (input.sqrMagnitude>.0001f) AdjustStrike(p,input);
                _pinPointer=pointed;
                _lastPointer=pointer;
            }
            else if (input.sqrMagnitude>.0001f)
            {
                var move=lane.SideView ? input : MovementRelativeToView(input);
                _cursor+=(lane.Tangent*move.x+(lane.SideView ? lane.Normal : lane.transform.right)*move.y)
                         * (Mathf.Min(.05f,Time.deltaTime)*AimSensitivity*(fine?.24f:1.55f));
                _pinPointer=true;
                _lastPointer=pointer;
            }
            else if (!fine && pointed && (!_pinPointer || (_lastPointer-pointer).sqrMagnitude>(_desktop ? .0004f : .0025f)))
            {
                _pinPointer=false;
                _cursor=pointer;
            }

            if (lane.SideView)
            {
                var offset=_cursor-lane.transform.position;
                _cursor=lane.Point(Mathf.Clamp(Vector3.Dot(offset,lane.Tangent),lane.MinDistance,lane.MaxDistance),
                    Mathf.Clamp(Vector3.Dot(offset,lane.Normal),.005f,BattleLane.SideCeiling));
            }
            else
            {
                // На объёмной арене сохраняем возможность выбрать соседнюю платформу.
                _cursor=_active.transform.position+Vector3.ClampMagnitude(_cursor-_active.transform.position,10f);
                _cursor.y=Mathf.Max(_waterY+.02f,_cursor.y);
            }
            var heading=Vector3.ProjectOnPlane(_cursor-_active.transform.position,lane.Normal);
            if (heading.sqrMagnitude>.0001f) _aimHeading=heading.normalized;
            if ((_cursor-_lastCursor).sqrMagnitude>.000004f) _idleAimRefresh=0;
        }

        // Единая раскладка для маркеров, оценки ИИ и запуска. Точки фиксируются в момент выстрела.
        internal bool PlanStrike(WeaponBalance.Profile p, Vector3 focus)
        {
            var lane=_active.Lane;
            var across=lane.Tangent;
            bool drill=p.flight==FlightKind.Skater;
            bool carpet=p.flight==FlightKind.Glider;
            bool storm=p.flight==FlightKind.Salute;
            int edge=p.strikes/2;
            float facing=Vector3.Dot(focus-_active.transform.position,across)<0f ? -1f : 1f;
            bool manual=HumanTurn && p.Type==_weapon;
            if (manual && carpet && _sweepDirection!=0) facing=_sweepDirection;
            float spacing=p.spacing*(manual ? _strikeWidth : 1f);
            float slope=manual ? Mathf.Tan(_entryAngle*Mathf.Deg2Rad) : 0f;
            for (int i=0;i<p.strikes;i++)
            {
                int slot=((i+1)/2)*(i%2==0 ? -1 : 1);
                Vector3 target=focus+across*(slot*spacing);
                if (storm && !lane.SideView && i>0)
                {
                    float angle=2f*Mathf.PI*(i-1)/(p.strikes-1);
                    float orbit=p.payload switch {
                        Payload.Vortex => 1.12f, Payload.Arc=>1.9f, Payload.Ring=>1.3f,
                        Payload.Bloom=>1.26f, _=>1.67f
                    };
                    if (p.payload is Payload.Frost or Payload.Breaker)
                        target+=lane.transform.right*((i%2==0 ? -1 : 1)*spacing*.47f);
                    else target=focus+(across*Mathf.Cos(angle)+lane.transform.right*Mathf.Sin(angle))*spacing*orbit;
                }
                float top=Mathf.Max(target.y+.65f,lane.transform.position.y+BattleLane.SideCeiling+.16f);
                var from=target;
                from.y=drill ? target.y+.13f : top;
                float tilt=carpet ? -.13f*facing : 0f;
                float delay=carpet ? (slot*facing+edge)*.17f : i*.095f;
                float duration=drill ? .38f : carpet ? .84f : .45f;
                if (storm)
                {
                    // Главная метка всегда в центре. Волна может идти от краёв к ней или наоборот.
                    int band=Mathf.Abs(slot);
                    float wing=slot==0 ? 0f : Mathf.Sign(slot);
                    (delay,duration,tilt)=p.payload switch
                    {
                        Payload.Pulse=>(band*.155f,.68f,-wing*.18f),
                        Payload.Vortex=>((edge-band)*.215f,.63f,wing*.29f),
                        Payload.Frost=>((slot*facing+edge)*.115f,.72f,-facing*.24f),
                        Payload.Lift=>(i*.13f,.46f+.04f*band,-wing*.11f),
                        Payload.Fan=>(band*.28f,.61f,-wing*.27f),
                        Payload.Echo=>(i*.172f,.56f,wing*.12f),
                        Payload.Breaker=>((slot*facing+edge)*.1f,.52f,0f),
                        Payload.Ring=>((edge-band)*.23f,.65f,-wing*.1f),
                        Payload.Arc=>(i*.116f,.41f,wing*.31f),
                        Payload.Bloom=>(band*.12f,.85f,facing*.085f),
                        _=>(i*.145f,.52f,0f)
                    };
                }
                if (!drill && !carpet) tilt-=slope;
                from+=across*((from.y-target.y)*tilt);
                var delta=(Vector3.down-across*tilt)*Mathf.Max(.01f,from.y-_waterY);
                bool contact=ShotCollision.TryFindContact(from,delta,drill?0:p.collisionRadius,null,
                    _aimHits,out var hit,ignoreFighters:drill);
                if (drill && !contact)
                {
                    // Если курсор внутри грунта, ищем верх этой же колонны.
                    from.y=top;
                    delta=Vector3.down*(top-_waterY);
                    contact=ShotCollision.TryFindContact(from,delta,0,null,_aimHits,out hit,ignoreFighters:true);
                }
                var to=contact ? hit.point : from+delta;
                bool water=!contact || to.y<=_waterY;
                if (drill)
                {
                    from=to+Vector3.up*(water ? .22f : -.34f);
                    if (manual && !water && _drillHeight!=0f)
                    {
                        // Выход из земли останавливается о следующую плиту или бойца.
                        if (_drillHeight>0f && ShotCollision.TryFindContact(to+Vector3.up*.003f,
                            Vector3.up*_drillHeight,0f,null,_aimHits,out var obstacle))
                            to=obstacle.point;
                        else to.y+=Mathf.Max(_drillHeight,_waterY+.012f-to.y);
                        duration=Mathf.Clamp((to.y-from.y)/.89f,.21f,.78f);
                    }
                }
                _salvo[i]=new StrikePoint {
                    From=from, To=to, Water=water,
                    Delay=delay, Duration=duration
                };
            }
            return !_salvo[0].Water;
        }

        internal bool StrikeContact(int index, out Vector3 point)
        {
            point=_salvo[index].To;
            return !_salvo[index].Water;
        }

        private void ExecuteStrike(WeaponType weapon, WeaponBalance.Profile p)
        {
            var dealt = new Dictionary<BattleFighter,int>();
            int remaining=p.strikes;
            float power=p.ImpactPower;
            _lastImpact=_salvo[0].To;
            BattleAudio.Launch(_active.transform.position,weapon);
            if (HumanTurn) PulseController(.8f,.32f,.08f);
            SetStatus($"{p.name}  ·  {p.StrikeMode} × {p.strikes}");
            for (int i=0;i<p.strikes;i++)
            {
                var hit=_salvo[i];
                BattleProjectile.Strike(hit.From,hit.To,hit.Delay,hit.Duration,weapon,
                    hit.Water ? Miss : Impact,hit.Water);
            }

            void Done()
            {
                if (--remaining==0) FinishAction();
            }
            void Miss(Vector3 point,WeaponType type) => Done();
            void Impact(Vector3 point,WeaponType type)
            {
                if (point.y<=_waterY) { Done(); return; }
                if (p.flight==FlightKind.Skater)
                    ShotFlash.Show(RoomBattleArt.GetResourceSprite("WeaponsPack/effects/dirt_splash"),point,.34f,.26f);
                ApplyWeaponBlast(point,p.radius,power,dealt,p.TargetLimit,p);
                if (p.payload==Payload.Echo)
                {
                    remaining++;
                    BattleProjectile.Strike(point,point,.25f,.19f,type,(again,_) =>
                    {
                        if (again.y>_waterY)
                            ApplyWeaponBlast(again,p.radius*WeaponBalance.EchoReach,power*WeaponBalance.EchoPower,dealt,p.TargetLimit,p);
                        Done();
                    });
                }
                if (p.payload==Payload.Fan)
                {
                    remaining+=p.fragments;
                    Scatter(point,type,p,dealt,Done);
                }
                Done();
            }
        }

        private LineRenderer Beam(LineRenderer[] pool,int index,int count,Color color,float width)
        {
            var line=pool[index];
            if (!line)
            {
                line=pool[index]=new GameObject(pool==_guides?"Aim guide":"Tracer").AddComponent<LineRenderer>();
                line.transform.SetParent(transform,false);
                line.sharedMaterial=_trajectoryMaterial;
                line.useWorldSpace=true;
            }
            line.enabled=true;
            line.positionCount=count;
            line.startWidth=line.endWidth=width;
            line.startColor=line.endColor=color;
            return line;
        }

        private void HideGuides()
        {
            while (_guideCount>0) _guides[--_guideCount].enabled=false;
        }

        private void ClearTracers()
        {
            while (_tracerCount>0) _tracers[--_tracerCount].enabled=false;
        }

        private void FadeTracers()
        {
            for (int i=_tracerCount-1; i>=0; i--)
            {
                var line=_tracers[i];
                float left=_tracerEnds[i]-Time.time;
                if (left<=0f)
                {
                    line.enabled=false;
                    --_tracerCount;
                    _tracers[i]=_tracers[_tracerCount];
                    _tracerEnds[i]=_tracerEnds[_tracerCount];
                    _tracers[_tracerCount]=line;
                    continue;
                }
                var head=line.endColor;
                head.a=Mathf.Clamp01(left*14f)*.95f;
                line.endColor=head;
                head.a*=.45f;
                line.startColor=head;
            }
        }

        private void LightningLink(Vector3 start,Vector3 end)
        {
            if (!_trajectoryMaterial || _tracerCount+2>_tracers.Length) return;
            var delta=end-start;
            var side=Vector3.Cross(delta,_active.Lane.SideView ? _active.Lane.transform.right : Vector3.up);
            if (side.sqrMagnitude<.00001f) side=_active.Lane.Tangent;
            side=side.normalized*Mathf.Min(.048f,delta.magnitude*.09f);
            var glow=Beam(_tracers,_tracerCount++,9,new Color(.22f,.48f,1f,.75f),.027f);
            var core=Beam(_tracers,_tracerCount++,9,new Color(.81f,1f,1f),.007f);
            _tracerEnds[_tracerCount-2]=Time.time+.16f;
            _tracerEnds[_tracerCount-1]=Time.time+.22f;
            for (int i=0;i<9;i++)
            {
                float offset=i==0 || i==8 ? 0f : (i%2==0 ? -.66f : i%3==0 ? 1f : .45f);
                var point=start+delta*(i*.125f)+side*offset;
                glow.SetPosition(i,point);
                core.SetPosition(i,point);
            }
            ShotFlash.Show(CombatIcons.Get(CombatMark.Spark),end,.18f,.18f);
        }

        private void TraceRound(WeaponType type,Vector3 start,Vector3 end)
        {
            if (!_trajectoryMaterial || _tracerCount>=_tracers.Length) return;
            Color color=type switch {
                WeaponType.Crossbow => new Color(.41f,1f,.77f),
                WeaponType.SlimeGun => new Color(.65f,1f,.14f),
                WeaponType.Sniper => new Color(.46f,.89f,1f),
                WeaponType.Revolver => new Color(1f,.45f,.13f),
                WeaponType.SubmachineGun => new Color(1f,.59f,.31f),
                _ => new Color(1f,.88f,.48f)
            };
            color.a=type==WeaponType.Minigun?.65f:.96f;
            float width=type switch {
                WeaponType.SlimeGun=>.017f, WeaponType.Crossbow=>.008f, WeaponType.Sniper=>.007f,
                WeaponType.Revolver=>.009f, WeaponType.Minigun=>.005f, _=>.0045f
            };
            var line=Beam(_tracers,_tracerCount++,2,color,width);
            line.SetPosition(0,start);
            line.SetPosition(1,end);
            line.startWidth=width*.59f;
            _tracerEnds[_tracerCount-1]=Time.time+(type switch {
                WeaponType.Sniper=>.24f, WeaponType.Minigun=>.075f, WeaponType.SlimeGun=>.17f,
                WeaponType.Crossbow=>.14f, WeaponType.Revolver=>.188f, _=>.105f
            });
        }

        private void DrawRadius(LineRenderer line,Vector3 center,float radius)
        {
            var lane=_active.Lane;
            if (!lane.SideView) center+=Vector3.up*.008f;
            var up=lane.SideView ? lane.Normal : lane.transform.right;
            for (int i=0;i<line.positionCount;i++)
            {
                float a=i*2f*Mathf.PI/line.positionCount;
                line.SetPosition(i,center+radius*(lane.Tangent*Mathf.Cos(a)+up*Mathf.Sin(a)));
            }
        }

        private int _predictedLoss, _predictedHealing, _atRisk;

        // Суммируем прямые попадания по неподвижным целям с учётом щитов и лимита залпа.
        // Вклад отколовшихся осколков, падений и последующих скачков молнии неизвестен.
        private int AssessBlasts(WeaponBalance.Profile p,Vector3 point)
        {
            int danger=0;
            bool show=PreviewVisible;
            foreach (var f in _fighters)
            {
                if (!f || f.Removed || f.Health<=0) continue;
                bool ally=f.Team==_active.Team;
                if (!show && !ally) continue;
                bool heal=ally && p.payload==Payload.Bloom;
                int total=0;
                for (int i=0;i<(p.Targeted ? p.strikes : 1);i++)
                {
                    if (p.Targeted && _salvo[i].Water) continue;
                    int damage=ShotCollision.PredictedBlast(p.Targeted ? _salvo[i].To : point,p,f,_aimHits);
                    if (damage<=0) continue;
                    if (ally && !heal) danger|=1<<i;
                    total+=damage;
                }
                if (total==0) continue;
                if (heal)
                {
                    _predictedHealing+=Mathf.Min(f.MaxHealth-f.Health,Mathf.Min(total,WeaponBalance.HealLimit));
                    continue;
                }
                int loss=f.HealthLoss(p.TargetLimit>0 ? Mathf.Min(total,p.TargetLimit) : total);
                if (ally) _atRisk+=loss;
                else _predictedLoss+=loss;
            }
            _friendlyAim=danger!=0;
            return danger;
        }

        private void DrawBlastZone(LineRenderer main,Vector3 center,WeaponBalance.Profile p,bool detail)
        {
            bool ring=p.payload==Payload.Ring;
            DrawRadius(main,center,ring ? p.RingDistance : p.radius);
            if (!_trajectoryMaterial) return;
            void Edge(float scale,Color color)
            {
                var edge=Beam(_guides,_guideCount++,32,color,.0025f);
                edge.loop=true;
                DrawRadius(edge,center,p.radius*scale+(ring ? BattleFighter.BodyRadius : 0f));
            }
            if (detail && p.payload==Payload.Arc) PreviewLightning(center,p);
            if (ring && detail)
                Edge(WeaponBalance.RingPeak-WeaponBalance.RingBand,new Color(.44f,1f,.88f,.72f));
            if (ring || p.payload==Payload.Echo)
                Edge(ring ? 1f : WeaponBalance.EchoReach,new Color(.73f,.78f,1f,.65f));
        }

        private readonly List<(BattleFighter Fighter,int Damage)> _arcPreview=new(12);

        private void PreviewLightning(Vector3 center,WeaponBalance.Profile p)
        {
            _arcPreview.Clear();
            foreach (var target in _fighters)
            {
                if (!target || target.Removed || target.Health<=0 || target.Team==_active.Team) continue;
                int damage=ShotCollision.PredictedBlast(center,p,target,_aimHits);
                if (damage>0) _arcPreview.Add((target,damage));
            }
            var source=NextConductor(center,p.radius,_arcPreview,null);
            for (int hop=0;source && hop<2;hop++)
            {
                var next=NextConductor(center,p.radius,_arcPreview,source);
                if (!next) break;
                var line=Beam(_guides,_guideCount++,5,new Color(.49f,.81f,1f,.88f),.004f);
                line.loop=false;
                var a=source.transform.position;
                var b=next.transform.position;
                var offset=_active.Lane.Normal*Mathf.Min(.035f,(b-a).magnitude*.13f);
                line.SetPosition(0,a);
                line.SetPosition(1,Vector3.Lerp(a,b,.38f)+offset);
                line.SetPosition(2,Vector3.Lerp(a,b,.5f)-offset);
                line.SetPosition(3,Vector3.Lerp(a,b,.66f)+offset*.5f);
                line.SetPosition(4,b);
                _arcPreview.Add((next,0));
                source=next;
            }
        }

        private void PreviewStrike(WeaponBalance.Profile p)
        {
            SelectStrikeFocus(p);
            _lastCursor=_cursor;
            _active.Aim(p.flight==FlightKind.Skater ? -22f : 56f,_weapon,PlayerAimHeading());
            _aimBlocked=!PlanStrike(p,_cursor);
            _aimMarker.gameObject.SetActive(true);
            _aimMarker.transform.position=_salvo[0].To;
            FaceAimMarker();
            if (_trajectory) _trajectory.positionCount=0;
            if (_blastPreview) _blastPreview.enabled=false;
            int warning=AssessBlasts(p,_cursor);
            for (int i=0;i<p.strikes;i++)
            {
                var hit=_salvo[i];
                bool danger=(warning & (1<<i))!=0;
                Color color=hit.Water || danger ? new Color(1f,.25f,.19f,.94f) :
                    p.flight==FlightKind.Skater ? new Color(1f,.72f,.24f,.94f) :
                    new Color(.32f,1f,.91f,.92f);
                if (i==0) _aimMarker.color=color;
                if (danger) _aimMarker.color=new Color(1f,.28f,.22f,.97f);
                if (!_trajectoryMaterial || !PreviewVisible && i!=0) continue;
                var arrow=Beam(_guides,_guideCount++,5,color,i==0?.0075f:.0052f);
                arrow.loop=false;
                var direction=(hit.From-hit.To).normalized;
                var tip=hit.To+direction*.014f;
                var wing=direction*.055f;
                var side=_active.Lane.Tangent*.032f;
                arrow.SetPosition(0,tip+direction*(i==0?.31f:.17f));
                arrow.SetPosition(1,tip);
                arrow.SetPosition(2,tip+wing+side);
                arrow.SetPosition(3,tip);
                arrow.SetPosition(4,tip+wing-side);
                // Остальные центры видны по стрелкам. Точный режим раскрывает все радиусы.
                if (hit.Water || !PreviewVisible || (!_fineAim && i!=0 && (_shortPath || p.strikes>3))) continue;
                color.a=i==0 || danger ? .77f : .39f;
                var ring=Beam(_guides,_guideCount++,28,color,i==0?.004f:.0025f);
                ring.loop=true;
                DrawBlastZone(ring,hit.To,p,i==0);
                if (i==0) PreviewFragments(p,hit.To);
            }
        }

        private void PreviewFlightDetails(WeaponBalance.Profile p,Vector3 impact,int count)
        {
            // Отмечаем повороты именно на рассчитанной кривой. Это работает и при прореживании точек.
            Vector3 axis=PlayerAimHeading();
            bool bounce=BattleProjectile.IsTimedGrenade(_weapon) ||
                p.flight is FlightKind.Spring or FlightKind.Hopper or FlightKind.Mirror;
            int last=-3, marks=0;
            for (int i=1;i<count-1 && marks<4;i++)
            {
                var point=_trajectoryPoints[i];
                var before=point-_trajectoryPoints[i-1];
                var after=_trajectoryPoints[i+1]-point;
                if (before.sqrMagnitude<.0000001f || after.sqrMagnitude<.0000001f || i-last<2) continue;
                bool turn=p.flight switch {
                    FlightKind.Return => Vector3.Dot(before,axis)>0 && Vector3.Dot(after,axis)<=0,
                    FlightKind.Dive => before.y>=0 && after.y<0,
                    FlightKind.Wave or FlightKind.Bubble => before.y*after.y<0,
                    _ => bounce && (Vector3.Dot(before.normalized,after.normalized)<.74f ||
                        before.y<0 && after.y>0)
                };
                if (!turn) continue;
                var tick=Beam(_guides,_guideCount++,12,new Color(1f,.86f,.36f,.95f),.003f);
                tick.loop=true;
                DrawRadius(tick,point,.014f);
                marks++;
                last=i;
            }

            if (p.flight==FlightKind.Sticky)
            {
                var adhesive=Beam(_guides,_guideCount++,16,new Color(.55f,1f,.42f,.92f),.004f);
                adhesive.loop=true;
                DrawRadius(adhesive,impact,.036f);
            }
            PreviewFragments(p,impact);
        }

        private void PreviewFragments(WeaponBalance.Profile p,Vector3 impact)
        {
            if (p.fragments<=0 || p.randomFragments) return;
            var heading=PlayerAimHeading();
            var fragmentType=_weapon==WeaponType.ClusterGrenade ? WeaponType.Grenade : WeaponType.Banana;
            float previewTime=.055f*BattleProjectile.SpeedMultiplier(fragmentType);
            // Первые сантиметры разлёта. Полный путь осколков зависит от разрушения грунта.
            for (int i=0;i<p.fragments;i++)
            {
                var ray=Beam(_guides,_guideCount++,2,new Color(1f,.83f,.37f,.8f),.003f);
                ray.loop=false;
                ray.SetPosition(0,impact+Vector3.up*.05f);
                ray.SetPosition(1,impact+Vector3.up*.05f+FragmentVelocity(_weapon,p,i,heading)*previewTime);
            }
        }

        private Vector3 FragmentVelocity(WeaponType weapon,WeaponBalance.Profile p,int i,Vector3 heading)
        {
            float lift=p.randomFragments ? UnityEngine.Random.Range(.9f,1.9f) : 1.35f;
            if (p.payload!=Payload.Fan && !_active.Lane.SideView)
            {
                float angle=i*2f*Mathf.PI/p.fragments;
                var scatter=p.randomFragments ? UnityEngine.Random.insideUnitCircle*1.6f :
                    new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*1.15f;
                return new Vector3(scatter.x,lift,scatter.y);
            }
            float t=i/(float)(p.fragments-1);
            float width=weapon switch {
                WeaponType.ClusterGrenade=>1.15f, WeaponType.Banana=>1.47f,
                WeaponType.SuperBanana=>2.30f, _=>1.85f
            };
            float spread=Mathf.Lerp(-width,width,t);
            if (p.randomFragments) spread+=UnityEngine.Random.Range(-.3f,.3f);
            var across=_active.Lane.SideView ? _active.Lane.Tangent : Vector3.Cross(Vector3.up,heading).normalized;
            var velocity=across*spread+Vector3.up*(lift+.45f*Mathf.Sin(t*Mathf.PI));
            if (!_active.Lane.SideView) velocity+=heading*.62f;
            return velocity;
        }

    }
}
