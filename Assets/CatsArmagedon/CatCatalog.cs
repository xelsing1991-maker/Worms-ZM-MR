using System;
using UnityEngine;

namespace RoomBattle
{
    // Координаты набора отсчитываются от нижнего левого края, в пикселях.
    [Serializable]
    public sealed class CatCatalog
    {
        [Serializable] public sealed class Squad { public string name_ru, id, weapon_id, color; }
        [Serializable] public sealed class Cat
        {
            public string id, category, name_ru, role_ru, line_ru, file, paw_file, weapon_id;
            public int[] weapon_anchor_px, ground_anchor_px;
            public Vector2 Grip => new(weapon_anchor_px[0]-ground_anchor_px[0],weapon_anchor_px[1]-ground_anchor_px[1]);
        }
        [Serializable] public sealed class Gun
        {
            public string id, name_ru, file;
            public int width, height;
            public int[] grip_px, muzzle_px;
            public Vector2 Barrel => new(muzzle_px[0]-grip_px[0],muzzle_px[1]-grip_px[1]);
        }
        public Cat[] assets;
        public Squad[] categories;
        public Gun[] weapons;
        static CatCatalog _data;
        public static CatCatalog Data => _data ??= JsonUtility.FromJson<CatCatalog>(Resources.Load<TextAsset>("Cats/catalog").text);
        public const int Count = 50;
        public const int Page = 2048;
        public static RectInt Tile(int i)
        {
            if (i<50) return new RectInt(i%4*512,i%16/4*512,512,512);
            if (i<100) return new RectInt((i-50)%16*112+8,520+(i-50)/16*112,96,96);
            var gun=Data.weapons[i-100];
            return new RectInt((i-100)%5*320+8,980+(i-100)/5*128,gun.width,gun.height);
        }

        // Ленивая загрузка четырёх страниц. Атлас лап и оружия общий для всех отрядов.
        static readonly Texture2D[] Pages = new Texture2D[4];
        static readonly Sprite[] Sprites = new Sprite[110];
        public static Sprite Image(int index)
        {
            if (Sprites[index]) return Sprites[index];
            int page = Mathf.Min(3,index/16);
            if (!Pages[page]) Pages[page] = Resources.Load<Texture2D>("Cats/Atlas"+page);
            var tile=Tile(index);
            var r=new Rect(tile.x,tile.y,tile.width,tile.height);
            var pivot = index < 50 ? new Vector2(.5f,48f/512) : Vector2.one*.5f;
            if(index>=100)
            {
                var g=Data.weapons[index-100];
                pivot=new Vector2(g.grip_px[0]/r.width,g.grip_px[1]/r.height);
            }
            return Sprites[index]=Sprite.Create(Pages[page],r,pivot,1f,0,SpriteMeshType.FullRect);
        }
    }
}
