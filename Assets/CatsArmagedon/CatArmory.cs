using UnityEngine;

namespace RoomBattle
{
    // Атласы имеют разную сетку. Границы и дульные срезы размечены от верхнего края картинок.
    internal static class CatArmory
    {
        static readonly Sprite[] Launchers=new Sprite[16], Charges=new Sprite[12], Held=new Sprite[(int)WeaponType.SaluteBloom+1];
        static readonly Sprite[] Basics=new Sprite[17];
        static Texture2D _guns,_ammo,_relicSheet,_trickSheet;
        static readonly Sprite[] Relics=new Sprite[(int)WeaponType.Waygates-(int)WeaponType.Portal+1];
        // У каждого предмета свой видимый контур. Промежутки защищают от соседей на миниатюрах.
        static readonly Rect[] RelicBounds = {
            new(24,21,266,273),new(305,27,257,270),new(564,39,307,244),new(874,3,226,288),new(1117,3,281,298),
            new(20,304,258,268),new(305,304,259,269),new(579,303,255,269),new(857,304,253,269),new(1137,302,262,269),
            new(1,597,284,207),new(291,595,261,213),new(558,598,299,206),new(862,589,257,219),new(1131,575,268,248),
            new(0,848,296,235),new(301,828,248,283),new(563,844,277,248),new(851,832,269,256),new(1138,826,243,291)
        };

        static readonly Rect[] TrickBounds = {
            new(25,47,239,201),new(287,29,261,225),new(561,13,255,263),new(838,41,271,191),new(1125,57,265,195),
            new(13,313,249,225),new(288,311,239,227),new(559,343,273,173),new(853,309,261,225),new(1137,291,251,259),
            new(11,580,259,223),new(285,576,253,237),new(550,588,275,217),new(871,562,201,253),new(1107,592,289,207),
            new(11,850,259,249),new(287,858,247,235),new(569,850,237,259),new(830,842,279,259),new(1113,864,279,231)
        };

        static Texture2D _missiles,_stage,_cataclysms;
        static readonly Sprite[] StormArt=new Sprite[12];
        static readonly Rect[] StormBounds={
            new(51,5,257,347),new(383,11,317,343),new(801,5,205,349),new(1133,19,265,325),
            new(23,382,315,323),new(367,368,342,344),new(765,364,277,347),new(1093,369,338,309),
            new(19,725,327,351),new(413,727,257,349),new(733,755,347,293),new(1131,727,269,349)
        };

        internal static Sprite Cataclysm(Payload charge) => StormSprite((int)charge-1);
        static Sprite StormSprite(int id)
        {
            if (StormArt[id]) return StormArt[id];
            if (!_cataclysms) _cataclysms=Resources.Load<Texture2D>("Cats/Cataclysms");
            return StormArt[id]=CutAtlas(_cataclysms,StormBounds[id],1448f,1086f);
        }

        static readonly Sprite[] StageArt=new Sprite[16];
        static readonly Rect[] StageBounds={
            new(17,109,281,137),new(382,25,177,265),new(698,23,161,269),new(956,21,279,269),
            new(6,325,301,283),new(339,334,265,261),new(644,332,269,267),new(949,402,293,137),
            new(12,624,285,308),new(330,624,276,308),new(639,639,286,283),new(947,661,295,225),
            new(4,953,305,295),new(325,987,291,205),new(648,973,249,233),new(949,963,289,253)
        };

        // Предметы и вспышки в мире отделены от значков арсенала.
        internal static Sprite Effect(WeaponType type,bool exit=false)
        {
            if (type==WeaponType.Mine) return StormSprite(10);
            if (type==WeaponType.FireFlask) return StormSprite(11);
            int id=type switch {
                WeaponType.BoxBridge=>0, WeaponType.IceWall=>1, WeaponType.ArcFence=>2,
                WeaponType.Volcano=>3, WeaponType.Claws=>4, WeaponType.GravityWell=>5,
                WeaponType.Sunbeam=>6, WeaponType.Quake=>7,
                WeaponType.Waygates or WeaponType.Portal=>exit ? 9 : 8,
                WeaponType.RedDot=>10, WeaponType.Surf=>11, WeaponType.Aegis=>12,
                WeaponType.NineLives=>13, WeaponType.Catnip=>14, WeaponType.Rewind=>15,
                _=>-1
            };
            if (id<0) return Launcher(type);
            if (StageArt[id]) return StageArt[id];
            if (!_stage) _stage=Resources.Load<Texture2D>("Cats/StageEffects");
            return StageArt[id]=CutAtlas(_stage,StageBounds[id]);
        }
        static readonly Sprite[] Shots=new Sprite[16];
        static readonly Rect[] FlightBounds={
            new(31,81,257,173),new(382,43,173,249),new(666,55,213,235),new(944,71,283,181),
            new(45,342,229,273),new(350,364,245,229),new(640,376,269,195),new(977,370,223,217),
            new(39,669,237,235),new(324,653,277,249),new(650,667,259,229),new(967,657,257,257),
            new(41,979,231,231),new(370,951,191,271),new(634,957,289,269),new(969,971,251,241)
        };

