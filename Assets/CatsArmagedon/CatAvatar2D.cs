using UnityEngine;
using UnityEngine.Rendering;

namespace RoomBattle
{
    // Мир и баллистика работают в метрах. Всё внутри визуального узла размечено в пикселях каталога.
    internal sealed class CatAvatar2D : MonoBehaviour
    {
        internal const float Pixel = .00026f;
        static readonly Material[] Pages = new Material[4];
        static readonly Mesh[] Bodies = new Mesh[50];
        static readonly int Pose = Shader.PropertyToID("_Pose"), Face = Shader.PropertyToID("_Face");
        static readonly int Condition=Shader.PropertyToID("_Condition");
        MaterialPropertyBlock _props;
        MeshRenderer _body;
        SpriteRenderer _weapon, _paw, _cartridge;
        Transform _arm;
        BattleFighter _owner;
        int _index, _gun, _sign=1;
        WeaponType _equipped;
        float _phase, _gait, _recoil, _flinch, _joy, _squash, _fear, _draw, _angle, _turn;
        bool _victory, _defeated, _critical, _preview, _armed;
        Vector3 _heading;
        internal CatCatalog.Cat Cat => CatCatalog.Data.assets[_index];
        internal static int Skin(int index, WeaponType weapon) =>
            weapon>=WeaponType.Portal ? 0 :
            weapon>=WeaponType.CometPulse ? ((int)WeaponBalance.Get(weapon).flight-1)%10 :
            weapon==WeaponType.Rocket ? 0 : ((int)weapon-1)%10;
        static bool Handheld(WeaponType weapon) => weapon>=WeaponType.Portal || weapon is WeaponType.Grenade or
            WeaponType.ClusterGrenade or WeaponType.Banana || WeaponBalance.Get(weapon).placed;
        static bool Tool(WeaponType weapon) => weapon is WeaponType.PhaseRay or WeaponType.Prism or
            WeaponType.Harpoon or WeaponType.Gust or WeaponType.Drill;
        static Vector2 Barrel(WeaponType weapon) => Tool(weapon) ? new Vector2(220,48) :
            weapon>=WeaponType.Portal ? new Vector2(143,66) : Handheld(weapon) ? new Vector2(92,36) :
            CatCatalog.Data.weapons[Skin(0,weapon)].Barrel * WeaponScale(weapon);
        // Широкая модель держится впереди мордочки. Укороченный ствол компенсирует вынос лапы.
        static bool Wide(WeaponType weapon) => CatArmory.LongWeapon(weapon) ||
            weapon==WeaponType.SuperBanana || weapon>=WeaponType.CometPulse;
        static float WeaponScale(WeaponType weapon) => Wide(weapon) ? .76f :
            WeaponBalance.Get(weapon).placed ? .72f : 1f;

        // Одна и та же матрица хвата и поворота используется для прогноза, ИИ и фактического залпа.
        internal static Vector2 MuzzlePixels(int index, WeaponType weapon, float angle)
        {
            Vector2 barrel=Barrel(weapon);
            return Grip(index,weapon) + (Vector2)(Quaternion.Euler(0,0,angle)*barrel);
        }
        static Vector2 Grip(int index,WeaponType weapon)
        {
            var data=CatCatalog.Data;
            Vector2 grip=data.assets[index].Grip;
            if(Wide(weapon)) grip.x+=68;
            float barrel=Barrel(weapon).y;
            // Приподнимаем переднюю лапу под крупный снаряд, чтобы на горизонтали он не задевал опору.
            grip.y=Mathf.Max(grip.y,(WeaponBalance.Get(weapon).collisionRadius+.002f)/Pixel-barrel);
            return grip;
        }
        internal Vector3 Origin(Vector3 heading, float angle, WeaponType weapon)
        {
            var p=MuzzlePixels(_index,weapon,angle);
            return _owner.transform.position + _owner.Lane.Normal*(p.y*Pixel-BattleFighter.StandingHeight)+heading*(p.x*Pixel);
        }

