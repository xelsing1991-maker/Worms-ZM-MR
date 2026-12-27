using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RoomBattle
{
    // Numbers 1..150 follow the supplied catalog. Keep old map and weapon IDs intact.
    internal static class IslandCatalog
    {
        private const int Offset = 1000;
        internal const int FirstMap = 10;
        internal const int FirstSky = 18;
        internal const int FirstTheme = 13;
        private static readonly int[,] Scenery =
        {
            { 76,92,79 }, { 84,142,85 }, { 77,138,104 }, { 139,80,137 },
            { 101,121,78 }, { 99,105,84 }, { 104,93,77 }, { 103,105,137 },
            { 76,98,80 }, { 83,99,142 }, { 138,103,77 }, { 139,137,93 }
        };

        internal static void AddScenery(BattleLane lane,Vector3 view,int map)
        {
            // Faded objects behind the playable plane have no colliders and cannot stop a shot.
            for (int i=0;i<3;i++)
            {
                var art = Get(Offset+Scenery[map-FirstMap,i]).Sprite;
                if (!art) continue;
                var image = new GameObject("Дальний план").AddComponent<SpriteRenderer>();
                image.sprite = art;
                image.sortingOrder = -40;
                image.color = new Color(0.41f,0.54f,0.73f,0.33f);
                float height = (i==1 ? .86f : .59f)*Mathf.Clamp(lane.Length/5.25f,.85f,1.1f);
                float x = lane.Length * (i==0 ? -0.39f : i==1 ? 0.07f : 0.38f);
                image.transform.SetPositionAndRotation(lane.SurfacePoint(x,0f,height*0.5f-0.018f)+view*0.50f,
                    Quaternion.LookRotation(view,Vector3.up));
                image.transform.localScale = Vector3.one * Mathf.Min(height/art.bounds.size.y,1.18f/art.bounds.size.x);
                image.transform.SetParent(lane.transform,true);
            }
        }
        [Serializable] private sealed class Data { public Shape[] items = null; }
        [Serializable] private sealed class Shape
        {
            public string path = null;
            public float width = 0;
            public float[] crop = null;
            public int cols = 0, rows = 0;
            public int[] boxes = null;
        }
        private static Shape[] _shapes;
        private static readonly ArenaObjectCatalog.Entry[] Cache = new ArenaObjectCatalog.Entry[150];

        internal static ArenaObjectCatalog.Entry Get(int id)
        {
            if (id < Offset) return ArenaObjectCatalog.Entries[id];
            int i = id - Offset - 1;
            if (Cache[i] != null) return Cache[i];
            _shapes ??= JsonUtility.FromJson<Data>(Resources.Load<TextAsset>("Islands/colliders").text).items;
            var shape = _shapes[i];
            var r = shape.crop;
            var b = shape.boxes;
            var boxes = new Rect[b.Length/4];
            for (int j=0; j<b.Length; j+=4)
                boxes[j/4] = new Rect((float)b[j]/shape.cols-0.5f,(float)b[j+1]/shape.rows-0.5f,
                    (float)b[j+2]/shape.cols,(float)b[j+3]/shape.rows);
            int hp = i < 60 ? 100 : i < 75 ? 65 : i < 90 ? 35 : i < 105 ? 85 : 50;
            return Cache[i] = new ArenaObjectCatalog.Entry(shape.path,shape.width,hp,
                new Rect(r[0],r[1],r[2],r[3]),boxes);
        }

        // Two compositions per landscape. Each uses an approach, a bridge and a summit.
        internal static int[] District(int map, bool reserve)
        {
            int biome = map % 4;
            int first = Offset+1+biome*15;
            int Pick(int group) => Offset+1+group*15+Random.Range(0,15);
            int crest = map switch
            {
                0 => Pick(5), 1 => Pick(9), 2 => Offset+98, 3 => Offset+139,
                4 => Offset+121, 5 => Offset+Random.Range(99,101), 6 => Offset+104, _ => Offset+137
            };
            return new[] { first+(reserve ? 2 : Random.Range(0,15)), first+(reserve ? 4 : Random.Range(0,15)),
                first+(reserve ? 0 : Random.Range(0,15)), first+(reserve ? 9 : Random.Range(0,15)),
                first+(reserve ? 1 : Random.Range(0,15)), first, first+(reserve ? 0 : Random.Range(0,15)),
                Pick(4), crest };
        }

        internal static int[] Theme(int group)
        {
            // Alternating landmarks and props lets the volume generator pick wide ledges first.
            var result = new int[30];
            int ground = group < 4 ? group : group % 4;
            int decor = group < 4 ? new[] {5,9,6,7}[group] : group;
            for (int i=0; i<15; i++)
            {
                result[2*i] = Offset + 1 + ground*15+i;
                result[2*i+1] = Offset + 1 + decor*15+i;
            }
            return result;
        }
    }
}
