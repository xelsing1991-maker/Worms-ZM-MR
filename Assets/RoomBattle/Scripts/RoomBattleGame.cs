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
    public sealed partial class RoomBattleGame : MonoBehaviour
    {
        private const string SpatialPermission = "com.oculus.permission.USE_SCENE";
        private readonly List<BattleLane> _lanes = new();
        private readonly ArenaCover _cover = new();
        private readonly ArenaSupplies _supplies = new();
        private readonly RoomCollision _roomCollision = new();
        private readonly List<BattleFighter> _fighters = new();
        private static readonly string[] MenuItems = { "Начать бой", "Загрузить комнату", "Сканировать заново", "Нарисовать арену", "Оружие", "Сложность ботов", "Бойцов в команде", "Траектория", "Таймер гранаты", "Назад", "Завершить бой", "Случайные позиции", "Настройки", "Карты", "Править площадку", "К подготовке", "Боковые уровни", "Обновить объекты", "Перемешать бойцов", "Режим", "Правила матча", "Управление", "Скорость ходьбы", "Чувствительность прицела", "Выстрел", "Время хода", "Плотность объектов", "Ветер", "Карта", "Объёмная карта", "Размер", "Создать", "Оружие и прицел", "Использовать найденную комнату", "Диагностика комнаты", "Своя сохранённая арена", "Комната и разметка", "Повторить бой", "Новая расстановка", "Главное меню", "Уровень", "Создать", "До внезапной смерти", "Внезапная смерть", "Интервал припасов", "Отступление", "Новый рельеф", "Как играть", "Изменить карту", "Тип рельефа", "Масштаб", "Дополнительно", "Готовые карты" };
        private static readonly int[] MainMenu = { 0, 13, 12, 47 };
        private static readonly int[] PauseMenu = { 9, 21, 19, 0, 10 };
        private static readonly int[] SurfaceMenu = { 16, 29, 36, 52, 9 };
        private static readonly int[] SideMenu = { 40, 50, 19, 41, 9 };
        private static readonly int[] RulesMenu = { 25, 27, 11, 51, 9 };
        private static readonly int[] AdvancedMenu = { 42, 43, 44, 45, 9 };
        private static readonly int[] HelpMenu = { 9 };
        private static readonly string[] DeathLabels = { "1 HP", "Потеря HP", "Вода", "1 HP и вода" };
        private readonly Stack<(int[] Page, int Index)> _parents = new();
        private float _repeatAt;
        private int _repeatDirection;
        private static readonly int[] QuestRoomMenu = { 1, 35, 3, 2, 34, 9 };
        private bool _placingSavedArena;
        private Vector3? _savedArenaOrigin;
        private static readonly int[] ArenaMenu = { 0, 18, 48, 12, 9 };
        private static readonly int[] EditMenu = { 49, 46, 26, 17, 9 };
        private static readonly int[] DrawnEditMenu = { 14, 49, 46, 26, 17, 9 };
        private static readonly int[] MapMenu = { 28, 15, 9 };
        private static readonly string[] LayoutNames = { "Случайный", "Холмы", "Острова", "Ярусы", "Пещеры", "Смешанный", "Два мыса" };
        private static readonly int[] FightMenu = { 5, 6, 19, 21, 20, 9 };
        private static readonly int[] WeaponsMenu = { 4, 7, 8, 9 };
        private static readonly int[] VirtualMenu = { 30, 50, 31, 9 };
        private static readonly int[] RoomFallbackMenu = { 33, 1, 2, 9 };
        private MRUKRoom _unmatchedRoom;
        [SerializeField] private ArenaRelief.Settings landscape = new();
        private int _virtualSize = 1;
        private static readonly int[] ArenaScales = { 1, 3, 10 };
        private int _scaleIndex = 2;
        private int ArenaScale => ArenaScales[_scaleIndex];
        private Vector2 VirtualDimensions => Mathf.Sqrt(ArenaScale) * (_virtualSize == 0 ?
            new Vector2(2.8f,2.2f) : _virtualSize == 1 ? new Vector2(4.4f,3.2f) : new Vector2(6.4f,4.4f));
        private static readonly int[] ControlsMenu = { 22, 23, 24, 32, 9 };
        private static readonly string[] MenuIconNames = { "play", "scan-line", "scan", "pencil-ruler", "crosshair",
            "bot", "users", "route", "timer", "arrow-left", "square", "shuffle", "settings", "layers", "move",
            "layers", "scan-line", "shuffle", "users", "layers", "layers", "settings", "move", "crosshair", "crosshair", "timer", "layers", "settings", "layers", "layers", "layers", "play", "crosshair", "scan-line", "info", "layers", "scan-line", "play", "shuffle", "arrow-left", "layers", "play", "timer", "settings", "layers", "timer", "shuffle", "info", "layers", "layers", "layers", "settings", "layers" };
        private int[] _menuPage = MainMenu;

        private const string RandomDeploymentKey = "RoomBattle.RandomDeployment";
        private bool _randomDeployment;
        private bool _menuHorizontalLatched, _weaponPicker;
        private WeaponType _pendingWeapon;
        private int _pickerSeconds;
        private Vector2 _walkVelocity;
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
        private enum ArenaSource { Room, Drawn, Virtual, Side }
        private ArenaSource _arenaSource;
        private static ArenaSource SourceOf(BattleLane lane) => lane.SideView ? ArenaSource.Side : lane.IsProcedural ? ArenaSource.Virtual :
            lane.IsManual ? ArenaSource.Drawn : ArenaSource.Room;
        private bool IsSelected(BattleLane lane) => lane && SourceOf(lane) == _arenaSource;
        private List<BattleLane> ArenaLanes => _lanes.Where(lane => IsSelected(lane) && lane.isActiveAndEnabled).ToList();
        private string ArenaName => _arenaSource == ArenaSource.Side ? SideNames[_builtSide] : _arenaSource == ArenaSource.Room ? "Вся комната" :
            _arenaSource == ArenaSource.Drawn ? "Своя арена" : "Автоматическая VR-карта";
        private int RequestedTeamSize => _teamSize > 0 ? _teamSize : Mathf.Clamp(
            Mathf.CeilToInt(ArenaLanes.Sum(lane => lane.AvailableArea) * 1.5f),
            1, MaxTeamSize);
        private string TeamSizeLabel => _teamSize == 0 ? $"авто ({RequestedTeamSize} на команду)" : _teamSize.ToString();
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
        private static readonly string[] DifficultyNames = { "Лёгкая", "Средняя", "Сложная" };
        private const string DifficultyKey = "RoomBattle.BotDifficulty";
        private int _difficulty;
        private BattleFighter _active;
        private TextMesh _status;
        private Renderer _statusRenderer;
        private Transform _statusBackdrop;
        private Material _statusBackdropMaterial;
        private Texture2D _panelTexture;
        private Sprite _panelSprite;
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
        private const float WeaponTileSpacing = 0.085f;
        private const int WeaponGridColumns = 5;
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
        private float _nextAimPreview, _passUntil, _statusUntil;
        private float _aimAngle = 45f, _shotSpeed = 1.8f;
        private const float FullChargeSeconds = 1.35f;
        private float _chargeStartedAt = -1f;
        private float _nextCombatHudUpdate;
        private readonly float[] _savedShotSpeeds = new float[Enum.GetValues(typeof(WeaponType)).Length];
        private Vector3 _aimHeading;
        private WeaponType _weapon;
        private float TurnDuration => TurnTimes[_turnTimeIndex];
        private float _currentTurnDuration;
        private readonly int[] _lastTeamSlot = new int[4];
        private float _turnRemaining;
        private int _turnTeam;
        private readonly BotShotPlanner _bot = new();
        private Vector3 _wind;
        private float _hapticEndsAt;
        private readonly int[,] _ammo = new int[4, Enum.GetValues(typeof(WeaponType)).Length];
        private readonly int[] _teamTurns = new int[4];
        private bool _botTriedRelocation;
        private Vector3? _botWalkTarget;
        private bool _botPlannedWalk;
        private string _lastStatus;

        private void Start()
        {
            Time.fixedDeltaTime = 1f / 72f;
            matchSeconds = Mathf.Max(1, PlayerPrefs.GetInt("RoomBattle.MatchSeconds", matchSeconds));
            suddenDeath = (SuddenDeath)Mathf.Clamp(PlayerPrefs.GetInt("RoomBattle.Death", (int)suddenDeath),0,3);
            supplyInterval = Mathf.Max(1,PlayerPrefs.GetInt("RoomBattle.Supply",supplyInterval));
            retreatSeconds = Mathf.Max(0, PlayerPrefs.GetFloat("RoomBattle.Retreat", retreatSeconds));
            _sideIndex = Mathf.Clamp(PlayerPrefs.GetInt("RoomBattle.Side",0),0,SideNames.Length-1);
            _randomDeployment = PlayerPrefs.GetInt(RandomDeploymentKey, 1) != 0;
            var manager = FindFirstObjectByType<OVRManager>();
            if (manager) manager.shouldBoundaryVisibilityBeSuppressed = false;
            _grenadeFuse = Mathf.Clamp(PlayerPrefs.GetInt(GrenadeFuseKey,
                Mathf.RoundToInt(WeaponBalance.Get(WeaponType.Grenade).fuse)), 1, 5);
            _showTrajectory = PlayerPrefs.GetInt(TrajectoryKey, 1) != 0;
            _difficulty = Mathf.Clamp(PlayerPrefs.GetInt(DifficultyKey, 1), 0, DifficultyNames.Length - 1);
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
            _mixedReality = PlayerPrefs.GetInt(MixedRealityKey, 1) != 0;
            EnsurePassthrough();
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
            SetStatus("Ожидание активной VR-сессии...");
            yield return WaitForRoomFocus();
            if (!HasRoomFocus()) { CancelRoomLoadWithoutFocus(); yield break; }
            SetStatus("Проверка доступа к пространственным данным...");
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
            SetStatus("Загрузка сохранённой модели комнаты...");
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
                    nameof(MRUK.LoadDeviceResult.NoRoomsFound) => "Сохранённых комнат нет. Выбери «Сканировать пространство Quest».",
                    nameof(MRUK.LoadDeviceResult.NoScenePermission) => "Quest не дал доступ к данным помещения.",
                    nameof(MRUK.LoadDeviceResult.FailurePermissionInsufficient) => "Служба пространственных данных Quest отклонила запрос комнаты.",
                    nameof(MRUK.LoadDeviceResult.NotInitialized) => "OpenXR ещё не готов. Вернись в игру и выбери «Создать карту из комнаты».",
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
                OpenRoomLoadFailure("В скане нет пригодных площадок. Проверь пол в настройке пространства Quest.", 2);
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

        private void Update()
        {
            if (_panelPointer) _panelPointer.enabled = false;
            if (_hapticEndsAt > 0f && Time.unscaledTime >= _hapticEndsAt) StopHaptics();
            UpdateStatusPose();
            UpdateWalkArrow();
            if (!_menuOpen && !_sceneLoading) _supplies.Tick(Time.deltaTime, _waterY);
            if (_sceneLoading) return;
            if (OVRInput.GetDown(OVRInput.Button.Start))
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
            if (TickMatch()) return;
            if (_active.Health <= 0) { FinishAction(); return; }
            _turnRemaining = Mathf.Max(0f, _turnRemaining - Time.deltaTime);
            if (_turnRemaining <= 0f)
            {
                FinishAction();
                return;
            }
            if (_turnTeam != 0)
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
                if (WalkBotToPosition() || _active.IsJumping) return;
                var planned = _bot.Step(_active, _fighters, _wind, this);
                if ((planned || _turnRemaining <= 2f) && _turnRemaining <= _currentTurnDuration - 0.8f)
                {
                    if (!_bot.HasShot)
                    {
                        if (!_botTriedRelocation && _turnRemaining > 4f && TryRelocateBot())
                        {
                            _bot.Reset(_difficulty);
                            return;
                        }
                        FinishAction();
                        return;
                    }
                    var angleError = WeaponBalance.Get(_bot.Weapon).hitscan ? 0f :
                        _difficulty == 0 ? 7f : _difficulty == 1 ? 2f : 0.5f;
                    var angle = Mathf.Clamp(_bot.Angle + UnityEngine.Random.Range(-angleError, angleError),
                        BotShotPlanner.MinAngle, BotShotPlanner.MaxAngle);
                    Fire(_bot.Weapon, angle, _bot.Speed);
                }
                return;
            }
            var movement = ReadMoveStick();
            if (_weaponPicker) { UpdateWeaponPicker(); return; }
            if (_active.IsJumping)
            {
                _chargeStartedAt = -1f;
                ClearAimPreview();
                return;
            }
            if (_chargeStartedAt >= 0f && !OVRInput.IsControllerConnected(OVRInput.Controller.RTouch))
                _chargeStartedAt = -1f;
            movement = MovementRelativeToView(movement);
            if (_chargeStartedAt >= 0f && OVRInput.GetDown(OVRInput.Button.Two))
            {
                _chargeStartedAt = -1f;
                _walkVelocity = Vector2.zero;
                RefreshStatus();
                return;
            }
            if (_chargeStartedAt < 0f && OVRInput.GetDown(OVRInput.Button.Two))
            {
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
                    SetStatus("Нажми B ещё раз, чтобы пропустить ход.");
                }
                return;
            }
            if (_chargeStartedAt >= 0f)
            {
                _walkVelocity = Vector2.zero;
            }
            else if (OVRInput.GetDown(OVRInput.Button.One))
            {
                _walkVelocity = Vector2.zero;
                if (_active.Jump(movement, ArenaLanes))
                {
                    ClearAimPreview();
                    return;
                }
            }
            else if (WalkPlayer(movement) && _active.Lane.SideView)
                _aimHeading = _active.Facing;
            if (_active.IsJumping) return;
            var aim = OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick);
            var aimProfile = WeaponBalance.Get(_weapon);
            var usesPower = !aimProfile.hitscan && !aimProfile.placed;
            var adjustingPower = usesPower && _chargeStartedAt < 0f && OVRInput.Get(OVRInput.RawButton.LHandTrigger);
            var fine = OVRInput.Get(OVRInput.RawButton.RHandTrigger);
            if (fine != _fineAim)
            {
                _fineAim = fine;
                _nextAimPreview = _nextCombatHudUpdate = 0f;
            }
            float dt = Mathf.Min(Time.deltaTime, 0.05f) * (fine ? 0.23f : 1f);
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
            if (OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger))
            {
                if (!usesPower || adjustingPower || _manualPower || _pressToFire)
                {
                    Fire(_weapon, _aimAngle, _shotSpeed);
                    return;
                }
                _walkVelocity = Vector2.zero;
                _chargeStartedAt = Time.unscaledTime;
                _nextCombatHudUpdate = 0f;
            }
            if (_chargeStartedAt >= 0f && OVRInput.GetUp(OVRInput.RawButton.RIndexTrigger))
            {
                var speed = CurrentShotSpeed();
                _chargeStartedAt = -1f;
                Fire(_weapon, _aimAngle, speed);
                return;
            }
            if (Time.unscaledTime >= _nextAimPreview)
            {
                _nextAimPreview = Time.unscaledTime + 0.04f;
                UpdateAimMarker();
            }
            if (Time.unscaledTime >= _nextCombatHudUpdate && Mathf.Max(_passUntil, _statusUntil) <= Time.unscaledTime)
            {
                _nextCombatHudUpdate = Time.unscaledTime + 0.08f;
                RefreshStatus();
            }
        }

        private static Vector2 ReadMoveStick()
        {
            var input = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick);
            return input.magnitude <= 0.15f ? Vector2.zero :
                input.normalized * Mathf.InverseLerp(0.15f, 1f, input.magnitude);
        }

        private static float AimAxis(float value)
        {
            float t = Mathf.InverseLerp(0.16f,1f,Mathf.Abs(value));
            return Mathf.Sign(value)*t*(0.24f+0.76f*t);
        }

        private float CurrentShotSpeed()
        {
            if (_chargeStartedAt < 0f) return _shotSpeed;
            var profile = WeaponBalance.Get(_weapon);
            var charge = (Time.unscaledTime - _chargeStartedAt) / FullChargeSeconds;
            return Mathf.Lerp(profile.minSpeed, profile.maxSpeed, charge);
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
            _walkVelocity = target;
            var step = _walkVelocity * dt;
            if (step == Vector2.zero) return false;
            if (_active.Move(step.x, step.y)) return true;
            if (step.x != 0f && step.y != 0f)
            {
                var first = Mathf.Abs(step.x) >= Mathf.Abs(step.y) ? Vector2.right : Vector2.up;
                if (TrySlidePlayer(step, first) || TrySlidePlayer(step, new Vector2(first.y, first.x))) return true;
            }
            _walkVelocity = Vector2.zero;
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
                    var alreadyCovered = _difficulty > 0 && ShotCollision.TryFindContact(threat, origin - threat,
                        0f, enemy.transform, _aimHits, out _, ignoreFighters: true);
                    var distancePreference = _difficulty > 0 && _active.Health <= 35 ? -0.5f : 1f;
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
                        var inCover = _difficulty > 0 && ShotCollision.TryFindContact(threat, target - threat,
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
            AdjustManualHeight();
            UpdateManualPreview();
            if (OVRInput.GetDown(OVRInput.Button.Four)) { ExitManualSetup(); return; }
            if (OVRInput.GetDown(OVRInput.Button.Three))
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
                if (OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger))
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
                if (OVRInput.GetDown(OVRInput.Button.Two))
                {
                    if (_manualPoints.Count > 0) _manualPoints.RemoveAt(_manualPoints.Count - 1);
                    else UndoManualSurface();
                    SetManualStatus();
                }
                if (OVRInput.GetDown(OVRInput.Button.One))
                {
                    if (_manualPoints.Count == 0 && _lanes.Count > _manualBaseline) FinishManualSetup();
                    else SaveManualContour();
                }
                return;
            }
            if (OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger)) HandleManualPoint();
            if (_lanes.Count > _manualBaseline && !_manualStart.HasValue && OVRInput.GetDown(OVRInput.Button.One))
            {
                FinishManualSetup();
                return;
            }
            if (OVRInput.GetDown(OVRInput.Button.Two))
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
            if (lane) { lane.gameObject.SetActive(false); Destroy(lane.gameObject); }
        }

        private void AdjustManualHeight()
        {
            var stick = OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick);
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
            var added = _lanes.Count - _manualBaseline;
            _manualSetup = false;
            _manualStart = _manualEnd = null;
            _manualPoints.Clear();
            ClearManualPreview();
            if (added > 0)
            {
                SetArenaSource(ArenaSource.Drawn);
                SaveDrawnArena();
                OpenMenu("Своя арена сохранена.", ArenaMenu);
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
            _manualPointer.enabled = hasPoint && OVRInput.Get(OVRInput.RawButton.LHandTrigger);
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
            var count = $"Площадок добавлено: {_lanes.Count - _manualBaseline}";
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
            if (!PrepareArena(terrain,keepPositions))
            {
                ShowMenu("Не удалось подобрать безопасную карту на 85 баллов. Измени площадку или рельеф.");
                return;
            }
            RebuildDeploymentMarkers();
            LogDeployment("prepared", _preparedDeployment);
            ApplyEnvironmentMode();
            ShowMenu();
        }

        private bool PrepareArena(bool terrain, bool keepPositions)
        {
            var lanes = ArenaLanes;
            if (lanes.Count == 0) return false;
            var state = UnityEngine.Random.state;
            var seed = landscape.seed == 0 ? System.Guid.NewGuid().GetHashCode() : landscape.seed;
            var original = keepPositions && _arenaSource != ArenaSource.Side ? _preparedDeployment : null;
            _preparedDeployment = null;
            try
            {
                for (int attempt=0;attempt<4;attempt++)
                {
                    bool reserve = attempt==3;
                    int candidate = unchecked(seed + attempt*104729);
                    UnityEngine.Random.InitState(candidate);
                    _cover.Clear();
                    _supplies.Clear();
                    bool side = _arenaSource == ArenaSource.Side;
                    if (side)
                    {
                        Physics.SyncTransforms();
                        if (!_cover.ComposeSide(lanes,_builtSide,reserve)) continue;
                    }
                    else if (terrain)
                    {
                        var settings = reserve ? new ArenaRelief.Settings {
                            layout=ArenaRelief.Layout.Themed, slope=0.19f, maximumHeight=Mathf.Min(0.42f,landscape.maximumHeight),
                            density=0.95f, islands=0, caves=0, bridges=0, cliffChance=0
                        } : landscape;
                        ArenaRelief.Generate(lanes,settings,candidate);
                    }
                    ArenaDeployment.MeasureAvailableArea(lanes);
                    if (!side)
                    {
                        var fixedStarts = original?.Select(p=>p.Lane.StandingPoint(p.Offset,p.Lateral)).ToArray();
                        _cover.Populate(lanes,fixedStarts,landmarks:true);
                        if (!reserve && _cover.Landmarks<2 && lanes.Sum(l=>l.Relief?.Shelves.Count ?? 0)>=2)
                            continue;
                    }
                    var positions = original ?? FindDeployment(_randomDeployment);
                    if (!ArenaDeployment.Ready(positions,teamCount))
                    {
                        Debug.Log($"ROOM_BATTLE_MAP candidate={candidate} rejected=spawn");
                        continue;
                    }
                    var reserved = positions.Select(p=>p.Lane.StandingPoint(p.Offset,p.Lateral)).ToArray();
                    if (!side) _cover.Populate(lanes,reserved,reserve ? 0.35f : ObjectDensity);
                    if (!ArenaQuality.Accept(lanes,positions,teamCount,_cover)) continue;
                    _preparedDeployment = positions;
                    _supplies.Populate(lanes,animateDrop:false,reserved:reserved);
                    Debug.Log($"ROOM_BATTLE_MAP seed={seed} candidate={candidate} fallback={reserve}");
                    return true;
                }
                _cover.Clear();
                return false;
            }
            finally { UnityEngine.Random.state = state; }
        }

        private void ReshuffleArenaFighters()
        {
            if (_active) { ShowMenu("Сначала заверши текущий бой."); return; }
            if (_preparedDeployment == null) { RegenerateArena(); return; }
            var positions = ArenaDeployment.FindRandomPositions(ArenaLanes, RequestedTeamSize * teamCount, _supplies.IsNearPickup, teamCount);
            if (positions.Count < _preparedDeployment.Count || !ArenaQuality.Accept(ArenaLanes,positions,teamCount,_cover))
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
                var marker = RoomBattleArt.AddBillboard(point.Lane.transform.parent,
                    RoomBattleArt.Icon.Crosshair, 0.06f, 14);
                marker.transform.SetPositionAndRotation(point.Lane.GroundPoint(point.Offset, point.Lateral) + point.Lane.Normal * 0.012f,
                    Quaternion.LookRotation(-point.Lane.Normal, point.Lane.Tangent));
                marker.color = Colors[i % teamCount];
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
                !ArenaQuality.Accept(ArenaLanes,_preparedDeployment,teamCount,_cover))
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
                    OpenMenu(capacity == 0
                        ? "Недостаточно мест для всех команд. Добавь площадку."
                        : $"Мест на команду: {capacity}. Выбери «Начать бой» ещё раз.",
                        _menuPage, Array.IndexOf(_menuPage, 0));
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
            for (var i = 0; i < positions.Count; i++)
            {
                var (lane, offset, lateral) = positions[i];
                var team = i % teamCount;
                var fighter = BattleFighter.Create(lane, offset, team, Colors[team], $"{TeamNames[team]} {i / teamCount + 1}", lateral);
                fighter.SetArena(battleSurfaces);
                fighter.Configure(initialHealth, OnDamage);
                _fighters.Add(fighter);
            }
            Array.Fill(_lastTeamSlot, -1);
            Array.Clear(_teamTurns, 0, _teamTurns.Length);
            for (var team = 0; team < teamCount; team++)
            {
                for (var slot = 0; slot < _ammo.GetLength(1); slot++)
                    _ammo[team, slot] = WeaponBalance.Get((WeaponType)slot).ammo;
            }
            LogDeployment("started", positions);
            _cover.SaveLayout();
            StartMatch(positions, battleSurfaces);
            BeginTurn(0);
        }

        private float GetWeaponFuse(WeaponType weapon) =>
            weapon == WeaponType.Grenade ? _grenadeFuse : WeaponBalance.Get(weapon).fuse;

        private void Fire(WeaponType weapon, float angle, float speed)
        {
            if (!_active || _active.Health <= 0 || _busy || _active.IsJumping) return;
            var profile = WeaponBalance.Get(weapon);
            speed = Mathf.Clamp(speed, profile.minSpeed, profile.maxSpeed);
            if (!CanEquip(weapon))
            {
                if (_turnTeam == 0) OpenWeaponPicker();
                else FinishAction();
                return;
            }
            var r = angle * Mathf.Deg2Rad;
            var heading = _turnTeam == 0 ? PlayerAimHeading() : _bot.Heading;
            var direction = (heading * Mathf.Cos(r) + _active.Lane.Normal * Mathf.Sin(r)).normalized;
            var origin = _turnTeam == 0 ? PlayerAimOrigin(heading) : _active.MuzzleInDirection(heading);
            if (profile.placed && !TryFindPlacement(heading, profile.collisionRadius, out origin))
            {
                if (_turnTeam == 0)
                {
                    _statusUntil = Time.unscaledTime + 1f;
                    SetStatus("Выбери свободную поверхность перед бойцом");
                }
                else FinishAction();
                return;
            }
            if (!profile.placed && !ShotCollision.IsMuzzleClear(_active, origin, profile.collisionRadius, _aimHits))
            {
                if (_turnTeam == 0)
                {
                    _statusUntil = Time.unscaledTime + 1f;
                    SetStatus("Ствол перекрыт. Отойди от препятствия.");
                }
                else FinishAction();
                return;
            }
            if (profile.ammo >= 0) _ammo[_turnTeam, (int)weapon]--;
            _walkVelocity = Vector2.zero;
            if (_turnTeam == 0) _savedAngles[(int)weapon] = angle;
            _active.PlayAttack(heading, !profile.placed);
            _busy = true;
            _phase = Phase.Action;
            _deadline = Time.time + Mathf.Max(12f, profile.fuse + retreatSeconds + 4f);
            _retreatUntil = profile.placed ? Time.time + retreatSeconds : -1f;
            _passUntil = 0f;
            ClearAimPreview();
            if (profile.hitscan)
            {
                BattleAudio.Launch(origin, weapon);
                ShotFlash.Show(RoomBattleArt.GetResourceSprite("WeaponsPack/effects/flash"),
                    origin, 0.075f, 0.08f);
                if (_turnTeam == 0) PulseController(0.85f, 0.34f, 0.06f);
                var damageByFighter = new Dictionary<BattleFighter, int>();
                var damageByCover = new Dictionary<GameObject, (Collider Collider, int Damage)>();
                var aimRotation = Quaternion.LookRotation(direction, _active.Lane.Normal);
                var impactCount = 0;
                for (var round = 0; round < Mathf.Max(1, profile.rounds); round++)
                {
                    var spread = UnityEngine.Random.insideUnitCircle * profile.spread;
                    var shot = aimRotation * Quaternion.Euler(spread.y, _active.Lane.SideView ? 0f : spread.x, 0f) * Vector3.forward;
                    if (!ShotCollision.TryFindContact(origin, shot * profile.range, 0f,
                            _active.transform, _aimHits, out var hit)) continue;
                    var fighter = hit.collider.GetComponentInParent<BattleFighter>();
                    if (fighter)
                    {
                        damageByFighter.TryGetValue(fighter, out var damage);
                        damageByFighter[fighter] = damage + profile.damage;
                    }
                    else
                    {
                        var obstacle = hit.collider.gameObject;
                        damageByCover.TryGetValue(obstacle, out var previousHit);
                        damageByCover[obstacle] = (hit.collider, previousHit.Damage + profile.damage);
                    }
                    if (impactCount >= 3) continue;
                    impactCount++;
                    ShotFlash.Show("effects/impact", hit.point + hit.normal * 0.005f, 0.09f, 0.18f);
                }
                foreach (var (collider, damage) in damageByCover.Values)
                    _cover.ApplyHit(collider, damage);
                if (damageByCover.Count > 0) RecheckSupport();
                foreach (var result in damageByFighter)
                {
                    result.Key.Damage(result.Value);
                    result.Key.ApplySlow(profile.slowFactor, profile.slowTurns);
                }
                FinishAction();
                return;
            }
            var fuse = GetWeaponFuse(weapon);
            BattleProjectile.Create(origin, direction * speed, _wind, weapon, _active, fuse, OnProjectileFinished);
            if (_turnTeam == 0) PulseController(0.8f, 0.30f, 0.07f);
            SetStatus(profile.placed ? $"Установлено: {WeaponName(weapon)}" : $"Выстрел: {WeaponName(weapon)}");
        }

        private void OnProjectileFinished(Vector3 point, WeaponType weapon)
        {
            if (_rig && _rig.centerEyeAnchor)
            {
                var distance = Vector3.Distance(point, _rig.centerEyeAnchor.position);
                var intensity = Mathf.Lerp(0.6f, 0f, Mathf.InverseLerp(0.3f, 2f, distance));
                if (intensity > 0.01f) PulseController(0.35f, intensity, 0.14f);
            }
            var profile = WeaponBalance.Get(weapon);
            if (profile.fragments == 0)
            {
                ApplyWeaponBlast(point, profile.radius, profile.damage);
                FinishAction();
                return;
            }
            var remaining = profile.fragments;
            var fragments = new Collider[remaining];
            var accumulated = new Dictionary<BattleFighter, int>();
            var fragmentType = weapon == WeaponType.ClusterGrenade ? WeaponType.Grenade : WeaponType.Banana;
            ApplyWeaponBlast(point, profile.radius, profile.damage, accumulated, profile.damageCap);
            Physics.SyncTransforms();
            for (var i = 0; i < profile.fragments; i++)
            {
                var angle = i * 2f * Mathf.PI / profile.fragments;
                var scatter = profile.randomFragments ? UnityEngine.Random.insideUnitCircle * 1.6f :
                    new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 1.15f;
                var lift = profile.randomFragments ? UnityEngine.Random.Range(0.9f, 1.9f) : 1.35f;
                var velocity = new Vector3(scatter.x, lift, scatter.y);
                var origin = point + Vector3.up * 0.05f;
                fragments[i] = BattleProjectile.Create(origin, velocity, _wind, fragmentType, _active, 1.1f, (impact, _) =>
                {
                    ApplyWeaponBlast(impact, profile.fragmentRadius, profile.fragmentDamage, accumulated, profile.damageCap);
                    if (--remaining == 0) FinishAction();
                });
                for (var j = 0; j < i; j++) BattleProjectile.IgnoreSibling(fragments[i], fragments[j]);
            }
        }

        private readonly List<(BattleFighter Fighter, int Damage)> _pushed = new();
        private void ApplyWeaponBlast(Vector3 point, float radius, float damage,
            Dictionary<BattleFighter, int> accumulated = null, int cap = 0)
        {
            var pushed = _pushed;
            pushed.Clear();
            foreach (var fighter in _fighters)
            {
                if (!fighter || fighter.Health <= 0) continue;
                if ((fighter.transform.position - point).sqrMagnitude < radius * radius * 2.25f) fighter.React();
                var amount = ShotCollision.BlastDamage(point, radius, damage, fighter, _aimHits);
                if (amount == 0) continue;
                if (accumulated != null && cap > 0)
                {
                    accumulated.TryGetValue(fighter, out var previous);
                    amount = Mathf.Min(amount, cap - previous);
                    accumulated[fighter] = previous + amount;
                }
                fighter.Damage(amount);
                if (amount > 0) pushed.Add((fighter, amount));
            }
            _cover.ApplyBlast(point, radius, damage);
            foreach (var lane in _surfaces)
                if (lane) lane.MarkGroundBlast(point, radius);
            RecheckSupport();
            foreach (var (fighter, amount) in pushed)
            {
                fighter.PushFromBlast(point, amount);
            }
        }

        private void RecheckSupport()
        {
            Physics.SyncTransforms();
            _supplies.CheckSupport(_waterY);
            foreach (var f in _fighters) if (f && !f.Removed) f.CheckGroundNow();
        }

        private void PulseController(float frequency, float intensity, float duration)
        {
            OVRInput.SetControllerVibration(frequency, intensity, OVRInput.Controller.RTouch);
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
            if (!focused) OnApplicationPause(true);
        }
        private void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            _chargeStartedAt = -1f;
            _walkVelocity = Vector2.zero;
            StopHaptics();
        }

        private void FinishAction()
        {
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
            _active = _fighters[slot];
            _active.StartCombatTurn();
            _aimHeading = _active.Facing;
            _manualPower = _fineAim = _aimBlocked = false;
            _aimAngle = _savedAngles[(int)_weapon] ?? (WeaponBalance.Get(_weapon).hitscan ? 0f : 30f);
            _status.color = Color.white;
            _turnTeam = _active.Team;
            _teamTurns[_turnTeam]++;
            _lastTeamSlot[_turnTeam] = slot;
            _currentTurnDuration = TurnDuration;
            _turnRemaining = _currentTurnDuration;
            _phase = Phase.Control;
            _turnCount++;
            _warnSecond = -1;
            _betweenTurns = false;
            _botReady = Time.time + UnityEngine.Random.Range(0.45f, 0.9f);
            var strength = _windIndex == 0 ? 0 : UnityEngine.Random.Range(0, 4);
            var wind = UnityEngine.Random.insideUnitCircle.normalized * (strength * (_windIndex == 1 ? 0.14f : 0.27f));
            _wind = new Vector3(wind.x, 0f, wind.y);
            if (_active.Lane.SideView) _wind = Vector3.Project(_wind, _active.Lane.Tangent);
            _bot.Reset(_difficulty);
            _botTriedRelocation = false;
            _botPlannedWalk = false;
            _botWalkTarget = null;
            _busy = false;
            foreach (var item in _fighters)
                if (item && item.Health > 0) item.SetActive(item == _active);
            if (_turnTeam == 0 && !CanEquip(_weapon)) EquipWeapon(WeaponType.Rocket);
            if (_menuOpen) return;
            if (_turnTeam != 0)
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

        private void OpenWeaponPicker()
        {
            _chargeStartedAt = -1f;
            _pendingWeapon = _weapon;
            _weaponPicker = true;
            _walkVelocity = Vector2.zero;
            _menuHorizontalLatched = true;
            _aimMarker.gameObject.SetActive(false);
            ShowWeaponPicker();
        }

        private void UpdateWeaponPicker()
        {
            if (OVRInput.GetDown(OVRInput.Button.Two))
            {
                _weaponPicker = false;
                UpdateAimMarker();
                RefreshStatus();
                return;
            }
            if (_pickerSeconds != Mathf.CeilToInt(_turnRemaining)) ShowWeaponPicker();
            if (TryPointAtPanel(_weaponGrid, out var point))
            {
                if (Mathf.Abs(point.x) < 0.24f && point.y < 0.045f && point.y > -0.31f)
                    ShowPanelPointer(_weaponGrid, point);
                for (var i = 0; i < _weaponTiles.Length; i++)
                {
                    var center = _weaponTiles[i].transform.localPosition;
                    if (Mathf.Abs(point.x - center.x) > 0.038f || Mathf.Abs(point.y - center.y) > 0.038f) continue;
                    var weapon = (WeaponType)i;
                    if (_pendingWeapon != weapon)
                    {
                        _pendingWeapon = weapon;
                        ShowWeaponPicker();
                    }
                    if (OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger) && CanEquip(weapon))
                    {
                        EquipWeapon(weapon);
                        _weaponPicker = false;
                        UpdateAimMarker();
                        RefreshStatus();
                    }
                    return;
                }
            }
        }

        internal bool CanEquip(WeaponType weapon) =>
            HasAmmo(_turnTeam, weapon) && _teamTurns[_turnTeam] >= WeaponBalance.Get(weapon).unlockTurn;

        private void ShowWeaponPicker()
        {
            _pickerSeconds = Mathf.CeilToInt(_turnRemaining);
            var index = (int)_pendingWeapon;
            var profile = WeaponBalance.Get(_pendingWeapon);
            for (var i = 0; i < _weaponTiles.Length; i++)
            {
                var available = CanEquip((WeaponType)i);
                var turns = WeaponBalance.Get((WeaponType)i).unlockTurn - _teamTurns[0];
                _stock[i].text = turns > 0 ? $"через {turns}" : _ammo[0, i] < 0 ? "∞" : _ammo[0, i].ToString();
                _stock[i].color = available ? Color.white : Color.gray;
                _weaponTiles[i].color = i == index ? (available ? Color.cyan : new Color(1f, 0.58f, 0.29f)) :
                    available ? Color.white : new Color(0.44f, 0.47f, 0.51f);
            }
            var action = !HasAmmo(0, _pendingWeapon) ? "Пусто" :
                !CanEquip(_pendingWeapon) ? $"Через {profile.unlockTurn - _teamTurns[0]} ход." : "RT выбрать";
            var timer = profile.placed || BattleProjectile.IsTimedGrenade(_pendingWeapon) ? $" · {GetWeaponFuse(_pendingWeapon):0.#} с" : "";
            SetStatus($"{WeaponWithAmmo(_pendingWeapon)}{timer} · {_pickerSeconds} с\n{action} · B назад");
        }

        private bool UpdateBattleButtons()
        {
            var pause = false;
            var armory = false;
            if (TryPointAtPanel(_battleButtons, out var point))
            {
                pause = Mathf.Abs(point.x - 0.10f) < 0.078f && Mathf.Abs(point.y) < 0.030f;
                armory = _armoryButton.gameObject.activeSelf &&
                         Mathf.Abs(point.x + 0.10f) < 0.078f && Mathf.Abs(point.y) < 0.030f;
            }
            _pauseButton.color = pause ? Color.cyan : Color.white;
            _armoryButton.color = armory ? Color.cyan : Color.white;
            if (pause || armory) ShowPanelPointer(_battleButtons, point);
            if ((pause || armory) && _chargeStartedAt >= 0f &&
                OVRInput.GetUp(OVRInput.RawButton.RIndexTrigger))
            {
                _chargeStartedAt = -1f;
                UpdateAimMarker();
                RefreshStatus();
                return true;
            }
            if ((!pause && !armory) || !OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger)) return false;
            if (pause) OpenMenu();
            else OpenWeaponPicker();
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
            _aimMarker.sprite = RoomBattleArt.Get(RoomBattleArt.Icon.Crosshair);
            _aimMarker.sortingOrder = 20; go.transform.localScale = Vector3.one * 0.10f; go.SetActive(false);
            var shader = Shader.Find("Sprites/Default");
            if (!shader) return;
            _trajectory = new GameObject("Trajectory preview").AddComponent<LineRenderer>();
            _trajectory.transform.SetParent(transform, false);
            _trajectoryMaterial = new Material(shader);
            _trajectory.sharedMaterial = _trajectoryMaterial;
            _trajectory.useWorldSpace = true;
            _trajectory.startWidth = 0.005f;
            _trajectory.endWidth = 0.002f;
            _trajectory.startColor = new Color(0.35f, 0.85f, 1f, 0.7f);
            _trajectory.endColor = new Color(0.35f, 0.85f, 1f, 0.2f);
            _trajectory.enabled = false;
            _blastPreview = new GameObject("Blast radius preview").AddComponent<LineRenderer>();
            _blastPreview.transform.SetParent(transform, false);
            _blastPreview.sharedMaterial = _trajectoryMaterial;
            _blastPreview.useWorldSpace = true;
            _blastPreview.loop = true;
            _blastPreview.positionCount = 48;
            _blastPreview.startWidth = _blastPreview.endWidth = 0.004f;
            _blastPreview.startColor = _blastPreview.endColor = new Color(1f, 0.62f, 0.18f, 0.65f);
            _blastPreview.enabled = false;
        }

        private void OnDestroy()
        {
            ClearMatchEffects();
            _roomCollision.Dispose();
            if (_trajectoryMaterial) Destroy(_trajectoryMaterial);
            if (_statusBackdropMaterial) Destroy(_statusBackdropMaterial);
            if (_panelSprite) Destroy(_panelSprite);
            if (_panelTexture) Destroy(_panelTexture);
            if (_walkArrowMesh) Destroy(_walkArrowMesh);
            if (_walkArrowMaterial) Destroy(_walkArrowMaterial);
            if (_status) Destroy(_status.gameObject);
        }

        private Vector3 PlayerAimHeading()
        {
            var heading = Vector3.ProjectOnPlane(_aimHeading, _active.Lane.Normal);
            return heading.sqrMagnitude > 0.001f ? heading.normalized : _active.Facing;
        }

        private Vector3 PlayerAimOrigin(Vector3 heading) =>
            _active.transform.position + _active.Lane.Normal * 0.07f + heading * 0.055f;

        internal bool TryFindPlacement(Vector3 heading, float radius, out Vector3 position)
        {
            position = default;
            var normal = _active.Lane.Normal;
            var foot = _active.transform.position - normal * BattleFighter.StandingHeight;
            var reach = heading * 0.16f;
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
            return !Physics.CheckSphere(position, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private void ClearAimPreview()
        {
            if (_aimMarker) _aimMarker.gameObject.SetActive(false);
            if (_trajectory) { _trajectory.enabled = false; _trajectory.positionCount = 0; }
            if (_blastPreview) _blastPreview.enabled = false;
        }

        private void UpdateAimMarker()
        {
            if (!_active || !_active.Lane || !_aimMarker || _active.IsJumping || _busy)
            {
                ClearAimPreview();
                return;
            }
            var r = _aimAngle * Mathf.Deg2Rad;
            var heading = PlayerAimHeading();
            var origin = PlayerAimOrigin(heading);
            var direction = (heading * Mathf.Cos(r) + _active.Lane.Normal * Mathf.Sin(r)).normalized;
            var profile = WeaponBalance.Get(_weapon);
            _aimBlocked = !profile.placed && !ShotCollision.IsMuzzleClear(_active, origin, profile.collisionRadius, _aimHits);
            if (_aimBlocked)
            {
                _aimMarker.gameObject.SetActive(false);
                if (_trajectory) _trajectory.positionCount = 0;
                if (_blastPreview) _blastPreview.enabled = false;
                return;
            }
            var velocity = direction * (CurrentShotSpeed() * profile.speedMultiplier);
            var impact = origin;
            var count = 1;
            var hasImpact = false;
            var radius = BattleProjectile.CollisionRadius(_weapon);
            _trajectoryPoints[0] = origin;
            if (profile.placed)
            {
                hasImpact = TryFindPlacement(heading, radius, out impact);
                _aimBlocked = !hasImpact;
                count = 0;
            }
            else if (BattleProjectile.IsTimedGrenade(_weapon))
            {
                impact = PredictGrenade(origin, velocity, radius, _weapon);
                count = _trajectoryPoints.Length;
                hasImpact = true;
            }
            else if (profile.hitscan)
            {
                var path = direction * profile.range;
                hasImpact = ShotCollision.TryFindContact(origin, path, 0f, _active.transform, _aimHits, out var hit);
                impact = hasImpact ? hit.point : origin + path;
                _trajectoryPoints[count++] = impact;
            }
            else
            {
                impact = ShotCollision.PredictImpact(origin, velocity, WeaponBalance.Acceleration(_weapon, _wind),
                    GetWeaponFuse(_weapon), radius, _active.transform, _aimHits, out count, _trajectoryPoints);
                hasImpact = true;
            }
            _aimMarker.gameObject.SetActive(!profile.placed || hasImpact);
            if (_aimMarker.gameObject.activeSelf) _aimMarker.transform.position = impact;
            if (_blastPreview)
            {
                _blastPreview.enabled = PreviewVisible && hasImpact && !profile.hitscan && profile.radius > 0f;
                if (_blastPreview.enabled)
                {
                    var center = impact + Vector3.up * 0.008f;
                    for (var i = 0; i < _blastPreview.positionCount; i++)
                    {
                        var angle = 2f * Mathf.PI * i / _blastPreview.positionCount;
                        var offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * profile.radius;
                        _blastPreview.SetPosition(i, center + offset);
                    }
                }
            }
            if (_trajectory) _trajectory.enabled = PreviewVisible && count > 1;
            if (PreviewVisible && _trajectory)
            {
                _trajectory.positionCount = count;
                for (var i = 0; i < count; i++) _trajectory.SetPosition(i, _trajectoryPoints[i]);
            }
            RoomBattleArt.FaceCamera(_aimMarker.transform, Vector3.up);
        }

        internal Vector3 PredictGrenade(Vector3 position, Vector3 velocity, float radius, WeaponType weapon)
        {
            var acceleration = WeaponBalance.Acceleration(weapon, _wind);
            var fuse = GetWeaponFuse(weapon);
            var dt = fuse / (_trajectoryPoints.Length - 1);
            for (var i = 1; i < _trajectoryPoints.Length; i++)
            {
                var remaining = dt;
                for (var contact = 0; contact < 3 && remaining > 0.0001f; contact++)
                {
                    var displacement = velocity * remaining + acceleration * (0.5f * remaining * remaining);
                    if (!ShotCollision.TryFindContact(position, displacement, radius, _active.transform, _aimHits, out var hit))
                    {
                        position += displacement;
                        velocity += acceleration * remaining;
                        break;
                    }
                    var elapsed = remaining * Mathf.Clamp01(hit.distance / displacement.magnitude);
                    var incoming = velocity + acceleration * elapsed;
                    var normalSpeed = Vector3.Dot(incoming, hit.normal);
                    var approach = Mathf.Max(0f, -normalSpeed);
                    var restitution = approach > Physics.bounceThreshold ? BattleProjectile.GrenadeBounce : 0f;
                    var tangent = incoming - hit.normal * normalSpeed;
                    var friction = BattleProjectile.GrenadeFriction * approach * (1f + restitution);
                    velocity = Vector3.MoveTowards(tangent, Vector3.zero, friction) + hit.normal * (approach * restitution);
                    position += displacement.normalized * hit.distance + hit.normal * 0.002f;
                    remaining -= Mathf.Max(0.0001f, elapsed);
                }
                _trajectoryPoints[i] = position;
            }
            return position;
        }

        private bool HasAmmo(int team, WeaponType weapon) =>
            WeaponBalance.Get(weapon).ammo < 0 || _ammo[team, (int)weapon] > 0;

        private string WeaponWithAmmo() => WeaponWithAmmo(_weapon);

        private string WeaponWithAmmo(WeaponType weapon)
        {
            var profile = WeaponBalance.Get(weapon);
            var ammo = profile.ammo < 0 ? "∞" : _ammo[0, (int)weapon].ToString();
            var unlock = _teamTurns[0] < profile.unlockTurn ? $" · с хода {profile.unlockTurn}" : "";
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
            _savedAngles[(int)_weapon] = _aimAngle;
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
            _weaponPicker = false;
            _confirmedCapacity = 0;
            _menuOpen = true;
            if (_status) _status.color = Color.white;
            if (_active) Time.timeScale = 0f;
            ClearAimPreview();
            _parents.Clear();
            if (page == ArenaMenu || page == SurfaceMenu || page == QuestRoomMenu || page == RoomFallbackMenu)
                _parents.Push((MainMenu, Array.IndexOf(MainMenu,13)));
            if (page == ArenaMenu || page == QuestRoomMenu || page == RoomFallbackMenu)
                _parents.Push((SurfaceMenu, Array.IndexOf(SurfaceMenu,page == ArenaMenu ? 52 : 36)));
            if (page == RoomFallbackMenu) _parents.Push((QuestRoomMenu,0));
            if (page == ArenaMenu && (_menuPage == SideMenu || _menuPage == VirtualMenu))
            {
                _parents.Pop();
                _parents.Push((SurfaceMenu,Array.IndexOf(SurfaceMenu,_menuPage == SideMenu ? 16 : 29)));
                _parents.Push((_menuPage,_menuIndex));
            }
            SetMenuPage(page ?? (_active ? PauseMenu : MainMenu), message, index);
        }

        private void EnterPage(int[] page)
        {
            _parents.Push((_menuPage, _menuIndex));
            SetMenuPage(page);
        }

        private void SetMenuPage(int[] page, string message = null, int index = 0)
        {
            _confirmRemoveSurface = false;
            _repeatDirection = 0;
            _menuPage = page;
            _menuIndex = Mathf.Clamp(index, 0, VisibleMenuCount() - 1);
            _menuHorizontalLatched = true;
            ShowDeploymentMarkers();
            var showSurfaces = page == SurfaceMenu || page == ArenaMenu || !_active;
            foreach (var lane in _lanes) if (lane) lane.ShowPreview(page != Results && showSurfaces && IsSelected(lane));
            ShowMenu(message);
        }

        private void CloseMenu()
        {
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
            if (_turnTeam == 0 && !_busy) UpdateAimMarker();
            if (_turnTeam != 0) SetStatus($"Ход бота: {_active.DisplayName}");
            else RefreshStatus();
        }

        private void UpdateMenu()
        {
            if (OVRInput.GetDown(OVRInput.Button.Two)) { CloseMenu(); return; }
            var confirmButton = OVRInput.GetDown(OVRInput.Button.One) ||
                OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger);
            if (_confirmMatchAction)
            {
                if (!confirmButton) return;
                _confirmMatchAction = false;
                if (_menuPage[_menuIndex] == 10) EndMatch();
                else { _menuOpen = false; RestartGame(); }
                return;
            }
            if (_confirmRemoveSurface)
            {
                if (confirmButton) UpdateManualSurfaceSelection(0, true);
                return;
            }
            var stick = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick);
            if (_manualSurfaceSelection >= 0)
            {
                var selectionStep = ReadHorizontalStep(stick.x);
                var planar = OVRInput.Get(OVRInput.RawButton.LHandTrigger);
                var rightStick = OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick);
                var adjustment = ReadManualAdjustment(planar ? rightStick : new Vector2(0f, rightStick.y));
                var selectionConfirm = confirmButton;
                if (selectionStep != 0 || selectionConfirm || adjustment != Vector2.zero)
                    UpdateManualSurfaceSelection(selectionStep,
                        selectionConfirm && selectionStep == 0 && adjustment == Vector2.zero, adjustment, planar);
                return;
            }
            var input = ReadMenuStick(stick);
            if (input.y != 0)
            {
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
                if (item == 50) item = _menuPage == SideMenu ? 41 : 31;
                else if (item == 40) item = 41;
                else if (item == 30) item = 31;
                else if (item == 7) step = _showTrajectory ? -1 : 1;
                else if (item == 11) step = _randomDeployment ? -1 : 1;
                else if (item == 19) step = _mixedReality ? -1 : 1;
                else if (item == 24) step = _pressToFire ? -1 : 1;
                else { ShowMenu("Измени значение стиком ← или →"); return; }
            }
            if (IsConfigurableMenuItem(item) ? step == 0 : !confirm) return;
            var blocked = BlockedReason(item);
            if (blocked != null) { ShowMenu(blocked); return; }
            switch (item)
            {
                case 0:
                    if (ArenaLanes.Count == 0)
                    {
                        CreateSideArena();
                        if (_preparedDeployment != null) { _menuOpen=false; RestartGame(); }
                        break;
                    }
                    if (_active && !_confirmMatchAction && _confirmedCapacity == 0)
                    {
                        _confirmMatchAction = true;
                        ShowConfirmation("НАЧАТЬ НОВЫЙ БОЙ?", "Текущий бой завершится.");
                        break;
                    }
                    _confirmMatchAction = false;
                    _menuOpen = false; RestartGame(); break;
                case 1: _menuOpen = false; StartCoroutine(LoadRoom()); break;
                case 2: StartCoroutine(CaptureAndReload()); break;
                case 3: SetRealityMode(true); EnterManualSetup(); break;
                case 4: CycleWeapon(step); ShowMenu(); break;
                case 5:
                    _difficulty = Mathf.Clamp(_difficulty + step, 0, DifficultyNames.Length - 1);
                    PlayerPrefs.SetInt(DifficultyKey, _difficulty);
                    PlayerPrefs.Save();
                    _bot.Reset(_difficulty);
                    ShowMenu();
                    break;
                case 6:
                    var size = Mathf.Clamp(_teamSize + step, 0, MaxTeamSize);
                    if (size == _teamSize) break;
                    var refreshArena = _preparedDeployment != null && !_active;
                    ClearPreparedArena();
                    _teamSize = size;
                    PlayerPrefs.SetInt(TeamSizeKey, _teamSize);
                    PlayerPrefs.Save();
                    if (refreshArena) RegenerateArena(false);
                    else ShowMenu();
                    break;
                case 7:
                    _showTrajectory = step > 0;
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
                case 12: EnterPage(FightMenu); break;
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
                case 31: CreateVirtualArena(); break;
                case 32: EnterPage(WeaponsMenu); break;
                case 33:
                    var room = _unmatchedRoom;
                    _unmatchedRoom = null;
                    PrepareScannedRoom(room);
                    break;
                case 34: _menuOpen = false; StartCoroutine(DiagnoseRoomLoad()); break;
                case 35: BeginSavedArenaPlacement(); break;
                case 37:
                case 38:
                    var original = _opening;
                    ResetMatch(true);
                    _preparedDeployment = item == 37 ? original : FindDeployment(true);
                    if (_preparedDeployment != null && _preparedDeployment.Count > 0)
                    {
                        var reserved = _preparedDeployment.Select(p => p.Lane.StandingPoint(p.Offset, p.Lateral)).ToArray();
                        _supplies.Populate(ArenaLanes, reserved: reserved);
                    }
                    RestartGame();
                    break;
                case 16: EnterPage(SideMenu); break;
                case 20: EnterPage(RulesMenu); break;
                case 47: EnterPage(HelpMenu); break;
                case 48:
                    if (_arenaSource == ArenaSource.Side) EnterPage(SideMenu);
                    else EnterPage(_arenaSource == ArenaSource.Drawn ? DrawnEditMenu : EditMenu);
                    break;
                case 51: EnterPage(AdvancedMenu); break;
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
                case 46: RegenerateArena(); break;
                case 40:
                    _sideIndex = (_sideIndex + step + SideNames.Length) % SideNames.Length;
                    PlayerPrefs.SetInt("RoomBattle.Side",_sideIndex);
                    PlayerPrefs.Save();
                    ShowMenu();
                    break;
                case 41: CreateSideArena(); break;
                case 39: ResetMatch(); OpenMenu(); break;
                case 36: EnterPage(QuestRoomMenu); break;
                case 13: EnterPage(SurfaceMenu); break;
                case 15:
                    if (ArenaLanes.Count == 0) { ShowMenu("Сначала создай карту одним из пунктов выше."); break; }
                    EnterPage(ArenaMenu);
                    if (_preparedDeployment == null) RegenerateArena();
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
                    ShowConfirmation("ЗАВЕРШИТЬ БОЙ?", "Текущий матч будет закрыт.");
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
                ShowConfirmation("УДАЛИТЬ ПЛОЩАДКУ?", $"Ручная площадка {_manualSurfaceSelection + 1} из {manual.Length}.");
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
            item is >= 4 and <= 8 or 11 or 19 or >= 22 and <= 28 or 30 or 40 or >= 42 and <= 45 or 49 or 50;

        private static string HighlightMenuRow(string row) => $"<color=#79EFFF>› {row}</color>";

        private void ShowConfirmation(string title, string description)
        {
            _menuHorizontalLatched = true;
            SetStatus($"{title}\n{description}\n\nA/RT: подтвердить · B: отменить");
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
            ClearMatchEffects();
            foreach (var lane in _lanes)
                if (lane) { lane.ResetGroundDamage(); lane.ShowManualGround(false); }
            _preparedDeployment = null;
            ClearDeploymentMarkers();
            _chargeStartedAt = -1f;
            BattleProjectile.CancelAll();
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
            _sceneLoading = false;
            if (capture.Status != System.Threading.Tasks.TaskStatus.RanToCompletion || !capture.Result)
            {
                OpenMenu("Сканирование не завершено. Можно загрузить сохранённую комнату или разметить площадку.", SurfaceMenu);
                yield break;
            }
            yield return new WaitForSecondsRealtime(1f);
            yield return LoadRoom();
        }

        private string BlockedReason(int item)
        {
            if (_busy && _active && item != 9 && item != 10 && item != 47) return "Дождись завершения действия.";
            if (_active && item is 1 or 2 or 3 or 28 or 31 or 34 or 35 or 41) return "Сначала заверши бой.";
            if (item == 4 && _active && _turnTeam != 0) return "Инвентарь доступен в свой ход.";
            if (item == 35 && !LocalArenaStore.HasSaved && !_lanes.Any(l => l && SourceOf(l) == ArenaSource.Drawn)) return "Сначала сохрани свою арену.";
            if ((item == 15 || item == 52) && !_lanes.Any(IsSelected)) return "Сначала создай карту.";
            if (item == 14 && _arenaSource != ArenaSource.Drawn) return "Редактирование доступно для ручной карты.";
            if (item == 28 && !_lanes.Any(l => l && !IsSelected(l))) return "Других готовых карт пока нет.";
            if ((item == 46 || item == 49) && _arenaSource == ArenaSource.Side) return "Выбери другой боковой уровень.";
            return null;
        }

        private void ShowMenu(string message = null)
        {
            var icon = MenuIconNames[_menuPage[_menuIndex]];
            _menuIcon = RoomBattleArt.GetResourceSprite("MenuIcons/" + icon);
            var lines = _menuPage.Take(VisibleMenuCount()).Select((item, i) =>
            {
                var value = item switch
                {
                    4 => $": {(_active ? WeaponWithAmmo() : WeaponName(_weapon))}",
                    5 => $": {DifficultyNames[_difficulty]}",
                    6 => $": {TeamSizeLabel}",
                    7 => _showTrajectory ? ": вкл." : ": выкл.",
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
                    40 => $": {_sideIndex + 1}/10 · {SideNames[_sideIndex]}",
                    30 => $": {VirtualDimensions.x:0.0} × {VirtualDimensions.y:0.0} м",
                    50 => _menuPage == SideMenu ? $": {SideWidth(_sideIndex):0.0} м" : $": площадь ×{ArenaScale}",
                    _ => ""
                };
                var label = item == 9 && _menuPage == PauseMenu ? "Вернуться в бой" : MenuItems[item];
                if (item == 0 && _active) label = "Начать новый бой";
                if (item == 0 && !_active && !_lanes.Any(IsSelected)) label = "Быстрый бой";
                if (item == 48 && _arenaSource == ArenaSource.Side) label = "Сменить уровень";
                var adjustable = IsConfigurableMenuItem(item);
                var row = adjustable && i == _menuIndex ? $"{label}  ‹ {value.TrimStart(':',' ')} ›" : $"{label}{value}";
                if (BlockedReason(item) != null)
                    return $"<color=#96A3AA>{(i == _menuIndex ? "›  " : "")}{row}</color>";
                return i == _menuIndex ? $"<color=#F4DB86><b>›  {row}</b></color>" : $"<color=#E2EFF2>{row}</color>";
            });
            var title = _menuPage == AdvancedMenu ? "Дополнительные правила" : _menuPage == MapMenu ? "Готовые карты" :
                (_menuPage == EditMenu || _menuPage == DrawnEditMenu) ? "Изменить карту" : _menuPage == SideMenu ? "Боковые уровни" : _menuPage == RulesMenu ? "Правила матча" :
                _menuPage == HelpMenu ? "Как играть" : _menuPage == Results ? _summary : _menuPage == ArenaMenu ? "Подготовка боя" : _menuPage == SurfaceMenu ? "Выбор карты" :
                _menuPage == FightMenu ? "Настройки" : _menuPage == ControlsMenu ? "Управление" :
                _menuPage == VirtualMenu ? "Автоматическая VR-карта" : _menuPage == WeaponsMenu ? "Оружие и прицел" :
                (_menuPage == RoomFallbackMenu || _menuPage == QuestRoomMenu) ? "Комната и разметка" : _menuPage == PauseMenu ? "Пауза" : "WORMS ZM MR";
            var mapLanes = ArenaLanes;
            var state = "";
            if (_menuPage == MainMenu)
                state = mapLanes.Count == 0 ? $"Быстрый бой · {SideNames[_sideIndex]} · {SideWidth(_sideIndex):0.0} м" : ArenaName;
            if (_menuPage == ArenaMenu && mapLanes.Count > 0)
                state = $"{ArenaName} · {teamCount} × {(_preparedDeployment?.Count ?? 0)/teamCount} · {(_mixedReality ? "MR" : "VR")}";
            if (_menuPage == RoomFallbackMenu) state = "В шлеме сохранена одна комната";
            if (_menuPage == HelpMenu)
                state = "Левый стик — ход · A — прыжок\nПравый стик — прицел · правый хват — точно\nЛевый хват + правый стик ←→ — мощность\nRT — действие · B — сброс мощности\nB дважды — пропуск хода · Menu — пауза";
            var selected = _menuPage[_menuIndex];
            var action = BlockedReason(selected) ?? (selected is 30 or 40 or 50 ? "←/→ выбрать · A/RT создать" :
                selected is 7 or 11 or 19 or 24 ? "A/RT переключить" :
                IsConfigurableMenuItem(selected) ? "←/→ изменить" : "A/RT выбрать");
            var back = _menuPage == MainMenu ? "" : _menuPage == PauseMenu ? " · B продолжить" : " · B назад";
            var subtitle = string.IsNullOrEmpty(message) ? state : message;
            var hint = string.IsNullOrEmpty(subtitle) ? "" : $"\n<color=#A9CECA>{subtitle}</color>";
            SetStatus($"<color=#F4DB86><b>{title}</b></color>{hint}\n\n{string.Join("\n", lines)}\n\n<color=#A9CECA>{action}{back}</color>");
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
            var first = _manualContour && _manualPoints.Count > 0 ? _manualPoints[0] : _manualStart;
            if (OVRInput.Get(OVRInput.RawButton.LHandTrigger))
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
            var backdropShader = Shader.Find("Sprites/Default");
            if (backdropShader)
            {
                CreatePanelTexture();
                var backdrop = GameObject.CreatePrimitive(PrimitiveType.Quad);
                backdrop.name = "Status backdrop";
                var collider = backdrop.GetComponent<Collider>();
                if (collider) { collider.enabled = false; Destroy(collider); }
                _statusBackdrop = backdrop.transform;
                _statusBackdrop.SetParent(_status.transform, false);
                _statusBackdropMaterial = new Material(backdropShader)
                {
                    mainTexture = _panelTexture,
                    renderQueue = _statusRenderer.sharedMaterial.renderQueue - 1
                };
                backdrop.GetComponent<Renderer>().sharedMaterial = _statusBackdropMaterial;
                backdrop.SetActive(false);
                CreateWalkArrow(backdropShader);
            }
            _weaponIcon = RoomBattleArt.AddPackSprite(_status.transform, "weapons/bazooka", 0.055f);
            _weaponIcon.sprite = RoomBattleArt.GetResourceSprite("WeaponsPack/" + WeaponBalance.Get(_weapon).icon);
            _weaponIcon.transform.localPosition = new Vector3(0f, 0.095f, -0.002f);
            _weaponIcon.gameObject.SetActive(false);
            _menuLogo = RoomBattleArt.AddPackSprite(_status.transform, "characters/blue", 0.078f, 2);
            var customLogo = RoomBattleArt.GetResourceSprite("Branding/logo");
            if (customLogo) _menuLogo.sprite = customLogo;
            _menuLogo.gameObject.SetActive(false);
            CreateBattlePanels();
        }

        private void CreateBattlePanels()
        {
            _battleButtons = new GameObject("Battle HUD buttons").transform;
            _battleButtons.SetParent(_status.transform, false);
            _armoryButton = CreateBattleButton(-0.10f, "Оружие", "crosshair");
            _pauseButton = CreateBattleButton(0.10f, "Меню", "settings");
            _battleButtons.gameObject.SetActive(false);

            _weaponGrid = new GameObject("Weapon icon grid").transform;
            _weaponGrid.SetParent(_status.transform, false);
            _weaponGrid.localPosition = new Vector3(0f, -0.115f, -0.004f);
            _weaponTiles = new SpriteRenderer[_ammo.GetLength(1)];
            _stock = new TextMesh[_weaponTiles.Length];
            for (var i = 0; i < _weaponTiles.Length; i++)
            {
                var profile = WeaponBalance.Get((WeaponType)i);
                var tile = new GameObject(profile.name).AddComponent<SpriteRenderer>();
                tile.transform.SetParent(_weaponGrid, false);
                tile.transform.localPosition = new Vector3((i % WeaponGridColumns - 2) * WeaponTileSpacing,
                    -(i / WeaponGridColumns) * WeaponTileSpacing, 0f);
                tile.sprite = RoomBattleArt.GetResourceSprite("WeaponsPack/" + profile.icon) ??
                              RoomBattleArt.GetResourceSprite("MenuIcons/crosshair");
                tile.transform.localScale = Vector3.one * 0.051f;
                tile.sortingOrder = 3;
                _weaponTiles[i] = tile;
                var count = _stock[i] = new GameObject("Stock").AddComponent<TextMesh>();
                count.transform.SetParent(_weaponGrid, false);
                count.transform.localPosition = tile.transform.localPosition + new Vector3(0f, -0.032f, -0.006f);
                count.anchor = TextAnchor.MiddleCenter;
                count.fontSize = 42;
                count.characterSize = 0.0045f;
            }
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
            var bottom = new Color(0.04f, 0.085f, 0.11f, 0.97f);
            var top = new Color(0.11f, 0.25f, 0.26f, 0.98f);
            var edge = new Color(0.37f, 0.57f, 0.48f, 0.98f);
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

        private SpriteRenderer CreateBattleButton(float x, string label, string icon)
        {
            var plate = new GameObject(label + " — фон").AddComponent<SpriteRenderer>();
            plate.transform.SetParent(_battleButtons, false);
            plate.transform.localPosition = new Vector3(x, 0f, 0.002f);
            plate.transform.localScale = new Vector3(0.156f, 0.120f, 1f);
            plate.sprite = _panelSprite;
            plate.sortingOrder = 1;
            var button = new GameObject(label).AddComponent<SpriteRenderer>();
            button.transform.SetParent(_battleButtons, false);
            button.transform.localPosition = new Vector3(x - 0.052f, 0f, 0f);
            button.sprite = RoomBattleArt.GetResourceSprite("MenuIcons/" + icon);
            button.transform.localScale = Vector3.one * 0.026f;
            button.sortingOrder = 3;
            plate.transform.SetParent(button.transform, true);
            var text = new GameObject(label).AddComponent<TextMesh>();
            text.transform.SetParent(button.transform, false);
            text.transform.localPosition = new Vector3(0.82f, 0f, 0f);
            text.anchor = TextAnchor.MiddleLeft;
            text.fontSize = 42;
            text.characterSize = 0.17f;
            text.text = label;
            text.color = Color.white;
            return button;
        }

        private void SaveDrawnArena() =>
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
            if (OVRInput.GetDown(OVRInput.Button.Two)) { CancelSavedArenaPlacement(); return; }
            if (!OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger)) return;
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
            _arenaSource = source;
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
            foreach (var lane in _lanes)
                if (lane) lane.SetVirtualGround(!_mixedReality && IsSelected(lane));
            _roomCollision.SetEnabled(_arenaSource != ArenaSource.Virtual && _arenaSource != ArenaSource.Side);
            _roomCollision.SetVisible(!_mixedReality && _arenaSource == ArenaSource.Room);
        }

        private int _sideIndex, _builtSide;
        private static readonly string[] SideNames = {
            "Перевал", "Амфитеатр", "Две вершины", "Осколки", "Маяк",
            "Спуск", "Виадукт", "Кратер", "Гребень", "Сады в небе"
        };
        // Цифра задаёт ярус, дефис оставляет просвет, буквы обозначают подвесные площадки.
        private static readonly float[] SideWidths = { 4.6f,4.9f,4.8f,4.35f,4.5f,4.7f,5.1f,4.9f,4.65f,4.45f };
        private float SideWidth(int level) => SideWidths[level] * (0.8f + 0.1f*_scaleIndex);

        private void CreateSideArena()
        {
            if (_active) return;
            if (_fighters.Count > 0) ResetMatch();
            ClearPreparedArena();
            for (var i = _lanes.Count - 1; i >= 0; i--)
            {
                var old = _lanes[i];
                if (old && !old.SideView) continue;
                if (old) { old.gameObject.SetActive(false); Destroy(old.gameObject); }
                _lanes.RemoveAt(i);
            }
            _builtSide = _sideIndex;
            var head = _rig ? _rig.centerEyeAnchor : Camera.main?.transform;
            var view = head ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (view.sqrMagnitude < 0.1f) view = Vector3.forward;
            var axis = Vector3.Cross(Vector3.up, view);
            // Один общий участок позволяет переходить между нижним и верхним маршрутами.
            float span=SideWidth(_builtSide);
            var origin=(head ? head.position : Vector3.up*1.6f)+view*(span*0.55f)-Vector3.up*0.74f;
            var stage=BattleLane.Create(origin,axis,Vector3.up,span,"Side",0.18f,
                isManual:true,procedural:true,thickness:0.105f);
            stage.SideView=true;
            _lanes.Add(stage);
            SetArenaSource(ArenaSource.Side);
            OpenMenu(page: ArenaMenu);
            RegenerateArena();
        }

        private void CreateVirtualArena()
        {
            if (_active) { ShowMenu("Сначала заверши текущий бой."); return; }
            if (_fighters.Count > 0) ResetMatch();
            ClearPreparedArena();
            for (var i = _lanes.Count - 1; i >= 0; i--)
            {
                var lane = _lanes[i];
                if (lane && SourceOf(lane) != ArenaSource.Virtual) continue;
                if (lane) { lane.gameObject.SetActive(false); Destroy(lane.gameObject); }
                _lanes.RemoveAt(i);
            }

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
            RegenerateArena();
        }

        private void EnsurePassthrough()
        {
            if (_rig == null) return;
            var layer = FindFirstObjectByType<OVRPassthroughLayer>() ?? _rig.gameObject.AddComponent<OVRPassthroughLayer>();
            layer.overlayType = OVROverlay.OverlayType.Underlay;
            layer.hidden = !_mixedReality;
            foreach (var camera in _rig.GetComponentsInChildren<Camera>(true))
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = _mixedReality ? Color.clear : new Color(0.055f, 0.085f, 0.14f, 1f);
            }
        }

        private void UpdateStatusPose()
        {
            if (!_status) return;
            var bounds = _statusRenderer.localBounds;
            var fit = _menuOpen ? Mathf.Min(1f, 0.64f / Mathf.Max(0.01f,bounds.size.x + 0.15f),
                0.42f / Mathf.Max(0.01f,bounds.size.y + 0.12f)) : _weaponPicker ? 0.88f : 1f;
            _status.transform.localScale = Vector3.one * fit;
            var showLogo = _menuOpen && _menuPage == MainMenu && !_confirmMatchAction && _menuLogo.sprite;
            var logoSpace = showLogo ? 0.095f : 0f;
            var showGrid = _weaponPicker && !_menuOpen && !_sceneLoading && _active;
            if (_weaponGrid.gameObject.activeSelf != showGrid) _weaponGrid.gameObject.SetActive(showGrid);
            var showButtons = _active && !_menuOpen && !_manualSetup && !_sceneLoading && !_weaponPicker;
            if (_battleButtons.gameObject.activeSelf != showButtons) _battleButtons.gameObject.SetActive(showButtons);
            var canOpenArmory = showButtons && _turnTeam == 0 && !_busy && !_active.IsJumping;
            if (_armoryButton.gameObject.activeSelf != canOpenArmory) _armoryButton.gameObject.SetActive(canOpenArmory);
            if (showButtons) _battleButtons.localPosition = new Vector3(0f, bounds.min.y - 0.042f, -0.004f);
            if (_menuLogo.gameObject.activeSelf != showLogo) _menuLogo.gameObject.SetActive(showLogo);
            if (showLogo) _menuLogo.transform.localPosition = new Vector3(0f, bounds.max.y + 0.0475f, -0.002f);
            var showMenuIcon = _menuOpen && _menuIcon;
            var iconColumn = _weaponPicker || showMenuIcon ? 0.085f : 0f;
            if (_statusBackdrop)
            {
                var showBackdrop = _menuOpen || _manualSetup || _placingSavedArena || _sceneLoading || _weaponPicker;
                _statusBackdrop.gameObject.SetActive(showBackdrop);
                if (showBackdrop)
                {
                    var bottom = showGrid ? Mathf.Min(bounds.min.y, _weaponGrid.localPosition.y -
                        ((_weaponTiles.Length - 1) / WeaponGridColumns) * WeaponTileSpacing - 0.04f) : bounds.min.y;
                    var top = bounds.max.y + logoSpace;
                    _statusBackdrop.localPosition = new Vector3(bounds.center.x - iconColumn * 0.5f, (top + bottom) * 0.5f, 0.006f);
                    _statusBackdrop.localScale = new Vector3(Mathf.Max(bounds.size.x + 0.07f + iconColumn,
                        showGrid ? WeaponGridColumns * WeaponTileSpacing + 0.035f : 0f), top - bottom + 0.045f, 1f);
                }
            }
            var showWeapon = _active && _turnTeam == 0 && !_menuOpen && !_sceneLoading && !_manualSetup && !_busy;
            if (_trajectory) _trajectory.enabled = showWeapon && PreviewVisible && !_active.IsJumping &&
                !_weaponPicker && _trajectory.positionCount > 1;
            if (_blastPreview && (!showWeapon || !PreviewVisible || _active.IsJumping || _weaponPicker)) _blastPreview.enabled = false;
            var showIcon = showMenuIcon || (showWeapon);
            var iconWeapon = _weaponPicker ? _pendingWeapon : _weapon;
            if (_weaponIcon.gameObject.activeSelf != showIcon) _weaponIcon.gameObject.SetActive(showIcon);
            if (showIcon)
            {
                _weaponIcon.color = showMenuIcon ? new Color(0.47f, 0.94f, 1f) : Color.white;
                if (showMenuIcon) _weaponIcon.sprite = _menuIcon;
                else if (_displayedWeapon != iconWeapon || _weaponIcon.sprite == _menuIcon)
                {
                    _displayedWeapon = iconWeapon;
                    _weaponIcon.sprite = RoomBattleArt.GetResourceSprite("WeaponsPack/" + WeaponBalance.Get(iconWeapon).icon);
                }
                if (_weaponIcon.sprite)
                {
                    var size = _weaponIcon.sprite.bounds.size;
                    _weaponIcon.transform.localScale = Vector3.one * (0.055f / Mathf.Max(size.x, size.y));
                }
                _weaponIcon.transform.localPosition = _weaponPicker || showMenuIcon
                    ? new Vector3(bounds.min.x - iconColumn * 0.5f, bounds.center.y, -0.002f)
                    : new Vector3(0f, bounds.max.y + 0.04f, -0.002f);
            }
            var head = _rig ? _rig.centerEyeAnchor : Camera.main?.transform;
            if (!head) return;
            _status.transform.position = head.position + head.forward * 0.80f +
                                         head.up * (_menuOpen ? 0f : _manualSetup ? 0.23f : 0.14f);
            _status.transform.rotation = Quaternion.LookRotation(_status.transform.position - head.position, Vector3.up);
        }

        private void RefreshStatus()
        {
            if (!_active) return;
            var right = _rig && _rig.centerEyeAnchor ? _rig.centerEyeAnchor.right : Vector3.right;
            var forward = Vector3.Cross(right, Vector3.up).normalized;
            var lateral = Vector3.Dot(_wind, right);
            var depth = Vector3.Dot(_wind, forward);
            var direction = Mathf.Abs(lateral) > Mathf.Abs(depth)
                ? (lateral > 0f ? "вправо" : "влево")
                : (depth > 0f ? "вперёд" : "назад");
            var windLabel = _wind.magnitude < 0.05f ? "штиль" : $"{direction} {_wind.magnitude:0.0} м/с²";
            var profile = WeaponBalance.Get(_weapon);
            var power = Mathf.RoundToInt(Mathf.InverseLerp(profile.minSpeed, profile.maxSpeed, CurrentShotSpeed()) * 100f);
            Array.Clear(_alive, 0, _alive.Length);
            foreach (var f in _fighters) if (f && f.Health > 0) _alive[f.Team]++;
            var teamStatus = $"Синие {_alive[0]} · Красные {_alive[1]}";
            for (var i = 2; i < teamCount; i++) teamStatus += $" · {Teams[i]} {_alive[i]}";
            var left = Mathf.Max(0, Mathf.CeilToInt(matchSeconds - _elapsed));
            var clock = _sudden ? "Внезапная смерть" : (left <= 30 ? "До внезапной смерти " : "") + Clock(left);
            var info = _turnTeam != 0 ? "Бот выбирает действие" : WeaponWithAmmo() +
                (profile.placed ? $" · {profile.fuse:0.#} с" : (_fineAim ? $" · {_aimAngle:0.0}°" : $" · {_aimAngle:0}°") + (profile.hitscan ? "" : $" · {power}%"));
            if (_turnTeam == 0)
            {
                if (_aimBlocked) info += " · Препятствие";
                else if (_chargeStartedAt >= 0f) info += " · Отпусти RT";
                else if (_manualPower && !_pressToFire) info += " · RT выстрел · B заряд";
                else if (_fineAim) info += " · Точно";
            }
            SetStatus($"{_active.DisplayName} · {Mathf.CeilToInt(_turnRemaining)} с   |   {clock}\n" +
                $"{teamStatus}   |   Ветер {windLabel}\n{info}", false);
        }

        private void SetStatus(string value, bool log = true)
        {
            if (value == _lastStatus) return;
            _lastStatus = value;
            if (_status) _status.text = value;
            if (log) Debug.Log($"ROOM_BATTLE: {value.Replace('\n', ' ')}");
        }
    }
}