        static Mesh Grid(int index)
        {
            if(Bodies[index]) return Bodies[index];
            var r=CatCatalog.Tile(index);
            const int n=32;
            var v=new Vector3[(n+1)*(n+1)];
            var uv=new Vector2[v.Length];
            var t=new int[n*n*6];
            for(int y=0,k=0;y<=n;y++) for(int x=0;x<=n;x++)
            {
                int i=y*(n+1)+x;
                v[i]=new Vector3(x*16-256,y*16-48);
                uv[i]=new Vector2(r.x+x*16,r.y+y*16)/CatCatalog.Page;
                if(x==n||y==n) continue;
                t[k++]=i; t[k++]=i+n+1; t[k++]=i+1;
                t[k++]=i+1; t[k++]=i+n+1; t[k++]=i+n+2;
            }
            var m=new Mesh {name="Cat "+index,vertices=v,uv=uv,triangles=t};
            m.bounds=new Bounds(new Vector3(0,208),new Vector3(600,600,5));
            m.UploadMeshData(true);
            return Bodies[index]=m;
        }

        internal static CatAvatar2D Create(Transform parent,int index,BattleFighter owner=null)
        {
            var go=new GameObject("Cat",typeof(SortingGroup));
            var a=go.AddComponent<CatAvatar2D>();
            a._props=new MaterialPropertyBlock();
            go.transform.SetParent(parent,false);
            go.GetComponent<SortingGroup>().sortingOrder=owner?4:8;
            a._owner=owner;
            a._preview=!owner;
            var body=new GameObject("Body",typeof(MeshFilter),typeof(MeshRenderer));
            body.transform.SetParent(go.transform,false);
            a._body=body.GetComponent<MeshRenderer>();
            a._body.shadowCastingMode=ShadowCastingMode.Off;
            a._body.receiveShadows=false;
            a._body.lightProbeUsage=LightProbeUsage.Off;
            a._body.reflectionProbeUsage=ReflectionProbeUsage.Off;
            a._arm=new GameObject("Grip").transform;
            a._arm.SetParent(go.transform,false);
            SpriteRenderer Layer(string label,int order)
            {
                var sr=new GameObject(label).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(a._arm,false);
                sr.sortingOrder=order;
                return sr;
            }
            a._weapon=Layer("Weapon",1);
            a._cartridge=Layer("Charge",2);
            a._cartridge.transform.SetParent(a._weapon.transform,false);
            a._cartridge.transform.localPosition=new Vector3(107,38,0);
            a._cartridge.transform.localScale=Vector3.one*101f;
            a._paw=Layer("Paw",3);
            a.Dress(index);
            a.ClearAimPose();
            return a;
        }

        void Dress(int index)
        {
            _index=index;
            _phase=index*1.873f;
            int page=index/16;
            if(!Pages[page]) Pages[page]=new Material(Resources.Load<Shader>("Cats/Stage")) {
                mainTexture=CatCatalog.Image(index).texture,enableInstancing=true };
            _body.sharedMaterial=Pages[page];
            _body.GetComponent<MeshFilter>().sharedMesh=Grid(index);
            _arm.localPosition=Cat.Grip;
            _paw.sprite=CatCatalog.Image(50+index);
        }