        internal static Sprite Shot(FlightKind flight) => FlightSprite((int)flight-1);
        internal static Sprite Toast => FlightSprite(15);

        static Sprite FlightSprite(int id)
        {
            if (Shots[id]) return Shots[id];
            if (!_missiles) _missiles=Resources.Load<Texture2D>("Cats/Missiles");
            return Shots[id]=CutAtlas(_missiles,FlightBounds[id]);
        }

        static Sprite CutAtlas(Texture2D atlas,Rect r,float width=1254f,float height=1254f)
        {
            float sx=atlas.width/width,sy=atlas.height/height;
            r=new Rect(r.x*sx,(height-r.yMax)*sy,r.width*sx,r.height*sy);
            return Sprite.Create(atlas,r,Vector2.one*.5f,Mathf.Max(r.width,r.height),0,SpriteMeshType.FullRect);
        }

        static Sprite RelicSprite(WeaponType type)
        {
            int id=(int)type-(int)WeaponType.Portal;
            if (Relics[id]) return Relics[id];
            bool trick=type>=WeaponType.Yarn;
            ref var sheet=ref (trick ? ref _trickSheet : ref _relicSheet);
            if (!sheet) sheet=Resources.Load<Texture2D>(trick ? "Cats/Mischief" : "Cats/Relics");
            var r=trick ? TrickBounds[id-RelicBounds.Length] : RelicBounds[id];
            return Relics[id]=CutAtlas(sheet,r,1402f,1122f);
        }
        // Набор Sidearms нарисован на общей сетке 4×4. У связки бананов
        // собственная ячейка в Launchers. Все новые стволы смотрят вправо.
        static Texture2D _sidearms;
        static readonly Rect[] BasicBounds = {
            new(15,81,348,201),new(446,29,259,325),new(780,59,348,245),new(1160,70,361,201),
            new(8,450,362,238),new(396,443,352,233),new(778,493,361,203),new(1179,453,333,270),
            new(17,851,348,226),new(390,870,360,163),new(780,792,366,319),new(1169,797,352,325),
            new(9,1163,333,331),default,new(408,1176,333,334),new(803,1176,329,292),
            new(1205,1178,269,331)
        };
        static readonly Vector2[] BasicTips = {
            new(319.5f,172.5f),default,new(1089f,165f),new(1512f,162f),
            new(337.5f,556.5f),new(690f,553.5f),new(1129.5f,547.5f),new(1500f,537f),
            new(355.5f,907.5f),new(730.5f,927f),new(1135.5f,928.5f),new(1498.5f,952.5f)
        };
        internal static bool LongWeapon(WeaponType type) =>
            type==WeaponType.Rocket || type>=WeaponType.HeavyRocket && type<=WeaponType.SlimeGun;

