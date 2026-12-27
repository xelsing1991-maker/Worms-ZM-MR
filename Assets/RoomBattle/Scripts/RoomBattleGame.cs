using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Meta.XR.MRUtilityKit;
using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace RoomBattle
{
    [DefaultExecutionOrder(-10000)]
    public sealed partial class RoomBattleGame : MonoBehaviour
    {
        private const string SpatialPermission = "com.oculus.permission.USE_SCENE";
        private readonly List<BattleLane> _lanes = new();
        private readonly ArenaCover _cover = new();
        private readonly ArenaSupplies _supplies = new();
        private readonly RoomCollision _roomCollision = new();
        private readonly List<BattleFighter> _fighters = new();
        private static readonly string[] MenuItems = { "Начать бой", "Загрузить комнату", "Сканировать заново", "Нарисовать арену", "Оружие", "Сложность ботов", "Бойцов в команде", "Траектория", "Таймер гранаты", "Назад", "Завершить бой", "Случайные позиции", "Стандартные настройки", "Выбор карты", "Править площадку", "К подготовке", "Уровни и острова", "Обновить объекты", "Перемешать бойцов", "Окружение", "Правила матча", "Управление", "Скорость ходьбы", "Чувствительность прицела", "Выстрел", "Время хода", "Плотность объектов", "Ветер", "Карта", "Объёмная карта", "Размер", "Создать", "Оружие и прицел", "Использовать найденную комнату", "Диагностика комнаты", "Своя сохранённая арена", "Комната и разметка", "Повторить бой", "Новая расстановка", "Главное меню", "Уровень", "Создать", "До внезапной смерти", "Внезапная смерть", "Интервал припасов", "Отступление", "Новый рельеф", "Как играть", "Изменить карту", "Тип рельефа", "Масштаб", "Расширенные настройки", "Готовые карты",
            "Команды и расстановка", "Режим боя", "Моя команда", "Число команд", "Здоровье", "Боеприпасы", "Первый ход", "Поверхность", "Зерно карты",
            "Прицел", "Мёртвая зона", "Вибрация", "Звук", "Вспышки", "Диагностика", "Комфорт", "Запомнить карту", "Загрузить карту", "Избранная карта", "Статистика", "Полигон", "Закрепить в комнате", "Открыть по якорю", "Качество", "Тема объектов", "Реплики", "Громкость речи", "Острова", "План поля", "Выйти из игры", "Мой отряд", "Отряд", "Капитан", "Состав", "Случайный кот", "Место в строю", "Взять весь отряд", "Справка и статистика", "Раздел" };
        private static readonly int[] MainMenu = { 0, 12, 51, 13, 90,
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            82
#endif
        };
        private static readonly int[] PauseMenu = { 9, 47, 21, 19, 0, 10 };
        private static readonly int[] SurfaceMenu = { 16, 29, 36, 73, 52, 71, 9 };
        private static readonly int[] HeadsetSideMenu = { 40, 50, 81, 19, 41, 9 };
        private static readonly int[] SideMenu = { 40, 50, 81, 41, 9 };
        private int[] SidePage => _desktop ? SideMenu : HeadsetSideMenu;
        private static readonly int[] RulesMenu = { 57, 58, 25, 27, 42, 43, 44, 45, 9 };
        private static readonly int[] AdvancedMenu = { 0, 53, 20, 21, 71, 9 };
        private static readonly int[] HeadsetAdvancedMenu = { 0, 53, 20, 21, 19, 71, 9 };
        private int[] AdvancedPage => _desktop ? AdvancedMenu : HeadsetAdvancedMenu;
        private static readonly int[] InfoMenu = { 47, 21, 72, 9 };
        private static readonly int[] HelpMenu = { 91, 9 };
        private static readonly string[] DeathLabels = { "1 HP", "Потеря HP", "Вода", "1 HP и вода" };
        private readonly Stack<(int[] Page, int Index)> _parents = new();
        private float _repeatAt;
        private int _repeatDirection;
        private static readonly int[] QuestRoomMenu = { 1, 60, 35, 75, 3, 2, 34, 9 };
        private bool _placingSavedArena;
        private Vector3? _savedArenaOrigin;
        private static readonly int[] ArenaMenu = { 0, 12, 51, 48, 18, 9 };
        private static readonly int[] EditMenu = { 49, 77, 46, 26, 17, 9 };
        private static readonly int[] DrawnEditMenu = { 14, 74, 49, 46, 26, 17, 9 };
        private static readonly int[] MapMenu = { 28, 15, 9 };
        private static readonly string[] LayoutNames = { "Случайный", "Холмы", "Острова", "Ярусы", "Пещеры", "Смешанный", "Два мыса" };
        // Оба экрана используют одни сохранённые правила и общую кнопку старта.
        private static readonly int[] FightMenu = { 0, 54, 13, 6, 5, 83, 9 };
        private static readonly int[] LocalFightMenu = { 0, 54, 13, 6, 83, 9 };
        private int[] StandardPage => _mode is Mode.Local or Mode.Practice ? LocalFightMenu : FightMenu;
        private static readonly int[] WeaponsMenu = { 4, 7, 8, 9 };
        private static readonly int[] VirtualMenu = { 30, 50, 77, 31, 9 };
        private static readonly int[] RoomFallbackMenu = { 33, 1, 2, 9 };
        private MRUKRoom _unmatchedRoom;
        [SerializeField] private ArenaRelief.Settings landscape = new();
        private int _virtualSize = 1;
        private static readonly int[] ArenaScales = { 1, 3, 10 };
        private int _scaleIndex = 2;
        private int ArenaScale => ArenaScales[_scaleIndex];
        private Vector2 VirtualDimensions => Mathf.Sqrt(ArenaScale) * (_virtualSize == 0 ?
            new Vector2(2.8f,2.2f) : _virtualSize == 1 ? new Vector2(4.4f,3.2f) : new Vector2(6.4f,4.4f));
        private static readonly int[] ControlsMenu = { 81, 22, 23, 24, 32, 68, 9 };
        private static readonly string[] MenuIconNames = { "play", "scan-line", "scan", "pencil-ruler", "crosshair",
            "bot", "users", "route", "timer", "arrow-left", "square", "shuffle", "settings", "layers", "move",
            "layers", "scan-line", "shuffle", "users", "layers", "layers", "settings", "move", "crosshair", "crosshair", "timer", "layers", "settings", "layers", "layers", "layers", "play", "crosshair", "scan-line", "info", "layers", "scan-line", "play", "shuffle", "arrow-left", "layers", "play", "timer", "settings", "layers", "timer", "shuffle", "info", "layers", "layers", "layers", "settings", "layers" };
        private int[] _menuPage = MainMenu;

        private const string RandomDeploymentKey = "RoomBattle.RandomDeployment";
        private bool _randomDeployment;
        private bool _menuHorizontalLatched, _weaponPicker;
        private WeaponType _pendingWeapon;
        private Vector2 _walkVelocity;
        private float _sideStep;
        private bool _confirmMatchAction;
        private bool _confirmRemoveSurface;
        private int _manualSurfaceSelection = -1;
        private const string GrenadeFuseKey = "RoomBattle.GrenadeFuse";
        private int _grenadeFuse;
        private const string TrajectoryKey = "RoomBattle.ShowTrajectory";
        private bool _showTrajectory;
        private LineRenderer _trajectory;
        private LineRenderer _blastPreview;
        private Material _trajectoryMaterial;
        private readonly Vector3[] _trajectoryPoints = new Vector3[70];
        private readonly RaycastHit[] _aimHits = new RaycastHit[24];
        private const string TeamSizeKey = "RoomBattle.TeamSize.v2";
        private int _teamSize;
        private const int MaxTeamSize = 32;
        private enum ArenaSource { Room, Drawn, Virtual, Side, Range }
        private ArenaSource _arenaSource;
        private ArenaSource SourceOf(BattleLane lane) => lane == _range ? ArenaSource.Range : lane.SideView ? ArenaSource.Side : lane.IsProcedural ? ArenaSource.Virtual :
            lane.IsManual ? ArenaSource.Drawn : ArenaSource.Room;
        private bool IsSelected(BattleLane lane) => lane && SourceOf(lane) == _arenaSource;
        private List<BattleLane> ArenaLanes => _lanes.Where(lane => IsSelected(lane) && lane.isActiveAndEnabled).ToList();
        private string ArenaName => _arenaSource == ArenaSource.Range ? "Полигон" : _arenaSource == ArenaSource.Side ? SideNames[_builtSide] : _arenaSource == ArenaSource.Room ? "Вся комната" :
            _arenaSource == ArenaSource.Drawn ? "Своя арена" : "Автоматическая VR-карта";
        private int RequestedTeamSize => _arenaSource == ArenaSource.Range ? RangeRows : _teamSize > 0 ? _teamSize : Mathf.Clamp(
            Mathf.CeilToInt(ArenaLanes.Sum(lane => lane.AvailableArea) * 1.5f),
            1, MaxTeamSize);
        private string TeamSizeLabel => _teamSize>0 ? _teamSize.ToString() :
            _preparedDeployment!=null ? $"Авто · {_preparedDeployment.Count/teamCount}" : "Авто";
        private static readonly float[] WalkSpeeds = { 0.15f, 0.22f, 0.32f };
        private static readonly float[] AimSpeeds = { 0.6f, 1f, 1.4f };
        private readonly int[] TurnTimes = { 30, 45, 60, 90 };
        private static readonly float[] ObjectDensities = { 0.6f, 1f, 1.5f };
        private static readonly string[] SettingLevels = { "низкая", "обычная", "высокая" };
        private int _walkSpeedIndex, _aimSpeedIndex, _turnTimeIndex, _densityIndex, _windIndex;
        private bool _pressToFire;
        private bool _manualPower, _fineAim, _aimBlocked;
        private bool PreviewVisible => _showTrajectory || _fineAim;
        private readonly float?[] _savedAngles = new float?[Enum.GetValues(typeof(WeaponType)).Length];
        private float WalkSpeed => WalkSpeeds[_walkSpeedIndex];
        private float AimSensitivity => AimSpeeds[_aimSpeedIndex];
        private float ObjectDensity => ObjectDensities[_densityIndex];
        private List<(BattleLane Lane, float Offset, float Lateral)> _preparedDeployment;
        private readonly List<GameObject> _deploymentMarkers = new();
        private int _confirmedCapacity;
        private static readonly string[] DifficultyNames = { "Новичок", "Лёгкая", "Средняя", "Сложная", "Эксперт" };
        private const string DifficultyKey = "RoomBattle.BotLevel";
        private int _difficulty;
        private BattleFighter _active;
        private TextMesh _status;
        private Renderer _statusRenderer;
        private Transform _statusBackdrop;
        private Material _statusBackdropMaterial;
        private Texture2D _panelTexture;
        private Sprite _panelSprite, _focusSprite;
        private MeshRenderer _walkArrow;
        private Mesh _walkArrowMesh;
        private Material _walkArrowMaterial;
        private SpriteRenderer _weaponIcon;
        private SpriteRenderer _menuLogo;
        private Transform _battleButtons;
        private Transform _weaponGrid;
        private SpriteRenderer[] _weaponTiles;
        private TextMesh[] _stock;
        private SpriteRenderer _armoryButton;
        private SpriteRenderer _pauseButton;
        private SpriteRenderer _panelPointer;
        private Sprite _menuIcon;
        private WeaponType _displayedWeapon;
        private const string MixedRealityKey = "RoomBattle.MixedReality";
        private bool _mixedReality;
        private OVRCameraRig _rig;
        private MRUK _mruk;
        private SpriteRenderer _aimMarker;
        private LineRenderer _manualPreview;
        private LineRenderer _manualPointer;
        private Vector3? _manualStart;
        private Vector3? _manualEnd;
        private int _manualBaseline;
        private bool _manualContour;
        private Material _manualPreviewMaterial;
        private bool _manualHeightLatched;
        private Vector2Int _manualDimensions;
        private readonly List<Vector3> _manualPoints = new();
        private bool _manualSetup, _menuOpen, _sceneLoading, _busy;
        private int _menuIndex;
        
        private float _retreatUntil = -1f;
        private float _nextReaction, _nextAimPreview, _passUntil, _statusUntil;
        private float _aimAngle = 45f, _shotSpeed = 1.8f;
        private const float FullChargeSeconds = 1.35f;
        private float _chargeStartedAt = -1f;
        private float _nextCombatHudUpdate;
        private float _idleAimRefresh, _lastAimAngle, _lastAimPower;
        private Vector3 _lastAimPosition, _lastAimDirection;
        private readonly float[] _savedShotSpeeds = new float[Enum.GetValues(typeof(WeaponType)).Length];
        private Vector3 _aimHeading;
        private WeaponType _weapon;
        private float TurnDuration => TurnTimes[_turnTimeIndex];
        private float _currentTurnDuration;
        private readonly int[] _lastTeamSlot = new int[MaxTeams];
        private float _turnRemaining;
        private int _turnTeam;
        private readonly BotShotPlanner _bot = new();
        private Vector3 _wind;
        private float _hapticEndsAt;
        private readonly int[,] _ammo = new int[MaxTeams, Enum.GetValues(typeof(WeaponType)).Length];
        private readonly int[] _teamTurns = new int[MaxTeams];
        private bool _botTriedRelocation;
        private Vector3? _botWalkTarget;
        private bool _botPlannedWalk;
        private string _lastStatus;

        private void Start()
        {
            Time.fixedDeltaTime = 1f / 72f;
            LoadRules();
            LoadSquad();
            _quality = Setting("Quality",1,0,QualityCount-1);
            if (PlayerPrefs.HasKey("RoomBattle.Quality")) ApplyQuality();
            matchSeconds = Mathf.Max(1, PlayerPrefs.GetInt("RoomBattle.MatchSeconds", matchSeconds));
            suddenDeath = (SuddenDeath)Mathf.Clamp(PlayerPrefs.GetInt("RoomBattle.Death", (int)suddenDeath),0,3);
            supplyInterval = Mathf.Max(1,PlayerPrefs.GetInt("RoomBattle.Supply",supplyInterval));
            retreatSeconds = Mathf.Max(0, PlayerPrefs.GetFloat("RoomBattle.Retreat", retreatSeconds));
            _sideIndex = Mathf.Clamp(PlayerPrefs.GetInt("RoomBattle.Side",IslandCatalog.FirstMap),0,SideNames.Length-1);
            _randomDeployment = PlayerPrefs.GetInt(RandomDeploymentKey, 1) != 0;
            var manager = FindFirstObjectByType<OVRManager>();
            if (manager) manager.shouldBoundaryVisibilityBeSuppressed = false;
            _grenadeFuse = Mathf.Clamp(PlayerPrefs.GetInt(GrenadeFuseKey,
                Mathf.RoundToInt(WeaponBalance.Get(WeaponType.Grenade).fuse)), 1, 5);
            _showTrajectory = PlayerPrefs.GetInt(TrajectoryKey, 1) != 0;
            _difficulty = Mathf.Clamp(PlayerPrefs.GetInt(DifficultyKey, 1 + PlayerPrefs.GetInt("RoomBattle.BotDifficulty",1)), 0, DifficultyNames.Length - 1);
            _teamSize = Mathf.Clamp(PlayerPrefs.GetInt(TeamSizeKey, initialTeamSize), 0, MaxTeamSize);
            _scaleIndex = Mathf.Clamp(PlayerPrefs.GetInt("RoomBattle.ArenaScale", 2), 0, ArenaScales.Length-1);
            _virtualSize = Mathf.Clamp(PlayerPrefs.GetInt("RoomBattle.VirtualSize", 1), 0, 2);
            _walkSpeedIndex = Mathf.Clamp(PlayerPrefs.GetInt("RoomBattle.WalkSpeed", 1), 0, 2);
            _aimSpeedIndex = Mathf.Clamp(PlayerPrefs.GetInt("RoomBattle.AimSpeed", 1), 0, 2);
            TurnTimes[1] = turnSeconds;
            _turnTimeIndex = Mathf.Clamp(PlayerPrefs.GetInt("RoomBattle.TurnTime", 1), 0, 3);
            _densityIndex = Mathf.Clamp(PlayerPrefs.GetInt("RoomBattle.ObjectDensity", 1), 0, 2);
            _windIndex = Mathf.Clamp(PlayerPrefs.GetInt("RoomBattle.Wind", 1), 0, 2);
            _pressToFire = PlayerPrefs.GetInt("RoomBattle.PressToFire", 0) != 0;
            _rig = FindFirstObjectByType<OVRCameraRig>();
            _mixedReality = !_desktop && PlayerPrefs.GetInt(MixedRealityKey, 1) != 0;
            EnsurePassthrough();
            if (Application.isBatchMode) CreateInterface();
            else StartCoroutine(OpenFirstMenu());
        }

        private void CreateInterface()
        {
            BattleAudio.Prepare(transform);
            CreateStatusPanel();
            CreateAimMarker();
            _arenaSource = _mixedReality ? ArenaSource.Room : ArenaSource.Virtual;
            OpenMenu();
            if (RoomLoadDiagnostics.RequestedAtLaunch()) StartCoroutine(DiagnoseRoomLoad());
        }

        private IEnumerator DiagnoseRoomLoad()
        {
            using var diagnostics = new RoomLoadDiagnostics();
            diagnostics.Record("start");
            yield return LoadRoom();
            diagnostics.Record($"done. source={_arenaSource}, surfaces={ArenaLanes.Count}, status={_lastStatus}");
        }

        private System.Threading.Tasks.Task<MRUK.LoadDeviceResult> _roomQuery;

        private IEnumerator LoadRoom()
        {
            if (_sceneLoading) yield break;
            _unmatchedRoom = null;
            Debug.Log("ROOM_BATTLE_SCENE_LOAD requested");
            if (_roomQuery != null && !_roomQuery.IsCompleted)
            {
                OpenMenu("Предыдущий запрос комнаты ещё выполняется. Ручная разметка доступна.", SurfaceMenu);
                yield break;
            }
            _sceneLoading = true;
            SetStatus("Ждём подключения шлема");
            yield return WaitForRoomFocus();
            if (!HasRoomFocus()) { CancelRoomLoadWithoutFocus(); yield break; }
            SetStatus("Проверяем доступ к комнате");
            yield return EnsureSpatialPermission();
#if UNITY_ANDROID
            if (!Permission.HasUserAuthorizedPermission(SpatialPermission))
            {
                _sceneLoading = false;
                OpenRoomLoadFailure("Разреши доступ к пространственным данным Quest или выбери свою арену.", 3);
                yield break;
            }
#endif
            yield return WaitForRoomFocus();
            if (!HasRoomFocus()) { CancelRoomLoadWithoutFocus(); yield break; }
            _mruk = MRUK.Instance ?? FindFirstObjectByType<MRUK>();
            if (_mruk == null)
            {
                _sceneLoading = false;
                OpenMenu("Модуль чтения комнаты недоступен.", SurfaceMenu);
                yield break;
            }
            SetStatus("Читаем сохранённую комнату");
            _mruk.EnableWorldLock = true;
            yield return new WaitForSecondsRealtime(0.5f);
            if (!HasRoomFocus()) yield return WaitForRoomFocus();
            if (!HasRoomFocus()) { CancelRoomLoadWithoutFocus(); yield break; }
#if UNITY_ANDROID && !UNITY_EDITOR
            var xrDeadline = Time.realtimeSinceStartup + 5f;
            while (HasRoomFocus() && !HasOpenXrSession() && Time.realtimeSinceStartup < xrDeadline)
                yield return null;
            if (!HasRoomFocus()) { CancelRoomLoadWithoutFocus(); yield break; }
            if (!HasOpenXrSession())
            {
                _sceneLoading = false;
                Debug.LogWarning($"ROOM_BATTLE_SCENE_LOAD: OpenXR session unavailable; pluginInitialized={OVRPlugin.initialized}");
                OpenMenu("OpenXR ещё не готов. Попробуй загрузить комнату снова.", SurfaceMenu);
                yield break;
            }
#endif
            var task = _roomQuery = QuerySavedRoom(MRUK.SceneModel.V2FallbackV1);
            yield return WaitForRoomQuery(task);
            if (!task.IsCompleted) { HandleRoomQueryTimeout(); yield break; }
            if (task.Status == System.Threading.Tasks.TaskStatus.RanToCompletion &&
                task.Result is MRUK.LoadDeviceResult.Failure or MRUK.LoadDeviceResult.NoRoomsFound
                    or MRUK.LoadDeviceResult.FailureDataIsInvalid)
            {
                Debug.LogWarning($"ROOM_BATTLE_SCENE_RETRY: {task.Result}; V1");
                SetStatus("Повторно запрашиваем комнату");
                yield return new WaitForSecondsRealtime(0.6f);
                yield return WaitForRoomFocus();
                if (!HasRoomFocus()) { CancelRoomLoadWithoutFocus(); yield break; }
                task = _roomQuery = QuerySavedRoom(MRUK.SceneModel.V1);
                yield return WaitForRoomQuery(task);
                if (!task.IsCompleted) { HandleRoomQueryTimeout(); yield break; }
            }
            if (task.Status != System.Threading.Tasks.TaskStatus.RanToCompletion || task.Result != MRUK.LoadDeviceResult.Success)
            {
                _sceneLoading = false;
                var reason = task.Status == System.Threading.Tasks.TaskStatus.RanToCompletion
                    ? task.Result.ToString() : task.Exception?.GetBaseException().Message ?? task.Status.ToString();
                Debug.LogError($"ROOM_BATTLE_SCENE_LOAD: {reason}");
                if (task.Status == System.Threading.Tasks.TaskStatus.RanToCompletion &&
                    task.Result == MRUK.LoadDeviceResult.Failure && HasRoomFocus() &&
                    (_roomAnchorProbe == null || _roomAnchorProbe.IsCompleted))
                    _roomAnchorProbe = LogSavedAnchorStatus();
                var hint = reason switch
                {
                    nameof(MRUK.LoadDeviceResult.NoRoomsFound) => "Сохранённых комнат нет. Выбери «Сканировать заново».",
                    nameof(MRUK.LoadDeviceResult.NoScenePermission) => "Quest не дал доступ к данным помещения.",
                    nameof(MRUK.LoadDeviceResult.FailurePermissionInsufficient) => "Служба пространственных данных Quest отклонила запрос комнаты.",
                    nameof(MRUK.LoadDeviceResult.NotInitialized) => "OpenXR ещё не готов. Вернись в игру и выбери «Загрузить комнату».",
                    nameof(MRUK.LoadDeviceResult.DiscoveryOngoing) => "Quest ещё обрабатывает запрос комнаты. Попробуй загрузить её снова.",
                    nameof(MRUK.LoadDeviceResult.FailureRateLimited) => "Служба Quest временно ограничила запросы. Попробуй позже.",
                    nameof(MRUK.LoadDeviceResult.Failure) => "Quest не смог прочитать сохранённую комнату. Доступна ручная разметка.",
                    _ => $"Чтение сохранённой комнаты не удалось: {reason}."
                };
                var surfaceAction = reason switch
                {
                    nameof(MRUK.LoadDeviceResult.NoRoomsFound) => 2,
                    nameof(MRUK.LoadDeviceResult.NoScenePermission) or
                    nameof(MRUK.LoadDeviceResult.FailurePermissionInsufficient) => 3,
                    _ => 1
                };
                OpenRoomLoadFailure(hint, surfaceAction);
                yield break;
            }
            SetStatus("Определяем положение арены");
            var localizationDeadline = Time.realtimeSinceStartup + 2f;
            var room = ResolveRoomAtHeadset();
            while (!room && _mruk.Rooms.Count > 0 && HasRoomFocus() &&
                   Time.realtimeSinceStartup < localizationDeadline)
            {
                yield return new WaitForSecondsRealtime(0.1f);
                room = ResolveRoomAtHeadset();
            }
            if (!HasRoomFocus()) { CancelRoomLoadWithoutFocus(); yield break; }
            _sceneLoading = false;
            if (!room)
            {
                var rooms = _mruk.Rooms.Where(candidate => candidate).ToList();
                Debug.LogWarning($"ROOM_BATTLE_SCENE_ROOM: no headset match, saved={rooms.Count}");
                if (rooms.Count == 1)
                {
                    _unmatchedRoom = rooms[0];
                    OpenMenu("Quest загрузил одну комнату, но не определил положение шлема.\n" +
                        "Если ты в этой комнате, проверь совпадение контура с полом.", RoomFallbackMenu);
                }
                else
                    OpenRoomLoadFailure(rooms.Count == 0 ? "Quest не вернул сохранённую комнату." :
                        "Найдено несколько комнат. Встань внутри нужной комнаты и повтори загрузку.", 1);
                yield break;
            }
            PrepareScannedRoom(room);
        }

        private void PrepareScannedRoom(MRUKRoom room)
        {
            if (!room)
            {
                OpenRoomLoadFailure("Сохранённая комната больше недоступна. Загрузи её снова.", 1);
                return;
            }

            var scannedLanes = BuildLanes(room);
            if (scannedLanes.Count == 0)
            {
                Debug.LogWarning($"ROOM_BATTLE_SCENE_NO_SURFACES anchors={room.Anchors.Count}");
                OpenRoomLoadFailure(_placement == Placement.Room ? "В скане нет пригодных площадок." :
                    "Поверхность не найдена. Выбери всю комнату или ручную разметку.", 3);
                return;
            }
            var colliderCount = _roomCollision.Rebuild(room, scannedLanes.All(lane => lane.MeshSupport));
            ResetMatch();
            ClearScannedLanes();
            _lanes.AddRange(scannedLanes);
            Debug.Log($"ROOM_BATTLE_SCENE_LOADED surfaces={scannedLanes.Count} colliders={colliderCount}");
            SetArenaSource(ArenaSource.Room);
            SetRealityMode(true);
            OpenMenu(page: ArenaMenu);
            RegenerateArena();
        }

        private MRUKRoom ResolveRoomAtHeadset()
        {
            var head = _rig ? _rig.centerEyeAnchor : Camera.main?.transform;
            if (!head) return null;
            var reported = _mruk.GetCurrentRoom();
            if (reported && reported.IsPositionInRoom(head.position)) return reported;
            foreach (var candidate in _mruk.Rooms)
                if (candidate && candidate.IsPositionInRoom(head.position)) return candidate;

            // Some scans lack reliable ceiling height. The outline is sufficient only when unique.
            MRUKRoom match = null;
            foreach (var candidate in _mruk.Rooms)
            {
                if (!candidate || !candidate.IsPositionInRoom(head.position, false)) continue;
                if (match) return null;
                match = candidate;
            }
            return match;
        }

        private static IEnumerator WaitForRoomQuery(System.Threading.Tasks.Task<MRUK.LoadDeviceResult> query)
        {
            var deadline = Time.realtimeSinceStartup + 20f;
            while (!query.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
        }

        private void HandleRoomQueryTimeout()
        {
            _sceneLoading = false;
            Debug.LogWarning("ROOM_BATTLE_SCENE_QUERY timeout; native request still pending");
            OpenRoomLoadFailure("Quest не ответил за 20 секунд.", 3);
        }

        private void OpenRoomLoadFailure(string message, int surfaceAction)
        {
            _lanes.RemoveAll(lane => !lane);
            if (ActiveFighterLostSurface() || _fighters.Any(fighter => fighter && !fighter.Lane))
            {
                ResetMatch();
                message += "\nБой завершён: одна из площадок исчезла.";
            }
            if (_lanes.Count == 0)
            {
                var page = QuestRoomMenu;
                OpenMenu(message, page, Array.IndexOf(page, surfaceAction));
                return;
            }
            var canResume = _active && _active.Lane;
            OpenMenu($"{message}\nПрежняя арена доступна: {_lanes.Count} площадок.",
                canResume ? PauseMenu : MainMenu, 0);
        }

        private System.Threading.Tasks.Task _roomAnchorProbe;

        private async System.Threading.Tasks.Task<MRUK.LoadDeviceResult> QuerySavedRoom(MRUK.SceneModel model)
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
#if UNITY_ANDROID && !UNITY_EDITOR
            var permission = Permission.HasUserAuthorizedPermission(SpatialPermission);
#else
            var permission = true;
#endif
            Debug.Log($"ROOM_BATTLE_SCENE_QUERY start model={model} permission={permission} focused={HasRoomFocus()}");
            try
            {
                var result = await _mruk.LoadSceneFromDevice(false, true, model);
                Debug.Log($"ROOM_BATTLE_SCENE_QUERY end model={model} result={result} ms={timer.ElapsedMilliseconds}");
                return result;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                throw;
            }
        }

        private static async System.Threading.Tasks.Task LogSavedAnchorStatus()
        {
            try
            {
                var anchors = new List<OVRAnchor>();
                var layouts = await OVRAnchor.FetchAnchorsAsync(anchors, new OVRAnchor.FetchOptions
                {
                    SingleComponentType = typeof(OVRRoomLayout)
                });
                Debug.Log($"ROOM_BATTLE_SCENE_PROBE layout status={layouts.Status} count={anchors.Count}");
                if (layouts.Success && anchors.Count > 0) return;
                anchors.Clear();
                var meshes = await OVRAnchor.FetchAnchorsAsync(anchors, new OVRAnchor.FetchOptions
                {
                    SingleComponentType = typeof(OVRRoomMesh)
                });
                Debug.Log($"ROOM_BATTLE_SCENE_PROBE mesh status={meshes.Status} count={anchors.Count}");
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"ROOM_BATTLE_SCENE_PROBE failed: {exception}");
            }
        }

        private static bool HasRoomFocus()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return Application.isFocused && OVRManager.hasVrFocus;
#else
            return true;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static bool HasOpenXrSession() =>
            OVRPlugin.initialized && OVRPlugin.GetNativeOpenXRSession() != 0;
#endif

        private static IEnumerator WaitForRoomFocus()
        {
            var deadline = Time.realtimeSinceStartup + 15f;
            while (!HasRoomFocus() && Time.realtimeSinceStartup < deadline) yield return null;
        }

        private void CancelRoomLoadWithoutFocus()
        {
            _sceneLoading = false;
            Debug.LogWarning("ROOM_BATTLE_SCENE_LOAD: VR focus not acquired");
            OpenMenu("VR-сессия не активна. Вернись в игру и загрузи комнату снова.", SurfaceMenu);
        }

        private IEnumerator EnsureSpatialPermission()
        {
#if UNITY_ANDROID
            if (Permission.HasUserAuthorizedPermission(SpatialPermission)) yield break;
            var finished = false;
            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ => finished = true;
            callbacks.PermissionDenied += _ => finished = true;
            Permission.RequestUserPermission(SpatialPermission, callbacks);
            var timeout = Time.realtimeSinceStartup + 20f;
            yield return new WaitUntil(() => finished || Time.realtimeSinceStartup >= timeout);
#else
            yield return null;
#endif
        }

        private const float StrongWindStep=.27f;

        private void Update()
        {
            bool inBattle=_active && !_menuOpen && !_launchBusy && !_sceneLoading && !_manualSetup &&
                !_placingSavedArena && !_handoff && _trackingLostAt<0 && Time.timeScale>0f && Application.isFocused;
            var listener=_rig ? _rig.centerEyeAnchor : (_desktop ? _desktop.transform : null);
            BattleAudio.Background(inBattle,_wind/(3f*StrongWindStep),listener ? listener.right : Vector3.right);
            if (_tracerCount>0) FadeTracers();
            if (_panelPointer) _panelPointer.enabled = false;
            if (_hapticEndsAt > 0f && Time.unscaledTime >= _hapticEndsAt) StopHaptics();
            if (_launchBusy || _sceneLoading)
            {
                DrawLoading();
                return;
            }
            HideLoading();
            if (_desktop && !_menuOpen && !_weaponPicker && _active && !_handoff)
                UpdateDesktopView();
            UpdateStatusPose();
            UpdateDiagnostics();
            FaceCaption();
            UpdateWalkArrow();
            if (!_menuOpen) _supplies.Tick(Time.deltaTime, _waterY);
            if (!TrackingAvailable()) return;
            if (_handoff)
            {
                if (Press(OVRInput.Button.One)) { _handoff = false; ResumeFight(); }
                return;
            }
            if (Press(OVRInput.Button.Start))
            {
                if (_placingSavedArena) CancelSavedArenaPlacement();
                else if (_manualSetup) ExitManualSetup();
                else if (_menuOpen && _active && _manualSurfaceSelection < 0) ResumeFight();
                else if (_menuOpen) CloseMenu();
                else OpenMenu();
                return;
            }
            if (_placingSavedArena) { UpdateSavedArenaPlacement(); return; }
            if (_menuOpen) { UpdateMenu(); return; }
            if (_manualSetup) { UpdateManualSetup(); return; }
            if (_battleButtons.gameObject.activeSelf && UpdateBattleButtons()) return;
            if (ActiveFighterLostSurface())
            {
                OpenRoomLoadFailure("Quest больше не видит площадку активного бойца.", 1);
                return;
            }
            if (!_active) return;
            if (Time.time >= _nextReaction)
            {
                _nextReaction = Time.time + 0.12f;
                bool hand = TryGetControllerTip(out var tip) && !_desktop;
                foreach (var f in _fighters)
                {
                    if (!f || f.Removed || f.Health <= 0) continue;
                    if (BattleProjectile.IsNear(f.transform.position,0.28f))
                    {
                        f.React();
                        Say(Cue.Danger,f.transform.position);
                    }
                    else if (hand && (f.transform.position-tip).sqrMagnitude<0.0256f)
                    {
                        f.React();
                        Say(Cue.Wave,f.transform.position,f);
                    }
                }
            }
            if (TickMatch()) return;
            if (_active.Health <= 0) { FinishAction(); return; }
            _turnRemaining = Mathf.Max(0f, _turnRemaining - Time.deltaTime);
            if (_turnRemaining <= 0f)
            {
                FinishAction();
                return;
            }
            if (!HumanTurn)
            {
                if (Time.time < _botReady || _active.IsJumping) return;
                if (Time.time - _botReady < 3f && _active.Health <= _active.MaxHealth * 0.75f && _turnRemaining > 8f &&
                    _supplies.TryFindMedicalOffset(_active, 0.45f, out var medicalOffset))
                {
                    var step = Vector2.ClampMagnitude(medicalOffset, Mathf.Min(Time.deltaTime, 0.05f) * WalkSpeed);
                    if (_active.Move(step.x, step.y))
                    {
                        _bot.Reset(_difficulty);
                        return;
                    }
                }
                if (!_active.Frozen && WalkBotToPosition() || _active.IsJumping) return;
                var planned = _bot.Step(_active, _fighters, _wind, this);
                if (_bot.HasShot) _active.Aim(_bot.Angle,_bot.Weapon,_bot.Heading);
                if ((planned || _turnRemaining <= 2f) && _turnRemaining <= _currentTurnDuration - 0.8f)
                {
                    if (!_bot.HasShot)
                    {
                        if (!_active.Frozen && !_botTriedRelocation && _turnRemaining > 4f && TryRelocateBot())
                        {
                            _bot.Reset(_difficulty);
                            return;
                        }
                        FinishAction();
                        return;
                    }
                    var angleError = WeaponBalance.Get(_bot.Weapon).hitscan ? (_difficulty < 2 ? 2f : 0f) :
                        _difficulty switch { 0=>12f, 1=>7f, 2=>2f, 3=>0.5f, _=>0f };
                    var angle = Mathf.Clamp(_bot.Angle + UnityEngine.Random.Range(-angleError, angleError),
                        BotShotPlanner.MinAngle, BotShotPlanner.MaxAngle);
                    Fire(_bot.Weapon, angle, _bot.Speed);
                }
                return;
            }
            if (_weaponPicker) { UpdateWeaponPicker(); return; }
            var movement = ReadMoveStick();
            if (_active.IsJumping)
            {
                _chargeStartedAt = -1f;
                ClearAimPreview();
                return;
            }
            if (_chargeStartedAt < 0 && Armory) { OpenWeaponPicker(); return; }
            if (_chargeStartedAt < 0 && SwitchFighter) { CancelGrab(); SelectTeammate(); return; }
            if (!_desktop && _chargeStartedAt >= 0f && !OVRInput.IsControllerConnected(OVRInput.Controller.RTouch))
                _chargeStartedAt = -1f;
            movement = MovementRelativeToView(movement);
            if (PickingSecondPoint && Press(OVRInput.Button.Two))
            {
                CancelGrab();
                BattleAudio.Back();
                return;
            }
            if (_chargeStartedAt >= 0f && Press(OVRInput.Button.Two))
            {
                _chargeStartedAt = -1f;
                _walkVelocity = Vector2.zero;
                RefreshStatus();
                return;
            }
            if (_chargeStartedAt < 0f && Press(OVRInput.Button.Two))
            {
                if (_manualLock)
                {
                    _manualLock=null;
                    _passUntil=_nextAimPreview=_nextCombatHudUpdate=0f;
                    BattleAudio.Back();
                    return;
                }
                if (_manualPower && !_pressToFire)
                {
                    _manualPower = false;
                    _passUntil = 0f;
                    RefreshStatus();
                    return;
                }
                if (_passUntil > Time.unscaledTime) FinishAction();
                else
                {
                    _passUntil = Time.unscaledTime + 1.5f;
                    SetStatus(_desktop ? "Ещё раз ПКМ или Esc — пропустить ход" : "Нажми B ещё раз, чтобы пропустить ход.");
                }
                return;
            }
            var aimProfile=WeaponBalance.Get(_weapon);
            bool homing=aimProfile.flight==FlightKind.Magnet;
            if (homing && (_desktop ? Input.GetKeyDown(KeyCode.R) : Press(OVRInput.Button.Three)))
                NextHomingTarget(aimProfile);
            if (_chargeStartedAt >= 0f || PickingSecondPoint)
            {
                _walkVelocity = Vector2.zero;
            }
            else if (Press(OVRInput.Button.One) || Press(OVRInput.Button.Three) && !homing && !aimProfile.Targeted && !aimProfile.hitscan)
            {
                _walkVelocity = Vector2.zero;
                if (_active.Jump(movement, _surfaces))
                {
                    ClearAimPreview();
                    return;
                }
            }
            else if (WalkPlayer(movement) && _active.Lane.SideView)
                _aimHeading = _active.Facing;
            if (_active.IsJumping) return;
            var aim = RightStick;
            if (aimProfile.hitscan && (_desktop ? Input.GetKeyDown(KeyCode.R) : Press(OVRInput.Button.Three)))
                NextSight(aimProfile);
            if (aimProfile.Targeted)
            {
                AimStrike(aimProfile,aim);
                if (TriggerDown)
                {
                    Fire(_weapon,aimProfile.flight==FlightKind.Skater ? -22f : 56f,0f);
                    return;
                }
                TickAimPreview();
                return;
            }
            if (_previewAlt!=AlternateFire(aimProfile)) _nextAimPreview=_nextCombatHudUpdate=0f;
            var usesPower = !aimProfile.hitscan && !aimProfile.placed;
            bool setFuse=CanTuneFuse(_weapon) && LeftGrip && _chargeStartedAt<0f;
            if (setFuse && Mathf.Abs(aim.y)>.2f)
            {
                float rate=RightGrip ? .47f : 2.45f;
                _shotFuse=Mathf.Clamp(GetWeaponFuse(_weapon)+AimAxis(aim.y)*rate*Mathf.Min(Time.deltaTime,.05f),
                    aimProfile.placed ? 1f : .65f,5f);
                _idleAimRefresh=0f;
            }
            if (aimProfile.placed && !setFuse && Mathf.Abs(aim.y)>.2f)
            {
                _placementReach=Mathf.Clamp(_placementReach+AimAxis(aim.y)*Time.deltaTime*(RightGrip?.045f:.15f),
                    .085f,PlacementRange(_weapon));
                _idleAimRefresh=0;
            }
            var adjustingPower = usesPower && _chargeStartedAt < 0f && LeftGrip;
            var fine = RightGrip;
            bool point=_pointAim || (_desktop && Input.GetKey(KeyCode.LeftAlt));
            if (point && !adjustingPower && !fine && !aimProfile.placed &&
                (!_desktop || !Application.isBatchMode && !Input.GetMouseButton(2)))
                AimByHand();
            if (fine != _fineAim)
            {
                _fineAim = fine;
                _nextAimPreview = _nextCombatHudUpdate = 0f;
            }
            float fineRate=_weapon==WeaponType.Sniper ? .095f : aimProfile.hitscan ? .16f : .23f;
            float dt = Mathf.Min(Time.deltaTime, 0.05f) * (fine ? fineRate : 1f);
            float horizontal = AimAxis(aim.x);
            float vertical = AimAxis(aim.y);
            if (usesPower) _shotSpeed = Mathf.Clamp(_shotSpeed, aimProfile.minSpeed, aimProfile.maxSpeed);
            if (!aimProfile.placed && !adjustingPower && Mathf.Abs(aim.y) >= Mathf.Abs(aim.x)*0.32f)
                _aimAngle = Mathf.Clamp(_aimAngle + vertical * 72f * AimSensitivity * dt, -70f, 82f);
            if (adjustingPower)
            {
                if (horizontal != 0f)
                {
                    _manualPower = true;
                    float range = aimProfile.maxSpeed - aimProfile.minSpeed;
                    _shotSpeed = Mathf.Clamp(_shotSpeed + horizontal * range * 0.6f * dt,
                        aimProfile.minSpeed, aimProfile.maxSpeed);
                }
            }
            else if (_active.Lane.SideView)
            {
                if (Mathf.Abs(aim.x)>0.62f && Mathf.Abs(aim.x)>Mathf.Abs(aim.y)*1.3f)
                    _aimHeading = _active.Lane.Tangent * Mathf.Sign(aim.x);
            }
            else if (horizontal != 0f && Mathf.Abs(aim.x)>=Mathf.Abs(aim.y)*0.32f)
                _aimHeading = Quaternion.AngleAxis(horizontal * 135f * AimSensitivity * dt,
                    _active.Lane.Normal) * PlayerAimHeading();
            if (TriggerDown)
            {
                if (!usesPower || adjustingPower || _manualPower || _pressToFire)
                {
                    Fire(_weapon, _aimAngle, _shotSpeed);
                    return;
                }
                _walkVelocity = Vector2.zero;
                _chargeStartedAt = Time.unscaledTime;
                _nextAimPreview = _nextCombatHudUpdate = 0f;
            }
            if (_chargeStartedAt >= 0f && TriggerUp)
            {
                var speed = CurrentShotSpeed();
                _chargeStartedAt = -1f;
                Fire(_weapon, _aimAngle, speed);
                return;
            }
            TickAimPreview();
        }

        private void TickAimPreview()
        {
            if (Time.unscaledTime >= _nextAimPreview)
            {
                var now=Time.unscaledTime;
                var speed=CurrentShotSpeed();
                // Полная трассировка нужна при изменении прицела. В покое перепроверяем
                // окружение пять раз в секунду и продолжаем разворачивать маркер к голове.
                if (_nextAimPreview<=0 || now>=_idleAimRefresh || _lastAimPosition!=_active.transform.position ||
                    _lastAimDirection!=_aimHeading || _lastAimAngle!=_aimAngle || _lastAimPower!=speed)
                {
                    _idleAimRefresh=now+.2f;
                    _lastAimPosition=_active.transform.position;
                    _lastAimDirection=_aimHeading;
                    _lastAimPower=speed;
                    _lastAimAngle=_aimAngle;
                    UpdateAimMarker();
                }
                else if (_aimMarker.gameObject.activeSelf) FaceAimMarker();
                _nextAimPreview=now+AimInterval;
            }
            if (Time.unscaledTime >= _nextCombatHudUpdate && Mathf.Max(_passUntil, _statusUntil) <= Time.unscaledTime)
            {
                _nextCombatHudUpdate = Time.unscaledTime + 0.08f;
                RefreshStatus();
            }
        }

        private Vector2 ReadMoveStick()
        {
            var input = LeftStick;
            if (_desktop && _active.Lane.SideView && !WeaponBalance.Get(_weapon).Targeted && !LeftGrip && !RightGrip && input.x==0)
                input.x=Axis(KeyCode.LeftArrow,KeyCode.RightArrow);
            return input.magnitude <= _deadZone ? Vector2.zero :
                input.normalized * Mathf.InverseLerp(_deadZone, 1f, input.magnitude);
        }

        private float AimAxis(float value)
        {
            float t = Mathf.InverseLerp(_deadZone,1f,Mathf.Abs(value));
            return Mathf.Sign(value)*t*(0.24f+0.76f*t);
        }

        private float CurrentShotSpeed()
        {
            if (_chargeStartedAt < 0f) return _shotSpeed;
            var profile = WeaponBalance.Get(_weapon);
            var charge = (Time.unscaledTime - _chargeStartedAt) / FullChargeSeconds;
            return Mathf.Lerp(profile.minSpeed,profile.maxSpeed,Mathf.SmoothStep(0f,1f,charge));
        }

        private Vector2 MovementRelativeToView(Vector2 input)
        {
            if (input == Vector2.zero) return input;
            if (_active.Lane.SideView) return new Vector2(input.x, 0f);
            var lane = _active.Lane;
            var head = _rig ? _rig.centerEyeAnchor : Camera.main?.transform;
            var right = head ? Vector3.ProjectOnPlane(head.right, lane.Normal) : lane.transform.right;
            if (right.sqrMagnitude < 0.001f) right = lane.transform.right;
            right.Normalize();
            var forward = Vector3.Cross(right, lane.Normal);
            var world = input.x * right + input.y * forward;
            return new Vector2(Vector3.Dot(world, lane.Tangent), Vector3.Dot(world, lane.transform.right));
        }

        private bool WalkPlayer(Vector2 input)
        {
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            var target = Vector2.ClampMagnitude(input, 1f) * WalkSpeed;
            if (target.x*_walkVelocity.x<=0f) _sideStep=0f;
            _walkVelocity = target;
            var step = _walkVelocity * dt;
            if (step == Vector2.zero) return false;
            if (_active.Frozen)
            {
                _walkVelocity=Vector2.zero;
                if (Time.unscaledTime>=_statusUntil)
                {
                    _statusUntil=Time.unscaledTime+.55f;
                    SetStatus("Ледяные оковы · можно стрелять",false);
                }
                return false;
            }
            if (_active.Lane.SideView)
            {
                // На высоком FPS шаг за один кадр меньше погрешности стыков коллайдеров.
                // Сохраняем дистанцию за кадр и проходим её одинаковыми короткими шагами.
                const float stride=.003f;
                _sideStep+=Mathf.Abs(step.x);
                if (_sideStep<stride) return false;
                bool moved=false;
                while (_sideStep>=stride)
                {
                    _sideStep-=stride;
                    if (!_active.Move(Mathf.Sign(step.x)*stride)) { _sideStep=0; break; }
                    moved=true;
                }
                if (moved) return true;
            }
            else if (_active.Move(step.x, step.y)) return true;
            if (step.x != 0f && step.y != 0f)
            {
                var first = Mathf.Abs(step.x) >= Mathf.Abs(step.y) ? Vector2.right : Vector2.up;
                if (TrySlidePlayer(step, first) || TrySlidePlayer(step, new Vector2(first.y, first.x))) return true;
            }
            _walkVelocity = Vector2.zero;
            if (_desktop && _active.Lane.SideView && Time.unscaledTime>=_statusUntil && !_active.IsJumping)
            {
                _statusUntil=Time.unscaledTime+.55f;
                SetStatus("Препятствие   ·   Пробел + A или D для прыжка",false);
            }
            return false;
        }

        private bool TrySlidePlayer(Vector2 step, Vector2 axis)
        {
            var slide = Vector2.Scale(step, axis);
            if (!_active.Move(slide.x, slide.y)) return false;
            _walkVelocity = Vector2.Scale(_walkVelocity, axis);
            return true;
        }

        private bool WalkBotToPosition()
        {
            var lane = _active.Lane;
            var origin = _active.transform.position;
            if (!_botPlannedWalk)
            {
                _botPlannedWalk = true;
                var enemy = _fighters.Where(f => f && f.Health > 0 && f.Team != _active.Team)
                    .OrderBy(f => (f.transform.position - origin).sqrMagnitude).FirstOrDefault();
                if (enemy)
                {
                    var threat = enemy.MuzzlePosition;
                    var startingDistance = Vector3.Distance(threat, origin);
                    var alreadyCovered = _difficulty > 1 && ShotCollision.TryFindContact(threat, origin - threat,
                        0f, enemy.transform, _aimHits, out _, ignoreFighters: true);
                    var distancePreference = _difficulty > 1 && _active.Health <= 35 ? -0.5f : 1f;
                    var bestScore = 0.02f;
                    for (var forward = -1; forward <= 1; forward++)
                    for (var side = -1; side <= 1; side++)
                    {
                        if ((forward == 0 && side == 0) || (lane.SideView && side != 0)) continue;
                        var delta = (lane.Tangent * forward + lane.transform.right * side).normalized * 0.20f;
                        if (!_active.CanWalkTo(origin + delta))
                        {
                            delta *= 0.5f;
                            if (!_active.CanWalkTo(origin + delta)) continue;
                        }
                        var target = origin + delta;
                        var inCover = _difficulty > 1 && ShotCollision.TryFindContact(threat, target - threat,
                            0f, enemy.transform, _aimHits, out _, ignoreFighters: true);
                        var score = (startingDistance - Vector3.Distance(threat, target)) * distancePreference;
                        if (inCover != alreadyCovered) score += inCover ? 0.5f : -0.5f;
                        if (score <= bestScore) continue;
                        bestScore = score;
                        _botWalkTarget = target;
                    }
                }
            }
            if (!_botWalkTarget.HasValue || _turnRemaining < 5f || Time.time - _botReady > 4.5f) return false;
            var remaining = Vector3.ProjectOnPlane(_botWalkTarget.Value - origin, lane.Normal);
            var step = Vector3.ClampMagnitude(remaining, Mathf.Min(Time.deltaTime, 0.05f) * WalkSpeed);
            if (remaining.sqrMagnitude < 0.0001f ||
                !_active.Move(Vector3.Dot(step, lane.Tangent), Vector3.Dot(step, lane.transform.right)))
            {
                _botWalkTarget = null;
                _bot.Reset(_difficulty);
                return false;
            }
            return true;
        }

        private bool TryRelocateBot()
        {
            _botTriedRelocation = true;
            var origin = _active.transform.position;
            BattleFighter nearest = null;
            var distance = float.PositiveInfinity;
            foreach (var fighter in _fighters)
            {
                if (!fighter || fighter.Health <= 0 || fighter.Team == _active.Team) continue;
                var candidate = (fighter.transform.position - origin).sqrMagnitude;
                if (candidate >= distance) continue;
                nearest = fighter;
                distance = candidate;
            }
            if (!nearest) return false;
            var toward = nearest.transform.position - origin;
            var lane = _active.Lane;
            var direction = new Vector2(Vector3.Dot(toward, lane.Tangent),
                Vector3.Dot(toward, lane.transform.right)).normalized;
            return direction != Vector2.zero &&
                   (_active.Jump(direction, ArenaLanes) || _active.Jump(-direction, ArenaLanes));
        }

        private List<BattleLane> BuildLanes(MRUKRoom room)
        {
            var lanes = new List<BattleLane>();
            foreach (var anchor in room.Anchors)
            {
                if (!anchor || (_placement == Placement.Table && !anchor.HasAnyLabel(MRUKAnchor.SceneLabels.TABLE)) ||
                    (_placement == Placement.Floor && !anchor.HasAnyLabel(MRUKAnchor.SceneLabels.FLOOR))) continue;
                if (!RoomSurface.TryGetTopSurface(anchor, out var outline)) continue;
                var center = Vector3.zero;
                foreach (var point in outline) center += point;
                center /= outline.Length;
                var edgeA = outline[1] - outline[0];
                var edgeB = outline[^1] - outline[0];
                var areaNormal = Vector3.zero;
                for (var i = 0; i < outline.Length; i++)
                    areaNormal += Vector3.Cross(outline[i] - center, outline[(i + 1) % outline.Length] - center);
                if (areaNormal.sqrMagnitude < 0.000001f) continue;
                var normal = areaNormal.normalized;
                if (Vector3.Dot(normal, Vector3.up) < 0f) normal = -normal;
                var tangent = edgeA.sqrMagnitude >= edgeB.sqrMagnitude ? edgeA.normalized : edgeB.normalized;
                var right = Vector3.Cross(normal, tangent).normalized;
                var minAlong = float.PositiveInfinity;
                var maxAlong = float.NegativeInfinity;
                var minSide = float.PositiveInfinity;
                var maxSide = float.NegativeInfinity;
                foreach (var point in outline)
                {
                    var delta = point - center;
                    var along = Vector3.Dot(delta, tangent);
                    var side = Vector3.Dot(delta, right);
                    minAlong = Mathf.Min(minAlong, along); maxAlong = Mathf.Max(maxAlong, along);
                    minSide = Mathf.Min(minSide, side); maxSide = Mathf.Max(maxSide, side);
                }
                center += tangent * ((minAlong + maxAlong) * 0.5f) + right * ((minSide + maxSide) * 0.5f);
                if (maxAlong - minAlong < 0.16f || maxSide - minSide < 0.10f) continue;
                var lane = BattleLane.Create(center, tangent, normal, maxAlong - minAlong,
                    anchor.Label.ToString(), maxSide - minSide, outline);
                lane.GetComponent<Collider>().enabled = false;
                lane.transform.SetParent(anchor.transform, true);
                lanes.Add(lane);
            }
            if (_placement != Placement.Room)
            {
                lanes.Sort((a,b) => b.PlayableArea.CompareTo(a.PlayableArea));
                for (int i = lanes.Count-1; i > 0; i--)
                {
                    lanes[i].gameObject.SetActive(false);
                    Destroy(lanes[i].gameObject);
                    lanes.RemoveAt(i);
                }
                return lanes;
            }
            var explicitSurfaces = lanes.ToArray();
            foreach (var anchor in room.Anchors)
            {
                if (!anchor || !anchor.HasAnyLabel(MRUKAnchor.SceneLabels.GLOBAL_MESH)) continue;
                foreach (var patch in RoomSurface.FindHorizontalMeshPatches(anchor, explicitSurfaces))
                {
                    var min = patch[0];
                    var max = min;
                    var height = 0f;
                    foreach (var point in patch)
                    {
                        min = Vector3.Min(min, point);
                        max = Vector3.Max(max, point);
                        height += point.y;
                    }
                    var size = max - min;
                    var length = Mathf.Max(size.x, size.z);
                    var width = Mathf.Min(size.x, size.z);
                    if (length < 0.16f || width < 0.10f) continue;
                    var center = (min + max) * 0.5f;
                    center.y = height / patch.Length;
                    var tangent = size.x >= size.z ? Vector3.right : Vector3.forward;
                    var lane = BattleLane.Create(center, tangent, Vector3.up, length, "MESH", width, meshPatch: patch);
                    lane.GetComponent<BoxCollider>().enabled = false;
                    lane.transform.SetParent(anchor.transform, true);
                    lanes.Add(lane);
                }
            }
            lanes.Sort((a, b) => b.Length.CompareTo(a.Length));
            return lanes;
        }

        private void UpdateManualSetup()
        {
            if (UpdateBoardGrip()) return;
            if (!_manualStart.HasValue && _manualPoints.Count == 0 && Armory && _undone.Count > 0)
            {
                var lane = _undone.Pop();
                lane.gameObject.SetActive(true);
                _lanes.Add(lane);
                SetManualStatus();
                return;
            }
            AdjustManualHeight();
            UpdateManualPreview();
            if (Press(OVRInput.Button.Four)) { ExitManualSetup(); return; }
            if (Press(OVRInput.Button.Three))
            {
                if (_manualStart.HasValue || _manualPoints.Count > 0)
                {
                    SetStatus("Заверши площадку или отмени точки кнопкой B перед сменой формы.");
                    return;
                }
                _manualContour = !_manualContour;
                _manualPoints.Clear();
                _manualStart = _manualEnd = null;
                SetManualStatus();
                return;
            }
            if (_manualContour)
            {
                if (TriggerDown)
                {
                    if (!TryGetManualPoint(out var point))
                    {
                        SetStatus("Точка недоступна. Проверь правый контроллер и направление на площадку.");
                        return;
                    }
                    if (IsNearContourStart(point)) { SaveManualContour(); return; }
                    if (_manualPoints.Count >= 16) { SetStatus("До 16 точек. A: замкнуть контур"); return; }
                    if (_manualPoints.Count > 0)
                    {
                        point.y = _manualPoints[0].y;
                        if (!ManualContour.CanAppend(_manualPoints, point))
                        {
                            SetStatus("Точка слишком близко или ребро пересекает контур. A: замкнуть.");
                            return;
                        }
                    }
                    _manualPoints.Add(point);
                    SetManualStatus();
                }
                if (Press(OVRInput.Button.Two))
                {
                    if (_manualPoints.Count > 0) _manualPoints.RemoveAt(_manualPoints.Count - 1);
                    else UndoManualSurface();
                    SetManualStatus();
                }
                if (Press(OVRInput.Button.One))
                {
                    if (_manualPoints.Count == 0 && _lanes.Count > _manualBaseline) FinishManualSetup();
                    else SaveManualContour();
                }
                return;
            }
            if (TriggerDown) HandleManualPoint();
            if (_lanes.Count > _manualBaseline && !_manualStart.HasValue && Press(OVRInput.Button.One))
            {
                FinishManualSetup();
                return;
            }
            if (Press(OVRInput.Button.Two))
            {
                if (_manualEnd.HasValue) _manualEnd = null;
                else if (_manualStart.HasValue) _manualStart = null;
                else UndoManualSurface();
                SetManualStatus();
            }
        }

        private bool IsNearContourStart(Vector3 point) =>
            _manualPoints.Count >= 3 && (point - _manualPoints[0]).sqrMagnitude <= 0.0036f;

        private void SaveManualContour()
        {
            if (!ManualContour.TryCreate(_manualPoints, out var contour))
            {
                SetStatus("Нужен контур без пересечений и с местом для бойцов. B: отменить точку.");
                return;
            }
            ClearPreparedArena();
            ClearUndone();
            _lanes.Add(contour);
            _manualPoints.Clear();
            SetManualStatus();
        }

        private void UndoManualSurface()
        {
            if (_lanes.Count <= _manualBaseline) return;
            ClearPreparedArena();
            var lane = _lanes[^1];
            _lanes.RemoveAt(_lanes.Count - 1);
            if (lane) { lane.gameObject.SetActive(false); _undone.Push(lane); }
        }

        private void AdjustManualHeight()
        {
            var stick = RightStick;
            var height = ReadManualAdjustment(new Vector2(0f, stick.y)).y;
            if (height == 0f || (!_manualStart.HasValue && _manualPoints.Count == 0)) return;
            var delta = Vector3.up * height;
            if (_manualStart.HasValue) _manualStart = _manualStart.Value + delta;
            if (_manualEnd.HasValue) _manualEnd = _manualEnd.Value + delta;
            for (var i = 0; i < _manualPoints.Count; i++) _manualPoints[i] += delta;
            SetManualStatus();
        }

        private Vector2 ReadManualAdjustment(Vector2 input)
        {
            var horizontal = Mathf.Abs(input.x) > Mathf.Abs(input.y);
            var value = horizontal ? input.x : input.y;
            if (Mathf.Abs(value) < 0.25f) _manualHeightLatched = false;
            if (_manualHeightLatched || Mathf.Abs(value) < 0.65f) return Vector2.zero;
            _manualHeightLatched = true;
            return (horizontal ? Vector2.right : Vector2.up) * (value > 0f ? 0.01f : -0.01f);
        }

        private void HandleManualPoint()
        {
            if (!TryGetManualPoint(out var point))
            {
                SetStatus("Точка недоступна. Проверь правый контроллер и направление на площадку.");
                return;
            }
            if (!_manualStart.HasValue) { _manualStart = point; SetManualStatus(); return; }
            var start = _manualStart.Value;
            point.y = start.y;
            if (!_manualEnd.HasValue)
            {
                if (Vector3.Distance(start, point) < 0.45f) { SetStatus("Длина края должна быть не меньше 45 см"); return; }
                _manualEnd = point;
                SetManualStatus();
                return;
            }
            var edge = _manualEnd.Value - start;
            var across = Vector3.ProjectOnPlane(point - start, edge.normalized);
            if (across.magnitude < 0.22f) { SetStatus("Ширина должна быть не меньше 22 см"); return; }
            var lane = BattleLane.Create(start + (edge + across) * 0.5f, edge.normalized,
                Vector3.up, edge.magnitude, "MANUAL", across.magnitude, isManual: true);
            ClearPreparedArena();
            ClearUndone();
            _lanes.Add(lane);
            _manualStart = null;
            _manualEnd = null;
            SetManualStatus();
        }

        private void EnterManualSetup()
        {
            _menuOpen = false; _manualSetup = true; _manualStart = null;
            _manualEnd = null;
            _manualBaseline = _lanes.Count;
            foreach (var lane in _lanes)
            {
                if (!lane) continue;
                var drawn = SourceOf(lane) == ArenaSource.Drawn;
                lane.gameObject.SetActive(drawn);
                lane.ShowPreview(drawn);
            }
            _manualContour = false;
            _manualHeightLatched = true;
            _manualPoints.Clear();
            var go = new GameObject("ManualSurfacePreview");
            _manualPreview = go.AddComponent<LineRenderer>();
            _manualPreviewMaterial = new Material(Shader.Find("Sprites/Default"));
            _manualPreview.sharedMaterial = _manualPreviewMaterial;
            _manualPreview.startColor = Color.cyan; _manualPreview.endColor = Color.green;
            _manualPreview.startWidth = _manualPreview.endWidth = 0.012f;
            _manualPreview.positionCount = 0;
            var pointer = new GameObject("ManualSurfacePointer");
            pointer.transform.SetParent(go.transform, false);
            _manualPointer = pointer.AddComponent<LineRenderer>();
            _manualPointer.sharedMaterial = _manualPreviewMaterial;
            _manualPointer.startWidth = 0.001f;
            _manualPointer.endWidth = 0.005f;
            _manualPointer.startColor = new Color(0f, 0.8f, 1f, 0.2f);
            _manualPointer.endColor = Color.cyan;
            _manualPointer.positionCount = 2;
            _manualPointer.enabled = false;
            SetManualStatus();
        }

        private void FinishManualSetup(bool goToBattleMenu = true)
        {
            ClearUndone();
            _gripping = false;
            var added = _lanes.Count - _manualBaseline;
            _manualSetup = false;
            _manualStart = _manualEnd = null;
            _manualPoints.Clear();
            ClearManualPreview();
            if (added > 0)
            {
                SetArenaSource(ArenaSource.Drawn);
                bool saved = SaveDrawnArena();
                OpenMenu(saved ? "Своя арена сохранена." : "Ошибка записи ручной арены.", ArenaMenu);
                RegenerateArena();
                return;
            }
            foreach (var lane in _lanes)
                if (lane) lane.gameObject.SetActive(IsSelected(lane));
            ApplyEnvironmentMode();
            OpenMenu(goToBattleMenu ? "Сначала обведи границы арены." : null,
                QuestRoomMenu, Array.IndexOf(QuestRoomMenu, 3));
        }

        private void ExitManualSetup() => FinishManualSetup(goToBattleMenu: false);

        private void ClearManualPreview()
        {
            if (_manualPreview) Destroy(_manualPreview.gameObject);
            if (_manualPreviewMaterial) Destroy(_manualPreviewMaterial);
            _manualPreview = null;
            _manualPointer = null;
            _manualPreviewMaterial = null;
        }

        private void UpdateManualPreview()
        {
            if (!_manualPreview) return;
            _manualPreview.loop = false;
            var hasPoint = TryGetManualPoint(out var current, out var controllerTip);
            var closeContour = hasPoint && _manualContour && IsNearContourStart(current);
            if (closeContour) current = _manualPoints[0];
            _manualPointer.enabled = hasPoint && LeftGrip;
            if (_manualPointer.enabled)
            {
                _manualPointer.SetPosition(0, controllerTip);
                _manualPointer.SetPosition(1, current);
            }
            if (!hasPoint)
            {
                _manualPreview.positionCount = _manualContour ? _manualPoints.Count : _manualEnd.HasValue ? 2 : 0;
                if (_manualContour)
                {
                    for (var i = 0; i < _manualPoints.Count; i++) _manualPreview.SetPosition(i, _manualPoints[i]);
                }
                else if (_manualEnd.HasValue)
                {
                    _manualPreview.SetPosition(0, _manualStart.Value);
                    _manualPreview.SetPosition(1, _manualEnd.Value);
                }
                return;
            }
            _manualPreview.startColor = _manualPreview.endColor = Color.cyan;
            if (_manualContour)
            {
                if (_manualPoints.Count == 0) { ShowManualCursor(current); return; }
                _manualPreview.positionCount = _manualPoints.Count + (closeContour ? 0 : 1);
                for (var i = 0; i < _manualPoints.Count; i++) _manualPreview.SetPosition(i, _manualPoints[i]);
                current.y = _manualPoints[0].y;
                if (!closeContour) _manualPreview.SetPosition(_manualPoints.Count, current);
                _manualPreview.loop = _manualPoints.Count >= 2;
                if (closeContour) _manualPreview.startColor = _manualPreview.endColor =
                    ManualContour.CanClose(_manualPoints) ? Color.green : Color.yellow;
                else if (!ManualContour.CanAppend(_manualPoints, current))
                    _manualPreview.startColor = _manualPreview.endColor = Color.yellow;
                return;
            }
            if (!_manualStart.HasValue) { ShowManualCursor(current); return; }
            current.y = _manualStart.Value.y;
            if (_manualEnd.HasValue)
            {
                var start = _manualStart.Value;
                var end = _manualEnd.Value;
                var width = Vector3.ProjectOnPlane(current - start, (end - start).normalized);
                _manualPreview.positionCount = 5;
                _manualPreview.SetPosition(0, start);
                _manualPreview.SetPosition(1, end);
                _manualPreview.SetPosition(2, end + width);
                _manualPreview.SetPosition(3, start + width);
                _manualPreview.SetPosition(4, start);
                if (width.magnitude < 0.22f) _manualPreview.startColor = _manualPreview.endColor = Color.yellow;
                ShowManualDimensions(Vector3.Distance(start, end), width.magnitude);
                return;
            }
            _manualPreview.positionCount = 2;
            _manualPreview.SetPosition(0, _manualStart.Value);
            _manualPreview.SetPosition(1, current);
            var length = Vector3.Distance(_manualStart.Value, current);
            if (length < 0.45f)
                _manualPreview.startColor = _manualPreview.endColor = Color.yellow;
            ShowManualDimensions(length);
        }

        private void ShowManualCursor(Vector3 point)
        {
            _manualPreview.positionCount = 2;
            _manualPreview.SetPosition(0, point - Vector3.up * 0.015f);
            _manualPreview.SetPosition(1, point + Vector3.up * 0.015f);
        }

        private void ShowManualDimensions(float length, float width = 0f)
        {
            var dimensions = new Vector2Int(Mathf.RoundToInt(length * 100f), Mathf.RoundToInt(width * 100f));
            if (dimensions != _manualDimensions) SetManualStatus(dimensions);
        }

        private void SetManualStatus(Vector2Int dimensions = default)
        {
            _manualDimensions = dimensions;
            var count = $"Площадок добавлено: {_lanes.Count - _manualBaseline}" + (_undone.Count > 0 ? " · LT вернуть" : " · оба хвата — панель");
            var footer = "\nЛевый хват: указка · правый стик ↑↓: высота ±1 см\nB: отменить последнее · Y/Menu: выйти";
            if (_manualContour)
            {
                SetStatus($"КОНТУР · {_manualPoints.Count}/16 точек\nRT: вершина · A: {(_manualPoints.Count == 0 ? "готово" : "замкнуть контур")}\n{count} · X: прямоугольник{footer}");
                return;
            }
            var step = !_manualStart.HasValue ? "Первый угол" :
                !_manualEnd.HasValue ? "Второй угол вдоль края" : "Точка на противоположном краю";
            var size = !_manualStart.HasValue || dimensions == Vector2Int.zero ? "" :
                _manualEnd.HasValue ? $" · {dimensions.x} × {dimensions.y} см" : $" · {dimensions.x} см";
            SetStatus($"ПРЯМОУГОЛЬНИК{size}\n{step} · RT: поставить точку\n{count} · A: готово · X: контур{footer}");
        }

        private List<(BattleLane Lane, float Offset, float Lateral)> FindDeployment(bool random)
        {
            if (random) return ArenaDeployment.FindRandomPositions(ArenaLanes, RequestedTeamSize * teamCount, teams: teamCount);
            var previous = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(173);
                return FixedDeployment();
            }
            finally { UnityEngine.Random.state = previous; }
        }

        private List<(BattleLane Lane, float Offset, float Lateral)> FixedDeployment()
        {
            if (teamCount != 2 || ArenaLanes.Any(lane => lane.IsManual || lane.Relief != null))
                return ArenaDeployment.FindRandomPositions(ArenaLanes, RequestedTeamSize * teamCount, teams: teamCount);
            var pairs = ArenaDeployment.FindPairs(ArenaLanes, RequestedTeamSize);
            if (pairs.Count < RequestedTeamSize)
            {
                var distributed = ArenaDeployment.FindRandomPositions(ArenaLanes, RequestedTeamSize * teamCount, teams: teamCount);
                if (distributed.Count > pairs.Count * 2) return distributed;
            }
            return ArenaDeployment.Scatter(pairs).Select(point => (point.Lane, point.Offset, Lateral: 0f)).ToList();
        }

        private void RegenerateArena(bool terrain = true, bool keepPositions = false)
        {
            if (_active) { ShowMenu("Сначала заверши текущий бой."); return; }
            if (ArenaLanes.Count == 0)
            {
                SetMenuPage(SurfaceMenu, "Выбери, из чего создать карту.");
                return;
            }
            if (_fighters.Count > 0) ResetMatch();
            _lanes.RemoveAll(lane => !lane);
            ClearDeploymentMarkers();
            PrepareArena(terrain,keepPositions);
            ShowPreparedArena();
        }

        private void ShowPreparedArena()
        {
            if (_preparedDeployment==null)
            {
                ShowMenu("Не удалось расставить команды. Смени карту или уменьши размер отряда.");
                return;
            }
            if (_desktop && _arenaSource==ArenaSource.Side) FrameDesktopArena(overview:true);
            RebuildDeploymentMarkers();
            LogDeployment("prepared", _preparedDeployment);
            ApplyEnvironmentMode();
            ShowMenu();
        }

        private bool PrepareArena(bool terrain, bool keepPositions)
        {
            // Прямые вызовы из редактора и небольшие правки карты завершаются синхронно.
            foreach (var _ in ArenaSteps(terrain,keepPositions)) { }
            return _preparedDeployment!=null;
        }

        private IEnumerable<string> ArenaSteps(bool terrain,bool keepPositions)
        {
            // Между кадрами генератор не должен менять последовательность случайных чисел игры.
            var layoutState=UnityEngine.Random.state;
            _lastGenerationMs=0;
            using var build=BuildLayout(terrain,keepPositions);
            while (true)
            {
                var outside=UnityEngine.Random.state;
                double started=Time.realtimeSinceStartupAsDouble;
                bool more;
                try
                {
                    UnityEngine.Random.state=layoutState;
                    more=build.MoveNext();
                    layoutState=UnityEngine.Random.state;
                }
                finally
                {
                    UnityEngine.Random.state=outside;
                    _lastGenerationMs+=(Time.realtimeSinceStartupAsDouble-started)*1000;
                }
                if (!more) yield break;
                yield return build.Current;
            }
        }

        private IEnumerator<string> BuildLayout(bool terrain,bool keepPositions)
        {
            if (_arenaSource==ArenaSource.Range)
            {
                if (!PrepareRange()) _preparedDeployment=null;
                yield break;
            }
            var lanes=ArenaLanes;
            if (lanes.Count==0) { _preparedDeployment=null; yield break; }
            var seed = landscape.seed == 0 ? (System.Guid.NewGuid().GetHashCode() & 0x3fffffff) | 1 : landscape.seed;
            _compact = false;
            var original = keepPositions && _arenaSource != ArenaSource.Side ? _preparedDeployment : null;
            _preparedDeployment = null;
            bool island = _arenaSource == ArenaSource.Side && _builtSide >= IslandCatalog.FirstMap;
            int attempts = island ? 5 : 4;
            bool side=_arenaSource==ArenaSource.Side;
            int layouts=side ? attempts+2 : attempts;
            for (int attempt=0;attempt<layouts;attempt++)
            {
                bool terraces=attempt>=attempts;
                bool reserve=attempt>=attempts-1;
                // Сначала пробуем лестницы на новых уровнях. У обычных островов это
                // второй вариант после недоступного исходного рельефа.
                bool skyline=island && !reserve && (_builtSide>=IslandCatalog.FirstSky || attempt==1);
                int level = _builtSide;
                int candidate = unchecked(seed + attempt*104729);
                // Если случайные варианты не прошли проверку, сначала пробуем свой рельеф острова.
                if (island && attempt==attempts-2)
                    candidate=_builtSide switch
                    {
                        13 => 837969, 14 => 2513633, 15 => 523782, 16 => 4189297, 17 => 209595, _ => candidate
                    };
                bool preset = island && reserve && !terraces;
                if (preset)
                {
                    // Hand-picked fallback layouts per biome still pass the normal spawn and route checks.
                    (level,candidate,reserve) = ((_builtSide-IslandCatalog.FirstMap)%4) switch
                    {
                        0 => (10,628511,true), 1 => (11,523782,false),
                        2 => (12,137,false), _ => (17,209595,false)
                    };
                }
                yield return attempt==0 ? "Создаём рельеф" : "Подбираем другой рельеф";
                UnityEngine.Random.InitState(candidate);
                _cover.Clear();
                _supplies.Clear();
                if (side)
                {
                    Physics.SyncTransforms();
                    if (!_cover.ComposeSide(lanes,level,reserve,raised:!reserve && !preset,terraces:terraces,upper:attempt==attempts,skyline:skyline)) continue;
                }
                else if (terrain)
                {
                    var settings = reserve ? new ArenaRelief.Settings {
                        layout=ArenaRelief.Layout.Themed, slope=0.19f, maximumHeight=Mathf.Min(0.42f,landscape.maximumHeight),
                        density=0.95f, islands=0, caves=0, bridges=0, cliffChance=0
                    } : landscape;
                    ArenaRelief.Generate(lanes,settings,candidate);
                }
                yield return "Расставляем команды";
                ArenaDeployment.MeasureAvailableArea(lanes);
                if (!side)
                {
                    var fixedStarts = original?.Select(p=>p.Lane.StandingPoint(p.Offset,p.Lateral)).ToArray();
                    _cover.Populate(lanes,fixedStarts,landmarks:true);
                    if (!reserve && _cover.Landmarks<2 && lanes.Sum(l=>l.Relief?.Shelves.Count ?? 0)>=2)
                        continue;
                }
                // Для резервных островов важна исходная последовательность выборки опор.
                // Они проходят те же проверки выхода, маршрутов и качества.
                var positions = original ?? (preset
                    ? ArenaDeployment.FindRandomPositions(lanes,RequestedTeamSize*teamCount,teams:teamCount,preferWalking:false)
                    : FindDeployment(_randomDeployment));
                if (!ArenaDeployment.Ready(positions,teamCount))
                {
                    Debug.Log($"ROOM_BATTLE_MAP candidate={candidate} rejected=spawn");
                    continue;
                }
                var reserved = positions.Select(p=>p.Lane.StandingPoint(p.Offset,p.Lateral)).ToArray();
                if (!side) _cover.Populate(lanes,reserved,reserve ? 0.35f : ObjectDensity);
                yield return "Проверяем маршруты";
                bool accepted=ArenaQuality.Accept(lanes,positions,teamCount,_cover);
                // Перед перестройкой острова пробуем другие стартовые точки на той же геометрии.
                if (!accepted && side && (preset || terraces || skyline || attempt==0))
                {
                    yield return "Выбираем безопасные позиции";
                    var alternate=ArenaDeployment.FindRandomPositions(lanes,RequestedTeamSize*teamCount,
                        teams:teamCount,preferWalking:!preset);
                    accepted=ArenaQuality.Accept(lanes,alternate,teamCount,_cover);
                    if (accepted)
                    {
                        positions=alternate;
                        reserved=positions.Select(p=>p.Lane.StandingPoint(p.Offset,p.Lateral)).ToArray();
                    }
                }
                if (!accepted) continue;
                _preparedDeployment = positions;
                _mapSeed = seed;
                if (terrain) RememberRecipe();
                else _currentRecipe = null;
                _supplies.Populate(lanes,animateDrop:false,reserved:reserved);
                Debug.Log($"ROOM_BATTLE_MAP seed={seed} candidate={candidate} fallback={reserve} map={_builtSide} level={level} preset={preset} terraces={terraces} sky={skyline}");
                yield break;
            }
            _cover.Clear();
            if (_arenaSource is ArenaSource.Drawn or ArenaSource.Room && lanes.Count == 1 && lanes[0].PlayableArea <= 4f)
                CompactBoard(lanes);
        }

        private void ReshuffleArenaFighters()
        {
            if (_active) { ShowMenu("Сначала заверши текущий бой."); return; }
            if (_preparedDeployment == null) { RegenerateArena(); return; }
            var positions = ArenaDeployment.FindRandomPositions(ArenaLanes, RequestedTeamSize * teamCount, _supplies.IsNearPickup, teamCount);
            if (positions.Count < _preparedDeployment.Count || !ValidStarts(positions))
            {
                ShowMenu("Не удалось найти столько же мест с текущими укрытиями. Позиции сохранены.");
                return;
            }
            _preparedDeployment = positions;
            RebuildDeploymentMarkers();
            LogDeployment("reshuffled", _preparedDeployment);
            ShowMenu("Позиции бойцов обновлены.");
        }

        private void LogDeployment(string stage, List<(BattleLane Lane, float Offset, float Lateral)> positions)
        {
            var used = positions.GroupBy(point => point.Lane)
                .Select(group => $"{group.Key.name}@{group.Key.transform.position.y:0.00}m={group.Count()}");
            Debug.Log($"ROOM_BATTLE_ARENA {stage} requested={RequestedTeamSize * teamCount} assigned={positions.Count} surfaces={string.Join(",", used)}");
        }

        private void RebuildDeploymentMarkers()
        {
            ClearDeploymentMarkers();
            for (var i = 0; i < _preparedDeployment.Count; i++)
            {
                var point = _preparedDeployment[i];
                var lane = point.Lane;
                int team = i % teamCount;
                var ground = lane.GroundPoint(point.Offset, point.Lateral);
                var marker = RoomBattleArt.AddBillboard(lane.transform.parent,RoomBattleArt.Icon.Crosshair,0.06f,14);
                if (lane.SideView)
                {
                    marker.sprite = TeamFlag();
                    marker.color = Colors[team];
                    marker.transform.localScale = Vector3.one * .118f;
                    marker.transform.SetPositionAndRotation(ground + lane.Normal*.059f,
                        Quaternion.LookRotation(Vector3.Cross(lane.Tangent,lane.Normal),lane.Normal));
                }
                else
                {
                    marker.transform.SetPositionAndRotation(ground + lane.Normal * .012f,
                        Quaternion.LookRotation(-lane.Normal,lane.Tangent));
                    marker.color = Colors[team];
                }
                _deploymentMarkers.Add(marker.gameObject);
            }
            ShowDeploymentMarkers();
        }

        private void ClearPreparedArena()
        {
            if (_preparedDeployment == null) return;
            _preparedDeployment = null;
            ClearDeploymentMarkers();
            _cover.Clear();
            _supplies.Clear();
        }

        private void ClearDeploymentMarkers()
        {
            foreach (var marker in _deploymentMarkers)
                if (marker) { marker.SetActive(false); Destroy(marker); }
            _deploymentMarkers.Clear();
        }

        private void ShowDeploymentMarkers()
        {
            foreach (var marker in _deploymentMarkers)
                if (marker) marker.SetActive(_menuOpen && (_menuPage == ArenaMenu || _menuPage == EditMenu || _menuPage == DrawnEditMenu));
        }

        private void RestartGame()
        {
            _lanes.RemoveAll(lane => !lane);
            if (_fighters.Count > 0) ResetMatch();
            if (_preparedDeployment == null ? !PrepareArena(true,false) :
                !ValidStarts(_preparedDeployment))
            {
                ClearPreparedArena();
                OpenMenu("Карта не прошла проверку. Измени рельеф или площадку.",
                    ArenaMenu, Array.IndexOf(ArenaMenu, 48));
                return;
            }
            var positions = _preparedDeployment;
            var capacity = positions.Count / teamCount;
            if (capacity == 0 || (_teamSize > 0 && capacity < RequestedTeamSize))
            {
                if (capacity == 0 || _confirmedCapacity != capacity)
                {
                    var retryPage = _menuPage==Results ? ArenaMenu : _menuPage;
                    OpenMenu(capacity == 0
                        ? "Недостаточно мест для всех команд. Добавь площадку."
                        : $"Мест на команду: {capacity}. Выбери «Начать бой» ещё раз.",
                        retryPage, Array.IndexOf(retryPage, 0));
                    _confirmedCapacity = capacity;
                    return;
                }
            }
            _confirmedCapacity = 0;
            _menuOpen = false;
            _preparedDeployment = null;
            ClearDeploymentMarkers();
            BattleProjectile.CancelAll();
            _retreatUntil = -1f;
            _passUntil = 0f;
            foreach (var fighter in _fighters)
                if (fighter) { fighter.gameObject.SetActive(false); Destroy(fighter.gameObject); }
            _fighters.Clear(); _active = null; _busy = false;
            if (_lanes.Count == 0) { OpenMenu("Сначала загрузите комнату или создайте поверхность"); return; }
            foreach (var lane in _lanes)
            {
                lane.ShowPreview(false);
                lane.ResetGroundDamage();
                lane.ShowManualGround(IsSelected(lane));
            }
            var battleSurfaces = ArenaLanes;
            if (_desktop) FrameDesktopArena();
            var cats = DeployCats(positions.Count);
            for (var i = 0; i < positions.Count; i++)
            {
                var (lane, offset, lateral) = positions[i];
                var team = i % teamCount;
                var fighter = BattleFighter.Create(lane, offset, team, Colors[team], CatCatalog.Data.assets[cats[i]].name_ru, lateral, cats[i]);
                fighter.SetArena(battleSurfaces);
                fighter.Configure(initialHealth, OnDamage);
                _fighters.Add(fighter);
            }
            Physics.SyncTransforms();
            Array.Fill(_lastTeamSlot, -1);
            Array.Fill(_lastDrawn, -1);
            Array.Clear(_teamTurns, 0, _teamTurns.Length);
            for (var team = 0; team < teamCount; team++)
            {
                for (var slot = 0; slot < _ammo.GetLength(1); slot++)
                    _ammo[team, slot] = WeaponBalance.Get((WeaponType)slot).ammo;
            }
            LogDeployment("started", positions);
            _cover.SaveLayout();
            StartMatch(positions, battleSurfaces);
            BeginTurn(FirstTeam);
        }

        private static bool CanTuneFuse(WeaponType weapon) =>
            weapon is WeaponType.Grenade or WeaponType.ClusterGrenade or WeaponType.TimedBomb;

        internal float GetWeaponFuse(WeaponType weapon) =>
            _shotFuse>0f && CanTuneFuse(weapon) && weapon==_weapon && HumanTurn ? _shotFuse :
            weapon==WeaponType.Grenade ? _grenadeFuse : WeaponBalance.Get(weapon).fuse;

        private void Fire(WeaponType weapon, float angle, float speed)
        {
            if (!_active || _active.Health <= 0 || _busy || _active.IsJumping) return;
            var profile = WeaponBalance.Get(weapon);
            speed = Mathf.Clamp(speed, profile.minSpeed, profile.maxSpeed);
            if (!CanEquip(weapon))
            {
                if (HumanTurn) OpenWeaponPicker();
                else FinishAction();
                return;
            }
            if (profile.Special)
            {
                if (!CommitRelic(profile)) return;
                angle=_cast.Angle;
            }
            else if (profile.Targeted)
            {
                if (HumanTurn) SelectStrikeFocus(profile);
                angle=profile.flight==FlightKind.Skater ? -22f : 56f;
                if (!PlanStrike(profile,HumanTurn?_cursor:_bot.StrikeFocus))
                {
                    if (!HumanTurn) FinishAction();
                    else
                    {
                        _statusUntil=Time.unscaledTime+.8f;
                        SetStatus("Выбери участок суши");
                    }
                    return;
                }
            }
            var r = angle * Mathf.Deg2Rad;
            var heading = profile.Special ? _cast.Heading : HumanTurn ? PlayerAimHeading() : _bot.Heading;
            var direction = (heading * Mathf.Cos(r) + _active.Lane.Normal * Mathf.Sin(r)).normalized;
            var origin = _active.MuzzleInDirection(heading,angle,weapon);
            if (profile.placed && !TryFindPlacement(heading, profile.collisionRadius, out origin,HumanTurn?_placementReach:.16f))
            {
                if (HumanTurn)
                {
                    _statusUntil = Time.unscaledTime + 1f;
                    SetStatus("Выбери свободную поверхность перед бойцом");
                }
                else FinishAction();
                return;
            }
            if (!profile.Targeted && !profile.placed && !MuzzlesClear(profile,origin,heading,angle,AlternateFire(profile)))
            {
                if (HumanTurn)
                {
                    _statusUntil = Time.unscaledTime + 1f;
                    SetStatus("Ствол перекрыт. Отойди от препятствия.");
                }
                else FinishAction();
                return;
            }
            // Перемещение, щит и установка ловушки не должны звучать как промах.
            _fired=weapon is not (WeaponType.Portal or WeaponType.Exchange or WeaponType.Lantern or WeaponType.Aegis
                or WeaponType.Jetpack or WeaponType.Barricade or WeaponType.Mine or WeaponType.FireFlask
                or WeaponType.Catnip or WeaponType.NineLives or WeaponType.RedDot or WeaponType.BoxBridge
                or WeaponType.IceWall or WeaponType.Rewind or WeaponType.ArcFence or WeaponType.Nova or WeaponType.Waygates);
            if (!HumanTurn) _bot.Remember(_turnTeam,weapon);
            _scoreAtStart=_active.Score;
            _playedWeapon=weapon;
            _dockDirty=true;
            _allyLoss=_healedByShot=0;
            if (HumanTurn && _fired) _shots++;
            if (!Unlimited && profile.ammo >= 0) _ammo[_turnTeam, (int)weapon]--;
            _walkVelocity = Vector2.zero;
            if (HumanTurn) _savedAngles[(int)weapon] = angle;
            _active.Aim(profile.placed ? null : angle,weapon,heading);
            _shotHeading = heading;
            _active.PlayAttack(heading, !profile.placed);
            _busy = true;
            _phase = Phase.Action;
            _deadline = Time.time + Mathf.Max(12f, profile.fuse + retreatSeconds + 4f);
            _retreatUntil = retreatSeconds > 0f ? Time.time + retreatSeconds : -1f;
            _passUntil = 0f;
            ClearAimPreview();
            if (profile.Special)
            {
                CastRelic(profile);
                return;
            }
            if (profile.Targeted)
            {
                ShotFlash.Seal(profile,origin,.21f,.4f);
                ExecuteStrike(weapon,profile);
                return;
            }
            if (profile.hitscan)
            {
                BeginVolley(weapon,origin,Quaternion.LookRotation(direction,_active.Lane.Normal),angle);
                return;
            }
            if (profile.flight!=FlightKind.Classic) ShotFlash.Seal(profile,origin,.145f,.23f);
            var fuse = GetWeaponFuse(weapon);
            BattleProjectile.Create(origin, direction * speed, _wind, weapon, _active, fuse, OnProjectileFinished, _fighters,
                marked:HumanTurn ? _manualLock : null);
            if (HumanTurn) PulseController(0.8f, 0.30f, 0.07f);
            SetStatus(profile.placed ? $"Установлено: {WeaponName(weapon)}" : $"Выстрел: {WeaponName(weapon)}");
        }

        private Vector3 _lastImpact;
        private void OnProjectileFinished(Vector3 point, WeaponType weapon)
        {
            _lastImpact = point;
            if (_rig && _rig.centerEyeAnchor)
            {
                var distance = Vector3.Distance(point, _rig.centerEyeAnchor.position);
                var intensity = Mathf.Lerp(0.6f, 0f, Mathf.InverseLerp(0.3f, 2f, distance));
                if (intensity > 0.01f) PulseController(0.35f, intensity, 0.14f);
            }
            var profile = WeaponBalance.Get(weapon);
            if (point.y<=_waterY+.00001f)
            {
                FinishAction();
                return;
            }
            if (profile.payload == Payload.Echo)
            {
                var dealt = new Dictionary<BattleFighter,int>();
                ApplyWeaponBlast(point,profile.radius,profile.damage,dealt,profile.TargetLimit,profile);
                // Второй импульс входит в общий пул и прекращается при сбросе матча.
                BattleProjectile.Strike(point,point,.25f,.21f,weapon,(again,_) =>
                {
                    if (again.y>_waterY)
                        ApplyWeaponBlast(again,profile.radius*WeaponBalance.EchoReach,profile.ImpactPower*WeaponBalance.EchoPower,dealt,profile.TargetLimit,profile);
                    FinishAction();
                });
                return;
            }
            if (profile.fragments == 0)
            {
                ApplyWeaponBlast(point,profile.radius,profile.damage,profile:profile);
                FinishAction();
                return;
            }
            var accumulated = new Dictionary<BattleFighter,int>();
            ApplyWeaponBlast(point,profile.radius,profile.damage,accumulated,profile.TargetLimit,profile);
            int remaining=profile.fragments;
            Scatter(point,weapon,profile,accumulated,() => { if (--remaining==0) FinishAction(); });
        }

        private void Scatter(Vector3 point, WeaponType weapon, WeaponBalance.Profile profile,
            Dictionary<BattleFighter,int> accumulated, Action completed)
        {
            var fragments = new Collider[profile.fragments];
            var fragmentType = weapon==WeaponType.ClusterGrenade ? WeaponType.Grenade : WeaponType.Banana;
            var shell = profile.payload==Payload.Fan ? CatArmory.Charge(Payload.Fan) : CatArmory.Launcher(fragmentType);
            Physics.SyncTransforms();
            for (var i = 0; i < profile.fragments; i++)
            {
                Vector3 velocity=FragmentVelocity(weapon,profile,i,_shotHeading);
                var origin = point + Vector3.up * 0.05f;
                fragments[i] = BattleProjectile.Create(origin, velocity, _wind, fragmentType, _active, 1.1f, (impact, _) =>
                {
                    if (impact.y>_waterY+.00001f)
                        ApplyWeaponBlast(impact,profile.fragmentRadius,profile.FragmentPower,accumulated,profile.TargetLimit);
                    completed();
                },shell:shell);
                for (var j = 0; j < i; j++) BattleProjectile.IgnoreSibling(fragments[i], fragments[j]);
            }
        }

        private readonly List<(BattleFighter Fighter, int Damage)> _pushed = new();
        private void ApplyWeaponBlast(Vector3 point, float radius, float damage,
            Dictionary<BattleFighter, int> accumulated = null, int cap = 0, WeaponBalance.Profile profile = null)
        {
            var payload=profile?.payload ?? Payload.Classic;
            if (payload==Payload.Ring && _active && _active.Lane)
            {
                var lane=_active.Lane;
                var up=lane.SideView ? lane.Normal : lane.transform.right;
                var plane=Quaternion.LookRotation(Vector3.Cross(lane.Tangent,up),up);
                // Светящийся обод проходит на 33 из 109 единиц текстуры от центра.
                var center=lane.SideView ? point : point+Vector3.up*.008f;
                ShotFlash.Show(CombatIcons.Burst(payload),center,profile.RingDistance*(109f/33f),.36f,payload,plane);
            }
            var pushed = _pushed;
            pushed.Clear();
            foreach (var fighter in _fighters)
            {
                if (!fighter || fighter.Health <= 0) continue;
                if ((fighter.transform.position - point).sqrMagnitude < radius * radius * 2.25f) fighter.React();
                var amount = ShotCollision.BlastDamage(point, radius, damage, fighter, _aimHits, payload);
                if (amount == 0) continue;
                bool heal=payload==Payload.Bloom && fighter.Team==_active.Team;
                amount=LimitBlast(fighter,amount,accumulated,heal ? WeaponBalance.HealLimit : cap);
                if (amount<=0) continue;
                if (heal) { TallyHealing(fighter.Heal(amount)); continue; }
                if (profile!=null) fighter.ApplySlow(profile.MoveFactor,profile.SlowDuration);
                if (fighter.Frozen && profile?.Type is WeaponType.Sunbeam or WeaponType.Volcano)
                    fighter.Cleanse();
                fighter.ReceiveHit(amount,CombatIcons.Damage(profile));
                pushed.Add((fighter, amount));
            }
            if (payload == Payload.Arc) ChainLightning(point,radius,damage,accumulated,cap);
            if (_fields.Count!=0) ReactFields(point,radius,payload);
            double startCut = Time.realtimeSinceStartupAsDouble;
            if (payload is not (Payload.Bloom or Payload.Frost or Payload.Arc or Payload.Vortex))
            {
                float cut = radius*(payload == Payload.Breaker ? 1.42f : payload == Payload.Ring ? .32f : 1f);
                _cover.ApplyBlast(point, cut, payload == Payload.Breaker ? damage*2.7f : damage);
                foreach (var lane in _surfaces)
                    if (lane) lane.MarkGroundBlast(point, cut);
                RecheckSupport();
            }
            _lastCutMs = (Time.realtimeSinceStartupAsDouble-startCut)*1000;
            foreach (var (fighter, amount) in pushed)
            {
                var (lateral,lift) = payload switch {
                    Payload.Vortex => (-1.75f,.63f), Payload.Lift => (.18f,2.7f),
                    Payload.Pulse => (1.85f,.88f), Payload.Frost => (.28f,.36f),
                    Payload.Ring => (1.3f,.93f), Payload.Arc => (.25f,.31f),
                    _ => (1f,1f)
                };
                if (profile?.Type==WeaponType.GiantPaw) { lateral=1.87f; lift=1.36f; }
                if (profile?.Type==WeaponType.Sunbeam) { lateral=.33f; lift=.24f; }
                fighter.PushFromBlast(point,amount,lateral,lift);
            }
        }

        private static int LimitBlast(BattleFighter fighter,int amount,Dictionary<BattleFighter,int> dealt,int cap)
        {
            if (cap<=0) return amount;
            if (dealt==null) return Mathf.Min(amount,cap);
            dealt.TryGetValue(fighter,out int before);
            int applied=Mathf.Clamp(amount,0,Mathf.Max(0,cap-before));
            dealt[fighter]=before+applied;
            return applied;
        }

        private BattleFighter NextConductor(Vector3 center,float radius,
            List<(BattleFighter Fighter,int Damage)> visited,BattleFighter source)
        {
            BattleFighter next=null;
            if (!source)
            {
                foreach (var (fighter,_) in visited)
                    if (fighter.Team!=_active.Team && (!next || (fighter.transform.position-center).sqrMagnitude <
                        (next.transform.position-center).sqrMagnitude)) next=fighter;
                return next;
            }
            Vector3 from=source.transform.position;
            float limit=radius*radius*4f;
            foreach (var target in _fighters)
            {
                if (!target || target.Removed || target.Health<=0 || target.Team==_active.Team) continue;
                Vector3 delta=target.transform.position-from;
                if (delta.sqrMagnitude>limit) continue;
                bool used=false;
                foreach (var (previous,_) in visited) if (previous==target) { used=true; break; }
                if (used || ShotCollision.TryFindContact(from,delta,0f,source.transform,_aimHits,out _,true)) continue;
                next=target;
                limit=delta.sqrMagnitude;
            }
            return next;
        }

        private void ChainLightning(Vector3 center, float radius, float damage,Dictionary<BattleFighter,int> dealt,int cap)
        {
            var source=NextConductor(center,radius,_pushed,null);
            for (int hop=0;source && hop<2;hop++)
            {
                Vector3 from=source.transform.position;
                var next=NextConductor(center,radius,_pushed,source);
                if (!next) break;
                int amount = Mathf.RoundToInt(damage*(hop == 0 ? .62f : .38f));
                amount=LimitBlast(next,amount,dealt,cap);
                if (amount<=0) break;
                next.ReceiveHit(amount,CombatMark.Arc);
                _pushed.Add((next,amount));
                LightningLink(from,next.transform.position);
                source = next;
            }
        }

        private void RecheckSupport()
        {
            Physics.SyncTransforms();
            _supplies.CheckSupport(_waterY);
            foreach (var field in _fields) if (field.Flames!=null) field.Refresh=true;
            foreach (var f in _fighters) if (f && !f.Removed) f.CheckGroundNow();
        }

        private void PulseController(float frequency, float intensity, float duration)
        {
            if (_desktop || _vibration <= 0f) return;
            OVRInput.SetControllerVibration(frequency, intensity * _vibration, OVRInput.Controller.RTouch);
            _hapticEndsAt = Time.unscaledTime + duration;
        }

        private void StopHaptics()
        {
            if (_hapticEndsAt <= 0f) return;
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
            _hapticEndsAt = 0f;
        }

        private void OnDisable() => OnApplicationPause(true);
        private void OnApplicationFocus(bool focused)
        {
            if (!focused && !Application.isBatchMode) OnApplicationPause(true);
        }
        private void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            BattleAudio.StopAll();
            if (_active && !_menuOpen && isActiveAndEnabled && !_sceneLoading) OpenMenu(_desktop ? "Пауза · P для продолжения" : "Пауза · A для продолжения");
            _chargeStartedAt = -1f;
            _walkVelocity = Vector2.zero;
            if(_monitor) _monitor.gameObject.SetActive(false);
            StopHaptics();
        }

        private void FinishAction()
        {
            CancelGrab();
            if (_phase == Phase.Control) _deadline = Time.time + 12f;
            _busy = true;
            _weaponPicker = false;
            _chargeStartedAt = -1f;
            _walkVelocity = Vector2.zero;
            ClearAimPreview();
            if (!_menuOpen) SetStatus("Завершение хода", false);
            WaitForRest();
        }

        private int FindNextFighter(int team)
        {
            for (var offset = 1; offset <= _fighters.Count; offset++)
            {
                var slot = (_lastTeamSlot[team] + offset) % _fighters.Count;
                var fighter = _fighters[slot];
                if (fighter && fighter.Lane && fighter.Health > 0 && fighter.Team == team) return slot;
            }
            return -1;
        }

        private void BeginTurn(int slot)
        {
            _chargeStartedAt = -1f;
            _weaponPicker = false;
            _walkVelocity = Vector2.zero;
            _passUntil = _statusUntil = _nextAimPreview = 0f;
            CancelGrab();
            _active = _fighters[slot];
            _cursorOwner=null;
            if (_desktop && _zoom > 1f && _frameWidth > 0) FocusDesktopFighter();
            _active.StartCombatTurn();
            _aimHeading = _active.Facing;
            _manualPower = _fineAim = _aimBlocked = false;
            _aimAngle = _savedAngles[(int)_weapon] ?? (WeaponBalance.Get(_weapon).hitscan ? 0f : 30f);
            _status.color = Color.white;
            _fired = false;
            _playedWeapon=null;
            ResetShotOptions();
            _dockDirty=true;
            _turnTeam = _active.Team;
            _teamTurns[_turnTeam]++;
            _lastTeamSlot[_turnTeam] = slot;
            _currentTurnDuration = _sudden ? Mathf.Min(20f, TurnDuration) : TurnDuration;
            _turnRemaining = _currentTurnDuration;
            _phase = Phase.Control;
            _turnCount++;
            _warnSecond = -1;
            _betweenTurns = false;
            _botReady = Time.time + UnityEngine.Random.Range(0.45f, 0.9f);
            var strength = _windIndex == 0 ? 0 : UnityEngine.Random.Range(0, 4);
            var wind = UnityEngine.Random.insideUnitCircle.normalized * (strength * (_windIndex == 1 ? 0.14f : StrongWindStep));
            _wind = new Vector3(wind.x, 0f, wind.y);
            if (_active.Lane.SideView) _wind = Vector3.Project(_wind, _active.Lane.Tangent);
            if (_waterMaterial)
                _waterMaterial.SetFloat("_Wind",Vector3.Dot(_wind,_active.Lane.Tangent)/(3f*StrongWindStep));
            _bot.Reset(_difficulty);
            _botTriedRelocation = false;
            _botPlannedWalk = false;
            _botWalkTarget = null;
            _busy = false;
            foreach (var item in _fighters)
                if (item && item.Health > 0) item.SetActive(item == _active);
            _forcedWeapon = _mode == Mode.RandomWeapon ? DrawTurnWeapon() : null;
            if (HumanTurn && !CanEquip(_weapon)) EquipWeapon(_forcedWeapon ?? WeaponType.Rocket);
            if (_mode == Mode.Local && _turnCount > 1)
            {
                _handoff = _menuOpen = true;
                Time.timeScale = 0;
                ClearAimPreview();
                SetStatus(_desktop ? $"Ход команды «{Teams[_turnTeam]}»\n{_active.DisplayName} · Enter для начала хода" : $"Передай шлем · {Teams[_turnTeam]}\n{_active.DisplayName} · A для начала хода");
                return;
            }
            if (_menuOpen) return;
            if (_turnCount==1 && _language==0 && !Application.isBatchMode && !_menuOpen) Say(Cue.Wave,_active.transform.position,_active);
            if (!HumanTurn)
            {
                _aimMarker.gameObject.SetActive(false);
                SetStatus($"Ход бота: {_active.DisplayName}");
            }
            else
            {
                UpdateAimMarker();
                RefreshStatus();
            }
        }

        private const int PageSize = 10;
        // Меняем только порядок страниц. Числа WeaponType и индексы боезапаса остаются прежними.
        private static readonly WeaponType[] PageHeads = {
            WeaponType.Rocket,WeaponType.Crossbow,WeaponType.Portal,WeaponType.PhaseRay,
            WeaponType.SpringPulse,WeaponType.StickyPulse,WeaponType.ReturnPulse,WeaponType.HopperPulse,
            WeaponType.SnowPulse,WeaponType.BubblePulse,WeaponType.FalconPulse,WeaponType.MagnetPulse,
            WeaponType.DivePulse,WeaponType.WavePulse,WeaponType.MirrorPulse,WeaponType.SalutePulse,
            WeaponType.CometPulse,WeaponType.GliderPulse,WeaponType.SkaterPulse,
            WeaponType.Yarn,WeaponType.GravityWell
        };
        private static int ArmoryPages => PageHeads.Length;
        private int ArmoryPage
        {
            get
            {
                for (int i=0;i<ArmoryPages;i++)
                    if ((uint)((int)_pendingWeapon-PageStart(i))<(uint)PageLength(i)) return i;
                return 0;
            }
        }
        private static int PageStart(int page) => (int)PageHeads[page];
        private static int PageLength(int page) => page==1 ? 7 : PageSize;
        private readonly SpriteRenderer[] _slots = new SpriteRenderer[PageSize];
        private readonly TextMesh[] _slotLabels = new TextMesh[PageSize];
        private static readonly string[] ShortWeaponNames = {
            "Базука","Граната","Ракетница","Снайперка","Миниган","Обрез","Автомат","ПП","Револьвер","Двустволка",
            "Арбалет","Слиземёт","Банан","Связка","Кассетная","Динамит","Бомба"
        };
        private SpriteRenderer _selection;
        private bool _slotLatched, _stickSelect;
        private Vector2 _stickPointer;

        private void OpenWeaponPicker()
        {
            BattleAudio.Open();
            _chargeStartedAt=-1f;
            _pendingWeapon=_weapon;
            CancelGrab();
            _weaponPicker=true;
            _drawerForward=Vector3.zero;
            _drawerOpened=Time.unscaledTime;
            _walkVelocity=Vector2.zero;
            _menuHorizontalLatched=_slotLatched=true;
            _stickSelect=false;
            ClearAimPreview();
            _weaponGrid.gameObject.SetActive(true);
            ShowWeaponPicker();
            UpdateStatusPose();
        }

        private void CloseWeaponPicker()
        {
            BattleAudio.Back();
            _weaponPicker=false;
            _weaponGrid.gameObject.SetActive(false);
            UpdateAimMarker();
            RefreshStatus();
        }

        private void UpdateWeaponPicker()
        {
            if (Press(OVRInput.Button.Two) || Armory) { CloseWeaponPicker(); return; }
            int length=PageLength(ArmoryPage);
            if (_desktop)
            {
                for (int i=0;i<length;i++)
                {
                    if (!Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha0+(i+1)%10))) continue;
                    _pendingWeapon=(WeaponType)(PageStart(ArmoryPage)+i);
                    ShowWeaponPicker();
                    ConfirmWeapon();
                    return;
                }
            }
            int step=ReadHorizontalStep(LeftStick.x);
            if (_desktop && Input.mouseScrollDelta.y!=0f) step=Input.mouseScrollDelta.y>0 ? -1 : 1;
            int section=ArmorySection(ArmoryPage);
            if (Press(OVRInput.Button.Three)) { SelectSection(section-1); return; }
            if (Press(OVRInput.Button.Four)) { SelectSection(section+1); return; }
            if (_desktop)
                for (int i=0;i<SectionPages.Length;i++)
                    if (Input.GetKeyDown((KeyCode)((int)KeyCode.F1+i))) { SelectSection(i); return; }
            if (step!=0) { ChangeWeaponPage(step); return; }

            bool pointed=TryPointAtPanel(_weaponGrid,out var point);
            float horizontal=RightStick.x;
            if (Mathf.Abs(horizontal)<.25f) _slotLatched=false;
            if (!_slotLatched && Mathf.Abs(horizontal)>.62f)
            {
                _slotLatched=true;
                _stickSelect=true;
                _stickPointer=point;
                int start=PageStart(ArmoryPage);
                int index=((int)_pendingWeapon-start+(horizontal<0 ? -1 : 1)+length)%length;
                _pendingWeapon=(WeaponType)(start+index);
                BattleAudio.Tick();
                ShowWeaponPicker();
            }
            if (Press(OVRInput.Button.One)) { ConfirmWeapon(); return; }
            if (_stickSelect && pointed && (point-_stickPointer).sqrMagnitude>.0009f) _stickSelect=false;
            if (_stickSelect)
            {
                if (TriggerDown) ConfirmWeapon();
                return;
            }
            if (!pointed) return;
            if (Mathf.Abs(point.x)<DockWidth/2 && point.y>DockHeight/2 && point.y<DrawerTop)
                ShowPanelPointer(_weaponGrid,point);
            for (int i=0;i<SectionPages.Length;i++)
            {
                if (!SectionRect(i).Contains(point)) continue;
                if (TriggerDown) SelectSection(i);
                return;
            }
            if (PointAtCarrier(section,point)) return;
            for (int i=0;i<2;i++)
            {
                if (!PageRect(i).Contains(point)) continue;
                if (TriggerDown) ChangeWeaponPage(i==0 ? -1 : 1);
                return;
            }
            for (int i=0;i<length;i++)
            {
                if (!SlotRect(i,length).Contains(point)) continue;
                var type=(WeaponType)(PageStart(ArmoryPage)+i);
                if (_pendingWeapon!=type)
                {
                    _pendingWeapon=type;
                    if (!TriggerDown) BattleAudio.Tick();
                    ShowWeaponPicker();
                }
                if (TriggerDown) ConfirmWeapon();
                return;
            }
        }

        private void ChangeWeaponPage(int delta)
        {
            int page = (ArmoryPage+delta+ArmoryPages)%ArmoryPages;
            int index = Mathf.Min(PageLength(page)-1,(int)_pendingWeapon-PageStart(ArmoryPage));
            _pendingWeapon = (WeaponType)(PageStart(page)+index);
            BattleAudio.Tick();
            ShowWeaponPicker();
            PulseController(.25f,.095f,.028f);
        }

        private void ConfirmWeapon()
        {
            if (!CanEquip(_pendingWeapon)) { BattleAudio.Denied(); return; }
            BattleAudio.Equip();
            EquipWeapon(_pendingWeapon);
            _weaponPicker = false;
            _weaponGrid.gameObject.SetActive(false);
            PulseController(0.55f,0.2f,0.04f);
            UpdateAimMarker();
            RefreshStatus();
        }

        private readonly int[] _lastDrawn = new int[MaxTeams];

        private WeaponType DrawTurnWeapon()
        {
            // Равный шанс каждому доступному разделу, затем каждому предмету внутри раздела.
            int groups=0;
            var selected=WeaponType.Rocket;
            for (int section=0;section<SectionPages.Length;section++)
            {
                int count=0;
                var pick=WeaponType.Rocket;
                int end=section+1<SectionPages.Length ? SectionPages[section+1] : ArmoryPages;
                for (int page=SectionPages[section];page<end;page++)
                for (int i=0;i<PageLength(page);i++)
                {
                    int id=PageStart(page)+i;
                    var type=(WeaponType)id;
                    if (id==_lastDrawn[_turnTeam] || !Available(type) || !CanDrawRandom(type)) continue;
                    if (UnityEngine.Random.Range(0,++count)==0) pick=type;
                }
                if (count>0 && UnityEngine.Random.Range(0,++groups)==0) selected=pick;
            }
            _lastDrawn[_turnTeam]=(int)selected;
            return selected;
        }

        private bool CanDrawRandom(WeaponType type)
        {
            if (type<WeaponType.Portal) return true;
            if (type==WeaponType.Doll && _active.Health<=10 || type==WeaponType.Jetpack && _active.Frozen)
                return false;
            var profile=WeaponBalance.Get(type);
            if (type==WeaponType.Jetpack) return true;
            if (profile.Trick)
            {
                if (TrickSupport(type)) return PlanRelic(profile,BestSupportPoint(profile));
                foreach (var other in _fighters)
                {
                    if (!other || other.Removed || other.Health<=0 || other.Team==_active.Team) continue;
                    var aim=other.transform.position;
                    if (type==WeaponType.Waygates)
                    {
                        var v=FlatDirection(aim-_active.transform.position,_active.Lane,_active.Facing);
                        if (PlanGatePair(_active.transform.position+v*.24f,aim-v*.28f,profile.range)) return true;
                    }
                    else if (RateRelic(profile,ref aim,out _,out _,out _)) return true;
                }
                return false;
            }
            if (type is WeaponType.Portal or WeaponType.Barricade or WeaponType.Mine or WeaponType.FireFlask)
            {
                foreach (int side in Sides)
                    if (PlanRelic(profile,_active.transform.position+_active.Facing*(side*.33f))) return true;
                return false;
            }
            foreach (var f in _fighters)
            {
                if (!f || f.Removed || f.Health<=0) continue;
                if (type is WeaponType.Gust or WeaponType.Prism or WeaponType.Harpoon or WeaponType.PhaseRay or
                    WeaponType.Feather or WeaponType.Maul or WeaponType.Drill)
                {
                    if (f.Team==_active.Team) continue;
                    var focus=f.transform.position;
                    if (RateRelic(profile,ref focus,out _,out _,out _)) return true;
                }
                else if (PlanRelic(profile,f.transform.position)) return true;
            }
            return false;
        }

        private WeaponType? _forcedWeapon;
        private bool Available(WeaponType weapon) => HasAmmo(_turnTeam, weapon) &&
            (_mode == Mode.Practice || _teamTurns[_turnTeam] >= WeaponBalance.Get(weapon).unlockTurn);
        internal bool CanEquip(WeaponType weapon) => (!_forcedWeapon.HasValue || _forcedWeapon == weapon) && Available(weapon);

        private void ShowWeaponPicker()
        {
            _dockDirty=true;
            int page = ArmoryPage, start = PageStart(page), length = PageLength(page);
            int index = (int)_pendingWeapon-start;
            var profile = WeaponBalance.Get(_pendingWeapon);
            for (int i=0;i<PageSize;i++)
            {
                bool used=i<length;
                _weaponTiles[i].gameObject.SetActive(used);
                _stock[i].gameObject.SetActive(used);
                _slots[i].gameObject.SetActive(used);
                _slotLabels[i].gameObject.SetActive(used);
                _tilePower[i].gameObject.SetActive(used);
                if (used) DrawWeaponTile(i,(WeaponType)(start+i),i==index,length);
                else _tileMarks[i].gameObject.SetActive(false);
            }
            _selection.transform.localPosition = _slots[index].transform.localPosition + Vector3.forward*.001f;
            _selection.color = CanEquip(_pendingWeapon) ? (Color)DuskHoney : DockAlert;
            DrawDrawerHeading(page,profile);
            DrawWeaponDetails(profile);
        }

        private bool UpdateBattleButtons()
        {
            if (_busy) return false;
            bool pointed=TryPointAtPanel(_battleButtons,out var point);
            bool hud=pointed && Mathf.Abs(point.x)<=DockWidth/2 && Mathf.Abs(point.y)<=DockHeight/2;
            bool pause=hud && _pauseButton.gameObject.activeSelf && PauseRect.Contains(point);
            bool armory=hud && _armoryButton.gameObject.activeSelf && ArmoryRect.Contains(point);
            _armoryButton.color=armory ? DuskMint : DuskHoney;
            _pauseButton.color=pause ? new Color32(54,116,132,255) : new Color32(45,69,101,255);
            if (pause || armory) ShowPanelPointer(_battleButtons,point);
            if (!hud) return false;
            if (_chargeStartedAt>=0 && TriggerUp)
            {
                _chargeStartedAt=-1f;
                UpdateAimMarker();
                RefreshStatus();
                return true;
            }
            if (!TriggerDown) return false;
            if (pause) OpenMenu();
            else if (armory)
            {
                if (_weaponPicker) CloseWeaponPicker();
                else OpenWeaponPicker();
            }
            return true;
        }

        private bool TryPointAtPanel(Transform panel, out Vector2 point)
        {
            point = default;
            if (!TryGetControllerTip(out var origin) || !TryGetRightControllerRotation(out var rotation)) return false;
            var start = panel.InverseTransformPoint(origin);
            var direction = panel.InverseTransformDirection(rotation * Vector3.forward);
            if (direction.z <= 0.0001f) return false;
            var distance = -start.z / direction.z;
            if (distance < 0f || distance > 3f) return false;
            var hit = start + direction * distance;
            point = new Vector2(hit.x, hit.y);
            return true;
        }

        private void ShowPanelPointer(Transform panel, Vector2 point)
        {
            _panelPointer.transform.position = panel.TransformPoint(new Vector3(point.x, point.y, -0.008f));
            _panelPointer.enabled = true;
        }

        private void CreateAimMarker()
        {
            var go = new GameObject("AimMarker");
            _aimMarker = go.AddComponent<SpriteRenderer>();
            _aimMarker.sprite = CombatIcons.Aim(_weapon);
            _aimMarker.sortingOrder = 20; go.transform.localScale = Vector3.one * 0.050f; go.SetActive(false);
            var shader = Shader.Find("Sprites/Default");
            if (!shader) return;
            _trajectory = new GameObject("Trajectory preview").AddComponent<LineRenderer>();
            _trajectory.transform.SetParent(transform, false);
            _trajectoryMaterial = new Material(shader);
            _trajectory.sharedMaterial = _trajectoryMaterial;
            _trajectory.useWorldSpace = true;
            _trajectory.startWidth = 0.0065f;
            _trajectory.endWidth = 0.003f;
            _trajectory.startColor = new Color(0.35f, 0.85f, 1f, 0.7f);
            _trajectory.endColor = new Color(0.35f, 0.85f, 1f, 0.2f);
            _trajectory.enabled = false;
            _blastPreview = new GameObject("Blast radius preview").AddComponent<LineRenderer>();
            _blastPreview.transform.SetParent(transform, false);
            _blastPreview.sharedMaterial = _trajectoryMaterial;
            _blastPreview.useWorldSpace = true;
            _blastPreview.loop = true;
            _blastPreview.positionCount = 48;
            _blastPreview.startWidth = _blastPreview.endWidth = 0.0035f;
            _blastPreview.startColor = _blastPreview.endColor = new Color(1f, 0.62f, 0.18f, 0.65f);
            _blastPreview.enabled = false;
        }

        private void OnDestroy()
        {
            DisposeScope();
            DisposeMenuArt();
            if(_teamFlag) { Destroy(_teamFlag.texture); Destroy(_teamFlag); }
            ClearMatchEffects();
            _roomCollision.Dispose();
            if (_trajectoryMaterial) Destroy(_trajectoryMaterial);
            if (_statusBackdropMaterial) Destroy(_statusBackdropMaterial);
            if (_dockShape) Destroy(_dockShape);
            if (_panelSprite) Destroy(_panelSprite);
            if (_panelTexture) Destroy(_panelTexture);
            if (_focusSprite) { Destroy(_focusSprite.texture); Destroy(_focusSprite); }
            if (_walkArrowMesh) Destroy(_walkArrowMesh);
            if (_walkArrowMaterial) Destroy(_walkArrowMaterial);
            if (_status) Destroy(_status.gameObject);
            if (_desktop) Destroy(_desktop.gameObject);
            if (_caption) Destroy(_caption.gameObject);
            if (_sky)
            {
                if (RenderSettings.skybox == _sky) RenderSettings.skybox = _previousSky;
                Destroy(_sky);
            }
        }

        private Vector3 PlayerAimHeading()
        {
            var heading = Vector3.ProjectOnPlane(_aimHeading, _active.Lane.Normal);
            return heading.sqrMagnitude > 0.001f ? heading.normalized : _active.Facing;
        }

        private Vector3 PlayerAimOrigin(Vector3 heading) =>
            _active.MuzzleInDirection(heading,_aimAngle,_weapon);

        private float _placementReach=.16f;
        private static float PlacementRange(WeaponType weapon) => weapon==WeaponType.Dynamite?.19f:.26f;

        internal bool TryFindPlacement(Vector3 heading, float radius, out Vector3 position,float reachDistance=.16f)
        {
            position = default;
            var normal = _active.Lane.Normal;
            var foot = _active.transform.position - normal * BattleFighter.StandingHeight;
            var reach = heading * reachDistance;
            var handHeight = Mathf.Max(0.05f, radius + 0.01f);
            var hand = foot + normal * handHeight;
            if (ShotCollision.TryFindContact(hand, reach, radius, _active.transform, _aimHits, out _))
                return false;
            var start = hand + reach;
            if (!ShotCollision.TryFindContact(start, -normal * 0.08f, 0f, _active.transform, _aimHits, out var hit) ||
                Vector3.Dot(hit.normal, normal) < 0.95f ||
                hit.collider.GetComponentInParent<BattleFighter>())
                return false;
            position = hit.point + normal * (radius + 0.005f);
            return position.y - radius > _waterY && !Physics.CheckSphere(position, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private void ClearAimPreview()
        {
            _idleAimRefresh=0;
            HideGuides();
            _magnetLock=null;
            _friendlyAim=false;
            _directHits=_directDamage=0;
            _predictedLoss=_predictedHealing=_atRisk=0;
            _directRange=0;
            if (_aimMarker) _aimMarker.gameObject.SetActive(false);
            if (_trajectory) { _trajectory.enabled = false; _trajectory.positionCount = 0; }
            if (_blastPreview) _blastPreview.enabled = false;
        }

        private bool _friendlyAim;
        private int _directHits, _directDamage;
        private float _directRange;

        private void FaceAimMarker()
        {
            var marker=_aimMarker.transform;
            var view=RoomBattleArt.View;
            float distance=view ? Vector3.Distance(view.transform.position,marker.position) : 1.5f;
            marker.localScale=Vector3.one*Mathf.Clamp(distance*.044f,.042f,.105f);
            if (view) marker.rotation=view.transform.rotation;
        }

        private void ShowBlockedAim(Vector3 point)
        {
            _aimMarker.gameObject.SetActive(true);
            _aimMarker.sprite=CombatIcons.Blocked;
            _aimMarker.color=new Color(1f,.26f,.18f,.98f);
            _aimMarker.transform.position=point;
            FaceAimMarker();
            if (_trajectory) _trajectory.positionCount=0;
            if (_blastPreview) _blastPreview.enabled=false;
        }

        private void UpdateAimMarker()
        {
            if (!_active || !_active.Lane || !_aimMarker || _active.IsJumping || _busy)
            {
                ClearAimPreview();
                return;
            }
            HideGuides();
            _magnetLock=null;
            _friendlyAim=false;
            _directHits=_directDamage=0;
            _predictedLoss=_predictedHealing=_atRisk=0;
            _directRange=0;
            var profile = WeaponBalance.Get(_weapon);
            _previewAlt=AlternateFire(profile);
            _pinPreview=_salvePreview=false;
            _aimMarker.sprite=CombatIcons.Aim(_weapon);
            if (profile.Special) { PreviewRelic(profile); return; }
            if (profile.Targeted) { PreviewStrike(profile); return; }
            _active.Aim(_aimAngle,_weapon,PlayerAimHeading());
            var r = _aimAngle * Mathf.Deg2Rad;
            var heading = PlayerAimHeading();
            var origin = PlayerAimOrigin(heading);
            var direction = (heading * Mathf.Cos(r) + _active.Lane.Normal * Mathf.Sin(r)).normalized;
            _aimBlocked = !profile.placed && !MuzzlesClear(profile,origin,heading,_aimAngle,_previewAlt);
            if (_aimBlocked) { ShowBlockedAim(origin); return; }
            var velocity = direction * Mathf.Clamp(CurrentShotSpeed(),profile.minSpeed,profile.maxSpeed);
            var impact = origin;
            var count = 1;
            var hasImpact = false;
            bool full = PreviewVisible && (!_shortPath || _fineAim);
            var radius = BattleProjectile.CollisionRadius(_weapon);
            _trajectoryPoints[0] = origin;
            if (profile.placed)
            {
                hasImpact = TryFindPlacement(heading, radius, out impact,_placementReach);
                _aimBlocked = !hasImpact;
                if (_aimBlocked)
                {
                    ShowBlockedAim(_active.transform.position+heading*_placementReach-
                        _active.Lane.Normal*(BattleFighter.StandingHeight-radius));
                    return;
                }
                count = 0;
            }
            else if (profile.hitscan)
            {
                var aim=Quaternion.LookRotation(direction,_active.Lane.Normal);
                PreviewDirect(profile,origin,aim,full && _trajectoryMaterial,ref count,out impact,out hasImpact);
            }
            else
            {
                var flight = WeaponFlight.Launch(origin,velocity,_wind,_weapon,_active,GetWeaponFuse(_weapon),_fighters,_manualLock);
                _magnetLock=flight.Lock;
                impact = flight.Predict(_active.transform,_aimHits,out count,_trajectoryPoints);
                hasImpact = !flight.Splash;
            }
            _aimMarker.gameObject.SetActive(full || profile.placed || profile.hitscan);
            if (!profile.hitscan && hasImpact)
                AssessBlasts(profile,impact);
            bool danger=_friendlyAim;
            Color warning = new Color(1f,.26f,.18f,.95f);
            Color guide = danger ? warning : _fineAim ? new Color(1f,.87f,.34f,.95f) : new Color(.26f,.94f,1f,.9f);
            _aimMarker.color = danger ? warning : _directHits>0 || _salvePreview || _magnetLock ? new Color(.32f,1f,.78f,.98f) : new Color(1f,.88f,.34f,.96f);
            if (_trajectory)
            {
                _trajectory.startColor = guide;
                _trajectory.endColor = new Color(guide.r,guide.g,guide.b,.58f);
            }
            if (!full && _shortPath && count > 2) count = Mathf.Max(2, count / 3);
            if (_aimMarker.gameObject.activeSelf) _aimMarker.transform.position = impact;
            if (_blastPreview)
            {
                _blastPreview.enabled = full && hasImpact && !profile.hitscan && profile.radius>0;
                _blastPreview.startColor = _blastPreview.endColor = danger ? warning : new Color(1f,.67f,.18f,.72f);
                if (_blastPreview.enabled) DrawBlastZone(_blastPreview,impact,profile,true);
                if (_magnetLock && _trajectoryMaterial)
                {
                    var lockRing=Beam(_guides,_guideCount++,22,new Color(.35f,1f,.61f,.9f),.004f);
                    lockRing.loop=true;
                    DrawRadius(lockRing,_magnetLock.transform.position,BattleFighter.BodyRadius*1.65f);
                }
            }
            if (full && hasImpact && !profile.hitscan && !profile.placed && _trajectoryMaterial)
                PreviewFlightDetails(profile,impact,count);
            if (_trajectory) _trajectory.enabled = PreviewVisible && count > 1;
            if (PreviewVisible && _trajectory)
            {
                _trajectory.positionCount = count;
                if (count>0) _trajectory.SetPositions(_trajectoryPoints);
            }
            if (_aimMarker.gameObject.activeSelf) FaceAimMarker();
        }

        private bool HasAmmo(int team, WeaponType weapon) =>
            Unlimited || WeaponBalance.Get(weapon).ammo < 0 || _ammo[team, (int)weapon] > 0;

        private string WeaponWithAmmo() => WeaponWithAmmo(_weapon);

        private string WeaponWithAmmo(WeaponType weapon)
        {
            var profile = WeaponBalance.Get(weapon);
            var ammo = Unlimited || profile.ammo < 0 ? "∞" : _ammo[_turnTeam, (int)weapon].ToString();
            var unlock = _mode != Mode.Practice && _teamTurns[_turnTeam] < profile.unlockTurn ? $" · с хода {profile.unlockTurn}" : "";
            return $"{profile.name} ({ammo}){unlock}";
        }

        private void CycleWeapon(int direction = 1)
        {
            var candidate = (int)_weapon;
            do { candidate = (candidate + direction + _ammo.GetLength(1)) % _ammo.GetLength(1); }
            while (_active && !CanEquip((WeaponType)candidate));
            EquipWeapon((WeaponType)candidate);
            RefreshStatus();
        }

        private void EquipWeapon(WeaponType weapon)
        {
            if (_weapon == weapon) return;
            CancelGrab();
            _cursorOwner=null;
            ClearAimPreview();
            _savedAngles[(int)_weapon] = _aimAngle;
            _placementReach=.16f;
            ResetShotOptions();
            _manualPower = _aimBlocked = false;
            _nextAimPreview = _nextCombatHudUpdate = 0f;
            _savedShotSpeeds[(int)_weapon] = _shotSpeed;
            _weapon = weapon;
            var profile = WeaponBalance.Get(weapon);
            _aimAngle = _savedAngles[(int)weapon] ?? (profile.hitscan ? 0f : 30f);
            if (!profile.hitscan && !profile.placed)
            {
                var saved = _savedShotSpeeds[(int)weapon];
                _shotSpeed = saved > 0f ? saved : Mathf.Lerp(profile.minSpeed, profile.maxSpeed, 0.35f);
            }
        }
        private static string WeaponName(WeaponType w) => WeaponBalance.Get(w).name;

        private void OpenMenu(string message = null, int[] page = null, int index = 0)
        {
            _chargeStartedAt = -1f;
            _walkVelocity = Vector2.zero;
            _confirmMatchAction = false;
            CancelGrab();
            _weaponPicker = false;
            _confirmedCapacity = 0;
            _menuOpen = true;
            if (_status) _status.color = Color.white;
            if (_active) Time.timeScale = 0f;
            ClearAimPreview();
            // При создании карты сохраняем исходный путь к выбору арены.
            bool viaStandard=_parents.Any(p=>p.Page==StandardPage && p.Index==Array.IndexOf(StandardPage,13));
            _parents.Clear();
            if (page == ArenaMenu || page == SurfaceMenu || page == QuestRoomMenu || page == RoomFallbackMenu)
            {
                _parents.Push((MainMenu,Array.IndexOf(MainMenu,viaStandard ? 12 : 13)));
                if (viaStandard) _parents.Push((StandardPage,Array.IndexOf(StandardPage,13)));
            }
            if (page == ArenaMenu || page == QuestRoomMenu || page == RoomFallbackMenu)
            {
                int source=page!=ArenaMenu ? 36 : _menuPage==SidePage ? 16 :
                    _menuPage==VirtualMenu ? 29 : _menuPage==SurfaceMenu ? SurfaceMenu[_menuIndex] :
                    _menuPage==QuestRoomMenu ? 36 : 52;
                _parents.Push((SurfaceMenu,Array.IndexOf(SurfaceMenu,source)));
            }
            if (page == RoomFallbackMenu) _parents.Push((QuestRoomMenu,0));
            if (page == ArenaMenu && (_menuPage == SidePage || _menuPage == VirtualMenu))
                _parents.Push((_menuPage,_menuIndex));
            SetMenuPage(page ?? (_active ? PauseMenu : MainMenu), message, index);
        }

        private void EnterPage(int[] page)
        {
            BattleAudio.Open();
            _parents.Push((_menuPage, _menuIndex));
            SetMenuPage(page);
        }

        private void SetMenuPage(int[] page, string message = null, int index = 0)
        {
            _confirmRemoveSurface = false;
            _repeatDirection = 0;
            _menuPage = page;
            _placePanel = true;
            _lastHover = -1;
            _stickUntil = Time.unscaledTime + 0.18f;
            _menuIndex = Mathf.Clamp(index, 0, VisibleMenuCount() - 1);
            _menuHorizontalLatched = true;
            ShowDeploymentMarkers();
            var showSurfaces = page == SurfaceMenu || page == ArenaMenu || !_active;
            foreach (var lane in _lanes) if (lane) lane.ShowPreview(page != Results && showSurfaces && IsSelected(lane));
            ShowMenu(message);
        }

        private void CloseMenu()
        {
            BattleAudio.Back();
            if (_menuPage == Results) { ResetMatch(); OpenMenu(); return; }
            if (_manualSurfaceSelection >= 0)
            {
                if (_confirmRemoveSurface)
                {
                    _confirmRemoveSurface = false;
                    UpdateManualSurfaceSelection(0, false);
                }
                else CloseManualSurfaceSelection();
                return;
            }
            if (_confirmMatchAction)
            {
                _confirmMatchAction = false;
                ShowMenu("Действие отменено.");
                return;
            }
            if (_menuPage == RoomFallbackMenu) _unmatchedRoom = null;
            if (_parents.Count > 0)
            {
                var parent = _parents.Pop();
                SetMenuPage(parent.Page, index: parent.Index);
                return;
            }
            if (_menuPage != MainMenu && _menuPage != PauseMenu)
            {
                SetMenuPage(_active ? PauseMenu : MainMenu);
                return;
            }
            if (ActiveFighterLostSurface())
            {
                OpenRoomLoadFailure("Quest больше не видит площадку активного бойца.", 1);
                return;
            }
            if (!_active)
            {
                _menuIndex = 0;
                ShowMenu();
                return;
            }
            ResumeFight();
        }

        private void ResumeFight()
        {
            Time.timeScale = 1f;
            _confirmMatchAction = false;
            _menuOpen = false;
            foreach (var lane in _lanes) if (lane) lane.ShowPreview(false);
            if (HumanTurn && !_busy) UpdateAimMarker();
            if (!HumanTurn) SetStatus($"Ход бота: {_active.DisplayName}");
            else RefreshStatus();
            UpdateStatusPose();
        }

        private void UpdateMenu()
        {
            if (Press(OVRInput.Button.Two)) { CloseMenu(); return; }
            var confirmButton = Press(OVRInput.Button.One) ||
                TriggerDown;
            if (_confirmMatchAction || _confirmRemoveSurface)
            {
                int answer = PointedRow(out _, 2);
                if (answer!=_lastHover)
                {
                    _lastHover=answer;
                    _strips[1].color = answer==1 ? new Color(.084f,.51f,.51f) : new Color(.45f,.68f,.89f,.075f);
                }
                if (TriggerDown && answer!=0)
                {
                    if (answer==1) CloseMenu();
                    return;
                }
                if (!confirmButton) return;
                if (_confirmRemoveSurface) UpdateManualSurfaceSelection(0, true);
                else
                {
                    _confirmMatchAction = false;
                    if (_menuPage[_menuIndex] == 10) EndMatch();
                    else LaunchFromMenu(0);
                }
                return;
            }
            var stick = LeftStick;
            if (_desktop && stick == Vector2.zero) stick = RightStick;
            if (_manualSurfaceSelection >= 0)
            {
                var selectionStep = ReadHorizontalStep(stick.x);
                var planar = LeftGrip;
                var rightStick = RightStick;
                var adjustment = ReadManualAdjustment(planar ? rightStick : new Vector2(0f, rightStick.y));
                var selectionConfirm = confirmButton;
                if (selectionStep != 0 || selectionConfirm || adjustment != Vector2.zero)
                    UpdateManualSurfaceSelection(selectionStep,
                        selectionConfirm && selectionStep == 0 && adjustment == Vector2.zero, adjustment, planar);
                return;
            }
            if (InspectingBoard) return;
            var input = ReadMenuStick(stick);
            if (_menuSurface && _menuSurface.gameObject.activeSelf)
            {
                int row = PointedRow(out float x);
                if (input != Vector2Int.zero)
                {
                    _stickUntil = Time.unscaledTime+0.65f;
                    _lastHover = row;
                }
                else if (TriggerDown)
                {
                    if (row < 0) return;
                    _menuIndex = row;
                    _lastHover = row;
                    if (IsConfigurableMenuItem(_menuPage[row]) && Mathf.Abs(x) >= StepEdge)
                        input.x = x < 0 ? -1 : 1;
                }
                else if (!confirmButton && row != _lastHover && Time.unscaledTime >= _stickUntil)
                {
                    _lastHover = row;
                    if (row >= 0 && row != _menuIndex)
                    {
                        BattleAudio.Tick();
                        _menuIndex = row;
                        _confirmedCapacity = 0;
                        ShowMenu();
                    }
                }
            }
            if (input.y != 0)
            {
                BattleAudio.Tick();
                _confirmedCapacity = 0;
                var count = VisibleMenuCount();
                _menuIndex = (_menuIndex - input.y + count) % count;
                ShowMenu();
                return;
            }
            var step = input.x;
            var confirm = step == 0 && confirmButton;
            var item = _menuPage[_menuIndex];
            if (confirm && IsConfigurableMenuItem(item))
            {
                if (item == 50) item = _menuPage == SidePage ? 41 : 31;
                else if (item == 40) item = 41;
                else if (item == 30) item = 31;
                else if (item == 11) step = _randomDeployment ? -1 : 1;
                else if (item == 19) step = _mixedReality ? -1 : 1;
                else if (item == 24) step = _pressToFire ? -1 : 1;
                else step = 1;
            }
            if (IsConfigurableMenuItem(item) ? step == 0 : !confirm) return;
            var blocked = BlockedReason(item);
            if (blocked != null) { BattleAudio.Denied(); ShowMenu(blocked); return; }
            if (IsConfigurableMenuItem(item)) BattleAudio.Tick();
            if (item is 74 or 75) { PinBoard(item == 75); return; }
            if (item == 73) { LaunchFromMenu(item); return; }
            if (item == 80)
            {
                if (_sideIndex < IslandCatalog.FirstMap) _sideIndex = IslandCatalog.FirstMap;
                EnterPage(SidePage);
                return;
            }
            if (item == 90) { EnterPage(InfoMenu); return; }
            if (item==91)
            {
                _helpTopic=(_helpTopic+step+HelpTopics.Length)%HelpTopics.Length;
                ShowMenu();
                return;
            }
            if (item is >=83 and <=89) { ChooseCat(item,step); return; }
            if (item == 82) { Application.Quit(); return; }
            if (item >= 53) { ChangeRule(item, step); return; }
            switch (item)
            {
                case 0:
                    if (_active && !_confirmMatchAction && _confirmedCapacity == 0)
                    {
                        _confirmMatchAction = true;
                        ShowConfirmation("Начать новый бой?", "Текущий бой завершится.", "Начать заново");
                        break;
                    }
                    _confirmMatchAction = false;
                    LaunchFromMenu(0); break;
                case 1: _menuOpen = false; StartCoroutine(LoadRoom()); break;
                case 2: StartCoroutine(CaptureAndReload()); break;
                case 3: SetRealityMode(true); EnterManualSetup(); break;
                case 4: CycleWeapon(step); ShowMenu(); break;
                case 5:
                    _difficulty = confirm ? Cycle(_difficulty,1,DifficultyNames.Length) :
                        Mathf.Clamp(_difficulty + step, 0, DifficultyNames.Length - 1);
                    PlayerPrefs.SetInt(DifficultyKey, _difficulty);
                    PlayerPrefs.Save();
                    _bot.Reset(_difficulty);
                    ShowMenu();
                    break;
                case 6:
                    var size = confirm ? Cycle(_teamSize,1,MaxTeamSize+1) : Mathf.Clamp(_teamSize + step, 0, MaxTeamSize);
                    if (size == _teamSize) break;
                    var refreshArena = _preparedDeployment != null && !_active;
                    ClearPreparedArena();
                    _teamSize = size;
                    PlayerPrefs.SetInt(TeamSizeKey, _teamSize);
                    PlayerPrefs.Save();
                    if (refreshArena && _arenaSource == ArenaSource.Range) CreateRange(keepMenu:true);
                    else if (refreshArena) RegenerateArena(false);
                    else ShowMenu();
                    break;
                case 7:
                    int path = Cycle(!_showTrajectory ? 0 : _shortPath ? 1 : 2, step, 3);
                    _showTrajectory = path != 0;
                    _shortPath = path == 1;
                    PlayerPrefs.SetInt("RoomBattle.ShortPath", _shortPath ? 1 : 0);
                    PlayerPrefs.SetInt(TrajectoryKey, _showTrajectory ? 1 : 0);
                    PlayerPrefs.Save();
                    ShowMenu();
                    break;
                case 8:
                    _grenadeFuse = Mathf.Clamp(_grenadeFuse + step, 1, 5);
                    PlayerPrefs.SetInt(GrenadeFuseKey, _grenadeFuse);
                    PlayerPrefs.Save();
                    ShowMenu();
                    break;
                case 9: CloseMenu(); break;
                case 12: EnterPage(StandardPage); break;
                case 21: EnterPage(ControlsMenu); break;
                case 22: ChangeControlSetting("RoomBattle.WalkSpeed", ref _walkSpeedIndex, step, 2); break;
                case 23: ChangeControlSetting("RoomBattle.AimSpeed", ref _aimSpeedIndex, step, 2); break;
                case 24:
                    _chargeStartedAt = -1f;
                    _pressToFire = step > 0;
                    PlayerPrefs.SetInt("RoomBattle.PressToFire", _pressToFire ? 1 : 0);
                    PlayerPrefs.Save();
                    ShowMenu();
                    break;
                case 25: ChangeControlSetting("RoomBattle.TurnTime", ref _turnTimeIndex, step, 3); break;
                case 26:
                    ChangeControlSetting("RoomBattle.ObjectDensity", ref _densityIndex, step, 2);
                    if (!_active && _preparedDeployment != null) RegenerateArena(false,true);
                    break;
                case 27: ChangeControlSetting("RoomBattle.Wind", ref _windIndex, step, 2); break;
                case 28:
                {
                    var maps = _lanes.Where(l => l).Select(SourceOf).Distinct().OrderBy(source => source).ToList();
                    if (maps.Count <= 1) { ShowMenu("Другие карты можно создать в меню выбора карты."); break; }
                    var map = maps[(maps.IndexOf(_arenaSource) + step + maps.Count) % maps.Count];
                    SetArenaSource(map);
                    if (map == ArenaSource.Virtual) SetRealityMode(false);
                    RegenerateArena();
                    break;
                }
                case 29: EnterPage(VirtualMenu); break;
                case 50: ChangeControlSetting("RoomBattle.ArenaScale", ref _scaleIndex, step, ArenaScales.Length-1); break;
                case 30: ChangeControlSetting("RoomBattle.VirtualSize", ref _virtualSize, step, 2); break;
                case 31: LaunchFromMenu(item); break;
                case 32: EnterPage(WeaponsMenu); break;
                case 33:
                    var room = _unmatchedRoom;
                    _unmatchedRoom = null;
                    PrepareScannedRoom(room);
                    break;
                case 34: _menuOpen = false; StartCoroutine(DiagnoseRoomLoad()); break;
                case 35: BeginSavedArenaPlacement(); break;
                case 37:
                case 38: LaunchFromMenu(item); break;
                case 16: EnterPage(SidePage); break;
                case 20: EnterPage(RulesMenu); break;
                case 47: EnterPage(HelpMenu); break;
                case 48:
                    if (_arenaSource == ArenaSource.Side) EnterPage(SidePage);
                    else EnterPage(_arenaSource == ArenaSource.Drawn ? DrawnEditMenu : EditMenu);
                    break;
                case 51: EnterPage(AdvancedPage); break;
                case 52:
                    if (_lanes.Any(l=>l && !IsSelected(l))) EnterPage(MapMenu);
                    else goto case 15;
                    break;
                case 49:
                    landscape.layout = (ArenaRelief.Layout)(((int)landscape.layout + step + LayoutNames.Length) % LayoutNames.Length);
                    ShowMenu("Применить выбор — «Новый рельеф»");
                    break;
                case 42:
                    matchSeconds = Mathf.Clamp(matchSeconds + step * 60, 60, 3600);
                    PlayerPrefs.SetInt("RoomBattle.MatchSeconds",matchSeconds);
                    break;
                case 43:
                    suddenDeath = (SuddenDeath)(((int)suddenDeath + step + 4) % 4);
                    PlayerPrefs.SetInt("RoomBattle.Death",(int)suddenDeath);
                    break;
                case 44:
                    supplyInterval = Mathf.Clamp(supplyInterval + step,1,12);
                    PlayerPrefs.SetInt("RoomBattle.Supply",supplyInterval);
                    break;
                case 45:
                    retreatSeconds = Mathf.Clamp(retreatSeconds + step,0f,10f);
                    PlayerPrefs.SetFloat("RoomBattle.Retreat",retreatSeconds);
                    break;
                case 46: LaunchFromMenu(item); break;
                case 40:
                    _sideIndex = (_sideIndex + step + SideNames.Length) % SideNames.Length;
                    PlayerPrefs.SetInt("RoomBattle.Side",_sideIndex);
                    PlayerPrefs.Save();
                    ShowMenu();
                    break;
                case 41:
                    PlayerPrefs.SetInt("RoomBattle.Side",_sideIndex);
                    PlayerPrefs.Save();
                    LaunchFromMenu(item);
                    break;
                case 39: ResetMatch(); OpenMenu(); break;
                case 36: EnterPage(QuestRoomMenu); break;
                case 13: EnterPage(SurfaceMenu); break;
                case 15:
                    if (ArenaLanes.Count == 0) { ShowMenu("Сначала создай карту одним из пунктов выше."); break; }
                    EnterPage(ArenaMenu);
                    if (_preparedDeployment == null) LaunchFromMenu(item);
                    break;
                case 17: RegenerateArena(false,true); break;
                case 18: ReshuffleArenaFighters(); break;
                case 19:
                    SetRealityMode(step > 0);
                    ShowMenu();
                    break;
                case 14:
                    if (_fighters.Count > 0) { ShowMenu("Сначала выбери «Завершить бой»."); break; }
                    if (!_lanes.Any(lane => lane && SourceOf(lane) == ArenaSource.Drawn))
                    { ShowMenu("Сначала нарисуй свою арену."); break; }
                    if (_arenaSource != ArenaSource.Drawn)
                    {
                        SetArenaSource(ArenaSource.Drawn);
                        SetRealityMode(true);
                    }
                    _manualSurfaceSelection = 0;
                    _manualHeightLatched = true;
                    UpdateManualSurfaceSelection(0, false);
                    break;
                case 11:
                    var updatePositions = _preparedDeployment != null && _randomDeployment != (step > 0);
                    _randomDeployment = step > 0;
                    PlayerPrefs.SetInt(RandomDeploymentKey, _randomDeployment ? 1 : 0);
                    PlayerPrefs.Save();
                    if (updatePositions) RegenerateArena(false);
                    else ShowMenu();
                    break;
                case 10:
                    if (!_active && _fighters.Count == 0)
                    {
                        ShowMenu("Нет активного боя");
                        break;
                    }
                    _confirmMatchAction = true;
                    ShowConfirmation("Завершить бой?", "Вернёшься в главное меню.", "Завершить бой");
                    break;
            }
            if (item >= 42 && item <= 45) { PlayerPrefs.Save(); ShowMenu(); }
        }

        private void ChangeControlSetting(string key, ref int value, int step, int maximum)
        {
            value = Mathf.Clamp(value + step, 0, maximum);
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
            _walkVelocity = Vector2.zero;
            ShowMenu();
        }

        private void UpdateManualSurfaceSelection(int step, bool confirm, Vector2 adjustment = default, bool planar = false)
        {
            var manual = _lanes.Where(lane => lane && SourceOf(lane) == ArenaSource.Drawn).ToArray();
            if (manual.Length == 0) { CloseManualSurfaceSelection("Ручных площадок нет."); return; }
            if (step != 0)
            {
                _confirmRemoveSurface = false;
                _manualSurfaceSelection = (_manualSurfaceSelection + step + manual.Length) % manual.Length;
            }
            var selected = manual[_manualSurfaceSelection];
            if (adjustment != Vector2.zero && step == 0)
            {
                ClearPreparedArena();
                _confirmRemoveSurface = false;
                selected.transform.position += planar
                    ? selected.transform.right * adjustment.x + selected.Tangent * adjustment.y
                    : Vector3.up * adjustment.y;
            }
            if (confirm && _confirmRemoveSurface)
            {
                ClearPreparedArena();
                _lanes.Remove(selected);
                selected.gameObject.SetActive(false);
                Destroy(selected.gameObject);
                SaveDrawnArena();
                CloseManualSurfaceSelection("Площадка убрана.");
                if (ArenaLanes.Count > 0) RegenerateArena();
                else SetMenuPage(SurfaceMenu, "Нарисуй новую арену или выбери другой источник.");
                return;
            }
            if (confirm)
            {
                _confirmRemoveSurface = true;
                ShowConfirmation("Удалить площадку?", $"Площадка {_manualSurfaceSelection + 1} из {manual.Length} исчезнет с карты.", "Удалить площадку");
                return;
            }
            foreach (var lane in _lanes) if (lane) lane.ShowPreview(lane == selected);
            const string action = "Левый стик ←→: выбрать · правый ↑↓: высота\nЛевый хват + правый стик: сдвиг по плоскости\nШаг 1 см · A/RT: удалить · B: назад";
            SetStatus($"РУЧНАЯ ПЛОЩАДКА {_manualSurfaceSelection + 1} / {manual.Length}\n{action}");
        }

        private void CloseManualSurfaceSelection(string message = null)
        {
            _manualSurfaceSelection = -1;
            _confirmRemoveSurface = false;
            foreach (var lane in _lanes) if (lane) lane.ShowPreview(IsSelected(lane));
            SaveDrawnArena();
            if (message == null && ArenaLanes.Count > 0 && _preparedDeployment == null) RegenerateArena();
            else ShowMenu(message);
        }

        private int ReadHorizontalStep(float value)
        {
            if (Mathf.Abs(value) < 0.25f) _menuHorizontalLatched = false;
            if (_menuHorizontalLatched || Mathf.Abs(value) < 0.65f) return 0;
            _menuHorizontalLatched = true;
            return value < 0f ? -1 : 1;
        }

        private Vector2Int ReadMenuStick(Vector2 stick)
        {
            if (Mathf.Abs(stick.y) <= Mathf.Abs(stick.x))
            {
                _repeatDirection = 0;
                return new Vector2Int(ReadHorizontalStep(stick.x), 0);
            }
            var direction = ReadHorizontalStep(stick.y);
            if (direction != 0)
            {
                _repeatDirection = direction;
                _repeatAt = Time.unscaledTime + 0.48f;
            }
            else if (Mathf.Abs(stick.y) < 0.65f) _repeatDirection = 0;
            else if (_repeatDirection == Mathf.Sign(stick.y) && Time.unscaledTime >= _repeatAt)
            {
                direction = _repeatDirection;
                _repeatAt = Time.unscaledTime + 0.18f;
            }
            return new Vector2Int(0, direction);
        }

        private int VisibleMenuCount() => _menuPage.Length;

        private static bool IsConfigurableMenuItem(int item) =>
            item is >= 4 and <= 8 or 11 or 19 or >= 22 and <= 28 or 30 or 40 or >= 42 and <= 45 or 49 or 50 or >= 54 and <= 67 or >= 76 and <= 79 or 81 or 84 or 85 or 86 or 88 or 91;

        private static string HighlightMenuRow(string row) => $"<color=#79EFFF>› {row}</color>";

        private void ShowConfirmation(string title, string description, string action)
        {
            _menuHorizontalLatched = true;
            _lastHover = -1;
            _menuIcon = MenuItemIcon(_menuPage[_menuIndex]);
            DrawMenu(title, description, new[] {action, "Отмена"},
                _desktop ? new[] {"Enter", "Esc"} : new[] {"A", "B"}, dialog:true);
        }

        private void EndMatch()
        {
            ResetMatch();
            OpenMenu("Бой завершён");
        }

        private bool ActiveFighterLostSurface() =>
            !ReferenceEquals(_active, null) && (!_active || !_active.Lane);

        private void ResetMatch(bool restoreLayout = false)
        {
            if (_desktop && _frameWidth > 0f) { _zoom = 1f; _pan = Vector3.zero; PlaceDesktopCamera(); }
            StopHaptics();
            if (_monitor) _monitor.gameObject.SetActive(false);
            ClearMatchEffects();
            if (_caption) _caption.gameObject.SetActive(false);
            _captionUntil = _nextAmbientLine = 0f;
            foreach (var lane in _lanes)
                if (lane) { lane.ResetGroundDamage(); lane.ShowManualGround(false); }
            _preparedDeployment = null;
            ClearDeploymentMarkers();
            _chargeStartedAt = -1f;
            _retreatUntil = -1f;
            _passUntil = 0f;
            _busy = false;
            foreach (var fighter in _fighters)
                if (fighter) { fighter.gameObject.SetActive(false); Destroy(fighter.gameObject); }
            _fighters.Clear();
            _active = null;
            _weaponPicker = false;
            _walkVelocity = Vector2.zero;
            if (restoreLayout) _cover.RestoreLayout();
            else _cover.Clear();
            _supplies.Clear();
            _aimMarker.gameObject.SetActive(false);
        }

        private static async System.Threading.Tasks.Task<bool> CaptureRoom() => await OVRScene.RequestSpaceSetup();

        private IEnumerator CaptureAndReload()
        {
            if (_roomQuery != null && !_roomQuery.IsCompleted)
            {
                ShowMenu("Дождись завершения текущего запроса комнаты перед пересканированием.");
                yield break;
            }
            _menuOpen = false;
            _sceneLoading = true;
            SetStatus("Готовим сканирование");
            yield return WaitForRoomFocus();
            if (!HasRoomFocus()) { CancelRoomLoadWithoutFocus(); yield break; }
            yield return EnsureSpatialPermission();
#if UNITY_ANDROID
            if (!Permission.HasUserAuthorizedPermission(SpatialPermission))
            {
                _sceneLoading = false;
                OpenRoomLoadFailure("Разреши игре доступ к пространственным данным в настройках Quest.", 2);
                yield break;
            }
#endif
            yield return WaitForRoomFocus();
            if (!HasRoomFocus()) { CancelRoomLoadWithoutFocus(); yield break; }
            SetStatus("Заверши настройку пространства в меню Quest");
            var capture = CaptureRoom();
            yield return new WaitUntil(() => capture.IsCompleted);
            if (capture.Status != System.Threading.Tasks.TaskStatus.RanToCompletion || !capture.Result)
            {
                _sceneLoading = false;
                OpenMenu("Сканирование не завершено. Можно загрузить сохранённую комнату или разметить площадку.", SurfaceMenu);
                yield break;
            }
            SetStatus("Ожидаем сохранения комнаты");
            yield return new WaitForSecondsRealtime(1f);
            _sceneLoading = false;
            yield return LoadRoom();
        }

        private string BlockedReason(int item)
        {
            if (item == 48 && _arenaSource == ArenaSource.Range) return "На полигоне ровная площадка.";
            if (item == 77 && _active) return "Сначала заверши бой.";
            if (_desktop && item is 74 or 75) return "Доступно в шлеме Quest";
            if (item == 75 && _lanes.Any(l => l && SourceOf(l) == ArenaSource.Drawn))
                return "Своя арена уже открыта.";
            if (_active && item is 73 or 74 or 75 or >= 53 and <= 61 or 69 or 70) return "Сначала заверши бой.";
            if (item == 69 && (_preparedDeployment == null || _arenaSource is not (ArenaSource.Side or ArenaSource.Virtual)))
                return "Подготовь боковую или объёмную карту.";
            if (_desktop && item is 1 or 2 or 33 or 34 or 19) return "Доступно в шлеме Quest";
            if (_busy && _active && item != 9 && item != 10 && item != 47 && item != 91) return "Дождись завершения действия.";
            if (_active && item is 1 or 2 or 3 or 15 or 28 or 31 or 34 or 35 or 41 or 46) return "Сначала заверши бой.";
            if (item == 4 && _active && !HumanTurn) return "Инвентарь доступен в свой ход.";
            if (item == 35 && !LocalArenaStore.HasSaved && !_lanes.Any(l => l && SourceOf(l) == ArenaSource.Drawn)) return "Сначала сохрани свою арену.";
            if ((item == 15 || item == 52) && !_lanes.Any(IsSelected)) return "Сначала создай карту.";
            if (item == 14 && _arenaSource != ArenaSource.Drawn) return "Редактирование доступно для ручной карты.";
            if (item == 28 && !_lanes.Any(l => l && !IsSelected(l))) return "Других готовых карт пока нет.";
            if ((item == 46 || item == 49) && _arenaSource == ArenaSource.Side) return "Выбери другой боковой уровень.";
            return null;
        }

        private void ShowMenu(string message = null)
        {
            var iconId = _menuPage[_menuIndex];
            _menuIcon = MenuItemIcon(iconId);
            var mapLanes = ArenaLanes;
            string mapName = mapLanes.Count==0 ? (_mode==Mode.Practice ? "Полигон" : SideNames[_sideIndex]) :
                _arenaSource==ArenaSource.Virtual ? "VR-карта" : ArenaName;
            var labels = new string[VisibleMenuCount()];
            var values = new string[labels.Length];
            for (int i=0; i<labels.Length; i++)
            {
                int item = _menuPage[i];
                var value = item switch
                {
                    91 => $"{_helpTopic+1}/{HelpTopics.Length}  ·  {HelpTopics[_helpTopic]}",
                    13 when _menuPage==StandardPage => mapName,
                    83 when _menuPage==StandardPage => _randomSquad ? "Случайный" : CatCatalog.Data.assets[_crew[0]].name_ru,
                    53 => $"{teamCount} × {TeamSizeLabel}",
                    20 => $"{initialHealth} HP · {TurnDuration:0} с",
                    88 => _slot==0 ? "Капитан" : $"Боец {_slot+1}",
                    84 => CatCatalog.Data.categories[_captain/5].name_ru,
                    85 => Captain.name_ru,
                    86 => _randomSquad ? "Случайный" : "Мой выбор",
                    4 => $": {(_active ? WeaponWithAmmo() : WeaponName(_weapon))}",
                    5 => $": {DifficultyNames[_difficulty]}",
                    6 => $": {TeamSizeLabel}",
                    7 => !_showTrajectory ? ": выкл." : _shortPath ? ": часть" : ": полная",
                    8 => $": {_grenadeFuse} с",
                    11 => _randomDeployment ? ": вкл." : ": выкл.",
                    19 => _mixedReality ? ": MR" : ": VR",
                    22 => $": {SettingLevels[_walkSpeedIndex]}",
                    23 => $": {SettingLevels[_aimSpeedIndex]}",
                    24 => _pressToFire ? ": нажатие" : ": заряд и отпускание",
                    25 => $": {TurnDuration:0} с",
                    26 => $": {SettingLevels[_densityIndex]}",
                    27 => _windIndex == 0 ? ": выкл." : _windIndex == 1 ? ": слабый" : ": сильный",
                    28 => $": {ArenaName}",
                    35 => BlockedReason(35) == null ? "" : " (пока нет)",
                    49 => $": {LayoutNames[(int)landscape.layout]}",
                    42 => $": {Clock(matchSeconds)}",
                    43 => $": {DeathLabels[(int)suddenDeath]}",
                    44 => $": {supplyInterval} ход.",
                    45 => retreatSeconds == 0 ? ": выкл." : $": {retreatSeconds:0.#} с",
                    40 => $": {_sideIndex + 1}/{SideNames.Length} · {SideNames[_sideIndex]}",
                    30 => $": {VirtualDimensions.x:0.0} × {VirtualDimensions.y:0.0} м",
                    50 => _menuPage == SidePage ? $": {SideWidth(_sideIndex):0.0} м" : $": площадь ×{ArenaScale}",
                    _ => RuleValue(item)
                };
                var label = item == 9 && _menuPage == PauseMenu ? "Вернуться в бой" : MenuItems[item];
                if (item == 85) label = "Персонаж";
                if (item == 13 && _menuPage==StandardPage) label = "Карта";
                if (item == 0 && _active) label = "Начать новый бой";
                if (item == 0 && _menuPage==MainMenu && mapLanes.Count==0) label = "Быстрый бой";
                if (item == 48 && _arenaSource == ArenaSource.Side) label = "Сменить уровень";
                labels[i] = label;
                values[i] = value.TrimStart(':',' ');
            }
            var title = _menuPage == SessionMenu ? "Команды и расстановка" : _menuPage == ComfortMenu ? "Комфорт" :
                _menuPage == MapOptionsMenu ? "Избранная карта" : _menuPage == AdvancedPage ? "Расширенные настройки" : _menuPage == MapMenu ? "Готовые карты" :
                (_menuPage == EditMenu || _menuPage == DrawnEditMenu) ? "Изменить карту" : _menuPage == SidePage ? "Уровни и острова" : _menuPage == RulesMenu ? "Правила матча" :
                _menuPage == HelpMenu ? "Как играть" : _menuPage == Results ? _summary : _menuPage == ArenaMenu ? "Подготовка боя" : _menuPage == SurfaceMenu ? "Выбор карты" :
                _menuPage == StandardPage ? "Стандартные настройки" : _menuPage==InfoMenu ? "Справка и статистика" : _menuPage == ControlsMenu ? "Управление" :
                _menuPage == VirtualMenu ? "Автоматическая VR-карта" : _menuPage == WeaponsMenu ? "Оружие и прицел" :
                (_menuPage == RoomFallbackMenu || _menuPage == QuestRoomMenu) ? "Комната и разметка" : _menuPage == PauseMenu ? "Пауза" :
                _menuPage==MainMenu && !ShowMenuArt ? "CATS ARMAGEDON" : "Главное меню";
            var state = "";
            if (_menuPage == ArenaMenu && mapLanes.Count > 0)
            {
                var stage=mapLanes[0];
                var dimensions=stage.SideView && stage.SidePeak>0 && _preparedDeployment!=null
                    ? $" · {stage.Length:0.0}×{stage.SidePeak:0.0} м" : "";
                state = $"{ArenaName}{dimensions} · {teamCount}×{(_preparedDeployment?.Count ?? 0)/teamCount} · {(_desktop ? "ПК" : _mixedReality ? "MR" : "VR")}";
            }
            if (_menuPage == RoomFallbackMenu) state = "В шлеме сохранена одна комната";
            if (_menuPage==HelpMenu) state=HelpText();
            if (_menuPage==MainMenu || _menuPage==AdvancedPage || _menuPage==StandardPage)
            {
                string size=_preparedDeployment!=null ? (_preparedDeployment.Count/teamCount).ToString() : TeamSizeLabel;
                state=_menuPage==StandardPage ? $"{teamCount} × {size} · {initialHealth} HP · {TurnDuration:0} с" :
                    $"{ModeTitle} · {teamCount}×{size} · {mapName}";
            }
            if (_menuPage == ControlsMenu && _menuPage[_menuIndex] == 81)
                state = _desktop ? "План в начале боя на боковой карте" : "Дистанция при создании боковой карты";
            if (_menuPage == CatsPage)
            {
                title = "Мой отряд";
                state = $"{_captain+1:00} / 50   ·   {Captain.name_ru}   /   {Captain.role_ru}\n«{Captain.line_ru}»";
            }
            if (_menuPage == Results) { title = _outcome; state = _summary; }
            var subtitle = string.IsNullOrEmpty(message) ? state : message;
            DrawMenu(title,subtitle,labels,values);
        }

        private void ClearScannedLanes()
        {
            _preparedDeployment = null;
            ClearDeploymentMarkers();
            _cover.Clear();
            _supplies.Clear();
            for (var i = _lanes.Count - 1; i >= 0; i--)
            {
                var lane = _lanes[i];
                if (lane && SourceOf(lane) != ArenaSource.Room) continue;
                _lanes.RemoveAt(i);
                if (lane) { lane.gameObject.SetActive(false); Destroy(lane.gameObject); }
            }
        }

        private bool TryGetControllerTip(out Vector3 point)
        {
            if (_desktop) { point = _desktop.ScreenPointToRay(Input.mousePosition).origin; return true; }
            point = default;
            if (_rig == null || _rig.trackingSpace == null || !OVRInput.IsControllerConnected(OVRInput.Controller.RTouch)) return false;
            if (!OVRInput.GetControllerPositionTracked(OVRInput.Controller.RTouch) ||
                !OVRInput.GetControllerOrientationTracked(OVRInput.Controller.RTouch)) return false;
            var position = _rig.trackingSpace.TransformPoint(OVRInput.GetLocalControllerPosition(OVRInput.Controller.RTouch));
            var rotation = _rig.trackingSpace.rotation * OVRInput.GetLocalControllerRotation(OVRInput.Controller.RTouch);
            point = position + rotation * Vector3.forward * 0.055f; return true;
        }

        private bool TryGetManualPoint(out Vector3 point) => TryGetManualPoint(out point, out _);

        private bool TryGetManualPoint(out Vector3 point, out Vector3 controllerTip)
        {
            var isTracked = TryGetControllerTip(out controllerTip);
            point = controllerTip;
            if (!isTracked) return false;
            if (_desktop)
            {
                var ray = _desktop.ScreenPointToRay(Input.mousePosition);
                float height = _manualStart?.y ?? (_manualPoints.Count > 0 ? _manualPoints[0].y : 0.8f);
                if (!new Plane(Vector3.up, Vector3.up * height).Raycast(ray, out float distance) || distance > 8f) return false;
                point = ray.GetPoint(distance);
                return true;
            }
            var first = _manualContour && _manualPoints.Count > 0 ? _manualPoints[0] : _manualStart;
            if (LeftGrip)
            {
                if (!TryGetRightControllerRotation(out var rotation)) return false;
                var direction = rotation * Vector3.forward;
                const float range = 8f;
                if (!first.HasValue)
                {
                    if (!ShotCollision.TryFindContact(point, direction * range, 0f, transform,
                            _aimHits, out var hit, ignoreFighters: true) ||
                        Vector3.Dot(hit.normal, Vector3.up) < 0.94f) return false;
                    point = hit.point;
                    return true;
                }
                var plane = new Plane(Vector3.up, first.Value);
                if (!plane.Raycast(new Ray(point, direction), out var distance) || distance > range) return false;
                point += direction * distance;
            }
            if (first.HasValue) point.y = first.Value.y;
            return true;
        }

        private bool TryGetRightControllerRotation(out Quaternion rotation)
        {
            if (_desktop) { rotation = Quaternion.LookRotation(_desktop.ScreenPointToRay(Input.mousePosition).direction); return true; }
            rotation = Quaternion.identity;
            if (!_rig || !_rig.trackingSpace || !OVRInput.IsControllerConnected(OVRInput.Controller.RTouch))
                return false;
            rotation = _rig.trackingSpace.rotation * OVRInput.GetLocalControllerRotation(OVRInput.Controller.RTouch);
            return true;
        }

        private void CreateStatusPanel()
        {
            _status = new GameObject("RoomBattleStatus").AddComponent<TextMesh>();
            _status.richText = true;
            _status.fontSize = 48; _status.characterSize = 0.0075f; _status.anchor = TextAnchor.MiddleCenter; _status.alignment = TextAlignment.Center; _status.color = Color.white;
            _statusRenderer = _status.GetComponent<Renderer>();
            _statusRenderer.sortingOrder = 5;
            _status.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder = 200;
            var backdropShader = Shader.Find("Sprites/Default");
            CreatePanelTexture();
            if (backdropShader)
            {
                var backdrop = GameObject.CreatePrimitive(PrimitiveType.Quad);
                backdrop.name = "Status backdrop";
                var collider = backdrop.GetComponent<Collider>();
                if (collider) { collider.enabled = false; Destroy(collider); }
                _statusBackdrop = backdrop.transform;
                _statusBackdrop.SetParent(_status.transform, false);
                _statusBackdropMaterial = new Material(backdropShader)
                {
                    mainTexture = _panelTexture,
                    renderQueue = 3000
                };
                backdrop.GetComponent<Renderer>().sortingOrder = -1;
                backdrop.GetComponent<Renderer>().sharedMaterial = _statusBackdropMaterial;
                backdrop.SetActive(false);
                CreateWalkArrow(backdropShader);
            }
            _weaponIcon = RoomBattleArt.AddPackSprite(_status.transform, "weapons/bazooka", 0.055f);
            _displayedWeapon=_weapon;
            CatArmory.SetIcon(_weaponIcon,_weapon,Color.white);
            _weaponIcon.transform.localPosition = new Vector3(0f, 0.095f, -0.002f);
            _weaponIcon.gameObject.SetActive(false);
            _menuLogo = RoomBattleArt.AddPackSprite(_status.transform, "ui/health", 0.078f, 2);
            _menuLogo.sprite = CatCatalog.Image(_captain);
            _menuLogo.gameObject.SetActive(false);
            CreateBattlePanels();
        }

        private void CreateBattlePanels()
        {
            _battleButtons = new GameObject("Нижняя панель боя").transform;
            _battleButtons.SetParent(_status.transform, false);
            CreateCombatDock();
            _battleButtons.gameObject.SetActive(false);

            _weaponGrid = new GameObject("Лента оружия").transform;
            _weaponGrid.SetParent(_status.transform, false);
            _weaponGrid.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder=4;
            _selection=DockPlate(_weaponGrid,SlotRect(0,PageSize),0,DuskHoney);
            for (int i=0;i<2;i++)
            {
                var arrow = new GameObject("Страница").AddComponent<SpriteRenderer>();
                arrow.transform.SetParent(_weaponGrid,false);
                var area=PageRect(i);
                DockPlate(_weaponGrid,area,0,new Color32(49,75,105,255));
                arrow.transform.localPosition=area.center;
                arrow.transform.localScale=Vector3.one*.048f;
                arrow.sprite = RoomBattleArt.GetResourceSprite("MenuIcons/arrow-left");
                arrow.flipX=i==1;
                arrow.color=new Color(1f,.84f,.47f);
                arrow.sortingOrder = 5;
            }
            _weaponTiles = new SpriteRenderer[PageSize];
            _stock = new TextMesh[_weaponTiles.Length];
            for (var i = 0; i < _weaponTiles.Length; i++)
            {
                var profile = WeaponBalance.Get((WeaponType)i);
                var tile = new GameObject(profile.name).AddComponent<SpriteRenderer>();
                tile.transform.SetParent(_weaponGrid, false);
                CatArmory.SetTile(tile,(WeaponType)i,Color.white);
                tile.transform.localScale = Vector3.one * 0.051f;
                tile.sortingOrder = 3;
                _weaponTiles[i] = tile;
                _slots[i]=DockPlate(_weaponGrid,SlotRect(i,PageSize),1,Color.white);
                _slotLabels[i]=DockType(_weaponGrid);
                _stock[i]=DockType(_weaponGrid);
            }
            CreateArmoryMarks();
            _weaponGrid.gameObject.SetActive(false);
            _panelPointer = new GameObject("Menu pointer").AddComponent<SpriteRenderer>();
            _panelPointer.transform.SetParent(_status.transform, false);
            _panelPointer.sprite = RoomBattleArt.GetResourceSprite("MenuIcons/crosshair");
            _panelPointer.transform.localScale = Vector3.one * 0.017f;
            _panelPointer.color = Color.cyan;
            _panelPointer.sortingOrder = 8;
            _panelPointer.enabled = false;
        }

        private void CreatePanelTexture()
        {
            const int width = 192, height = 96;
            const float radius = 11f;
            var pixels = new Color32[width * height];
            var bottom = new Color(0.068f, 0.053f, 0.155f, 0.98f);
            var top = new Color(0.168f, 0.174f, 0.342f, 0.98f);
            var edge = new Color(0.35f, 0.38f, 0.59f, 0.85f);
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var corner = new Vector2(
                    Mathf.Max(0f, Mathf.Abs(x + 0.5f - width / 2f) - (width / 2f - radius)),
                    Mathf.Max(0f, Mathf.Abs(y + 0.5f - height / 2f) - (height / 2f - radius)));
                var distance = Mathf.Min(radius - corner.magnitude,
                    Mathf.Min(Mathf.Min(x + 0.5f, width - x - 0.5f), Mathf.Min(y + 0.5f, height - y - 0.5f)));
                var fill = Color.Lerp(bottom, top, (float)y / (height - 1));
                var color = Color.Lerp(edge, fill, Mathf.Clamp01(distance - 1f));
                color.a *= Mathf.Clamp01(distance);
                pixels[y * width + x] = color;
            }
            _panelTexture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _panelTexture.SetPixels32(pixels);
            _panelTexture.Apply(false, true);
            _panelSprite = Sprite.Create(_panelTexture, new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f), width, 0, SpriteMeshType.FullRect);
            for (int i=0;i<pixels.Length;i++)
                pixels[i] = new Color32(255,255,255,pixels[i].a);
            var focus = new Texture2D(width,height,TextureFormat.RGBA32,false) { wrapMode = TextureWrapMode.Clamp };
            focus.SetPixels32(pixels);
            focus.Apply(false,true);
            _focusSprite = Sprite.Create(focus,new Rect(0,0,width,height),new Vector2(.5f,.5f),width,0,SpriteMeshType.FullRect);
        }

        private void CreateWalkArrow(Shader shader)
        {
            var arrow = new GameObject("Walk direction");
            arrow.transform.SetParent(transform, false);
            _walkArrowMesh = new Mesh { name = "Walk direction arrow" };
            _walkArrowMesh.vertices = new[]
            {
                new Vector3(-0.014f, 0f, 0.055f), new Vector3(0.014f, 0f, 0.055f),
                new Vector3(0.014f, 0f, 0.112f), new Vector3(-0.014f, 0f, 0.112f),
                new Vector3(-0.037f, 0f, 0.103f), new Vector3(0.037f, 0f, 0.103f),
                new Vector3(0f, 0f, 0.171f)
            };
            _walkArrowMesh.triangles = new[] { 0, 3, 2, 0, 2, 1, 4, 6, 5 };
            _walkArrowMesh.colors = Enumerable.Repeat(Color.white, 7).ToArray();
            _walkArrowMesh.RecalculateBounds();
            arrow.AddComponent<MeshFilter>().sharedMesh = _walkArrowMesh;
            _walkArrowMaterial = new Material(shader);
            _walkArrow = arrow.AddComponent<MeshRenderer>();
            _walkArrow.sharedMaterial = _walkArrowMaterial;
            _walkArrow.enabled = false;
        }

        private void UpdateWalkArrow()
        {
            if (!_walkArrow) return;
            _walkArrow.enabled = _active && _active.Lane && _active.IsWalking &&
                !_menuOpen && !_sceneLoading && !_manualSetup && !_weaponPicker;
            if (!_walkArrow.enabled) return;
            var normal = _active.Lane.Normal;
            _walkArrowMaterial.color = Colors[_active.Team];
            _walkArrow.transform.SetPositionAndRotation(_active.transform.position -
                normal * (BattleFighter.StandingHeight - 0.012f), Quaternion.LookRotation(_active.WalkDirection, normal));
        }

        private bool SaveDrawnArena() =>
            LocalArenaStore.Save(_lanes.Where(lane => lane && SourceOf(lane) == ArenaSource.Drawn).ToList());

        private void BeginSavedArenaPlacement()
        {
            if (_active) { ShowMenu("Сначала заверши бой."); return; }
            if (!LocalArenaStore.HasSaved) { ShowMenu("Сначала нарисуй свою арену. Игра сохранит её автоматически."); return; }
            if (_lanes.Any(lane => lane && SourceOf(lane) == ArenaSource.Drawn))
            {
                SetArenaSource(ArenaSource.Drawn);
                SetRealityMode(true);
                OpenMenu(page: ArenaMenu);
                RegenerateArena();
                return;
            }
            SetRealityMode(true);
            _placingSavedArena = true;
            _menuOpen = false;
            _savedArenaOrigin = null;
            SetStatus("Восстановление арены\nПоднеси контроллер к центру первой площадки.\nRT: отметить центр · B: отменить");
        }

        private void UpdateSavedArenaPlacement()
        {
            if (Press(OVRInput.Button.Two)) { CancelSavedArenaPlacement(); return; }
            if (!TriggerDown) return;
            if (!TryGetControllerTip(out var point))
            {
                SetStatus("Quest не видит правый контроллер. Попробуй снова.");
                return;
            }
            if (!_savedArenaOrigin.HasValue)
            {
                _savedArenaOrigin = point;
                SetStatus("Покажи направление первой площадки.\nОтметь вторую точку хотя бы в 20 см от центра.\nRT: поставить арену · B: отменить");
                return;
            }

            var origin = _savedArenaOrigin.Value;
            var direction = Vector3.ProjectOnPlane(point - origin, Vector3.up);
            if (direction.sqrMagnitude < 0.04f)
            {
                SetStatus("Вторая точка слишком близко. Отметь направление в 20 см или дальше.");
                return;
            }
            var restored = new List<BattleLane>();
            if (!LocalArenaStore.TryRestore(origin, direction.normalized, restored))
            {
                CancelSavedArenaPlacement("Не удалось прочитать сохранённую арену.");
                return;
            }
            _placingSavedArena = false;
            _savedArenaOrigin = null;
            _lanes.AddRange(restored);
            SetArenaSource(ArenaSource.Drawn);
            OpenMenu(page: ArenaMenu);
            RegenerateArena();
        }

        private void CancelSavedArenaPlacement(string message = null)
        {
            _placingSavedArena = false;
            _savedArenaOrigin = null;
            OpenMenu(message, QuestRoomMenu, Array.IndexOf(QuestRoomMenu, 35));
        }

        private void SetRealityMode(bool mixedReality)
        {
            if (_desktop) return;
            _mixedReality = mixedReality;
            PlayerPrefs.SetInt(MixedRealityKey, mixedReality ? 1 : 0);
            PlayerPrefs.Save();
            EnsurePassthrough();
            ApplyEnvironmentMode();
        }

        private void SetArenaSource(ArenaSource source)
        {
            ClearPreparedArena();
            _cover.Clear();
            _supplies.Clear();
            _compact = false;
            _arenaSource = source;
            if (_desktop) FrameDesktopArena();
            foreach (var lane in _lanes)
            {
                if (!lane) continue;
                lane.gameObject.SetActive(IsSelected(lane));
                if (!IsSelected(lane)) lane.ShowManualGround(false);
            }
            ApplyEnvironmentMode();
        }

        private void ApplyEnvironmentMode()
        {
            TintSky();
            foreach (var lane in _lanes)
                if (lane) lane.SetVirtualGround(!_mixedReality && IsSelected(lane));
            _roomCollision.SetEnabled(_arenaSource is ArenaSource.Room or ArenaSource.Drawn);
            _roomCollision.SetVisible(!_mixedReality && _arenaSource == ArenaSource.Room);
        }

        private int _sideIndex, _builtSide;
        private static readonly string[] SideNames = {
            "Перевал", "Амфитеатр", "Две вершины", "Осколки", "Маяк",
            "Спуск", "Виадукт", "Кратер", "Гребень", "Сады в небе",
            "Зелёный мыс", "Красный каньон", "Ледник", "Кальдера", "Бухта", "Сухой лог", "Северный форт", "Обсидиан",
            "Воздушный сад", "Песочные часы", "Полярный мост", "Огненные башни"
        };
        // Базовая ширина боковых карт. Размеры комнат и ручной разметки от неё не зависят.
        private static readonly float[] SideWidths = { 4.6f,4.9f,4.8f,4.35f,4.5f,4.7f,5.1f,4.9f,4.65f,4.45f,
            4.65f,4.9f,4.75f,4.7f,4.65f,4.9f,4.75f,4.7f,4.95f,4.78f,4.94f,4.85f };
        private float SideWidth(int level) => SideWidths[level] * (0.92f + 0.115f*_scaleIndex);

        private void CreateSideArena()
        {
            if (_active) return;
            PlaceSideArena();
            RegenerateArena();
        }

        private void PlaceSideArena()
        {
            if (_fighters.Count > 0) ResetMatch();
            ClearPreparedArena();
            for (var i = _lanes.Count - 1; i >= 0; i--)
            {
                var old = _lanes[i];
                if (old && !old.SideView) continue;
                if (old) { old.gameObject.SetActive(false); Destroy(old.gameObject); }
                _lanes.RemoveAt(i);
            }
            if (_desktop) ResetDesktopView();
            _builtSide = _sideIndex;
            var head = _rig ? _rig.centerEyeAnchor : Camera.main?.transform;
            var view = head ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (view.sqrMagnitude < 0.1f) view = Vector3.forward;
            var axis = Vector3.Cross(Vector3.up, view);
            // Один общий участок позволяет переходить между нижним и верхним маршрутами.
            float span=SideWidth(_builtSide);
            // Приближаем саму арену, сохраняя позу головы и поле зрения шлема.
            float distance = _desktop ? .55f : _viewPreset switch { 0=>.55f, 1=>.39f, _=>.315f };
            var origin=(head ? head.position : Vector3.up*1.6f)+view*Mathf.Max(.92f,span*distance)-Vector3.up*.83f;
            var stage=BattleLane.Create(origin,axis,Vector3.up,span,"Side",0.18f,
                isManual:true,procedural:true,thickness:0.105f);
            stage.SideView=true;
            if (_builtSide >= IslandCatalog.FirstMap)
            {
                stage.TintIsland((_builtSide-IslandCatalog.FirstMap)%4);
                IslandCatalog.AddScenery(stage,view,_builtSide);
            }
            _lanes.Add(stage);
            SetArenaSource(ArenaSource.Side);
            OpenMenu(page: ArenaMenu);
        }

        private void CreateVirtualArena()
        {
            if (_active) { ShowMenu("Сначала заверши текущий бой."); return; }
            PlaceVirtualArena();
            RegenerateArena();
        }

        private void PlaceVirtualArena()
        {
            if (_fighters.Count > 0) ResetMatch();
            ClearPreparedArena();
            for (var i = _lanes.Count - 1; i >= 0; i--)
            {
                var lane = _lanes[i];
                if (lane && SourceOf(lane) != ArenaSource.Virtual) continue;
                if (lane) { lane.gameObject.SetActive(false); Destroy(lane.gameObject); }
                _lanes.RemoveAt(i);
            }

            if (_desktop) ResetDesktopView();
            var head = _rig ? _rig.centerEyeAnchor : Camera.main?.transform;
            var forward = head ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            var width = VirtualDimensions.x;
            var length = VirtualDimensions.y;
            var center = (head ? head.position : Vector3.up * 1.6f) +
                forward * (0.65f + length * 0.5f) - Vector3.up * 1.05f;
            _lanes.Add(BattleLane.Create(center, forward, Vector3.up, length, "VR Ground", width,
                isManual: true, procedural: true));
            SetArenaSource(ArenaSource.Virtual);
            SetRealityMode(false);
            OpenMenu(page: ArenaMenu);
        }

        private void EnsurePassthrough()
        {
            if (!_mixedReality) SetSky();
            if (_desktop) { _desktop.clearFlags = _sky ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor; return; }
            if (_rig == null) return;
            var layer = FindFirstObjectByType<OVRPassthroughLayer>() ?? _rig.gameObject.AddComponent<OVRPassthroughLayer>();
            layer.hidden = !_mixedReality;
            foreach (var camera in _rig.GetComponentsInChildren<Camera>(true))
            {
                camera.clearFlags = !_mixedReality && _sky ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                camera.backgroundColor = _mixedReality ? Color.clear : new Color(0.055f, 0.085f, 0.14f, 1f);
            }
        }

        private void UpdateStatusPose()
        {
            if (!_status) return;
            if (_menuSurface && _menuSurface.gameObject.activeSelf)
            {
                if (_menuOpen) { PositionMenu(); TickMenuMotion(); return; }
                HideMenuRows();
            }
            bool combat=_active && !_menuOpen && !_manualSetup && !_placingSavedArena && !_sceneLoading;
            bool grid=combat && _weaponPicker;
            bool aiming=combat && HumanTurn && !_busy && !_active.IsJumping && !grid;
            if (_trajectory) _trajectory.enabled=aiming && PreviewVisible && _trajectory.positionCount>1;
            if (!aiming) HideGuides();
            if (_blastPreview && (!aiming || !PreviewVisible)) _blastPreview.enabled=false;
            if (_weaponGrid.gameObject.activeSelf!=grid) _weaponGrid.gameObject.SetActive(grid);
            if (_battleButtons.gameObject.activeSelf!=combat)
            {
                _battleButtons.gameObject.SetActive(combat);
                _dockDirty=true;
            }
            _statusRenderer.enabled=!combat;
            var head=_rig ? _rig.centerEyeAnchor : RoomBattleArt.View?.transform;
            if (!head) return;
            if (combat)
            {
                if (_statusBackdrop && _statusBackdrop.gameObject.activeSelf) _statusBackdrop.gameObject.SetActive(false);
                PlaceCombatDock(head);
                UpdateCombatDock();
                return;
            }

            // Служебные сообщения, передача хода и разметка комнаты остаются отдельно от боевой панели.
            var bounds=_statusRenderer.localBounds;
            float fit=_menuOpen ? Mathf.Min(1f,.64f/Mathf.Max(.01f,bounds.size.x+.15f),
                .42f/Mathf.Max(.01f,bounds.size.y+.12f)) : 1f;
            _status.transform.localScale=Vector3.one*fit;
            if (_statusBackdrop)
            {
                bool show=_menuOpen || _manualSetup || _placingSavedArena || _sceneLoading;
                if (_statusBackdrop.gameObject.activeSelf!=show) _statusBackdrop.gameObject.SetActive(show);
                _statusBackdrop.localPosition=new Vector3(bounds.center.x,bounds.center.y,.006f);
                _statusBackdrop.localScale=new Vector3(bounds.size.x+.07f,bounds.size.y+.045f,1);
            }
            _status.transform.position=head.position+head.forward*.80f+head.up*(_menuOpen ? 0f : _manualSetup ? .23f : .14f);
            _status.transform.rotation=_desktop ? head.rotation : Quaternion.LookRotation(_status.transform.position-head.position,Vector3.up);
        }

        private void RefreshStatus()
        {
            if (!_active) return;
            HideMenuRows();
            _combatNotice=null;
            _dockDirty=true;
        }

        private void SetStatus(string value, bool log = true)
        {
            HideMenuRows();
            if (_active && !_menuOpen)
            {
                _combatNotice=value;
                _dockDirty=true;
            }
            if (value == _lastStatus) return;
            _lastStatus = value;
            if (_status) _status.text = value;
            if (log) Debug.Log($"ROOM_BATTLE: {value.Replace('\n', ' ')}");
        }
    }
}