        internal void Preview(int index,float height,bool right,float angle,WeaponType weapon=WeaponType.Rocket)
        {
            if(_index!=index) Dress(index);
            _sign=right?1:-1;
            transform.localScale=new Vector3(_sign,1,1)*(height/436f);
            Aim(angle,weapon,Vector3.zero);
            _draw=0;
        }
        void LateUpdate()
        {
            if(_preview) Animate(0,BattleFighter.Motion.Idle);
        }
        internal void Aim(float? angle,WeaponType weapon,Vector3 heading)
        {
            if(!angle.HasValue){ ClearAimPose(); return; }
            int skin=Skin(_index,weapon);
            if(!_armed || _gun!=skin || _equipped!=weapon)
            {
                _draw=1;
                _weapon.sprite=CatArmory.InPaws(weapon,skin);
                var p=WeaponBalance.Get(weapon);
                _cartridge.sprite=p.flight==FlightKind.Classic ? null :
                    p.flight==FlightKind.Salute ? CatArmory.Cataclysm(p.payload) : CatArmory.Charge(p.payload);
                _cartridge.enabled=_cartridge.sprite!=null;
                _equipped=weapon;
                _gun=skin;
                _arm.gameObject.SetActive(true);
            }
            _weapon.transform.localScale=Vector3.one*(Tool(weapon)?239f:weapon>=WeaponType.Portal?168f:Handheld(weapon)?116f:WeaponScale(weapon));
            _grip=Grip(_index,weapon);
            _angle=angle.Value;
            _heading=heading;
            _armed=true;
        }
        Vector2 _grip;
        internal void ClearAimPose(){ _armed=false; if(_recoil<=0) _arm.gameObject.SetActive(false); }
        internal void Flinch(bool critical){ _flinch=1; _critical=critical; }
        internal void React(bool victory){ _victory=victory; _fear=victory?0:1; }
        internal void Defeat(){ _defeated=true; ClearAimPose(); }
        internal void Cheer()=>_joy=.85f;
        internal void PrepareJump()=>_squash=.16f;
        internal void Land()=>_squash=.23f;
        private float _kick, _recovery;
        internal void Recoil()
        {
            var p=WeaponBalance.Get(_equipped);
            (_kick,_recovery)=_equipped switch {
                WeaponType.HeavyRocket=>(1.46f,3.8f),
                WeaponType.Shotgun or WeaponType.SawedOff=>(1.28f,4.6f),
                WeaponType.Sniper=>(1.08f,4f),
                WeaponType.Revolver=>(.94f,6.6f),
                WeaponType.AssaultRifle=>(.43f,13.8f),
                WeaponType.Minigun=>(.36f,18f),
                WeaponType.SubmachineGun=>(.31f,16f),
                WeaponType.Crossbow=>(.3f,4.7f),
                WeaponType.SlimeGun=>(.55f,5.1f),
                WeaponType.Maul=>(-1.46f,3.1f),
                WeaponType.Reaper=>(-1.16f,3.4f),
                WeaponType.Claws=>(-.94f,2.4f),
                WeaponType.Quake or WeaponType.GiantPaw=>(-1.08f,2.6f),
                WeaponType.SoulBell=>(-.38f,1.95f),
                WeaponType.Hourglass or WeaponType.Rewind=>(-.37f,2.25f),
                WeaponType.GravityWell or WeaponType.Nova=>(-.35f,1.82f),
                WeaponType.SkipFish or WeaponType.Yarn or WeaponType.FireFlask=>(-.78f,3.8f),
                WeaponType.Toaster=>(.65f,3.4f),
                WeaponType.Harpoon=>(1.04f,3.7f),
                WeaponType.PhaseRay or WeaponType.Prism=>(.41f,4f),
                WeaponType.Drill or WeaponType.Gust=>(.82f,2.8f),
                _ when Handheld(_equipped)=>(-.68f,4.8f),
                _ when p.flight==FlightKind.Salute=>(-.88f,1.94f),
                _ when p.Targeted=>(-.52f,2.4f),
                _ when p.flight==FlightKind.Spring=>(1.2f,7f),
                _ when p.flight==FlightKind.Bubble=>(.26f,3.8f),
                _ when p.flight==FlightKind.Snow=>(1.34f,4.2f),
                _ when p.flight==FlightKind.Falcon=>(1.1f,6.6f),
                _ => (.85f,5.3f)
            };
            _recoil=1;
            _draw=0;
            _armed=false;
            _arm.gameObject.SetActive(true);
        }

