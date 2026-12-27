using System.Collections;
using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        private IEnumerator ClawRush(WeaponBalance.Profile p)
        {
            var enemy=_cast.Unit;
            var caster=_active;
            caster.Dash(_cast.Ground,_cast.Other);
            float trailAt=0f;
            while (caster.IsJumping && Time.time<_deadline && caster.Health>0)
            {
                if (Time.time>=trailAt)
                {
                    ShotFlash.Show(CombatIcons.Get(CombatMark.Spark),caster.transform.position,.086f,.13f);
                    trailAt=Time.time+.037f;
                }
                yield return null;
            }
            for (int i=0;i<3;i++)
            {
                if (!Ready(caster) || !Ready(enemy) ||
                    (enemy.transform.position-caster.transform.position).sqrMagnitude>.034f || !CanReachUnit(enemy)) break;
                var point=enemy.transform.position;
                caster.PlayAttack(_cast.Heading,true);
                BattleAudio.Trick(point,p.Type,true);
                var art=Actor(0,CatArmory.Effect(p.Type),point,i<2 ? .183f : .251f);
                art.transform.Rotate(Vector3.forward,i==0 ? 46f : i==1 ? -79f : 3f);
                art.flipX=i==1;
                enemy.ReceiveHit(i==0 ? 10 : i==1 ? 12 : p.damage-22,CombatIcons.Damage(p));
                if (HumanTurn) PulseController(.72f,i==2 ? .44f : .21f,.057f);
                if (i==2) enemy.Hurl(_castHits[0].Impulse);
                yield return new WaitForSeconds(.077f);
                art.enabled=false;
                yield return new WaitForSeconds(.064f);
            }
        }

        private IEnumerator PawStrike(WeaponBalance.Profile p,Sprite icon)
        {
            var end=_cast.End;
            var origin=end+Vector3.up*Mathf.Min(1.33f,_cast.Origin.y-end.y);
            var art=Actor(0,icon,origin,.43f);
            ShotFlash.Show(CombatIcons.Get(CombatMark.Portal),origin,.54f,.41f,Payload.Vortex);
            float t=0f;
            while (t<1f)
            {
                t=Mathf.Min(1f,t+Time.deltaTime/.64f);
                art.transform.position=Vector3.Lerp(origin,end+Vector3.up*.161f,t*t*t);
                art.transform.localScale=Vector3.one*Mathf.Lerp(.30f,.47f,t);
                RoomBattleArt.FaceCamera(art.transform,Vector3.up);
                yield return null;
            }
            if (SkyContact(end,.072f,out _,out var impact)) end=impact;
            TrickBurst(p,end,p.damage);
            art.transform.position=end+Vector3.up*.092f;
            art.transform.localScale=new Vector3(.58f,.28f,.42f);
            ShotFlash.Show(CatArmory.Effect(WeaponType.Quake),end,.67f,.34f);
            yield return new WaitForSeconds(.12f);
        }

        private IEnumerator LureCats(WeaponBalance.Profile p)
        {
            var point=_cast.End;
            var star=Actor(0,CatArmory.Effect(p.Type),point,.063f);
            float elapsed=0f;
            while (elapsed<.91f)
            {
                yield return null;
                if (Time.deltaTime<=0f) continue;
                elapsed+=Time.deltaTime;
                star.transform.localScale=Vector3.one*(.065f+.022f*Mathf.Sin(elapsed*31f));
                foreach (var hit in _castHits)
                {
                    var f=hit.Unit;
                    if (!Ready(f) || f.Frozen) continue;
                    var lane=f.Lane;
                    var d=Vector3.ProjectOnPlane(point-f.transform.position,lane.Normal);
                    if (d.sqrMagnitude<.0009f) continue;
                    var step=Vector3.ClampMagnitude(d,Mathf.Min(Time.deltaTime,.06f)*.65f);
                    f.Move(Vector3.Dot(step,lane.Tangent),Vector3.Dot(step,lane.transform.right));
                }
            }
            BattleAudio.Trick(point,p.Type,true);
        }

        private IEnumerator Collapse(WeaponBalance.Profile p,Sprite icon)
        {
            var center=_cast.End;
            var art=Actor(0,icon,center,.18f);
            foreach (var h in _castHits) if (Ready(h.Unit)) h.Unit.Hurl(h.Impulse);
            art.sortingOrder=3;
            art.color=new Color(1f,1f,1f,.87f);
            float elapsed=0f;
            while (elapsed<.36f)
            {
                yield return null;
                elapsed+=Time.deltaTime;
                float t=Mathf.Clamp01(elapsed/.36f);
                art.transform.localScale=Vector3.one*(.12f+.47f*Mathf.Sin(t*Mathf.PI));
                RoomBattleArt.FaceCamera(art.transform,Vector3.up);
                art.transform.Rotate(Vector3.forward,-400f*t);
            }
            ShotFlash.Show(CombatIcons.Burst(Payload.Vortex),center,.72f,.28f,Payload.Vortex);
            _lastImpact=center;
            BattleAudio.Trick(center,p.Type,true);
            ApplyWeaponBlast(center,.32f,p.damage,profile:p);
        }

        private IEnumerator BreakerWave(WeaponBalance.Profile p,Sprite icon)
        {
            var start=_cast.Origin;
            var head=_cast.Heading;
            var front=Actor(0,icon,start,.56f);
            float reach=0f, foamAt=0f;
            while (reach<p.range)
            {
                yield return null;
                if (Time.deltaTime<=0f) continue;
                float before=reach;
                reach=Mathf.Min(p.range,reach+Time.deltaTime*2.35f);
                var point=start+head*reach;
                var towardViewer=_active.Lane.SideView && RoomBattleArt.View ?
                    Vector3.Project(RoomBattleArt.View.transform.position-point,_active.Lane.transform.right).normalized : Vector3.zero;
                front.transform.position=point+towardViewer*.16f+Vector3.up*(p.radius*.50f+Mathf.Sin(reach*12f)*.016f);
                RoomBattleArt.FaceCamera(front.transform,Vector3.up);
                front.flipX=Vector3.Dot(front.transform.right,head)<0f;
                if (reach>=foamAt)
                {
                    ShotFlash.Show(RoomBattleArt.GetResourceSprite("WeaponsPack/effects/water_splash"),
                        point,.28f,.29f,Payload.Lift);
                    foamAt=reach+.14f;
                }
                bool Crossed(Vector3 pos)
                {
                    if (pos.y>_waterY+p.radius) return false;
                    var delta=pos-start;
                    float t=Vector3.Dot(delta,head);
                    return t>before && t<=reach && Mathf.Abs(Vector3.Dot(delta,Vector3.Cross(head,Vector3.up)))<=.22f;
                }
                foreach (var field in _fields)
                    if (field.Profile.Type==WeaponType.FireFlask && Crossed(field.Marker.transform.position))
                        field.Expire=_turnCount-1;
                foreach (var f in _fighters)
                {
                    if (f==_active || !Ready(f) || _trickDamage.ContainsKey(f) || !Crossed(f.transform.position)) continue;
                    _trickDamage[f]=p.damage;
                    f.ReceiveHit(p.damage,CombatIcons.Damage(p));
                    f.Hurl(head*1.95f+Vector3.up*1.53f);
                    BattleAudio.Trick(f.transform.position,p.Type,true);
                }
            }
            ShotFlash.Splash(front.transform.position,.27f);
        }

        private IEnumerator SolarPulses(WeaponBalance.Profile p)
        {
            for (int i=0;i<3;i++)
            {
                yield return new WaitForSeconds(.173f);
                // Предыдущая вспышка могла открыть путь сквозь крышу.
                if (!SkyContact(_cast.End,.012f,out var from,out var point))
                {
                    ShotFlash.Splash(point,.21f);
                    break;
                }
                if (_trajectoryMaterial && _tracerCount+2<=_tracers.Length)
                {
                    for (int k=0;k<2;k++)
                    {
                        var line=Beam(_tracers,_tracerCount++,2,k==0 ? new Color(1f,.59f,.08f) :
                            new Color(1f,1f,.74f),k==0 ? .057f : .02f);
                        line.SetPosition(0,from);
                        line.SetPosition(1,point);
                        _tracerEnds[_tracerCount-1]=Time.time+.141f;
                    }
                }
                TrickBurst(p,point,p.damage,52);
            }
        }

        private IEnumerator Tremors(WeaponBalance.Profile p,Sprite icon)
        {
            var origin=_cast.End;
            var lane=_cast.Ground;
            var head=lane.Tangent;
            ShotFlash.Show(icon,origin,.30f,.31f,Payload.Lift);
            for (int pulse=0;pulse<2;pulse++)
            {
                BattleAudio.Trick(origin,p.Type,true);
                _trickDamage.Clear();
                float radius=0f;
                while (radius<p.radius)
                {
                    yield return null;
                    if (Time.deltaTime<=0f) continue;
                    radius=Mathf.Min(p.radius,radius+Time.deltaTime*2.67f);
                    for (int i=0;i<2;i++)
                    {
                        var position=origin+head*(radius*Sides[i]);
                        if (FloorNear(position,out _,out var floor)) position=floor;
                        Actor(i,icon,position,.119f);
                    }
                    foreach (var h in _castHits)
                    {
                        var f=h.Unit;
                        if (!Ready(f) || _trickDamage.ContainsKey(f) ||
                            (f.transform.position-origin).sqrMagnitude>radius*radius ||
                            !BattleFighter.HasFooting(f.transform.position,f.Lane,_aimHits)) continue;
                        int amount=pulse==0 ? h.Damage/2 : h.Damage-h.Damage/2;
                        _trickDamage[f]=amount;
                        f.ReceiveHit(amount,CombatIcons.Damage(p));
                        if (pulse==1) f.Hurl(h.Impulse);
                        ShotFlash.Show("effects/debris",f.transform.position,.19f,.17f);
                    }
                }
                if (HumanTurn) PulseController(.38f,.34f,.09f);
            }
            _cover.ApplyBlast(origin,.39f,48f);
            foreach (var surface in _surfaces) if (surface) surface.MarkGroundBlast(origin,.26f);
            RecheckSupport();
        }
    }
}
