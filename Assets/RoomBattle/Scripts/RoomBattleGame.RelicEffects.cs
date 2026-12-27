using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        private bool CommitRelic(WeaponBalance.Profile p)
        {
            if (HumanTurn) SelectStrikeFocus(p);
            if (!PlanRelic(p,HumanTurn ? _cursor : _bot.StrikeFocus))
            {
                if (!HumanTurn) FinishAction();
                else
                {
                    _statusUntil=Time.unscaledTime+.7f;
                    SetStatus(_cast.Error);
                    BattleAudio.Denied();
                }
                return false;
            }
            if (HumanTurn && p.Type==WeaponType.Waygates && !_gateEntry.HasValue)
            {
                _gateEntry=_cast.End;
                _cursor=_cast.End+_cast.Heading*.72f;
                _pinPointer=TryStrikePointer(out _lastPointer);
                _nextAimPreview=_nextCombatHudUpdate=0f;
                BattleAudio.Equip();
                PulseController(.34f,.18f,.04f);
                return false;
            }
            if (HumanTurn && p.Type==WeaponType.GravityGlove && !_grab)
            {
                _grab=_cast.Unit;
                _cursor=_grab.transform.position+_cast.Heading*.73f;
                _pinPointer=TryStrikePointer(out _lastPointer);
                _nextAimPreview=_nextCombatHudUpdate=0f;
                BattleAudio.Equip();
                PulseController(.34f,.18f,.04f);
                return false;
            }
            return true;
        }

        private void PreviewRelic(WeaponBalance.Profile p)
        {
            SelectStrikeFocus(p);
            _lastCursor=_cursor;
            _aimBlocked=!PlanRelic(p,_cursor);
            _active.Aim(_cast.Angle,p.Type,_cast.Heading);
            if (_aimBlocked) { ShowBlockedAim(_cast.End); return; }
            if (_trajectory) _trajectory.positionCount=0;
            if (_blastPreview) _blastPreview.enabled=false;
            bool glove=p.Type==WeaponType.GravityGlove;
            bool support=TrickSupport(p.Type);
            foreach (var hit in _castHits)
                if (hit.Unit.Team==_active.Team && !support) _friendlyAim=true;
            if (p.Type==WeaponType.FireFlask)
                foreach (var f in _fighters)
                    if (f && !f.Removed && f.Team==_active.Team &&
                        (f.transform.position-_cast.End).sqrMagnitude<p.radius*p.radius) _friendlyAim=true;
            var color=_friendlyAim ? new Color(1f,.29f,.19f,.96f) : support ? new Color(.26f,1f,.55f) :
                p.Type==WeaponType.Prism ? new Color(1f,.56f,1f) : new Color(.35f,.97f,1f);
            _aimMarker.gameObject.SetActive(true);
            _aimMarker.color=color;
            _aimMarker.transform.position=glove && !_grab ? _cast.Unit.transform.position : _cast.End;
            FaceAimMarker();
            if (!_trajectoryMaterial || !PreviewVisible) return;
            if (p.Trick) { PreviewTrick(p,color); return; }
            var lane=_active.Lane;
            LineRenderer Line(int count,float size=.0042f,bool loop=false)
            {
                var line=Beam(_guides,_guideCount++,count,color,size);
                line.loop=loop;
                return line;
            }
            void Segment(Vector3 a,Vector3 b)
            {
                var line=Line(2,.0035f);
                line.SetPosition(0,a);
                line.SetPosition(1,b);
            }

            var end=_cast.End;
            if (_cast.Points>1)
            {
                var path=Line(_cast.Points);
                for (int i=0;i<_cast.Points;i++) path.SetPosition(i,_castPath[i]);
                if (glove) Segment(_cast.Origin,_cast.Unit.transform.position);
            }
            else if (!support && p.Type!=WeaponType.Feather) Segment(_cast.Origin,end);

            if (p.Type==WeaponType.Gust)
            {
                var path=Line(13,.003f);
                var axis=Vector3.Cross(_cast.Heading,lane.Normal);
                var v=(end-_cast.Origin).normalized*p.range;
                for (int j=0;j<=12;j++)
                {
                    var q=_cast.Origin+Quaternion.AngleAxis(-30f+5f*j,axis)*v;
                    path.SetPosition(j,q);
                    if (j==0 || j==12) Segment(_cast.Origin,q);
                }
            }
            else if (p.Type==WeaponType.Barricade)
            {
                var path=Line(4,.005f,true);
                for (int i=0;i<4;i++) path.SetPosition(i,end+_cast.Rotation*new Vector3(
                    (i<2 ? -1 : 1)*WallSize.x*.5f,(i==0 || i==3 ? -1 : 1)*WallSize.y*.5f,0));
            }
            else if (p.Type==WeaponType.Feather && lane.SideView)
            {
                foreach (int side in Sides)
                {
                    var point=end+lane.Tangent*(p.radius*side);
                    point.y=_waterY;
                    Segment(point,point+Vector3.up*(BattleLane.SideCeiling+.18f));
                }
            }
            else if (p.radius>0 && !glove && p.Type!=WeaponType.Drill)
            {
                DrawRadius(Line(38,.0038f,true),end,p.radius);
                if (p.Type==WeaponType.Mine) DrawRadius(Line(28,.0025f,true),end,.20f);
            }
            foreach (var h in _castHits)
            {
                if (_guideCount>=_guides.Length) break;
                DrawRadius(Line(16,.0036f,true),h.Unit.transform.position,.063f);
            }
        }

        private static readonly int[] Sides={-1,1};

        private void CastRelic(WeaponBalance.Profile p)
        {
            var type=p.Type;
            var start=_active.transform.position;
            var end=_cast.End;
            var unit=_cast.Unit;
            var icon=CatArmory.Launcher(type);
            _grab=null;
            _lastImpact=end;
            if (p.Trick)
            {
                _gateEntry=null;
                BeginTrick(p);
                return;
            }
            BattleAudio.Relic(start,end,type);
            if (HumanTurn) PulseController(.68f,.27f,.09f);
            switch (type)
            {
                case WeaponType.Portal:
                case WeaponType.Exchange:
                    ShotFlash.Show(CatArmory.Effect(type),start,.24f,.46f,Payload.Vortex);
                    var oldLane=_active.Lane;
                    _active.Warp(type==WeaponType.Portal ? _cast.Ground : unit.Lane,end);
                    if (type==WeaponType.Exchange) unit.Warp(oldLane,start);
                    Physics.SyncTransforms();
                    if (_desktop && _zoom>1f) FocusDesktopFighter();
                    ShotFlash.Show(CatArmory.Effect(type,true),end,.22f,.46f,Payload.Echo);
                    break;
                case WeaponType.Lantern:
                    ShotFlash.Show(icon,end,.26f,.48f);
                    foreach (var h in _castHits)
                    {
                        h.Unit.Cleanse();
                        if (h.Damage<0) TallyHealing(h.Unit.Heal(-h.Damage));
                        ShotFlash.Show(CombatIcons.Get(CombatMark.Heal),h.Unit.transform.position,.13f,.46f,Payload.Lift);
                    }
                    break;
                case WeaponType.Aegis:
                    unit.Protect(32);
                    ShotFlash.Show(CatArmory.Effect(type),end,.207f,.50f);
                    break;
                case WeaponType.Doll:
                    _active.ReceiveHit(10,CombatIcons.Damage(p),true);
                    ShotFlash.Show(icon,end,.22f,.38f,Payload.Vortex);
                    break;
                case WeaponType.Jetpack:
                    ShotFlash.Show("effects/smoke_cloud",start,.26f,.52f);
                    _active.Hurl(_cast.Velocity);
                    break;
                case WeaponType.GravityGlove:
                    LightningLink(start,unit.transform.position);
                    ShotFlash.Show(icon,unit.transform.position,.16f,.34f,Payload.Lift);
                    break;
                case WeaponType.Harpoon:
                case WeaponType.PhaseRay:
                case WeaponType.Prism:
                    BeamDischarge(type);
                    break;
                case WeaponType.Gust:
                    ShotFlash.Show(CombatIcons.Burst(Payload.Vortex),_cast.Origin,.18f,.28f,Payload.Vortex);
                    for (int i=1;i<=4;i++) ShotFlash.Show(CombatIcons.Burst(Payload.Ring),
                        Vector3.Lerp(_cast.Origin,end,i*.2f),.085f*i,.13f+i*.052f);
                    break;
                case WeaponType.Drill:
                case WeaponType.Maul:
                    int cuts=type==WeaponType.Maul ? 1 : Mathf.Max(1,Mathf.CeilToInt((end-_cast.Origin).magnitude/.085f));
                    for (int i=1;i<=cuts;i++)
                    {
                        var point=Vector3.Lerp(_cast.Origin,end,i/(float)cuts);
                        _cover.ApplyBlast(point,p.radius,72f);
                        foreach (var lane in _surfaces) if (lane) lane.MarkGroundBlast(point,p.radius);
                        ShotFlash.Show("effects/debris",point,type==WeaponType.Maul ? .36f : .115f,.15f+i*.027f);
                    }
                    RecheckSupport();
                    break;
                case WeaponType.Barricade:
                    _cover.BuildWall(_cast.Ground,icon,end,_cast.Rotation,WallSize);
                    Physics.SyncTransforms();
                    ShotFlash.Show("effects/debris",end,.2f,.25f);
                    break;
                case WeaponType.Mine:
                case WeaponType.FireFlask:
                    PlaceField(p,end);
                    break;
                case WeaponType.SoulBell:
                    LightningLink(end,start);
                    ShotFlash.Show(CombatIcons.Get(CombatMark.Bloom),start,.17f,.44f,Payload.Lift);
                    break;
                default:
                    ShotFlash.Show(icon,end,.22f,.39f,type==WeaponType.Feather ? Payload.Lift : Payload.Echo);
                    break;
            }
            if (type!=WeaponType.Lantern)
            {
                foreach (var h in _castHits)
                {
                    var target=h.Unit;
                    var point=target.transform.position;
                    int before=target.Health;
                    if (type==WeaponType.Maul && target.Frozen)
                    {
                        target.Cleanse();
                        ShotFlash.Show(RoomBattleArt.GetResourceSprite("WeaponsPack/effects/ice_shards"),point,.245f,.34f,Payload.Frost);
                    }
                    if (h.Damage>0) target.ReceiveHit(h.Damage,CombatIcons.Damage(p));
                    if (type==WeaponType.SoulBell && before>target.Health)
                        TallyHealing(_active.Heal(Mathf.Min(20,before-target.Health)));
                    if (type==WeaponType.Hourglass && target.Health>0) target.Freeze();
                    if (h.Impulse!=Vector3.zero) target.Hurl(h.Impulse);
                    ShotFlash.Show(CombatIcons.Get(CombatMark.Spark),point,.15f,.23f);
                }
            }
            FinishAction();
        }

        private void BeamDischarge(WeaponType type)
        {
            if (!_trajectoryMaterial || _tracerCount+2>_tracers.Length) return;
            bool hook=type==WeaponType.Harpoon;
            var color=hook ? new Color(.81f,.5f,.22f) : type==WeaponType.Prism ?
                new Color(.79f,.25f,1f) : new Color(.15f,.87f,.98f);
            for (int pass=0;pass<2;pass++)
            {
                var line=Beam(_tracers,_tracerCount++,_cast.Points,pass==0 ? color : Color.white,
                    pass==0 ? hook ? .011f : .023f : hook ? .002f : .0065f);
                _tracerEnds[_tracerCount-1]=Time.time+(pass==0 ? .25f : .185f);
                for (int i=0;i<_cast.Points;i++) line.SetPosition(i,_castPath[i]);
            }
            for (int i=1;i<_cast.Points;i++)
                ShotFlash.Show(CombatIcons.Get(CombatMark.Spark),_castPath[i],.14f,.22f);
        }

        private sealed class Field
        {
            public WeaponBalance.Profile Profile;
            public BattleFighter Owner;
            public SpriteRenderer Marker, Exit;
            public Vector3 Other;
            public LineRenderer Edge;
            public TextMesh Caption;
            public BattleLane OtherGround;
            public SpriteRenderer[] Flames;
            public BattleLane Ground;
            public bool Refresh;
            public Collider Support;
            public float EmberAt, DetonateAt;
            public int LastTurn, Expire;
            public float ArmedAt;
            public readonly HashSet<BattleFighter> Hit=new();
        }

        private readonly List<Field> _fields=new();
        private static Sprite _flame;
        private BattleFighter _fieldOwner;

        private void PlaceField(WeaponBalance.Profile p,Vector3 position)
        {
            bool mine=p.Type==WeaponType.Mine;
            var sprite=new GameObject(p.name).AddComponent<SpriteRenderer>();
            sprite.transform.SetParent(transform,false);
            sprite.transform.position=position;
            sprite.sortingOrder=5;
            sprite.enabled=mine;
            if (mine) sprite.sprite=CatArmory.Effect(p.Type);
            Physics.Raycast(position,Vector3.down,out var support,.105f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if (_trajectoryMaterial)
            {
                var edge=new GameObject("Область действия").AddComponent<LineRenderer>();
                edge.transform.SetParent(sprite.transform,false);
                edge.sharedMaterial=_trajectoryMaterial;
                edge.useWorldSpace=true;
                edge.loop=true;
                edge.positionCount=32;
                edge.startWidth=edge.endWidth=.004f;
                edge.startColor=edge.endColor=mine ? new Color(1f,.33f,.21f,.54f) : new Color(1f,.59f,.14f,.72f);
                DrawRadius(edge,position,mine ? .2f : p.radius);
            }
            var field=new Field {
                Profile=p, Owner=_active, Marker=sprite, Support=support.collider, Ground=_cast.Ground,
                Expire=_turnCount+(mine ? 4 : 1), ArmedAt=Time.time+(mine ? .85f : .07f)
            };
            _fields.Add(field);
            if (mine)
            {
                sprite.transform.localScale=Vector3.one*.095f;
                RoomBattleArt.FaceCamera(sprite.transform,Vector3.up);
            }
            if (!mine)
            {
                ShotFlash.Show(CatArmory.Effect(p.Type),position+Vector3.up*.067f,.136f,.23f,Payload.Pulse);
                field.Flames=new SpriteRenderer[7];
                field.Refresh=true;
                ShotFlash.Show("effects/explosion_small",position,.35f,.31f);
                ReactFields(position,p.radius,Payload.Classic);
            }
            else foreach (var other in _fields)
                if (other.Profile.Type==WeaponType.FireFlask && _turnCount<=other.Expire &&
                    (other.Marker.transform.position-position).sqrMagnitude<other.Profile.radius*other.Profile.radius &&
                    OpenLine(position,other.Marker.transform.position))
                    field.DetonateAt=Time.time+.22f;
        }

        // Только помечаем соседние мины. Каждый следующий взрыв проходит отдельно, без рекурсии.
        private void ReactFields(Vector3 point,float radius,Payload payload)
        {
            if (payload is Payload.Bloom or Payload.Vortex) return;
            foreach (var field in _fields)
            {
                bool frost=payload==Payload.Frost;
                if (field.Profile.Trick || _turnCount>field.Expire || field.DetonateAt>0 ||
                    frost!=(field.Profile.Type==WeaponType.FireFlask)) continue;
                var center=field.Marker.transform.position;
                if ((center-point).sqrMagnitude>radius*radius || !OpenLine(point,center)) continue;
                if (frost)
                {
                    field.Expire=_turnCount-1;
                    ShotFlash.Show(RoomBattleArt.GetResourceSprite("WeaponsPack/effects/ice_shards"),center,.29f,.38f,Payload.Frost);
                }
                else field.DetonateAt=Time.time+.14f;
            }
        }

        private void DetonateMine(int index,Field field,Vector3 point)
        {
            _fields.RemoveAt(index);
            Destroy(field.Marker.gameObject);
            var p=field.Profile;
            BattleAudio.Explosion(point,WeaponType.Grenade);
            ShotFlash.Show("effects/explosion_medium",point,p.radius*1.35f,.34f);
            _fieldOwner=field.Owner;
            try { ApplyWeaponBlast(point,p.radius,p.damage,profile:p); }
            finally { _fieldOwner=null; }
            if (_phase==Phase.Settling) WaitForRest();
        }

        private void DrawFire(Field field,Vector3 point)
        {
            if (!_flame)
            {
                var tex=Resources.Load<Texture2D>("WeaponsPack/effects/fire_trail");
                if (!tex) return;
                _flame=Sprite.Create(tex,new Rect(tex.width*.25f,tex.height*.37f,tex.width*.482f,tex.height*.31f),
                    new Vector2(.5f,.19f),tex.width*.482f,0,SpriteMeshType.FullRect);
            }
            var lane=field.Ground;
            if (!lane) return;
            for (int i=0;i<field.Flames.Length;i++)
            {
                var fire=field.Flames[i];
                if (!fire)
                {
                    field.Flames[i]=fire=new GameObject("Пламя").AddComponent<SpriteRenderer>();
                    fire.transform.SetParent(field.Marker.transform,false);
                    fire.sprite=_flame;
                    fire.flipX=i%2==0;
                    fire.sortingOrder=2;
                }
                // Перепроверяем опору только после разрушения рельефа или при установке.
                if (field.Refresh)
                {
                    Vector3 offset=lane.SideView ? lane.Tangent*((i-3)*.276f) :
                        i==0 ? Vector3.zero : Quaternion.AngleAxis(i*60f,lane.Normal)*lane.Tangent*.61f;
                    var probe=point+offset*field.Profile.radius;
                    fire.enabled=_active.FindLanding(probe,out var surface,out var standing,false) &&
                        Mathf.Abs(standing.y-probe.y)<.146f;
                    if (fire.enabled) fire.transform.position=standing-surface.Normal*(BattleFighter.StandingHeight-.006f);
                }
                if (!fire.enabled) continue;
                float flicker=Mathf.Sin(Time.time*11f+i*4.2f)*Mathf.Sin(Time.time*5.7f+i);
                fire.transform.localScale=new Vector3(.128f-.014f*flicker,.131f+.051f*flicker,1);
                fire.color=new Color(1f,.91f+.08f*flicker,.84f,.88f);
                RoomBattleArt.FaceCamera(fire.transform,Vector3.up);
            }
            field.Refresh=false;
        }

        private void TickFields()
        {
            for (int i=_fields.Count-1;i>=0;i--)
            {
                var field=_fields[i];
                var p=field.Profile;
                var sprite=field.Marker;
                var point=sprite.transform.position;
                if (p.Trick)
                {
                    if (!TickTrickField(field,point))
                    {
                        Destroy(sprite.gameObject);
                        _fields.RemoveAt(i);
                    }
                    continue;
                }
                if (_turnCount>field.Expire || point.y<=_waterY ||
                    field.DetonateAt<=0 && (!field.Support || !field.Support.enabled || !field.Support.gameObject.activeInHierarchy) &&
                    !ReanchorField(field,point))
                {
                    Destroy(sprite.gameObject);
                    _fields.RemoveAt(i);
                    continue;
                }
                bool mine=p.Type==WeaponType.Mine;
                if (mine)
                {
                    RoomBattleArt.FaceCamera(sprite.transform,Vector3.up);
                    float glow=.5f+.5f*Mathf.Sin(Time.time*5f);
                    sprite.color=new Color(1f,1f-.35f*glow,1f-.35f*glow);
                }
                else DrawFire(field,point);
                if (!mine && Time.time>=field.EmberAt)
                {
                    field.EmberAt=Time.time+.17f;
                    var tangent=_active.Lane.Tangent;
                    var flame=CombatIcons.Get(CombatMark.Spark);
                    ShotFlash.Show(flame,point+tangent*(Mathf.Sin(Time.time*11f)*p.radius*.82f),.10f,.35f,Payload.Lift);
                }
                if (_phase is not (Phase.Control or Phase.Action or Phase.Settling)) continue;
                if (field.DetonateAt>0)
                {
                    sprite.color=Color.red;
                    if (Time.time>=field.DetonateAt) DetonateMine(i,field,point);
                    continue;
                }
                if (Time.time<field.ArmedAt) continue;
                if (field.LastTurn!=_turnCount) { field.Hit.Clear(); field.LastTurn=_turnCount; }
                float range=mine ? .20f : p.radius;
                foreach (var target in _fighters)
                {
                    if (!target || target.Removed || target.Health<=0 || field.Hit.Contains(target)) continue;
                    var delta=target.transform.position-point;
                    if (delta.sqrMagnitude>range*range || !OpenLine(point,target.transform.position)) continue;
                    if (mine) { DetonateMine(i,field,point); break; }
                    _fieldOwner=field.Owner;
                    try
                    {
                        field.Hit.Add(target);
                        if (target.Frozen) target.Cleanse();
                        target.ReceiveHit(p.damage,CombatIcons.Damage(p));
                        ShotFlash.Show(CombatIcons.Get(CombatMark.Pulse),target.transform.position,.16f,.3f,Payload.Lift);
                    }
                    finally { _fieldOwner=null; }
                }
            }
        }

        private static bool ReanchorField(Field field,Vector3 point)
        {
            if (!Physics.Raycast(point,Vector3.down,out var support,.105f,Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) || support.collider.GetComponentInParent<BattleFighter>()) return false;
            field.Support=support.collider;
            return true;
        }

        private void ClearFields()
        {
            foreach (var field in _fields) if (field.Marker) Destroy(field.Marker.gameObject);
            _fields.Clear();
            _fieldOwner=_grab=null;
            _gateEntry=null;
            _castHits.Clear();
            _cast=default;
        }
    }
}