        static readonly Vector2[] Exit = {
            new(373,112),new(746,111),new(1133,110),new(1528,110),
            new(360,391),new(727,370),new(1132,370),new(1520,371),
            new(364,633),new(748,640),new(1129,626),new(1501,631),
            new(357,884),new(756,882),new(1116,865),new(1515,889)
        };
        static Rect Cell(int i)
        {
            int col=i%4,row=i/4;
            int left=col*384;
            if(i==6) left-=5;
            if(i==5) return new Rect(left,512,373,256);
            return new Rect(left,1024-(row+1)*256,384,256);
        }
        static Texture2D Guns => _guns?_guns:_guns=Resources.Load<Texture2D>("Cats/Launchers");
        static int Index(WeaponType type)=>type==WeaponType.SuperBanana?15:(int)WeaponBalance.Get(type).flight-1;
        public static Sprite Launcher(WeaponType type)
        {
            if (type>=WeaponType.Portal) return RelicSprite(type);
            int i=Index(type);
            if(i<0)
            {
                int id=(int)type;
                if(Basics[id]) return Basics[id];
                if (!_sidearms) _sidearms=Resources.Load<Texture2D>(WeaponBalance.Get(type).icon);
                return Basics[id]=CutAtlas(_sidearms,BasicBounds[id],1536f,1536f);
            }
            if(!Launchers[i]) Launchers[i]=Sprite.Create(Guns,Cell(i),Vector2.one*.5f,384,0,SpriteMeshType.FullRect);
            return Launchers[i];
        }
        public static Sprite Charge(Payload effect)
        {
            if(effect==Payload.Classic) return null;
            int i=(int)effect-1;
            if(Charges[i]) return Charges[i];
            if(!_ammo) _ammo=Resources.Load<Texture2D>("Cats/Charges");
            int y=i<4?0:i<8?347:681;
            int end=i<4?347:i<8?681:1024;
            int x=i%4*384;
            if(i==6) x-=7;
            var rect=new Rect(x,1024-end,i==5?375:384,end-y);
            return Charges[i]=Sprite.Create(_ammo,rect,Vector2.one*.5f,384,0,SpriteMeshType.FullRect);
        }
        // На странице одного ствола выбирают заряд. В карточке и в бою видна вся сборка.
        public static void SetTile(SpriteRenderer tile,WeaponType type,Color tint)
        {
            var p=WeaponBalance.Get(type);
            tile.sprite=p.flight==FlightKind.Classic ? Launcher(type) :
                p.flight==FlightKind.Salute ? Cataclysm(p.payload) : Charge(p.payload);
            tile.flipX=false;
            tile.color=tint;
        }

        public static void SetIcon(SpriteRenderer root, WeaponType weapon, Color tint)
        {
            root.sprite=Launcher(weapon);
            root.flipX=false;
            root.color=tint;
            var profile=WeaponBalance.Get(weapon);
            var charge=profile.flight==FlightKind.Classic ? null :
                profile.flight==FlightKind.Salute ? Cataclysm(profile.payload) : Charge(profile.payload);
            var holder=root.transform.Find("Charge");
            if(!charge)
            {
                if(holder) holder.gameObject.SetActive(false);
                return;
            }
            if(!holder)
            {
                holder=new GameObject("Charge",typeof(SpriteRenderer)).transform;
                holder.SetParent(root.transform,false);
                holder.gameObject.layer=root.gameObject.layer;
                holder.localPosition=new Vector3(.34f,-.165f,-.006f);
                holder.localScale=Vector3.one*.56f;
            }
            holder.gameObject.SetActive(true);
            var label=holder.GetComponent<SpriteRenderer>();
            label.sprite=charge;
            label.sortingOrder=root.sortingOrder+1;
            label.color=tint;
        }

        public static Sprite InPaws(WeaponType type,int skin)
        {
            int i=Index(type);
            if(i<0 && !LongWeapon(type)) return Launcher(type);
            if(Held[(int)type]) return Held[(int)type];
            var barrel=CatCatalog.Data.weapons[skin].Barrel;
            if(i<0)
            {
                var icon=Launcher(type);
                var area=icon.rect;
                var muzzle=BasicTips[(int)type];
                var end=new Vector2(muzzle.x,1536f-muzzle.y)*(icon.texture.width/1536f)-area.position;
                float scale=(end.x-area.width*.22f)/barrel.x;
                var grip=new Vector2((end.x-barrel.x*scale)/area.width,(end.y-barrel.y*scale)/area.height);
                return Held[(int)type]=Sprite.Create(icon.texture,area,grip,scale,0,SpriteMeshType.FullRect);
            }
            var r=Cell(i);
            var tip=new Vector2(Exit[i].x-r.x,1024-Exit[i].y-r.y);
            float units=(tip.x-101f)/barrel.x;
            var pivot=tip-units*barrel;
            pivot.x/=r.width;
            pivot.y/=r.height;
            return Held[(int)type]=Sprite.Create(Guns,r,pivot,units,0,SpriteMeshType.FullRect);
        }
    }
}
