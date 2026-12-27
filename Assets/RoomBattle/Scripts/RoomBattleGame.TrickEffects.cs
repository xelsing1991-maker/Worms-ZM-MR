using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        // Пять летящих бомб и жерло вулкана покрывают самый большой залп.
        private readonly SpriteRenderer[] _trickActors=new SpriteRenderer[6];
        private readonly Dictionary<BattleFighter,int> _trickDamage=new();
        private Coroutine _trick;

        private SpriteRenderer Actor(int slot,Sprite sprite,Vector3 position,float size)
        {
            var art=_trickActors[slot];
            if (!art)
            {
                art=_trickActors[slot]=new GameObject("Снаряд").AddComponent<SpriteRenderer>();
                art.transform.SetParent(transform,false);
                art.sortingOrder=8;
            }
            art.enabled=true;
            art.sortingOrder=8;
            art.sprite=sprite;
            art.color=Color.white;
            art.flipX=false;
            art.transform.position=position;
            art.transform.localScale=Vector3.one*size;
            RoomBattleArt.FaceCamera(art.transform,Vector3.up);
            return art;
        }

        private void CancelTrick()
        {
            if (_trick!=null) StopCoroutine(_trick);
            _trick=null;
            foreach (var actor in _trickActors) if (actor) actor.enabled=false;
            _trickDamage.Clear();
        }

        private void BeginTrick(WeaponBalance.Profile p)
        {
            CancelTrick();
            if (HumanTurn) PulseController(.63f,.28f,.077f);
            if (p.Type is WeaponType.Claws or WeaponType.Rewind or WeaponType.BoxBridge or WeaponType.IceWall)
                _retreatUntil=-1f;
            SetStatus(p.name,false);
            BattleAudio.Trick(_active.transform.position,p.Type);
            _trick=StartCoroutine(DoTrick(p));
        }

        private IEnumerator DoTrick(WeaponBalance.Profile p)
        {
            yield return null;
            while (Time.timeScale<=0f) yield return null;
            var point=_cast.End;
            var type=p.Type;
            var icon=CatArmory.Effect(type);
            switch (type)
            {
                case WeaponType.Yarn:
                case WeaponType.ClockMouse:
                    yield return RunToy(p,icon);
                    break;
                case WeaponType.Toaster:
                case WeaponType.Volcano:
                case WeaponType.SkipFish:
                    yield return ThrowArcs(p,icon);
                    break;
                case WeaponType.Claws:
                    yield return ClawRush(p);
                    break;
                case WeaponType.GiantPaw:
                    yield return PawStrike(p,icon);
                    break;
                case WeaponType.RedDot:
                    yield return LureCats(p);
                    break;
                case WeaponType.BoxBridge:
                case WeaponType.IceWall:
                    for (int i=0;i<_blocks;i++)
                    {
                        bool ice=type==WeaponType.IceWall;
                        int k=ice ? (i+1)%3 : i;
                        _cover.BuildWall(_cast.Ground,icon,_blockCenter[k],_cast.Rotation,_blockSize[k],ice ? 36 : 22);
                        ShotFlash.Show(CombatIcons.Get(ice ? CombatMark.Frost : CombatMark.Spark),
                            _blockCenter[k],.15f,.23f);
                        BattleAudio.Trick(_blockCenter[k],type,true);
                        yield return new WaitForSeconds(.083f);
                    }
                    Physics.SyncTransforms();
                    if (type==WeaponType.BoxBridge && retreatSeconds>0f) _retreatUntil=Time.time+retreatSeconds;
                    break;
                case WeaponType.GravityWell:
                    yield return Collapse(p,icon);
                    break;
                case WeaponType.Surf:
                    yield return BreakerWave(p,icon);
                    break;
                case WeaponType.Sunbeam:
                    yield return SolarPulses(p);
                    break;
                case WeaponType.Quake:
                    yield return Tremors(p,icon);
                    break;
                case WeaponType.ArcFence:
                case WeaponType.Nova:
                case WeaponType.Waygates:
                    PlaceTrickField(p);
                    break;
                case WeaponType.Rewind:
                case WeaponType.Catnip:
                case WeaponType.NineLives:
                    var f=_cast.Unit;
                    if (!Ready(f)) break;
                    if (type==WeaponType.Rewind)
                    {
                        ShotFlash.Show(icon,point,.18f,.39f,Payload.Vortex);
                        point=_cast.Other;
                        f.Warp(_cast.Ground,point);
                        TallyHealing(f.Heal(f.Recoverable));
                        Physics.SyncTransforms();
                        if (f==_active && _desktop && _zoom>1f) FocusDesktopFighter();
                    }
                    else if (type==WeaponType.Catnip) TallyHealing(f.GiveMint());
                    else f.GiveLife();
                    BattleAudio.Trick(point,type,true);
                    ShotFlash.Show(icon,point,.177f,.55f,Payload.Lift);
                    break;
            }
            _trick=null;
            CancelTrick();
            FinishAction();
        }

        private IEnumerator RunToy(WeaponBalance.Profile p,Sprite icon)
        {
            bool mouse=p.Type==WeaponType.ClockMouse;
            var route=_routes[0];
            float time=0f;
            int touched=0;
            var actor=Actor(0,icon,route.Points[0],.094f);
            while (time<(route.Count-1)*route.Spacing)
            {
                yield return null;
                if (Time.deltaTime<=0f) continue;
                time+=Time.deltaTime;
                float index=time/route.Spacing;
                int at=Mathf.Min(route.Count-2,(int)index);
                var center=Vector3.Lerp(route.Points[at],route.Points[at+1],index-at);
                actor.transform.position=center;
                RoomBattleArt.FaceCamera(actor.transform,Vector3.up);
                float facing=Mathf.Sign(Vector3.Dot(actor.transform.right,_cast.Heading));
                if (mouse)
                {
                    actor.flipX=facing<0f;
                    actor.transform.position+=Vector3.up*(Mathf.Abs(Mathf.Sin(time*34f))*.013f);
                }
                else
                {
                    actor.transform.Rotate(Vector3.forward,-facing*index*52f);
                    while (touched<_castHits.Count)
                    {
                        var hit=_castHits[touched];
                        if (!Ready(hit.Unit)) { touched++; continue; }
                        if (Vector3.Dot(hit.Unit.transform.position-center,_cast.Heading)>.079f) break;
                        touched++;
                        if ((hit.Unit.transform.position-center).sqrMagnitude>.16f*.16f) continue;
                        var mark=CombatIcons.Damage(p);
                        hit.Unit.ReceiveHit(hit.Damage,mark);
                        hit.Unit.ApplySlow(.43f,1,mark);
                        ShotFlash.Show(icon,center,.17f,.27f,Payload.Vortex);
                        BattleAudio.Trick(center,p.Type,true);
                    }
                }
            }
            _lastImpact=route.Last;
            if (mouse) TrickBurst(p,route.Last,p.damage);
        }

        private struct FlyingTrick
        {
            public Vector3 Position,Velocity;
            public int Steps,Skips;
            public bool Started,Done;
        }

        private readonly FlyingTrick[] _inAir=new FlyingTrick[5];

        private IEnumerator ThrowArcs(WeaponBalance.Profile p,Sprite icon)
        {
            bool lava=p.Type==WeaponType.Volcano;
            bool fish=p.Type==WeaponType.SkipFish;
            var sprite=lava ? CatArmory.Shot(FlightKind.Comet) : fish ? icon : CatArmory.Toast;
            if (lava)
            {
                var cone=Actor(5,icon,_cast.End+Vector3.up*.067f,.28f);
                cone.sortingOrder=3;
            }
            for (int i=0;i<_routeCount;i++)
            {
                var route=_routes[i];
                _inAir[i]=new FlyingTrick {Position=route.Points[0],Velocity=route.Velocity};
            }
            int remaining=_routeCount;
            float elapsed=0f;
            while (remaining>0)
            {
                yield return null;
                if (Time.deltaTime<=0f) continue;
                elapsed+=Time.deltaTime;
                for (int i=0;i<_routeCount;i++)
                {
                    var route=_routes[i];
                    float age=elapsed-route.Delay;
                    var flight=_inAir[i];
                    if (age<0f || flight.Done) continue;
                    if (!flight.Started)
                    {
                        flight.Started=true;
                        Actor(i,sprite,flight.Position,.1f);
                        if (i>0) BattleAudio.Trick(flight.Position,p.Type);
                    }
                    while (age>=(flight.Steps+1)*ArcStep)
                    {
                        int skips=flight.Skips;
                        bool impact=StepArc(p.Type,ref flight.Position,ref flight.Velocity,ref flight.Skips,out bool wet);
                        flight.Steps++;
                        if (skips!=flight.Skips)
                        {
                            ShotFlash.Splash(flight.Position,.14f);
                            BattleAudio.Trick(flight.Position,p.Type,true);
                        }
                        if (!impact && flight.Steps<route.Points.Length-1) continue;
                        if (wet) ShotFlash.Splash(flight.Position,.24f);
                        else TrickBurst(p,flight.Position,p.damage+flight.Skips*7,lava ? 54 : fish ? 0 : p.damage);
                        remaining--;
                        flight.Done=true;
                        break;
                    }
                    _inAir[i]=flight;
                    if (flight.Done) { _trickActors[i].enabled=false; continue; }
                    var pos=flight.Position+flight.Velocity*(age-flight.Steps*ArcStep);
                    var actor=Actor(i,sprite,pos,fish ? .122f : .092f);
                    var local=actor.transform.InverseTransformDirection(flight.Velocity);
                    float roll=fish || lava ? Mathf.Atan2(local.y,local.x)*Mathf.Rad2Deg-(fish ? 27f : 0f) :
                        age*(i==0 ? 491f : -387f);
                    actor.transform.Rotate(Vector3.forward,roll);
                }
            }
        }

        private void TrickBurst(WeaponBalance.Profile p,Vector3 point,int damage,int cap=0)
        {
            _lastImpact=point;
            BattleAudio.Trick(point,p.Type,true);
            if (HumanTurn) PulseController(.42f,Mathf.Clamp(damage*.006f,.1f,.45f),.055f);
            bool fish=p.Type==WeaponType.SkipFish;
            if (fish) ShotFlash.Splash(point,p.radius*1.52f);
            else ShotFlash.Show(p.Type==WeaponType.Sunbeam ? CatArmory.Effect(p.Type) : CombatIcons.Burst(Payload.Pulse),
                point,p.radius*1.46f,.28f,Payload.Pulse);
            ApplyWeaponBlast(point,p.radius,damage,cap>0 ? _trickDamage : null,cap,p);
        }
    }
}
