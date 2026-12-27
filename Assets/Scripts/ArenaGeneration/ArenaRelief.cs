using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    // Координаты в метрах относительно плоскости BattleLane. Нижний слой
    // не меняет опору комнаты, верхний может перекрывать проходимый тоннель.
    internal sealed class ArenaRelief
    {
        internal enum Layout { Randomized, Hills, Islands, Terraces, Caverns, Mixed, Themed }

        [System.Serializable]
        internal sealed class Settings
        {
            public Layout layout;
            [Tooltip("0 — новая форма при генерации")] public int seed;
            [Range(0.08f, 1.2f)] public float maximumHeight = 0.52f;
            [Range(0.3f, 4f)] public float frequency = 1.12f;
            [Range(0.08f, 0.38f)] public float slope = 0.26f;
            [Range(0f, 1f)] public float density = 0.78f;
            [Range(0, 12)] public int islands = 4;
            [Range(0, 6)] public int caves = 2;
            [Range(0, 10)] public int bridges = 2;
            [Range(0.55f, 1.8f)] public float scale = 1f;
            [Range(0f, 1f)] public float cliffChance = 0.48f;
        }

        private const int Chunk = 14;
        private const float Headroom = BattleFighter.BodyHeight + 0.045f;
        private readonly BattleLane _lane;
        private readonly Settings _settings;
        private readonly Layout _layout;
        private readonly bool[] _route;
        internal bool Reserved(Vector3 world, float radius)
        {
            var p = _root.transform.InverseTransformPoint(world);
            var x = Mathf.FloorToInt((p.x-_originX)/_step);
            var z = Mathf.FloorToInt((p.z-_originZ)/_step);
            var n = Mathf.CeilToInt(radius/_step);
            for (var j = Mathf.Max(z-n,0); j <= Mathf.Min(z+n,_nz-1); j++)
            for (var k = Mathf.Max(x-n,0); k <= Mathf.Min(x+n,_nx-1); k++)
            {
                var cell = Id(k,j);
                if (_route[cell] || _approaches.Contains(cell) || (_cells[cell] & Bridge) != 0) return true;
            }
            return false;
        }
        private readonly HashSet<int> _approaches = new();
        private readonly GameObject _root;
        private readonly MaterialPropertyBlock _grass = new();
        private readonly MaterialPropertyBlock _soil = new();
        private readonly Material[] _materials;
        private readonly int _nx, _nz, _stride;
        private readonly float _step, _originX, _originZ;
        private readonly Vector2[] _points;
        private readonly float[] _ground, _top, _bottom, _free;
        private readonly byte[] _cells, _initial;
        private readonly List<Section> _sections = new();
        internal int Chunks => _sections.Count;
        private readonly List<Vector3> _vertices = new();
        private readonly List<int> _indices = new();
        private readonly List<int> _sides = new();
        private readonly List<Vector2> _uv = new();
        private bool _damaged;
        private const byte Land = 1, Roof = 2, Bridge = 4;
        private sealed class Section
        {
            public int X, Z;
            public Mesh Mesh;
            public MeshCollider Collider;
        }

        internal static void Generate(List<BattleLane> lanes, Settings settings, int seed)
        {
            foreach (var lane in lanes) lane.ClearRelief();
            Physics.SyncTransforms();
            var previous = Random.state;
            Random.InitState(seed);
            var layout = settings.layout == Layout.Randomized ? (Layout)Random.Range(1,7) : settings.layout;
            bool largeField = lanes.Count==1 && lanes[0].IsProcedural && lanes[0].PlayableArea>32f;
            var budget = largeField ? 9600 : 6200;
            var islands = settings.islands;
            var caves = settings.caves;
            var bridges = settings.bridges;
            try
            {
                var ordered = new List<BattleLane>(lanes);
                ordered.Sort((a,b) => b.PlayableArea.CompareTo(a.PlayableArea));
                foreach (var lane in ordered)
                {
                    if (budget < 60 || settings.density <= 0f) break;
                    if (lane.Normal.y < 0.98f || lane.Width < 0.48f || lane.Length < 0.48f) continue;
                    var step = Mathf.Max(0.078f * Mathf.Sqrt(settings.scale),
                        Mathf.Sqrt(lane.Width * lane.Length / Mathf.Min(largeField ? 9600 : 4600, budget)));
                    var relief = new ArenaRelief(lane, settings, step, layout);
                    budget -= relief._nx * relief._nz;
                    relief.Shape();
                    relief.KeepConnectedLand();
                    relief.CarveShelves();
                    if (layout != Layout.Hills) relief.AddFeatures(ref islands, ref caves, ref bridges);
                    if (!relief.Build()) { relief.Dispose(); continue; }
                    lane.Relief = relief;
                    Physics.SyncTransforms();
                }
            }
            finally { Random.state = previous; }
            Debug.Log($"ROOM_BATTLE_RELIEF layout={layout} seed={seed} islands={settings.islands-islands} caves={settings.caves-caves} bridges={settings.bridges-bridges}");
        }

        private ArenaRelief(BattleLane lane, Settings settings, float step, Layout layout)
        {
            _settings = settings;
            _layout = layout;
            _lane = lane;
            _step = step;
            _nx = Mathf.FloorToInt(lane.Width / step);
            _nz = Mathf.FloorToInt(lane.Length / step);
            _stride = _nx + 1;
            _corners = new[] { 0, _stride, _stride + 1, 1 };
            _originX = (lane.MinSide + lane.MaxSide - _nx * step) * 0.5f;
            _originZ = (lane.MinDistance + lane.MaxDistance - _nz * step) * 0.5f;
            var size = _stride * (_nz + 1);
            _points = new Vector2[size];
            _ground = new float[size];
            _top = new float[size];
            _bottom = new float[size];
            _free = new float[size];
            _route = new bool[size];
            _cells = new byte[size];
            _initial = new byte[size];
            _root = new GameObject("Arena relief");
            _root.transform.SetParent(lane.transform, false);
            var scale = lane.transform.lossyScale;
            _root.transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
            // Общий непрозрачный материал опоры пишет глубину для внутренних стен свода.
            var material = lane.GetComponent<MeshRenderer>().sharedMaterial;
            _materials = new[] { material, material };
            var grass = lane.GroundTexture;
            if (grass) _grass.SetTexture("_MainTex", grass);
            _grass.SetColor("_Color", grass ? Color.white : new Color(0.35f, 0.53f, 0.18f));
            _soil.SetColor("_Color", new Color(0.39f, 0.28f, 0.17f));
        }

        private int Id(int x, int z) => z * _stride + x;
        private Vector2 Center(int id) => (_points[id] + _points[id + _stride + 1]) * 0.5f;
        private float Highest(int i) => Mathf.Max(Mathf.Max(_ground[i], _ground[i + 1]),
            Mathf.Max(_ground[i + _stride], _ground[i + _stride + 1]));

        private void Shape()
        {
            var a = Random.Range(12f, 390f);
            var b = Random.Range(12f, 390f);
            var angle = (_nx > _nz ? 0f : Mathf.PI * 0.5f) + Random.Range(-0.2f,0.2f);
            var axis = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            var length = Mathf.Max(_nx,_nz) * _step;
            var span = Mathf.Min(_nx,_nz) * _step;
            var phase = Random.value * 6.28f;
            var channels = Mathf.Clamp(Mathf.FloorToInt(length / 1.1f), 1, 4);
            var frequency = _settings.frequency / _settings.scale;
            var max = _settings.maximumHeight;
            var valid = new bool[_points.Length];
            var valley = new float[_points.Length];
            var mid = new Vector2(_originX + _nx * _step * 0.5f, _originZ + _nz * _step * 0.5f);
            var cliff = (_layout == Layout.Mixed || _layout == Layout.Terraces) && Random.value < _settings.cliffChance;
            var channelsMask = new bool[_points.Length];
            for (var z = 0; z <= _nz; z++)
            for (var x = 0; x <= _nx; x++)
            {
                var i = Id(x,z);
                var p = new Vector2(_originX + x * _step, _originZ + z * _step) + Random.insideUnitCircle * (_step * 0.085f);
                _points[i] = p;
                var world = _lane.SurfacePoint(p.y, p.x, 0);
                valid[i] = _lane.ContainsSurfacePoint(world) &&
                    Physics.Raycast(world + _lane.Normal * 0.018f, -_lane.Normal, out var hit, 0.034f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.96f;
                var u = p.x * frequency + a;
                var v = p.y * frequency + b;
                var broad = Mathf.PerlinNoise(u * 0.59f, v * 0.59f);
                var ridge = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(u, v) - 1f);
                var detail = Mathf.PerlinNoise(u * 2.7f, v * 2.7f);
                var across = Vector2.Dot(p - mid, axis);
                var along = Vector2.Dot(p - mid, Vector2.Perpendicular(axis));
                var bend = Mathf.Sin(along * 2.7f + phase) * Mathf.Min(0.16f,span * 0.12f);
                var bank = across + bend;
                valley[i] = Mathf.Abs(bank) / _settings.scale;
                var ridgeLine = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0.085f,0.48f,valley[i]));
                var noise = Mathf.Clamp01(broad * 1.35f + ridge * 0.25f + detail * 0.12f - 0.5f);
                var uLong = along / length + 0.5f;
                var cross = Mathf.Clamp01(bank / span + 0.5f);
                var fold = Mathf.Sin(uLong * 9f + phase + 1.8f * cross);
                // Два продольных пути с поперечными седловинами.
                var saddle = Mathf.Abs(Mathf.Sin(uLong * 9f + phase));
                _route[i] = Mathf.Abs(bank) < 0.105f ||
                    Mathf.Abs(bank + span * 0.31f) < 0.085f || saddle < 0.12f;
                var shape = noise * ridgeLine;
                switch (_layout)
                {
                    case Layout.Themed:
                        // Два неравных мыса и пониженная седловина между ними.
                        var cape = Mathf.Exp(-18f * Mathf.Pow(uLong - 0.29f,2) - 6f * Mathf.Pow(cross - 0.72f,2));
                        var spur = Mathf.Exp(-31f * Mathf.Pow(uLong - 0.78f,2) - 9f * Mathf.Pow(cross - 0.26f,2));
                        shape = 0.055f + noise * 0.22f + cape * 0.65f + spur * 0.43f + ridgeLine * 0.09f;
                        break;
                    case Layout.Hills:
                        shape = 0.12f + noise * 0.52f + fold * 0.17f + 0.13f * ridgeLine;
                        break;
                    case Layout.Islands:
                        var distance = Mathf.Abs(Mathf.Repeat(uLong * (channels+1) +
                            0.064f * Mathf.Sin(5f * across + phase),1f) - 0.5f);
                        // Узкие перемычки сохраняют путь пешком, рядом остаются разрывы для прыжков.
                        var channel = (0.5f - distance) * length / (channels+1) < 0.065f;
                        var causeway = Mathf.Abs(bank) < Mathf.Max(0.085f,_step * 1.2f) ||
                            Mathf.Abs(bank + span * 0.31f) < _step;
                        channelsMask[i] = channel && !causeway;
                        if (channel && causeway) _route[i] = true;
                        shape = 0.16f + noise * 0.36f + 0.18f * ridgeLine;
                        break;
                    case Layout.Terraces:
                        var tier = Mathf.Clamp01(cross + fold * 0.12f);
                        shape = Mathf.Round(tier * 4f) * 0.19f + detail * 0.055f;
                        break;
                    case Layout.Caverns:
                        shape = 0.055f + noise * 0.18f + ridgeLine * 0.095f;
                        break;
                    case Layout.Mixed:
                        shape = ridgeLine * (0.17f + 0.58f * noise + 0.1f * fold);
                        break;
                }
                _ground[i] = Mathf.Lerp(0.026f, max * 0.94f, Mathf.Clamp01(shape));
            }

            // Ограничиваем перепады между соседними вершинами, сохраняя общую форму гор.
            var rise = _settings.slope * _step;
            for (var i = 0; i < _ground.Length; i++)
            {
                if (i % _stride > 0) _ground[i] = Mathf.Min(_ground[i], _ground[i-1] + rise);
                if (i >= _stride) _ground[i] = Mathf.Min(_ground[i], _ground[i-_stride] + rise);
            }
            for (var i = _ground.Length - 1; i >= 0; i--)
            {
                if (i % _stride < _nx) _ground[i] = Mathf.Min(_ground[i], _ground[i+1] + rise);
                if (i + _stride < _ground.Length) _ground[i] = Mathf.Min(_ground[i], _ground[i+_stride] + rise);
            }

            // Резкий перепад создаёт откос с нормалью ниже порога ходьбы.
            // Один берег остаётся пологим, овраг можно обойти с торцов.
            if (cliff)
                for (var i = 0; i < _points.Length; i++)
                {
                    var q = _points[i] - mid;
                    var along = Vector2.Dot(q,Vector2.Perpendicular(axis));
                    var bank = Vector2.Dot(q,axis) + Mathf.Sin(along * 2.7f + phase) * Mathf.Min(0.16f,span * 0.12f);
                    if (bank < 0.16f * _settings.scale) continue;
                    var taper = Mathf.SmoothStep(0f,1f,Mathf.Abs(Mathf.Sin(along * 6f / length + phase)));
                    _ground[i] = Mathf.Min(max, _ground[i] + Mathf.Min(0.19f, max * 0.44f) * taper);
                }

            for (var z = 0; z < _nz; z++)
            for (var x = 0; x < _nx; x++)
            {
                var i = Id(x,z);
                if (!valid[i] || !valid[i+1] || !valid[i+_stride] || !valid[i+_stride+1]) continue;
                var p = Center(i);
                var basePoint = _lane.SurfacePoint(p.y, p.x, 0);
                if (!_lane.ContainsSurfacePoint(basePoint)) continue;
                var free = Clearance(basePoint, max);
                if (free < 0.025f) continue;
                _free[i] = free;
                var cover = Mathf.PerlinNoise(a + p.x * 1.4f, b + p.y * 1.4f);
                if (Highest(i) > free || channelsMask[i]) continue;
                if (!_route[i] && _layout == Layout.Mixed && cover < (1f - _settings.density) * 0.55f) continue;
                if (!_route[i] && cliff && ((valley[i] < 0.11f && cover > 0.43f) ||
                    (valley[i] > 0.38f && cover > 0.69f))) continue;
                _cells[i] = Land;
            }
        }

        internal readonly List<Vector2> Shelves = new();
        internal bool LowerRoute(float u,float v,out Vector3 standing)
        {
            standing=default;
            int x=Mathf.FloorToInt((v-_originX)/_step), z=Mathf.FloorToInt((u-_originZ)/_step);
            if (x<0 || z<0 || x>=_nx || z>=_nz) return false;
            int id=Id(x,z);
            if ((_cells[id] & (Roof|Land))!=(Roof|Land)) return false;
            var ray=_lane.SurfacePoint(u,v,Highest(id)+0.04f);
            if (!Physics.Raycast(ray,-_lane.Normal,out var hit,0.12f,Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) || hit.transform.parent!=_root.transform) return false;
            standing=hit.point+_lane.Normal*BattleFighter.StandingHeight;
            return ArenaDeployment.CanStand(standing,_lane);
        }

        internal bool MeshMatches()
        {
            foreach (var section in _sections)
                if (section.Mesh.vertexCount > 0 && (!section.Collider || !section.Collider.enabled ||
                    section.Collider.sharedMesh != section.Mesh ||
                    section.Collider.GetComponent<MeshFilter>().sharedMesh != section.Mesh)) return false;
            return true;
        }

        // Площадки вырезаются только в сплошном грунте. Понижение не нарушает зазор до мебели.
        private void CarveShelves()
        {
            bool across = _nx >= _nz;
            int wide = Mathf.CeilToInt(0.21f / _step), deep = Mathf.CeilToInt(0.094f / _step);
            int rx = across ? wide : deep, rz = across ? deep : wide;
            if (_nx < 2*rx+2 || _nz < 2*rz+2) return;
            for (int flank = 0; flank < 2; flank++)
            {
                int bx = -1, bz = -1;
                float floor = 0, best = float.MaxValue;
                var target = flank == 0 ? Random.Range(0.16f,0.36f) : Random.Range(0.64f,0.85f);
                for (int z = rz+1; z < _nz-rz; z++)
                for (int x = rx+1; x < _nx-rx; x++)
                {
                    float t = across ? (float)x/_nx : (float)z/_nz;
                    if (Mathf.Abs(t-target) > 0.21f || (t < 0.5f) != (flank == 0)) continue;
                    float low = float.MaxValue, high = 0;
                    bool clear = true;
                    for (int j=z-rz; clear && j<=z+rz; j++)
                    for (int k=x-rx; k<=x+rx; k++)
                    {
                        var id = Id(k,j);
                        if (_cells[id]!=Land || _route[id] || _approaches.Contains(id) ||
                            _free[id] < _ground[id]+0.16f) { clear=false; break; }
                        low = Mathf.Min(low,_ground[id]);
                        high = Mathf.Max(high,_ground[id]);
                    }
                    float cost = high-low + Mathf.Abs(t-target)*0.17f;
                    if (!clear || high-low > 0.081f || cost >= best) continue;
                    best=cost; bx=x; bz=z; floor=low;
                }
                if (bx<0) continue;
                for (int j=bz-rz; j<=bz+rz; j++)
                for (int k=bx-rx; k<=bx+rx; k++)
                {
                    int id=Id(k,j);
                    _ground[id]=floor;
                    _approaches.Add(id);
                }
                Shelves.Add(_points[Id(bx,bz)]);
            }
        }

        // Убираем разрозненные пятна земли, не затрагивая острова верхнего слоя.
        private void KeepConnectedLand()
        {
            var labels = new int[_cells.Length];
            var queue = new int[_cells.Length];
            var largest = 0;
            var size = 0;
            var offsets = new[] { -1, 1, -_stride, _stride };
            for (var i = 0; i < _cells.Length; i++)
            {
                if (_cells[i] == 0 || labels[i] != 0) continue;
                var count = 1;
                queue[0] = i;
                labels[i] = i+1;
                for (var cursor = 0; cursor < count; cursor++)
                    foreach (var offset in offsets)
                    {
                        var next = queue[cursor] + offset;
                        if (next < 0 || _cells[next] == 0 || labels[next] != 0) continue;
                        labels[next] = i+1;
                        queue[count++] = next;
                    }
                if (_layout == Layout.Islands && count >= 12)
                    for (var k = 0; k < count; k++) labels[queue[k]] = -1;
                if (count > size) { size = count; largest = i+1; }
            }
            for (var i = 0; i < _cells.Length; i++)
                if (labels[i] != -1 && (labels[i] != largest || size < 12)) _cells[i] = 0;
        }

        private float Clearance(Vector3 foot, float maximum)
        {
            // Проверяем объём с запасом на капсулу и смещение вершин сетки.
            var half = new Vector3(_step * 0.69f, 0.004f, _step * 0.69f);
            var center = foot + _lane.Normal * 0.018f;
            var rotation = _lane.transform.rotation;
            if (Physics.CheckBox(center, half, rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return 0f;
            return Physics.BoxCast(center, half, _lane.Normal, out var hit, rotation, maximum + Headroom,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? Mathf.Min(maximum, hit.distance - Headroom) : maximum;
        }

        private readonly List<int> _patch = new();
        private readonly List<int> _islandCenters = new();
        private readonly List<float> _islandHeights = new();

        private void AddFeatures(ref int islands, ref int caves, ref int bridges)
        {
            if (_nx < 6 || _nz < 6 || _settings.maximumHeight < 0.21f) return;
            var count = Mathf.CeilToInt(_nx * _nz * _step * _step * _settings.density * 1.8f);
            for (var pass = 0; pass < 2; pass++)
            {
                var arch = _layout == Layout.Caverns ? pass == 0 : pass == 1;
                if (arch && _layout == Layout.Islands) continue;
                var attempts = Mathf.Min(70, (arch ? caves : islands) * 14);
                for (var trial = 0; trial < attempts && count > 0 && (arch ? caves : islands) > 0; trial++)
                {
                    var x = Random.Range(2, _nx-2);
                    var z = Random.Range(2, _nz-2);
                    var id = Id(x,z);
                    if (_route[id] || _free[id] < 0.21f || (_cells[id] & Roof) != 0) continue;
                    var angle = arch ? (_nx > _nz ? 0f : Mathf.PI * 0.5f) + Random.Range(-0.32f,0.32f) : Random.value * Mathf.PI;
                    var axis = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                    var width = Mathf.Max(2.1f * _step, Random.Range(0.16f, 0.26f) * _settings.scale);
                    var length = width * Random.Range(1.05f, arch ? 1.95f : 1.55f);
                    if (arch)
                    {
                        width = Mathf.Max(width,0.24f);
                        if (_layout == Layout.Caverns) length = Random.Range(0.29f,0.55f) * _settings.scale;
                    }
                    if (!FindPatch(x,z,axis,width,length,arch,out var low,out var high)) continue;
                    var height = Random.Range(low, Mathf.Min(high, low + (arch ? 0.09f : 0.04f)));
                    if (arch && !TunnelClear(id,axis,length)) continue;
                    if (!arch && !EnsureApproach(height)) continue;
                    foreach (var cell in _patch)
                    {
                        _cells[cell] |= Roof;
                        foreach (var corner in _corners)
                        {
                            var k = cell + corner;
                            var delta = _points[k] - Center(id);
                            var side = Mathf.Abs(Vector2.Dot(delta,axis)) / width;
                            var rock = Mathf.PerlinNoise(_points[k].x * 3f + 32, _points[k].y * 3f + 24);
                            _top[k] = height - 0.017f * rock;
                            if (arch)
                            {
                                var archFactor = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0.46f,0.87f,side));
                                _bottom[k] = Mathf.Lerp(height - 0.05f, _ground[k], archFactor);
                            }
                            else
                            {
                                var d = Mathf.Clamp01(delta.magnitude / length);
                                _bottom[k] = height - 0.045f - (1f - d) * 0.055f * rock;
                            }
                        }
                    }
                    if (arch) caves--;
                    else
                    {
                        islands--;
                        _islandCenters.Add(id);
                        _islandHeights.Add(height);
                    }
                    count--;
                }
            }

            // Соединяем ближайшие подходящие берега. Не прорезаем своды и мебель.
            for (var a = 1; a < _islandCenters.Count && bridges > 0; a++)
            {
                var best = -1;
                var length = 2.4f * _settings.scale;
                var start = Center(_islandCenters[a]);
                for (var b = 0; b < a; b++)
                {
                    var distance = Vector2.Distance(start, Center(_islandCenters[b]));
                    if (distance >= length || Mathf.Abs(_islandHeights[a] - _islandHeights[b]) > distance * 0.19f) continue;
                    best = b;
                    length = distance;
                }
                if (best < 0) continue;
                if (Connect(a,best)) { bridges--; continue; }
                for (var b = 0; b < a; b++)
                {
                    if (b == best) continue;
                    var distance = Vector2.Distance(start, Center(_islandCenters[b]));
                    if (distance > 2.4f * _settings.scale || Mathf.Abs(_islandHeights[a] - _islandHeights[b]) > distance * 0.19f) continue;
                    if (Connect(a,b)) { bridges--; break; }
                }
            }
        }

        private readonly int[] _corners;

        private bool FindPatch(int x, int z, Vector2 axis, float width, float length, bool arch,
            out float low, out float high)
        {
            _patch.Clear();
            low = 0f;
            high = _settings.maximumHeight;
            var origin = Center(Id(x,z));
            var extent = Mathf.CeilToInt((width + length) / _step);
            for (var j = z - extent; j <= z + extent; j++)
            for (var i = x - extent; i <= x + extent; i++)
            {
                var delta = new Vector2(i - x, j - z) * _step;
                var u = Vector2.Dot(delta,axis) / width;
                var v = Vector2.Dot(delta,Vector2.Perpendicular(axis)) / length;
                var edge = arch ? u*u*u*u + v*v*v*v : u*u + v*v;
                if (edge > 0.9f + 0.23f * Mathf.PerlinNoise(origin.x + i * 0.35f, origin.y + j * 0.35f)) continue;
                if (i < 1 || j < 1 || i >= _nx-1 || j >= _nz-1) return false;
                var cell = Id(i,j);
                if (_approaches.Contains(cell) || (_route[cell] && !arch) || _free[cell] == 0f || (arch && (_cells[cell] & Land) == 0)) return false;
                for (var dz = -1; dz <= 1; dz++)
                for (var dx = -1; dx <= 1; dx++)
                    if ((_cells[Id(i+dx,j+dz)] & Roof) != 0) return false;
                low = Mathf.Max(low, ((_cells[cell] & Land) != 0 ? Highest(cell) : 0f) + (arch ? 0.25f : 0.155f));
                high = Mathf.Min(high, _free[cell]);
                if (low > high) return false;
                _patch.Add(cell);
            }
            return _patch.Count >= 8;
        }

        // Дальность штатного прыжка 26 см, предельный подъём 18 см.
        // Сначала ищем подходящий берег, затем пробуем создать полку на склоне.
        private bool TunnelClear(int id, Vector2 axis, float length)
        {
            var center = Center(id);
            var direction = Vector2.Perpendicular(axis);
            for (var d = -length-0.12f; d <= length+0.12f; d += _step * 0.5f)
            {
                var p = center + direction * d;
                var x = Mathf.FloorToInt((p.x-_originX)/_step);
                var z = Mathf.FloorToInt((p.y-_originZ)/_step);
                if (x < 0 || z < 0 || x >= _nx || z >= _nz || _cells[Id(x,z)] != Land) return false;
            }
            for (var d = -length-0.12f; d <= length+0.12f; d += _step * 0.5f)
            {
                var p = center + direction * d;
                var i = Id(Mathf.FloorToInt((p.x-_originX)/_step), Mathf.FloorToInt((p.y-_originZ)/_step));
                _approaches.Add(i);
            }
            return true;
        }

        private bool EnsureApproach(float height)
        {
            var gap = Mathf.RoundToInt(BattleFighter.JumpReach / _step);
            if (gap < 2) return false;
            var ledge = -1;
            var level = height - 0.125f;
            foreach (var cell in _patch)
            {
                var cx = cell % _stride;
                var cz = cell / _stride;
                for (var direction = 0; direction < 4; direction++)
                {
                    var dx = direction == 0 ? 1 : direction == 1 ? -1 : 0;
                    var dz = direction == 2 ? 1 : direction == 3 ? -1 : 0;
                    var x = cx + dx * gap;
                    var z = cz + dz * gap;
                    if (x < 2 || z < 2 || x >= _nx-2 || z >= _nz-2) continue;
                    var i = Id(x,z);
                    if (_cells[i] != Land || _patch.Contains(i) || _approaches.Contains(i)) continue;
                    var clear = true;
                    for (var j = 1; j < gap; j++)
                    {
                        var crossing = Id(cx + dx * j,cz + dz * j);
                        if (_free[crossing] < height || (_cells[crossing] & Roof) != 0 ||
                            _patch.Contains(crossing) || Highest(crossing) > height - 0.035f) { clear = false; break; }
                    }
                    if (!clear) continue;
                    var start = Center(i);
                    var destination = Center(cell);
                    var origin = _lane.SurfacePoint(start.y,start.x,Highest(i)+BattleFighter.StandingHeight);
                    var landing = _lane.SurfacePoint(destination.y,destination.x,height+BattleFighter.StandingHeight);
                    for (var sample = 1; sample < 8; sample++)
                    {
                        var point = BattleFighter.JumpPoint(origin,landing,sample / 8f);
                        if (!Physics.CheckSphere(point + _lane.Normal * (BattleFighter.StandingHeight-BattleFighter.BodyRadius),
                            BattleFighter.BodyRadius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                        clear = false;
                        break;
                    }
                    if (!clear) continue;
                    var low = _ground[i];
                    foreach (var corner in _corners) low = Mathf.Min(low,_ground[i+corner]);
                    if (height - low <= 0.155f && Highest(i) - low < 0.035f)
                    {
                        for (var j = 1; j <= gap; j++) _approaches.Add(Id(cx+dx*j,cz+dz*j));
                        return true;
                    }
                    if (ledge >= 0 || level < Highest(i) || level - low > 0.115f) continue;
                    for (var j = z-1; j <= z+1 && clear; j++)
                    for (var k = x-1; k <= x+1; k++)
                    {
                        var neighbor = Id(k,j);
                        if (_cells[neighbor] != Land || _patch.Contains(neighbor) || _free[neighbor] < level)
                        { clear = false; break; }
                    }
                    if (clear) ledge = i;
                }
            }
            if (ledge < 0) return false;
            _approaches.Add(ledge);
            foreach (var corner in _corners) _ground[ledge+corner] = level;
            return true;
        }

        private bool Connect(int a, int b)
        {
            _patch.Clear();
            var start = Center(_islandCenters[a]);
            var end = Center(_islandCenters[b]);
            var delta = end - start;
            var length = delta.magnitude;
            var axis = delta / length;
            var radius = Mathf.Max(_step * 1.12f, 0.07f);
            for (var z = 0; z < _nz; z++)
            for (var x = 0; x < _nx; x++)
            {
                var i = Id(x,z);
                var offset = Center(i) - start;
                var along = Vector2.Dot(offset,axis);
                if (along < 0f || along > length || Mathf.Abs(Vector2.Dot(offset,Vector2.Perpendicular(axis))) > radius) continue;
                var y = Mathf.Lerp(_islandHeights[a], _islandHeights[b], along / length);
                if ((_cells[i] & Roof) != 0)
                {
                    if (Mathf.Abs(_top[i] - y) > 0.055f || (_cells[i] & Bridge) != 0) return false;
                    continue;
                }
                if (_approaches.Contains(i) || _free[i] < y + 0.02f || ((_cells[i] & Land) != 0 && Highest(i) > y - 0.065f)) return false;
                _patch.Add(i);
            }
            if (_patch.Count == 0) return false;
            foreach (var cell in _patch)
            {
                _cells[cell] |= Roof | Bridge;
                foreach (var corner in _corners)
                {
                    var k = cell + corner;
                    if (_top[k] > 0f) continue;
                    var t = Vector2.Dot(_points[k] - start,axis) / length;
                    _top[k] = Mathf.Lerp(_islandHeights[a], _islandHeights[b], t) - 0.01f;
                    _bottom[k] = _top[k] - 0.033f;
                }
            }
            return true;
        }

        private bool Build()
        {
            System.Array.Copy(_cells, _initial, _cells.Length);
            for (var z = 0; z < _nz; z += Chunk)
            for (var x = 0; x < _nx; x += Chunk)
            {
                var section = new Section { X = x, Z = z };
                Refresh(section);
                if (section.Mesh) _sections.Add(section);
            }
            return _sections.Count > 0;
        }

        private void Refresh(Section section)
        {
            _vertices.Clear();
            _sides.Clear();
            _indices.Clear();
            _uv.Clear();
            for (var z = section.Z; z < Mathf.Min(_nz,section.Z + Chunk); z++)
            for (var x = section.X; x < Mathf.Min(_nx,section.X + Chunk); x++)
            {
                var i = Id(x,z);
                if ((_cells[i] & Land) != 0) Emit(i,Land);
                if ((_cells[i] & Roof) != 0) Emit(i,Roof);
            }
            if (!section.Mesh)
            {
                if (_vertices.Count == 0) return;
                var go = new GameObject("Terrain section");
                go.transform.SetParent(_root.transform, false);
                section.Mesh = new Mesh { name = "Relief" };
                go.AddComponent<MeshFilter>().sharedMesh = section.Mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = _materials;
                renderer.SetPropertyBlock(_grass,0);
                renderer.SetPropertyBlock(_soil,1);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                section.Collider = go.AddComponent<MeshCollider>();
            }
            var mesh = section.Mesh;
            section.Collider.sharedMesh = null;
            mesh.Clear();
            if (_vertices.Count == 0) return;
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0,_uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(_indices,0,false);
            mesh.SetTriangles(_sides,1,false);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            section.Collider.sharedMesh = mesh;
        }

        private void Emit(int i, byte layer)
        {
            var upper = layer == Roof;
            var plank = upper && (_cells[i] & Bridge) != 0;
            var heights = upper ? _top : _ground;
            var start = _vertices.Count;
            for (var j = 0; j < 4; j++)
            {
                var k = i + _corners[j];
                var p = _points[k];
                var h = heights[k];
                _vertices.Add(new Vector3(p.x,h,p.y));
                _vertices.Add(new Vector3(p.x,upper ? _bottom[k] : 0.004f,p.y));
                var uv = new Vector2((p.x - _originX) / (_step * _nx), (p.y - _originZ) / (_step * _nz));
                _uv.Add(uv);
                _uv.Add(uv);
            }
            Quad(plank ? _sides : _indices,start,start+2,start+4,start+6);
            Quad(_sides,start+7,start+5,start+3,start+1);
            for (var j = 0; j < 4; j++)
            {
                var neighbor = i + (j == 0 ? -1 : j == 1 ? _stride : j == 2 ? 1 : -_stride);
                if (neighbor >= 0 && (_cells[neighbor] & layer) != 0) continue;
                var a = start + j * 2;
                var b = start + ((j + 1) % 4) * 2;
                Quad(_sides,a,a+1,b+1,b);
            }
        }

        private static void Quad(List<int> indices, int a, int b, int c, int d)
        {
            indices.Add(a); indices.Add(b); indices.Add(c);
            indices.Add(a); indices.Add(c); indices.Add(d);
        }

        internal bool TryTop(Vector3 foot, RaycastHit[] hits, out Vector3 point)
        {
            point = foot;
            var height = _settings.maximumHeight + 0.025f;
            var count = Physics.RaycastNonAlloc(foot + _lane.Normal * height, -_lane.Normal, hits,
                height, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var nearest = float.PositiveInfinity;
            for (var i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= nearest || hit.collider.transform.parent != _root.transform) continue;
                nearest = hit.distance;
                point = hit.point;
            }
            return !float.IsInfinity(nearest);
        }

        internal void Cut(Vector3 world, float radius)
        {
            var p = _root.transform.InverseTransformPoint(world);
            var r = radius * 0.43f;
            if (p.y < -r || p.y > _settings.maximumHeight + r) return;
            var x = Mathf.FloorToInt((p.x - _originX) / _step);
            var z = Mathf.FloorToInt((p.z - _originZ) / _step);
            var reach = Mathf.CeilToInt(r / _step) + 1;
            var changed = false;
            for (var j = Mathf.Max(0,z-reach); j < Mathf.Min(_nz,z+reach+1); j++)
            for (var k = Mathf.Max(0,x-reach); k < Mathf.Min(_nx,x+reach+1); k++)
            {
                var i = Id(k,j);
                if (_cells[i] == 0) continue;
                var d = (Center(i) - new Vector2(p.x,p.z)).sqrMagnitude;
                if (d > r*r) continue;
                var dy = Mathf.Sqrt(r*r-d);
                var before = _cells[i];
                if (p.y - dy <= Highest(i) && p.y + dy >= 0.004f) _cells[i] &= Roof | Bridge;
                if ((before & Roof) != 0)
                    foreach (var corner in _corners)
                    {
                        if (p.y - dy > _top[i+corner] || p.y + dy < _bottom[i+corner]) continue;
                        _cells[i] &= Land;
                        break;
                    }
                changed |= before != _cells[i];
            }
            if (!changed) return;
            _damaged = true;
            foreach (var s in _sections)
                if (s.X <= x+reach+1 && s.X+Chunk >= x-reach && s.Z <= z+reach+1 && s.Z+Chunk >= z-reach)
                    Refresh(s);
        }

        internal void Restore()
        {
            if (!_damaged) return;
            System.Array.Copy(_initial,_cells,_cells.Length);
            foreach (var section in _sections) Refresh(section);
            _damaged = false;
        }

        internal void Dispose()
        {
            if (_root) _root.SetActive(false);
            foreach (var section in _sections) Object.Destroy(section.Mesh);
            Object.Destroy(_root);
        }
    }
}