        // Жест начинается после спуска. Пока игрок наводится, ось оружия
        // и точка вылета остаются неподвижны относительно лапы.
        float FollowThrough(float kick,float arc)
        {
            if (_recoil<=0) return 0f;
            float t=1f-_recoil;
            return _equipped switch {
                WeaponType.Maul or WeaponType.Quake or WeaponType.GiantPaw =>
                    -52f*_recoil+23f*arc,
                WeaponType.Reaper => arc*(84f-163f*t),
                WeaponType.Claws => 38f*arc*Mathf.Sin(6f*Mathf.PI*t),
                WeaponType.SoulBell => 34f*_recoil*Mathf.Sin(5f*Mathf.PI*t),
                WeaponType.Hourglass => 180f*Mathf.SmoothStep(0f,1f,t),
                WeaponType.Rewind => -360f*Mathf.SmoothStep(0f,1f,t),
                WeaponType.GravityWell => 260f*t*t,
                WeaponType.SkipFish or WeaponType.Yarn or WeaponType.FireFlask
                    or WeaponType.Grenade or WeaponType.Banana or WeaponType.ClusterGrenade =>
                    44f*_recoil-28f*arc,
                WeaponType.Drill => 5f*_recoil*Mathf.Sin(14f*Mathf.PI*t),
                _ when _equipped>=WeaponType.SalutePulse && _equipped<=WeaponType.SaluteBloom =>
                    40f*arc,
                _ => kick<0 ? 24f*arc : 9f*kick
            };
        }

