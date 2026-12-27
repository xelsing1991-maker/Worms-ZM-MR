using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        private WeaponBalance.Profile _volley;
        private WeaponType _volleyType;
        private Vector3 _volleyOrigin;
        private Quaternion _volleyAim;
        private float _volleyStart, _volleyGap, _burstPitch, _steerAt;
        private int _round;
        private readonly Dictionary<BattleFighter,int> _roundHits = new();
        private readonly Dictionary<Collider,int> _roundCover = new();

        private void BeginVolley(WeaponType weapon, Vector3 origin, Quaternion aim,float angle)
        {
            _volley=WeaponBalance.Get(weapon);
            _volleyType=weapon;
            _volleyOrigin=origin;
            _volleyAim=aim;
            _volleyAlt=AlternateFire(_volley);
            _burstPitch=angle;
            _steerAt=Time.time;
            _volleyStart=Time.time;
            _round=0;
            // Записи уже содержат всю очередь. Один запуск, интервалы соответствуют пикам WAV.
            _volleyGap=weapon switch {
                WeaponType.Minigun=>.040f, WeaponType.AssaultRifle=>.068f,
                WeaponType.SubmachineGun=>.048f, WeaponType.Revolver=>.16f, _=>0f
            };
            BattleAudio.Launch(origin,weapon);
            _retreatUntil=-1f;
            TickVolley();
        }

        private void CancelVolley()
        {
            _volley=null;
            _volleyAlt=false;
            _roundHits.Clear();
            _roundCover.Clear();
        }

        // Поворот во время очереди не меняет уже пролетевшие трассеры.
        private void SteerVolley()
        {
            if (_round==0 || !HumanTurn || !CanSweep(_volleyType)) return;
            var input=RightStick;
            var lane=_active.Lane;
            float dt=Mathf.Clamp(Time.time-_steerAt,0f,.12f);
            _steerAt=Time.time;
            float scale=dt*AimSensitivity*(RightGrip ? .28f : 1f);
            var heading=_shotHeading;
            if (!lane.SideView)
                heading=Quaternion.AngleAxis(AimAxis(input.x)*61f*scale,lane.Normal)*heading;
            float speed=_volleyType==WeaponType.Minigun ? 31f : _volleyType==WeaponType.AssaultRifle ? 21f : 47f;
            float pitch=Mathf.Clamp(_burstPitch+AimAxis(input.y)*speed*scale,-70f,82f);
            if (pitch==_burstPitch && heading==_shotHeading) return;
            var start=_active.MuzzleInDirection(heading,pitch,_volleyType);
            if (!MuzzlesClear(_volley,start,heading,pitch,_volleyAlt)) return;
            _shotHeading=heading;
            _burstPitch=pitch;
            _volleyOrigin=start;
            float a=pitch*Mathf.Deg2Rad;
            _volleyAim=Quaternion.LookRotation(heading*Mathf.Cos(a)+lane.Normal*Mathf.Sin(a),lane.Normal);
        }

        private void TickVolley()
        {
            var p=_volley;
            if (!_active || _active.Health<=0 || _active.IsJumping)
            {
                CancelVolley();
                FinishAction();
                return;
            }
            int rounds=ShotCount(p,_volleyAlt);
            if (Time.time<_volleyStart+_round*_volleyGap) return;
            SteerVolley();
            var weapon=_volleyType;
            bool reversed=SplitBurst(p,_volleyAlt) && _round>=rounds/2;
            var face=reversed ? -_shotHeading : _shotHeading;
            var origin=reversed ? _active.MuzzleInDirection(face,_burstPitch,weapon) : _volleyOrigin;
            if (_round>0)
            {
                _active.Aim(_burstPitch,weapon,face);
                _active.PlayAttack(face,true);
            }
            if (HumanTurn && _round%3==0)
                PulseController(.85f,_volleyGap>0f && rounds>2 ? .16f : .36f,_volleyGap>0f ? .035f : .065f);
            float size=weapon switch {
                WeaponType.SawedOff=>.145f, WeaponType.Shotgun=>.125f, WeaponType.Revolver=>.102f,
                WeaponType.Sniper=>.086f, WeaponType.Crossbow=>.033f, WeaponType.Minigun=>.082f, _=>.06f
            };
            ShotFlash.Show(RoomBattleArt.GetResourceSprite(weapon==WeaponType.SlimeGun ?
                "WeaponsPack/effects/slime_splash" : "WeaponsPack/effects/flash"),origin,size,.055f);

            // Дробь вылетает одновременно. На каждом следующем такте пули заново проверяют укрытие.
            int impacts=0;
            do
            {
                int i=_round++;
                var shot=TraceDirect(p,_volleyOrigin,_volleyAim,i,_volleyAlt);
                if (shot.Bent)
                {
                    TraceRound(weapon,shot.From,shot.Corner);
                    ShotFlash.Show(CombatIcons.Get(CombatMark.Spark),shot.Corner,.105f,.17f);
                }
                TraceRound(weapon,shot.Bent ? shot.Corner : shot.From,shot.End);
                if (!shot.Surface)
                {
                    if (shot.Water && impacts++<2) ShotFlash.Splash(shot.End,.14f);
                    continue;
                }
                var target=shot.Unit;
                if (shot.Restore)
                {
                    target.Cleanse();
                    TallyHealing(target.Heal(18));
                    _fired=false;
                    if (HumanTurn) _shots--;
                    ShotFlash.Show(CombatIcons.Get(CombatMark.Heal),shot.End,.17f,.36f,Payload.Lift);
                    BattleAudio.Relic(shot.From,shot.End,WeaponType.Lantern);
                    continue;
                }
                if (target)
                {
                    _roundHits.TryGetValue(target,out int previous);
                    _roundHits[target]=previous+shot.Damage;
                    target.ReceiveHit(shot.Damage,CombatIcons.Attack(weapon));
                    if (shot.Pinned && target.Health>0)
                    {
                        target.Freeze();
                        TraceRound(weapon,shot.End,shot.Pin);
                        ShotFlash.Show(CombatIcons.Get(CombatMark.Bolt),shot.Pin,.12f,.4f);
                    }
                    else target.ApplySlow(p.MoveFactor,p.SlowDuration,weapon==WeaponType.Crossbow ? CombatMark.Bolt : CombatMark.Slime);
                }
                else
                {
                    _roundCover.TryGetValue(shot.Surface,out int previous);
                    _roundCover[shot.Surface]=previous+shot.Damage;
                }
                if (impacts++>=3) continue;
                if (weapon==WeaponType.SlimeGun)
                    ShotFlash.Show(RoomBattleArt.GetResourceSprite("WeaponsPack/effects/slime_splash"),shot.End,.19f,.32f);
                else ShotFlash.Show("effects/impact",shot.End,
                    weapon==WeaponType.Sniper ? .15f : rounds>=10 ? .058f : .09f,rounds>=10 ? .085f : .18f);
            } while (_round<rounds && Time.time>=_volleyStart+_round*_volleyGap);

            foreach (var hit in _roundCover) _cover.ApplyHit(hit.Key,hit.Value);
            if (_roundCover.Count!=0) RecheckSupport();
            _roundCover.Clear();
            _dockDirty=true;
            if (_round<rounds) return;

            if (_volleyAlt && weapon==WeaponType.Shotgun && !_active.Frozen && _active.Health>0)
                _active.Hurl(RecoilJump(_shotHeading,_burstPitch));
            // Суммарная потеря и один толчок на бойца, включая оба ствола дробовика.
            foreach (var result in _roundHits)
            {
                var target=result.Key;
                if (!target || target.Removed) continue;
                if (result.Value<12) continue;
                var source=SplitBurst(p,_volleyAlt) ? _active.transform.position : origin;
                switch (weapon)
                {
                    case WeaponType.SawedOff: target.PushFromBlast(origin,result.Value,1.18f,.59f); break;
                    case WeaponType.Shotgun: target.PushFromBlast(origin,result.Value,.94f,.48f); break;
                    case WeaponType.Minigun: target.PushFromBlast(origin,result.Value,.70f,.28f); break;
                    case WeaponType.SubmachineGun: target.PushFromBlast(source,result.Value,.44f,.24f); break;
                    case WeaponType.Crossbow when !_volleyAlt: target.PushFromBlast(origin,result.Value,.58f,.18f); break;
                }
            }
            CancelVolley();
            _retreatUntil=retreatSeconds>0f ? Time.time+retreatSeconds : -1f;
            FinishAction();
        }
    }
}
