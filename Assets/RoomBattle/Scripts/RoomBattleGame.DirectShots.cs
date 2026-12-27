using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        // Один маршрут пули для прицела и реального выстрела. Вторая часть
        // маршрута появляется только после удара о преграду.
        private struct RoundPath
        {
            public Vector3 From, Corner, End, Pin;
            public BattleFighter Unit;
            public Collider Surface;
            public float Distance;
            public int Damage;
            public bool Water, Bent, Pinned, Restore;
        }

        private bool _previewAlt, _volleyAlt, _pinPreview, _salvePreview;
        private BattleFighter _sighted;
        private Quaternion? _assistRotation;

        private void NextSight(WeaponBalance.Profile p)
        {
            // Захват только в момент нажатия. При движении стрелка или цели
            // угол не доворачивается автоматически. Проверяем путь от дула.
            bool alt=AlternateFire(p);
            bool healing=alt && p.Type==WeaponType.SlimeGun;
            int current=_sighted ? _fighters.IndexOf(_sighted) : -1;
            var lane=_active.Lane;
            for (int step=1;step<=_fighters.Count;step++)
            {
                var f=_fighters[(current+step)%_fighters.Count];
                if (!Ready(f) || f==_active || (f.Team==_active.Team)!=healing) continue;
                if (healing && f.Health>=f.MaxHealth && !f.Frozen && !f.IsSlowed) continue;
                var point=f.transform.position;
                var direction=FlatDirection(point-_active.transform.position,lane,_active.Facing);
                float pitch=ShotCollision.AimAt(_active,p.Type,direction,point,out var start);
                if (pitch<BotShotPlanner.MinAngle || pitch>BotShotPlanner.MaxAngle ||
                    (point-start).sqrMagnitude>p.range*p.range || !MuzzlesClear(p,start,direction,pitch,alt))
                    continue;
                float r=pitch*Mathf.Deg2Rad;
                var forward=direction*Mathf.Cos(r)+lane.Normal*Mathf.Sin(r);
                var axis=TraceDirect(p,start,Quaternion.LookRotation(forward,lane.Normal),-1,alt);
                if (axis.Unit!=f) continue;
                _sighted=f;
                _aimHeading=direction;
                _aimAngle=pitch;
                _assistRotation=TryGetRightControllerRotation(out var rotation) ? rotation : (Quaternion?)null;
                _nextAimPreview=_nextCombatHudUpdate=_passUntil=_statusUntil=0f;
                BattleAudio.Tick();
                PulseController(.29f,.10f,.038f);
                return;
            }
            BattleAudio.Denied();
            _statusUntil=Time.unscaledTime+.84f;
            SetStatus(healing ? "Нет раненого в прицеле" : "Нет открытой цели в пределах дальности");
        }

        private bool AlternateFire(WeaponBalance.Profile p) =>
            p.hitscan && (HumanTurn ? LeftGrip : _bot.Alternate && _bot.Weapon==p.Type) &&
            !(p.Type==WeaponType.Shotgun && _active.Frozen);

        private static int ShotCount(WeaponBalance.Profile p,bool alt) =>
            alt && p.Type==WeaponType.SawedOff ? 1 : Mathf.Max(1,p.rounds);

        private static bool CanSweep(WeaponType type) =>
            type is WeaponType.Minigun or WeaponType.AssaultRifle or WeaponType.SubmachineGun;

        private static Vector3 RecoilJump(Vector3 heading,float pitch) =>
            -heading*1.17f+Vector3.up*Mathf.Lerp(2.42f,1.43f,Mathf.InverseLerp(-50f,46f,pitch));

        private static bool SplitBurst(WeaponBalance.Profile p,bool alt) =>
            alt && p.Type==WeaponType.SubmachineGun;

        private RoundPath TraceDirect(WeaponBalance.Profile p,Vector3 start,Quaternion aim,int index,bool alt)
        {
            var type=p.Type;
            bool slug=alt && type==WeaponType.SawedOff;
            if (SplitBurst(p,alt) && index>=p.rounds/2)
            {
                aim=Quaternion.AngleAxis(180f,_active.Lane.Normal)*aim;
                var reverse=aim*Vector3.forward;
                var heading=Vector3.ProjectOnPlane(reverse,_active.Lane.Normal).normalized;
                float elevation=Vector3.SignedAngle(heading,reverse,Vector3.Cross(heading,_active.Lane.Normal));
                start=_active.MuzzleInDirection(heading,elevation,type);
            }
            float spread=alt && type==WeaponType.Minigun ? .42f : 1f;
            var trace=new RoundPath { From=start };
            bool hit=ShotCollision.TracePellet(start,aim,type,p,slug ? -1 : index,_active,_aimHits,
                out var contact,out var path,out trace.Water,spread);
            float flown=0;
            if (hit && alt && (type is WeaponType.Sniper or WeaponType.Revolver) &&
                !contact.collider.GetComponentInParent<BattleFighter>())
            {
                var dir=path.normalized;
                bool bank=type==WeaponType.Revolver;
                const float thickness=.18f;
                // Обратный луч должен найти дальнюю грань того же тонкого укрытия.
                // Цель за непрерывной стеной не поражается.
                if (bank || contact.collider.Raycast(new Ray(contact.point+dir*thickness,-dir),
                    out var back,thickness) && Vector3.Dot(dir,back.normal)>.001f)
                {
                    if (bank)
                    {
                        dir=Vector3.Reflect(dir,contact.normal).normalized;
                        if (_active.Lane.SideView)
                            dir=Vector3.ProjectOnPlane(dir,_active.Lane.transform.right).normalized;
                    }
                    trace.Bent=true;
                    trace.Corner=contact.point;
                    start=contact.point+dir*.002f;
                    flown=contact.distance+.002f;
                    path=dir*Mathf.Max(0f,p.range-flown);
                    trace.Water=ShotCollision.ClipWater(start,ref path,_waterY);
                    hit=ShotCollision.TryFindContact(start,path,0f,bank ? null : _active.transform,_aimHits,out contact);
                }
            }
            trace.End=hit ? contact.point : start+path;
            trace.Distance=flown+(hit ? contact.distance : path.magnitude);
            if (!hit) return trace;
            trace.Surface=contact.collider;
            trace.Unit=contact.collider.GetComponentInParent<BattleFighter>();
            int baseHit=ShotCollision.DirectDamage(p,trace.Distance);
            trace.Damage=baseHit;
            if (!alt) return trace;
            trace.Damage=type switch {
                WeaponType.Sniper=>Mathf.RoundToInt(baseHit*(trace.Bent ? .6f : .8f)),
                WeaponType.Revolver=>Mathf.RoundToInt(baseHit*.8f),
                WeaponType.Minigun=>Mathf.Max(1,baseHit-1),
                WeaponType.SawedOff=>Mathf.RoundToInt(baseHit*(40f/7f)),
                WeaponType.AssaultRifle=>trace.Unit ? (baseHit+1)/2 : baseHit*3,
                WeaponType.Crossbow=>Mathf.RoundToInt(baseHit*.72f),
                WeaponType.SlimeGun=>Mathf.RoundToInt(baseHit*.5f),
                _=>baseHit
            };
            if (trace.Unit && type==WeaponType.Crossbow)
            {
                var center=trace.Unit.transform.position;
                var tail=path.normalized*.19f;
                ShotCollision.ClipWater(center,ref tail,_waterY);
                trace.Pinned=ShotCollision.TryFindContact(center,tail,0f,trace.Unit.transform,
                    _aimHits,out var wall,ignoreFighters:true);
                if (trace.Pinned) trace.Pin=wall.point;
            }
            if (trace.Unit && type==WeaponType.SlimeGun && trace.Unit.Team==_active.Team)
            {
                trace.Restore=true;
                trace.Damage=0;
            }
            return trace;
        }

        private bool MuzzlesClear(WeaponBalance.Profile p,Vector3 start,Vector3 direction,float pitch,bool alt) =>
            ShotCollision.IsMuzzleClear(_active,start,p.collisionRadius,_aimHits) &&
            (!alt || CanSplitBurst(p,direction,pitch));

        private readonly Dictionary<BattleFighter,int> _roundEstimate=new();
        // Бот учитывает всех бойцов на пути дроби, в том числе за своей спиной.
        // Перебор не запускает анимацию, не тратит боеприпас и не меняет прицел.
        internal float RateRounds(WeaponBalance.Profile p,Vector3 start,Quaternion aim,
            bool alternate,float friendlyPenalty)
        {
            _roundEstimate.Clear();
            float score=-2f;
            int count=ShotCount(p,alternate);
            for (int i=0;i<count;i++)
            {
                var shot=TraceDirect(p,start,aim,i,alternate);
                var f=shot.Unit;
                if (!f || f.Health<=0) continue;
                if (shot.Restore)
                {
                    score+=Mathf.Min(18,f.MaxHealth-f.Health)+(f.Frozen ? 10f : 0f);
                    continue;
                }
                _roundEstimate.TryGetValue(f,out int prior);
                _roundEstimate[f]=prior+shot.Damage;
                if (shot.Pinned && !f.Frozen)
                    score+=f.Team==_active.Team ? -17f*friendlyPenalty : 17f;
            }
            foreach (var hit in _roundEstimate)
            {
                var f=hit.Key;
                int loss=f.HealthLoss(hit.Value);
                float utility=loss+.38f*Mathf.Min(hit.Value,f.Shield);
                if (loss>=f.Health) utility+=12f;
                else if (p.SlowDuration>0 && !f.IsSlowed)
                    utility+=5f*p.SlowDuration*(1f-p.MoveFactor);
                score+=f.Team==_active.Team ? -friendlyPenalty*utility : utility;
            }
            _roundEstimate.Clear();
            return score;
        }

        internal bool CanSplitBurst(WeaponBalance.Profile p,Vector3 heading,float pitch) =>
            !SplitBurst(p,true) || ShotCollision.IsMuzzleClear(_active,
                _active.MuzzleInDirection(-heading,pitch,p.Type),p.collisionRadius,_aimHits);

        private void PreviewDirect(WeaponBalance.Profile p,Vector3 start,Quaternion aim,bool draw,
            ref int count,out Vector3 end,out bool hasImpact)
        {
            _roundEstimate.Clear();
            _salvePreview=_pinPreview=false;
            int rounds=ShotCount(p,_previewAlt);
            var axis=TraceDirect(p,start,aim,rounds>1 ? -1 : 0,_previewAlt);
            end=axis.End;
            hasImpact=axis.Surface || axis.Water;
            _directRange=axis.Distance;
            if (axis.Bent) _trajectoryPoints[count++]=axis.Corner;
            _trajectoryPoints[count++]=end;
            for (int i=0;i<rounds;i++)
            {
                var shot=rounds==1 ? axis : TraceDirect(p,start,aim,i,_previewAlt);
                var target=shot.Unit;
                bool ally=target && target.Team==_active.Team && !shot.Restore;
                if (shot.Restore)
                {
                    _salvePreview=true;
                    _predictedHealing=Mathf.Min(18,target.MaxHealth-target.Health);
                }
                else if (target)
                {
                    _friendlyAim|=ally;
                    if (!ally) _directHits++;
                    _roundEstimate.TryGetValue(target,out int sum);
                    _roundEstimate[target]=sum+shot.Damage;
                }
                if (shot.Pinned) _pinPreview=true;
                if (!draw || rounds==1 && !shot.Pinned) continue;
                var color=ally ? new Color(1f,.25f,.19f,.95f) :
                    target ? new Color(.32f,1f,.8f,.72f) : new Color(1f,.75f,.36f,p.rounds>8?.23f:.44f);
                if (shot.Bent && !target) color=new Color(.97f,.71f,.18f,.9f);
                var line=Beam(_guides,_guideCount++,shot.Bent ? 3 : 2,color,shot.Pinned || shot.Bent ? .006f : .0025f);
                line.loop=false;
                line.SetPosition(0,shot.Pinned ? shot.End : shot.From);
                if (shot.Bent) line.SetPosition(1,shot.Corner);
                line.SetPosition(shot.Bent ? 2 : 1,shot.Pinned ? shot.Pin : shot.End);
            }
            foreach (var estimate in _roundEstimate)
            {
                int loss=estimate.Key.HealthLoss(estimate.Value);
                if (estimate.Key.Team==_active.Team) _atRisk+=loss;
                else _directDamage+=loss;
            }
            _roundEstimate.Clear();
            if (draw && axis.Bent)
            {
                var point=Beam(_guides,_guideCount++,18,new Color(1f,.75f,.25f,.96f),.004f);
                point.loop=true;
                DrawRadius(point,axis.Corner,.027f);
            }
            if (!draw || !_previewAlt || p.Type!=WeaponType.Shotgun) return;
            int n=_active.TraceHurl(RecoilJump(PlayerAimHeading(),_aimAngle),_castPath);
            bool water=_castPath[n-1].y<=_waterY+.002f;
            var arc=Beam(_guides,_guideCount++,n,water ? (Color)DockAlert : (Color)DuskMint,.005f);
            arc.loop=false;
            arc.SetPositions(_castPath);
        }
    }
}