        internal void Animate(float movement,BattleFighter.Motion state)
        {
            float dt=_preview?Time.unscaledDeltaTime:Time.deltaTime;
            float t=(_preview?Time.unscaledTime:Time.time)+_phase;
            float wag=Mathf.Sin(t*(2.5f+_index%4*.3f));
            float low=!_preview && _owner.Health*4<=_owner.MaxHealth?1:0;
            bool midair=state is BattleFighter.Motion.Jumping or BattleFighter.Motion.Falling;
            bool knocked=state is BattleFighter.Motion.Knockback or BattleFighter.Motion.Bouncing;
            bool stunned=state is BattleFighter.Motion.Recovering or BattleFighter.Motion.Sliding;
            bool aim=_armed || _recoil>0;
            Quaternion handRotation=Quaternion.identity;
            float kick=_recoil*_kick;
            float arc=_recoil>0 ? Mathf.Sin(_recoil*Mathf.PI) : 0f;
            if(!_preview)
            {
                var up=_owner.Lane.Normal;
                var camera=RoomBattleArt.View;
                var heading=aim?_heading:_owner.Facing;
                Vector3 right=camera?Vector3.Cross(up,camera.transform.forward):_owner.Lane.Tangent;
                right=right.sqrMagnitude<.001f?_owner.Lane.Tangent:right.normalized;
                int sign=Vector3.Dot(heading,right)<0?-1:1;
                if(sign!=_sign){ _turn=1; _sign=sign; }
                var foot=_owner.transform.position-up*BattleFighter.StandingHeight;
                transform.SetPositionAndRotation(foot,Quaternion.LookRotation(Vector3.Cross(right,up),up));
                transform.localScale=new Vector3(sign,1,1)*Pixel;
                if(aim)
                {
                    Vector2 grip=_grip;
                    _arm.position=foot+Pixel*(heading*grip.x+up*grip.y);
                    // Плоскость ствола совпадает с вертикальной плоскостью выстрела даже на объёмной карте.
                    Vector3 localHeading=transform.InverseTransformVector(heading).normalized;
                    _weapon.transform.localRotation=Quaternion.LookRotation(Vector3.Cross(localHeading,Vector3.up),Vector3.up)
                        *Quaternion.Euler(0,0,_angle);
                    handRotation=_weapon.transform.localRotation;
                    _weapon.transform.localRotation=handRotation*Quaternion.Euler(0,0,FollowThrough(kick,arc));
                    _paw.transform.localRotation=Quaternion.identity;
                }
            }
            if(aim)
            {
                if(_preview) _weapon.transform.localRotation=Quaternion.Euler(0,0,_angle+wag*3);
                if (_equipped is not (WeaponType.Rewind or WeaponType.Hourglass or WeaponType.GravityWell))
                    handRotation=_weapon.transform.localRotation;
                _weapon.transform.localPosition=new Vector3(-38*kick, kick<0 ? 45*arc : 6*kick) +
                    (Handheld(_equipped)?handRotation*(Tool(_equipped)?new Vector3(106,25):
                            _equipped>=WeaponType.Portal ? new Vector3(66,52) : new Vector3(44,36)):Vector3.zero);
                _weapon.color=new Color(1,1,1,1-.6f*_draw);
                if(_cartridge.enabled)
                {
                    _cartridge.color=_weapon.color;
                    bool storm=_equipped>=WeaponType.SalutePulse && _equipped<=WeaponType.SaluteBloom;
                    _cartridge.transform.localScale=Vector3.one*(storm ? 124f+32f*arc+6f*wag : 101f);
                }
            }
            else if(_arm.gameObject.activeSelf) _arm.gameObject.SetActive(false);

            _gait+=dt*(8+movement*9);
            float stride=Mathf.Sin(_gait)*movement;
            float joy=_victory?1:_joy;
            float hop=Mathf.Abs(Mathf.Sin(t*(5+_index%3)))*joy;
            float blink=Mathf.Clamp01(1-Mathf.Abs(Mathf.Repeat(t,3.2f+.18f*(_index%5))-.18f)*12);
            float hit=_flinch*(_critical?1.6f:1);
            float twist=_defeated?-69:knocked?Mathf.Sin(t*14)*32:midair?(state==BattleFighter.Motion.Falling?-14:10):
                stunned?Mathf.Sin(t*17)*8:hit*16+kick*7-4*stride-4*low+hop*7-7*_fear;
            float stretch=.014f*wag-_squash-.07f*hit+(_defeated?-.36f:midair?.07f:0);
            var body=_body.transform;
            body.localPosition=new Vector3(-kick*16,hop*60+Mathf.Abs(stride)*8-(_preview||midair||knocked?0:14),0);
            body.localRotation=Quaternion.Euler(0,0,twist);
            body.localScale=new Vector3(1-stretch*.6f-_turn*.22f,1+stretch,1);
            _props.SetVector(Pose,new Vector4(midair?.82f:stride,wag,Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*4.3f)),6),_defeated?1:blink));
            float slope=0;
            if(_owner && !midair && !knocked)
                slope=Mathf.Clamp(-Vector3.Dot(_owner.FootNormal,transform.right)*_sign,-.28f,.28f);
            _props.SetVector(Face,new Vector4(4*Mathf.Sin(t*1.6f)+_fear*11,4*wag-10*low+5*hop,hit*.42f,slope));
            if (!_preview)
            {
                float ice=_owner.Frozen ? 1f : _owner.IsSlowed ? .46f : 0f;
                _props.SetVector(Condition,new Vector4(ice,_owner.Mint ? 1f : 0f,
                    _owner.Shield/32f,_owner.ExtraLife ? 1f : 0f));
            }
            _body.SetPropertyBlock(_props);
            _draw=Mathf.Max(0,_draw-dt*7);
            _recoil=Mathf.Max(0,_recoil-dt*_recovery);
            _flinch=Mathf.Max(0,_flinch-dt*3);
            _squash=Mathf.Max(0,_squash-dt*1.6f);
            _turn=Mathf.Max(0,_turn-dt*8);
            _joy=Mathf.Max(0,_joy-dt);
            _fear=Mathf.Max(0,_fear-dt*2);
        }
    }
}
