using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    internal sealed partial class ArenaCover
    {
        private readonly List<(GameObject Object, int Health)> _obstacles = new();
        private readonly List<(GameObject Object, int Health)> _opening = new();
        private readonly List<Sprite> _slices = new();
        private readonly List<int> _remaining = new();
        internal readonly Queue<(Vector3 Point, bool Barrel)> Chain = new();
        private readonly List<Collider> _contacts = new();
        public int Count => _obstacles.Count;

        // Сначала пара крупных силуэтов, затем родственные детали из того же каталога.
        private static readonly int[][] Themes = {
            new[] { 7,4,0,5,6,17,33,37,11,40,46 },
            new[] { 1,3,27,32,17,20,34,41,45 },
            new[] { 14,24,10,13,28,29,35,38,42,47,48,49 },
            new[] { 9,26,12,19,23,36,11,16,43,44 },
            new[] { 4,21,2,8,17,37,40,45 },
            new[] { 24,14,18,25,31,39,15,16,41,42 },
            new[] { 7,0,5,20,30,33,34,40,46 },
            new[] { 3,23,8,22,17,32,43,44 }
        };
        internal int ThemeId;
        internal static readonly string[] ThemeNames = { "Случайная", "Тропики", "Военная база", "Завод",
            "Орбита", "Снежный перевал", "Пиратская бухта", "Пустыня", "Замок", "Город", "Игровая", "Лаборатория", "Парящие острова",
            "Луга", "Каньон", "Ледник", "Вулкан", "Мосты", "Роща", "Посёлок", "Склад", "Порт", "Реликвии" };
        private static readonly int[][] ThemeSets = {
            new[] {9,36,7,30,34,11,12,16,19,40,44},
            new[] {24,31,25,35,18,41,42,10,47,49},
            new[] {28,14,13,35,10,24,38,47,49,43},
            new[] {39,18,31,2,10,22,14,24,48},
            new[] {21,37,4,8,1,6,17,11,12,40},
            new[] {26,19,9,12,11,16,36,43,44},
            new[] {23,32,8,6,29,25,17,41,49},
            new[] {27,20,1,4,12,34,30,11,42},
            new[] {28,29,35,24,14,10,33,16,42},
            new[] {20,34,7,30,11,16,40,44,45,46},
            new[] {38,39,13,31,18,10,24,47,48},
            new[] {2,36,3,9,12,8,33,34,44}
        };
        private int[] _theme;
        internal int Landmarks { get; private set; }

        private readonly List<(BattleLane Lane,Vector3 Center)> _tops = new();
        internal void SampleTops(List<Vector3> samples)
        {
            foreach (var top in _tops)
                if (top.Lane && ArenaDeployment.CanStand(top.Center,top.Lane)) samples.Add(top.Center);
        }

        private ArenaObjectCatalog.Entry NextType()
        {
            if (_remaining.Count == 0)
            {
                _remaining.AddRange(_theme);
                for (var i = _remaining.Count - 1; i > 0; i--)
                {
                    var other = Random.Range(0, i + 1);
                    (_remaining[i], _remaining[other]) = (_remaining[other], _remaining[i]);
                }
            }
            var last = _remaining.Count - 1;
            var index = _remaining[last];
            _remaining.RemoveAt(last);
            return IslandCatalog.Get(index);
        }

        public void Populate(IReadOnlyList<BattleLane> lanes, IReadOnlyList<Vector3> reserved = null, float density = 1f, bool landmarks = false)
        {
            if (_theme == null)
            {
                if (ThemeId == 0)
                {
                    int pick = Random.Range(0,Themes.Length+10);
                    _theme = pick < Themes.Length ? Themes[pick] : IslandCatalog.Theme(pick-Themes.Length);
                }
                else _theme = ThemeId >= IslandCatalog.FirstTheme ? IslandCatalog.Theme(ThemeId-IslandCatalog.FirstTheme) :
                    ThemeSets[ThemeId-1];
            }
            Physics.SyncTransforms();
            var surfaces = new List<BattleLane>();
            foreach (var lane in lanes) if (lane && lane.isActiveAndEnabled) surfaces.Add(lane);
            // Populate small elevated surfaces before the floor consumes the object budget.
            surfaces.Sort((a, b) => b.transform.position.y.CompareTo(a.transform.position.y));
            foreach (var lane in surfaces)
            {
                if (!lane || lane.Length < 0.20f || lane.Width < 0.16f) continue;
                if (landmarks && Landmarks >= 2) break;
                if (landmarks && (lane.Relief == null || lane.Relief.Shelves.Count == 0)) continue;
                var area = lane.AvailableArea;
                if (area <= 0f) continue;
                var count = Mathf.Clamp(Mathf.CeilToInt(area * 2.4f * Mathf.Clamp(density, 0.25f, 2f)), 1, 64);
                count = landmarks ? Mathf.Min(2-Landmarks,lane.Relief.Shelves.Count) : Mathf.Min(count, 64 - _obstacles.Count);
                if (count <= 0) break;
                var placed = 0;
                for (var attempt = 0; attempt < count * (landmarks ? 5 : 16) && placed < count; attempt++)
                {
                    var type = landmarks ? IslandCatalog.Get(_theme[(Landmarks + 2*(attempt/2)) % _theme.Length]) : NextType();
                    if (landmarks && (type.Path.EndsWith("barrel") || type.Path.EndsWith("fuel_can"))) continue;
                    var sprite = type.Sprite;
                    if (!sprite) continue;
                    var width = Mathf.Min(type.Width * Random.Range(0.8f, 1.15f), Mathf.Min(lane.Width * 0.7f, lane.Width - 0.10f));
                    if (landmarks) width = Random.Range(0.315f,0.368f);
                    if (width < 0.05f) continue;
                    var height = width * sprite.bounds.size.y / sprite.bounds.size.x;
                    if (landmarks && height > 0.17f)
                    {
                        width *= 0.17f / height;
                        height = 0.17f;
                        if (width < 0.225f) continue;
                    }
                    var depth = Mathf.Clamp(width * 0.32f, 0.035f, 0.14f);
                    if (landmarks) depth = Mathf.Max(depth,0.096f);
                    var size = new Vector3(width, height, depth);
                    var halfSize = size * 0.5f;
                    var foot = lane.GroundPoint(Random.Range(lane.MinDistance, lane.MaxDistance),
                        Random.Range(lane.MinSide, lane.MaxSide));
                    if (landmarks)
                    {
                        var pad = lane.Relief.Shelves[attempt % lane.Relief.Shelves.Count];
                        foot = lane.GroundPoint(pad.y,pad.x);
                    }
                    else if (lane.Relief != null && lane.Relief.Reserved(foot, width * 0.5f)) continue;
                    var center = foot + lane.Normal * (halfSize.y + (landmarks ? 0.001f : 0.006f));
                    if (reserved != null && (type.Path.EndsWith("barrel") || type.Path.EndsWith("fuel_can")))
                    {
                        var nearSpawn = false;
                        foreach (var spawn in reserved)
                            if ((spawn-center).sqrMagnitude < 0.36f * 0.36f) { nearSpawn = true; break; }
                        if (nearSpawn) continue;
                    }
                    var yaw = lane.Length > lane.Width ? 90f : 0f;
                    var rotation = lane.transform.rotation * Quaternion.Euler(0f,
                        yaw + (lane.SideView ? 0f : Random.Range(-6f,6f)),0f);
                    var objectRight = rotation * Vector3.right;
                    var objectForward = rotation * Vector3.forward;
                    var footprint = new Vector3(
                        Mathf.Abs(Vector3.Dot(objectRight, lane.transform.right)) * halfSize.x +
                        Mathf.Abs(Vector3.Dot(objectForward, lane.transform.right)) * halfSize.z,
                        halfSize.y,
                        Mathf.Abs(Vector3.Dot(objectRight, lane.Tangent)) * halfSize.x +
                        Mathf.Abs(Vector3.Dot(objectForward, lane.Tangent)) * halfSize.z);
                    if (footprint.x * 2f > lane.Width - 0.018f) continue;
                    if (!lane.HasSupportedFootprint(foot, footprint.x + 0.012f, footprint.z + 0.012f)) continue;
                    if (IntersectsReservedSpawn(lane, center, footprint, reserved)) continue;
                    if (Physics.CheckBox(center, halfSize + (landmarks ? new Vector3(0.004f,0.0005f,0.004f) : Vector3.one * 0.004f), rotation,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;

                    var obstacle = AddObject(lane,type,sprite,size,center,
                        rotation * Quaternion.Euler(0f, Random.value < 0.5f ? 0f : 180f, 0f),type.Collision);
                    if (landmarks) Landmarks++;
                    placed++;
                    Physics.SyncTransforms();
                    if (landmarks)
                    {
                        // Выбираем опору по реальным ступеням силуэта, не по прямоугольнику спрайта.
                        bool supported=false;
                        for (int sample=-2;sample<=2;sample++)
                        {
                            var ray=center+objectRight*(sample*width*0.16f)+lane.Normal*(halfSize.y+0.02f);
                            if (!Physics.Raycast(ray,-lane.Normal,out var hit,height+0.021f,1<<10,
                                QueryTriggerInteraction.Ignore) || hit.transform!=obstacle.transform) continue;
                            var standing=hit.point+lane.Normal*BattleFighter.StandingHeight;
                            if (!ArenaDeployment.CanStand(standing,lane)) continue;
                            _tops.Add((lane,standing));
                            supported=true;
                            break;
                        }
                        if (!supported)
                        {
                            _obstacles.RemoveAt(_obstacles.Count-1);
                            Remove(obstacle);
                            placed--;
                            Landmarks--;
                        }
                    }
                }
            }
        }

        private GameObject AddObject(BattleLane lane,ArenaObjectCatalog.Entry type,Sprite sprite,
            Vector3 size,Vector3 center,Quaternion rotation,Rect[] collision)
        {
            var obstacle = new GameObject(System.IO.Path.GetFileName(type.Path));
            obstacle.layer = 10;
            obstacle.transform.SetParent(lane.transform.parent,false);
            obstacle.transform.SetPositionAndRotation(center,rotation);
            obstacle.transform.localScale=size;
            var face=new GameObject("Object artwork");
            face.transform.SetParent(obstacle.transform,false);
            face.AddComponent<SpriteRenderer>().sprite=sprite;
            face.transform.localScale=new Vector3(1f/sprite.bounds.size.x,1f/sprite.bounds.size.y,1f);
            foreach (var rect in collision)
            {
                var collider=obstacle.AddComponent<BoxCollider>();
                collider.center=new Vector3(rect.center.x,rect.center.y,0f);
                collider.size=new Vector3(rect.width,rect.height,1f);
            }
            _obstacles.Add((obstacle,type.Health));
            return obstacle;
        }

        internal void BuildWall(BattleLane lane,Sprite sprite,Vector3 center,Quaternion facing,Vector3 size,int hp=55)
        {
            // Segment уже участвует в разрушении, удалении и восстановлении исходного рельефа.
            var wall=new GameObject("Segment");
            wall.layer=10;
            wall.transform.SetParent(lane.transform.parent,false);
            wall.transform.SetPositionAndRotation(center,facing);
            wall.transform.localScale=size;
            wall.AddComponent<BoxCollider>();
            var art=new GameObject("Заслон").AddComponent<SpriteRenderer>();
            art.transform.SetParent(wall.transform,false);
            art.sprite=sprite;
            art.sortingOrder=2;
            art.transform.localScale=new Vector3(1f/sprite.bounds.size.x,1f/sprite.bounds.size.y,1f);
            _obstacles.Add((wall,hp));
        }

        private static bool IntersectsReservedSpawn(BattleLane lane, Vector3 center, Vector3 halfSize,
            IReadOnlyList<Vector3> reserved)
        {
            if (reserved == null) return false;
            foreach (var point in reserved)
            {
                var delta = point - center;
                if (Mathf.Abs(Vector3.Dot(delta, lane.Normal)) < halfSize.y + BattleFighter.StandingHeight &&
                    Mathf.Abs(Vector3.Dot(delta, lane.Tangent)) < halfSize.z + BattleFighter.BodyRadius + 0.12f &&
                    Mathf.Abs(Vector3.Dot(delta, lane.transform.right)) < halfSize.x + BattleFighter.BodyRadius + 0.12f)
                    return true;
            }
            return false;
        }

        internal void SaveLayout()
        {
            _opening.Clear();
            _opening.AddRange(_obstacles);
        }

        internal void RestoreLayout()
        {
            foreach (var (obj, _) in _obstacles)
                if (obj && obj.name == "Segment") Remove(obj);
            _obstacles.Clear();
            foreach (var entry in _opening)
            {
                if (!entry.Object) continue;
                entry.Object.SetActive(true);
                _obstacles.Add(entry);
            }
            ReleaseSlices();
            Physics.SyncTransforms();
        }

        private void ReleaseSlices()
        {
            foreach (var sprite in _slices) if (sprite) Object.Destroy(sprite);
            _slices.Clear();
        }

        // Разрезаем только задетый крупный спрайт. Прямоугольники коллизии
        // обрезаем по тем же границам, сохраняя исходные проёмы.
        private void Split(int index, Vector3 hit, float radius)
        {
            var (original, hp) = _obstacles[index];
            var sourceRenderer = original.GetComponentInChildren<SpriteRenderer>();
            var source = sourceRenderer.sprite;
            var size = original.transform.localScale;
            // ApplyBlast уже заполнил список коллайдеров и нашёл точку касания.
            var local=original.transform.InverseTransformPoint(hit);
            float cut=Mathf.Clamp(radius*0.42f,0.042f,0.16f);
            float left=Mathf.Max(-0.5f,local.x-cut/size.x);
            float right=Mathf.Min(0.5f,local.x+cut/size.x);
            Keep(-0.5f,-0.5f,left,0.5f);
            Keep(right,-0.5f,0.5f,0.5f);
            // Хорды круглой воронки. Рисунок и опора обрезаются в одном Keep.
            // Сквозной пролом и узкие осколки не дробим на лишние коллайдеры.
            float span=(right-left)*size.x;
            int bands=Mathf.Clamp(Mathf.FloorToInt(span/.041f),1,7);
            if ((.5f+Mathf.Abs(local.y))*size.y<=cut*.45f) bands=1;
            for (int i=0;i<bands;i++)
            {
                float a=Mathf.Lerp(left,right,i/(float)bands);
                float b=Mathf.Lerp(left,right,(i+1f)/bands);
                float offset=((a+b)*.5f-local.x)*size.x;
                float height=Mathf.Sqrt(Mathf.Max(0,cut*cut-offset*offset))/size.y;
                Keep(a,-.5f,b,Mathf.Max(-.5f,local.y-height));
                Keep(a,Mathf.Min(.5f,local.y+height),b,.5f);
            }

            void Keep(float x0,float y0,float x1,float y1)
            {
                float w=x1-x0, h=y1-y0;
                var pixel=source.rect;
                if (w*size.x<0.008f || h*size.y<0.008f || pixel.width*w<1 || pixel.height*h<1) return;
                float cx=(x0+x1)*0.5f, cy=(y0+y1)*0.5f;
                GameObject part=null;
                foreach (BoxCollider box in _contacts)
                {
                    var lo=box.center-box.size*0.5f;
                    var hi=box.center+box.size*0.5f;
                    float a=Mathf.Max(x0,lo.x), b=Mathf.Min(x1,hi.x);
                    float c=Mathf.Max(y0,lo.y), d=Mathf.Min(y1,hi.y);
                    if (b-a<0.0001f || d-c<0.0001f) continue;
                    if (!part)
                    {
                        part=new GameObject("Segment");
                        part.layer=original.layer;
                        part.transform.SetParent(original.transform.parent,false);
                        part.transform.SetPositionAndRotation(original.transform.TransformPoint(cx,cy,0f),original.transform.rotation);
                        part.transform.localScale=new Vector3(size.x*w,size.y*h,size.z);
                    }
                    var piece=part.AddComponent<BoxCollider>();
                    piece.center=new Vector3(((a+b)*0.5f-cx)/w,((c+d)*0.5f-cy)/h,0f);
                    piece.size=new Vector3((b-a)/w,(d-c)/h,1f);
                }
                if (!part) return;
                var rect=Rect.MinMaxRect(pixel.x+(x0+0.5f)*pixel.width,pixel.y+(y0+0.5f)*pixel.height,
                    Mathf.Min(source.texture.width,pixel.x+(x1+0.5f)*pixel.width),
                    Mathf.Min(source.texture.height,pixel.y+(y1+0.5f)*pixel.height));
                var sprite=Sprite.Create(source.texture,rect,Vector2.one*0.5f,source.pixelsPerUnit,0,SpriteMeshType.FullRect);
                _slices.Add(sprite);
                var art=new GameObject("Object artwork");
                art.transform.SetParent(part.transform,false);
                art.transform.localScale=new Vector3(1f/sprite.bounds.size.x,1f/sprite.bounds.size.y,1f);
                var renderer=art.AddComponent<SpriteRenderer>();
                renderer.sprite=sprite;
                renderer.sortingOrder=sourceRenderer.sortingOrder;
                _obstacles.Add((part,Mathf.Max(1,Mathf.CeilToInt(hp*Mathf.Max(w,h)))));
            }
            if (original.name=="Segment") Remove(original);
            else original.SetActive(false);
            _obstacles.RemoveAt(index);
            ShotFlash.Show("effects/debris", hit, 0.12f, 0.3f);
        }

        public void ApplyHit(Collider hit, int damage)
        {
            if (!hit || damage <= 0) return;
            for (var i = 0; i < _obstacles.Count; i++)
            {
                if (_obstacles[i].Object != hit.gameObject) continue;
                DamageAt(i, damage);
                return;
            }
        }

        private void DamageAt(int index, int damage)
        {
            var (obstacle, health) = _obstacles[index];
            health -= damage;
            if (health > 0) { _obstacles[index] = (obstacle, health); return; }
            ShotFlash.Show("effects/debris", obstacle.transform.position,
                Mathf.Max(obstacle.transform.localScale.x, 0.08f), 0.3f);
            if (obstacle.name.EndsWith("barrel", System.StringComparison.Ordinal) || obstacle.name.EndsWith("fuel_can", System.StringComparison.Ordinal))
                Chain.Enqueue((obstacle.transform.position, true));
            if (obstacle.name == "Segment") Remove(obstacle);
            else obstacle.SetActive(false);
            _obstacles.RemoveAt(index);
        }

        public void ApplyBlast(Vector3 point, float radius, float damage)
        {
            if (radius <= 0f || damage <= 0f) return;
            for (var i = _obstacles.Count - 1; i >= 0; i--)
            {
                var (obstacle, _) = _obstacles[i];
                if (!obstacle) { _obstacles.RemoveAt(i); continue; }
                var closest = point;
                var bestSquared = radius * radius;
                var reach = radius + obstacle.transform.localScale.magnitude * 0.5f;
                if ((obstacle.transform.position - point).sqrMagnitude > reach * reach) continue;
                obstacle.GetComponents(_contacts);
                foreach (var collider in _contacts)
                {
                    if (!collider.enabled) continue;
                    var contact = collider.ClosestPoint(point);
                    float squared = (point - contact).sqrMagnitude;
                    if (squared >= bestSquared) continue;
                    closest = contact;
                    bestSquared = squared;
                    if (squared == 0f) break;
                }
                if (bestSquared >= radius * radius) continue;
                var amount = Mathf.CeilToInt(Mathf.Lerp(damage, 0f, Mathf.Sqrt(bestSquared) / radius));
                if (amount >= 12 && Mathf.Max(obstacle.transform.localScale.x,obstacle.transform.localScale.y) > 0.29f &&
                    !obstacle.name.EndsWith("barrel") && !obstacle.name.EndsWith("fuel_can"))
                    Split(i, closest, radius);
                else DamageAt(i, amount);
            }
        }

        public void SetCollisionEnabled(bool enabled)
        {
            foreach (var (obstacle, _) in _obstacles)
                if (obstacle)
                    foreach (var collider in obstacle.GetComponents<Collider>()) collider.enabled = enabled;
        }

        public void Clear()
        {
            foreach (var (obstacle, _) in _obstacles)
                if (obstacle && (_opening.Count == 0 || obstacle.name == "Segment")) Remove(obstacle);
            _obstacles.Clear();
            foreach (var (obj, _) in _opening)
                if (obj) Remove(obj);
            _opening.Clear();
            ReleaseSlices();
            _remaining.Clear();
            _theme = null;
            Landmarks = 0;
            _tops.Clear();
            Chain.Clear();
        }

        private static void Remove(GameObject obstacle)
        {
            obstacle.SetActive(false);
            Object.Destroy(obstacle);
        }
    }
}
