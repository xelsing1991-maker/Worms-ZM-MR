using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        private void PlaceTrickField(WeaponBalance.Profile p)
        {
            bool gates=p.Type==WeaponType.Waygates;
            bool nova=p.Type==WeaponType.Nova;
            var point=gates ? _cast.Other : _cast.End;
            var other=gates ? _cast.End : _cast.Other;
            var item=new GameObject(p.name).AddComponent<SpriteRenderer>();
            item.transform.SetParent(transform,false);
            item.transform.position=point;
            item.transform.localScale=Vector3.one*(nova ? .149f : gates ? .121f : .088f);
            item.sortingOrder=5;
            item.sprite=CatArmory.Effect(p.Type);
            var field=new Field {
                Profile=p,Owner=_active,Marker=item,Other=other,Ground=_cast.Ground,OtherGround=_cast.OtherGround,
                LastTurn=_turnCount,Expire=_turnCount+(nova ? 1 : gates ? 4 : 2),
                ArmedAt=Time.time+(gates ? .22f : .12f)
            };
            _fields.Add(field);
            if (!nova)
            {
                var exit=field.Exit=new GameObject("Вторая опора").AddComponent<SpriteRenderer>();
                exit.transform.SetParent(item.transform,false);
                exit.sprite=item.sprite;
                exit.sortingOrder=5;
                exit.transform.position=other;
                if (gates)
                {
                    exit.sprite=CatArmory.Effect(p.Type,true);
                    ShotFlash.Show(exit.sprite,other,.15f,.34f,Payload.Vortex);
                }
            }
            if (nova || gates)
            {
                field.Caption=DockType(item.transform);
                DockText(field.Caption,gates ? "ВХОД" : "1 ХОД",0,gates ? -.73f : 1.64f,1.22f,.3f,
                    gates ? new Color(.57f,1f,1f) : new Color(1f,.84f,.32f));
            }
            if (_trajectoryMaterial)
            {
                var line=field.Edge=new GameObject("Поле").AddComponent<LineRenderer>();
                line.transform.SetParent(item.transform,false);
                line.sharedMaterial=_trajectoryMaterial;
                line.useWorldSpace=true;
                line.loop=nova;
                line.positionCount=nova ? 48 : gates ? 2 : 13;
                line.startWidth=line.endWidth=gates ? .002f : .0065f;
                line.sortingOrder=3;
                if (nova) DrawRadius(line,point,p.radius);
                if (gates)
                {
                    line.SetPosition(0,point);
                    line.SetPosition(1,other);
                    line.startColor=new Color(.34f,.98f,1f,.37f);
                    line.endColor=new Color(1f,.62f,.34f,.37f);
                }
            }
            BattleAudio.Trick(point,p.Type,true);
        }

        // true оставляет поле на карте. Все метки и дополнительные линии принадлежат Marker.
        private bool TickTrickField(Field field,Vector3 point)
        {
            if (_turnCount>field.Expire || point.y<=_waterY) return false;
            var p=field.Profile;
            var item=field.Marker;
            RoomBattleArt.FaceCamera(item.transform,Vector3.up);
            if (field.Caption && RoomBattleArt.View)
                field.Caption.transform.rotation=RoomBattleArt.View.transform.rotation;
            bool live=_phase is Phase.Control or Phase.Action or Phase.Settling;
            if (p.Type==WeaponType.Nova)
            {
                bool danger=field.Expire==_turnCount;
                float glow=.5f+.5f*Mathf.Sin(Time.time*(danger ? 9f : 4f));
                item.color=Color.Lerp(Color.white,new Color(1f,.42f,.23f),glow);
                if (field.Edge)
                    field.Edge.startColor=field.Edge.endColor=new Color(1f,danger ? .25f : .72f,.1f,.51f+.38f*glow);
                if (danger && field.LastTurn!=_turnCount)
                {
                    field.LastTurn=_turnCount;
                    DockText(field.Caption,"УХОДИ!",0,1.64f,1.62f,.34f,new Color(1f,.64f,.28f));
                    BattleAudio.Warn(point);
                }
                if (!danger || _phase!=Phase.Settling || _retreatUntil>Time.time) return true;
                _fieldOwner=field.Owner;
                try
                {
                    BattleAudio.Trick(point,p.Type,true);
                    ShotFlash.Show(CombatIcons.Burst(Payload.Pulse),point,p.radius*1.94f,.55f,Payload.Pulse);
                    ShotFlash.Show(CatArmory.Shot(FlightKind.Salute),point,p.radius,.43f,Payload.Echo);
                    ApplyWeaponBlast(point,p.radius,p.damage,profile:p);
                }
                finally { _fieldOwner=null; }
                WaitForRest();
                return false;
            }

            var other=field.Other;
            if (other.y<=_waterY) return false;
            if (Time.time>=field.EmberAt)
            {
                field.EmberAt=Time.time+.17f;
                if (!field.Ground || !field.OtherGround ||
                    !BattleFighter.HasFooting(point,field.Ground,_aimHits) ||
                    !BattleFighter.HasFooting(other,field.OtherGround,_aimHits)) return false;
            }
            field.Exit.transform.position=other;
            bool gates=p.Type==WeaponType.Waygates;
            if (!gates && field.Edge)
            {
                var line=field.Edge;
                float wave=Time.time*26f;
                line.startColor=line.endColor=new Color(.42f,.91f,1f,.83f);
                for (int j=0;j<line.positionCount;j++)
                {
                    float t=j/(float)(line.positionCount-1);
                    float offset=j==0 || j==line.positionCount-1 ? 0f : Mathf.Sin(wave+j*2.83f)*.017f;
                    line.SetPosition(j,Vector3.Lerp(point,other,t)+Vector3.up*offset);
                }
            }
            if (!live || Time.time<field.ArmedAt) return true;
            if (field.LastTurn!=_turnCount) { field.LastTurn=_turnCount; field.Hit.Clear(); }
            foreach (var f in _fighters)
            {
                if (!f || f.Removed || f.Health<=0 || field.Hit.Contains(f)) continue;
                var at=f.transform.position;
                if (gates)
                {
                    if (f.IsJumping || (at-point).sqrMagnitude>.091f*.091f ||
                        !f.FindLanding(other-Vector3.up*.045f,out var floor,out var safe) ||
                        (safe-other).sqrMagnitude>.0025f) continue;
                    f.Warp(floor,safe);
                    Physics.SyncTransforms();
                    ShotFlash.Show(item.sprite,at,.21f,.31f,Payload.Vortex);
                    ShotFlash.Show(item.sprite,safe,.21f,.31f,Payload.Echo);
                    BattleAudio.Trick(safe,p.Type,true);
                    if (f==_active && _desktop && _zoom>1f) FocusDesktopFighter();
                    return false;
                }
                if (!WithinWire(at,point,other) || !OpenLine(point,at) && !OpenLine(other,at)) continue;
                field.Hit.Add(f);
                _fieldOwner=field.Owner;
                try { f.ReceiveHit(p.damage,CombatIcons.Damage(p)); }
                finally { _fieldOwner=null; }
                LightningLink(point,at);
                LightningLink(at,other);
                BattleAudio.Trick(at,p.Type,true);
            }
            return true;
        }
    }
}
