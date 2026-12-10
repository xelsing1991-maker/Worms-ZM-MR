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
    public sealed class RoomBattleGame : MonoBehaviour
    {
        private const string SpatialPermission = "com.oculus.permission.USE_SCENE";
        private readonly List<BattleLane> _lanes = new();
        private readonly ArenaCover _cover = new();
        private readonly ArenaSupplies _supplies = new();
        private readonly RoomCollision _roomCollision = new();
        private readonly List<BattleFighter> _fighters = new();
        private static readonly string[] MenuItems = { "Начать бой", "Загрузить комнату", "Пересканировать комнату", "Нарисовать площадку", "Оружие", "Сложность ботов", "Бойцов в команде", "Траектория", "Таймер гранаты", "Назад", "Завершить бой", "Случайная расстановка", "Настройки боя", "Площадки", "Изменить ручную площадку", "Генерация арены", "Построить поверхности из скана", "Перегенерировать объекты", "Перемешать бойцов", "Режим игры", "Создать виртуальную арену" };
        private static readonly int[] MainMenu = { 0, 13, 19, 12, 10, 9 };
        private static readonly int[] SurfaceMenu = { 1, 20, 3, 14, 2, 15, 9 };
        private static readonly int[] ArenaMenu = { 16, 17, 18, 6, 0, 9 };
        private static readonly int[] FightMenu = { 5, 6, 11, 4, 7, 8, 9 };
        private static readonly string[] MenuIconNames = { "play", "scan-line", "scan", "pencil-ruler", "crosshair",
            "bot", "users", "route", "timer", "arrow-left", "square", "shuffle", "settings", "layers", "move",
            "layers", "scan-line", "shuffle", "users", "layers", "layers" };
        private int[] _menuPage = MainMenu;
        private int _mainMenuIndex;
        private const string RandomDeploymentKey = "RoomBattle.RandomDeployment";
        private bool _randomDeployment;
        private bool _menuHorizontalLatched, _weaponPicker;
        private WeaponType _pendingWeapon;
        private int _fighterPickerSlot = -1;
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
        private const string TeamSizeKey = "RoomBattle.TeamSize";
        private int _teamSize;
        private const int MaxTeamSize = 6;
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
        private SpriteRenderer _armoryButton;
        private SpriteRenderer _pauseButton;
        private SpriteRenderer _panelPointer;
        private const float WeaponTileSpacing = 0.085f;
        private const int WeaponGridColumns = 5;
        private Sprite _menuIcon;
        private WeaponType _displayedWeapon;
        private const string MixedRealityKey = "RoomBattle.MixedReality";
        private bool _mixedReality;
        private BattleLane _virtualArena;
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
        private float _aimAngle = 45f, _shotSpeed = 1.8f;
        private const float FullChargeSeconds = 1.35f;
        private float _chargeStartedAt = -1f;
        private float _nextCombatHudUpdate;
        private readonly float[] _savedShotSpeeds = new float[Enum.GetValues(typeof(WeaponType)).Length];
        private Vector3 _aimHeading;
        private WeaponType _weapon;
        private const float TurnDuration = 45f;
        private readonly int[] _lastTeamSlot = { -1, -1 };
        private float _turnRemaining;
        private int _turnTeam;
        private bool _canSelectFighter;
        private readonly BotShotPlanner _bot = new();
        private Vector3 _wind;
        private float _hapticEndsAt;
        private readonly int[,] _ammo = new int[2, Enum.GetValues(typeof(WeaponType)).Length];
        private readonly int[] _teamTurns = new int[2];
        private bool _botTriedRelocation;
        private Vector3? _botWalkTarget;
        private bool _botPlannedWalk;
        private string _lastStatus;

        private IEnumerator Start()
        {
            _randomDeployment = PlayerPrefs.GetInt(RandomDeploymentKey, 1) != 0;
            var manager = FindFirstObjectByType<OVRManager>();
            if (manager) manager.shouldBoundaryVisibilityBeSuppressed = false;
            _grenadeFuse = Mathf.Clamp(PlayerPrefs.GetInt(GrenadeFuseKey,
                Mathf.RoundToInt(WeaponBalance.Get(WeaponType.Grenade).fuse)), 1, 5);
            _showTrajectory = PlayerPrefs.GetInt(TrajectoryKey, 0) != 0;
            _difficulty = Mathf.Clamp(PlayerPrefs.GetInt(DifficultyKey, 1), 0, DifficultyNames.Length - 1);
            _teamSize = Mathf.Clamp(PlayerPrefs.GetInt(TeamSizeKey, 4), 1, MaxTeamSize);
            _rig = FindFirstObjectByType<OVRCameraRig>();
            _mixedReality = PlayerPrefs.GetInt(MixedRealityKey, 1) != 0;
            EnsurePassthrough();
            CreateStatusPanel();
            CreateAimMarker();
            if (_mixedReality) yield return LoadRoom();
            else
            {
                yield return WaitForRoomFocus();
                if (!HasRoomFocus())
                {
                    OpenMenu("Вернись в VR-сессию и выбери «Создать виртуальную арену».", SurfaceMenu);
                    yield break;
                }
                yield return null;
                CreateVirtualArena();
            }
        }

        private System.Threading.Tasks.Task<MRUK.LoadDeviceResult> _roomQuery;

        private IEnumerator LoadRoom(bool forGeneration = false)
        {
            if (_sceneLoading) yield break;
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
                OpenMenu("Нет доступа к пространственным данным Quest.", SurfaceMenu);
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
                    nameof(MRUK.LoadDeviceResult.NoRoomsFound) => "Сохранённых комнат нет. Выбери «Пересканировать комнату».",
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
            var localizationDeadline = Time.realtimeSinceStartup + 2f;
            var room = ResolveRoomAtHeadset(allowFallback: false);
            while (!room && _mruk.Rooms.Count > 0 && HasRoomFocus() &&
                   Time.realtimeSinceStartup < localizationDeadline)
            {
                yield return new WaitForSecondsRealtime(0.1f);
                room = ResolveRoomAtHeadset(allowFallback: false);
            }
            if (!HasRoomFocus()) { CancelRoomLoadWithoutFocus(); yield break; }
            if (!room) room = ResolveRoomAtHeadset(allowFallback: true);
            var scannedLanes = room ? BuildLanes(room) : new List<BattleLane>();
            var colliderCount = scannedLanes.Count > 0 ? _roomCollision.Rebuild(room, scannedLanes.All(lane => lane.MeshSupport)) : 0;
            _sceneLoading = false;
            if (scannedLanes.Count > 0)
            {
                ClearScannedLanes();
                _lanes.AddRange(scannedLanes);
            }
            else
            {
                _lanes.RemoveAll(lane => !lane);
                Debug.LogWarning($"ROOM_BATTLE_SCENE_NO_SURFACES rooms={_mruk.Rooms.Count} retained={_lanes.Count}");
                OpenRoomLoadFailure(!room ? "Скан загружен. Встань внутри сохранённой комнаты и повтори загрузку." :
                    "Скан загружен. Подходящих игровых поверхностей нет.", !room ? 1 : 3);
                yield break;
            }
            Debug.Log($"ROOM_BATTLE_SCENE_LOADED rooms={_mruk.Rooms.Count} scannedLanes={scannedLanes.Count} lanes={_lanes.Count} colliders={colliderCount}");
            ResetMatch();
            if (forGeneration)
            {
                _menuOpen = true;
                SetMenuPage(ArenaMenu);
                RegenerateArena();
            }
            else
            {
                OpenMenu("Арена готова. Выбери «Начать бой».");
                RegenerateArena();
            }
            ApplyEnvironmentMode();
        }

        private MRUKRoom ResolveRoomAtHeadset(bool allowFallback)
        {
            var reported = _mruk.GetCurrentRoom();
            var head = _rig ? _rig.centerEyeAnchor : Camera.main?.transform;
            if (head)
            {
                if (reported && reported.IsPositionInRoom(head.position, false)) return reported;
                foreach (var candidate in _mruk.Rooms)
                    if (candidate && candidate.IsPositionInRoom(head.position, false)) return candidate;
            }
            if (!allowFallback) return null;
            var fallback = reported;
            if (!fallback && _mruk.Rooms.Count == 1)
                fallback = _mruk.Rooms[0];
            Debug.LogWarning($"ROOM_BATTLE_SCENE_ROOM: headset not matched to an outline; candidates={_mruk.Rooms.Count} fallback={(fallback ? fallback.name : "none")}");
            return fallback;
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
                OpenMenu(message, SurfaceMenu, Array.IndexOf(SurfaceMenu, surfaceAction));
                return;
            }
            var canResume = _active && _active.Lane;
            OpenMenu($"{message}\nПрежняя арена доступна: {_lanes.Count} площадок.",
                MainMenu, Array.IndexOf(MainMenu, canResume ? 9 : 0));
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
            if (!_menuOpen && !_sceneLoading) _supplies.Tick(Time.deltaTime);
            if (_sceneLoading) return;
            if (OVRInput.GetDown(OVRInput.Button.Start))
            {
                if (_manualSetup) ExitManualSetup();
                else if (_menuOpen && _active && _manualSurfaceSelection < 0) ResumeFight();
                else if (_menuOpen) CloseMenu();
                else OpenMenu();
                return;
            }
            if (_menuOpen) { UpdateMenu(); return; }
            if (_manualSetup) { UpdateManualSetup(); return; }
            if (_battleButtons.gameObject.activeSelf && UpdateBattleButtons()) return;
            if (_busy) return;
            if (ActiveFighterLostSurface())
            {
                OpenRoomLoadFailure("Quest больше не видит площадку активного бойца.", 1);
                return;
            }
            if (!_active) return;
            if (!_active.IsJumping)
                _ammo[_turnTeam, (int)WeaponType.HeavyRocket] += _supplies.Collect(_active);
            _turnRemaining = Mathf.Max(0f, _turnRemaining - Time.unscaledDeltaTime);
            if (_turnRemaining <= 0f)
            {
                AdvanceTurn();
                return;
            }
            if (_turnTeam == 1)
            {
                if (_active.IsJumping) return;
                if (_difficulty >= 1 && _active.Health <= 75 && _turnRemaining > 8f &&
                    _supplies.TryFindMedicalOffset(_active, 0.45f, out var medicalOffset))
                {
                    var step = Vector2.ClampMagnitude(medicalOffset, Time.deltaTime * 0.22f);
                    if (_active.Move(step.x, step.y))
                    {
                        _bot.Reset(_difficulty);
                        return;
                    }
                }
                if (WalkBotToPosition()) return;
                if (_bot.Step(_active, _fighters, _wind, HasAmmo(_turnTeam, WeaponType.HeavyRocket)) &&
                    _turnRemaining <= TurnDuration - 0.8f)
                {
                    if (!_bot.HasShot)
                    {
                        if (!_botTriedRelocation && _turnRemaining > 4f && TryRelocateBot())
                        {
                            _bot.Reset(_difficulty);
                            return;
                        }
                        AdvanceTurn();
                        return;
                    }
                    var angleError = _difficulty == 0 ? 7f : _difficulty == 1 ? 2f : 0.5f;
                    var angle = Mathf.Clamp(_bot.Angle + UnityEngine.Random.Range(-angleError, angleError),
                        BotShotPlanner.MinAngle, BotShotPlanner.MaxAngle);
                    Fire(_bot.Weapon, angle, _bot.Speed);
                }
                return;
            }
            var movement = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick);
            if (movement.sqrMagnitude < 0.0225f) movement = Vector2.zero;
            if (_fighterPickerSlot >= 0)
            {
                UpdateFighterPicker();
                return;
            }
            if (_weaponPicker) { UpdateWeaponPicker(); return; }
            if (_active.IsJumping) return;
            if (_chargeStartedAt >= 0f && !OVRInput.IsControllerConnected(OVRInput.Controller.RTouch))
                _chargeStartedAt = -1f;
            if (_chargeStartedAt < 0f && _canSelectFighter && OVRInput.GetDown(OVRInput.RawButton.RHandTrigger))
            {
                OpenFighterPicker();
                return;
            }
            movement = MovementRelativeToView(movement);
            if (_chargeStartedAt >= 0f)
            {
                _walkVelocity = Vector2.zero;
            }
            else if (OVRInput.GetDown(OVRInput.Button.One))
            {
                _walkVelocity = Vector2.zero;
                if (_active.Jump(movement, _lanes))
                {
                    _canSelectFighter = false;
                    _aimMarker.gameObject.SetActive(false);
                    return;
                }
            }
            else if (WalkPlayer(movement)) _canSelectFighter = false;
            var aim = OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick);
            var aimProfile = WeaponBalance.Get(_weapon);
            var adjustingPower = OVRInput.Get(OVRInput.RawButton.LHandTrigger);
            var usesPower = !aimProfile.hitscan && !aimProfile.placed;
            if (usesPower) _shotSpeed = Mathf.Clamp(_shotSpeed, aimProfile.minSpeed, aimProfile.maxSpeed);
            if (!aimProfile.placed && !adjustingPower && Mathf.Abs(aim.y) > 0.15f)
                _aimAngle = Mathf.Clamp(_aimAngle + aim.y * 65f * Time.deltaTime, -70f, 82f);
            if (Mathf.Abs(aim.x) > 0.15f)
            {
                if (adjustingPower)
                {
                    if (usesPower)
                        _shotSpeed = Mathf.Clamp(_shotSpeed + aim.x * 1.5f * Time.deltaTime, aimProfile.minSpeed, aimProfile.maxSpeed);
                }
                else
                    _aimHeading = Quaternion.AngleAxis(aim.x * 105f * Time.deltaTime, _active.Lane.Normal) * PlayerAimHeading();
            }
            if (OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger))
            {
                if (!usesPower || adjustingPower)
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
            UpdateAimMarker();
            if (Time.unscaledTime >= _nextCombatHudUpdate)
            {
                _nextCombatHudUpdate = Time.unscaledTime + 0.08f;
                RefreshStatus();
            }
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
            var target = Vector2.ClampMagnitude(input, 1f) * 0.22f;
            _walkVelocity = Vector2.MoveTowards(_walkVelocity, target, (input == Vector2.zero ? 2.2f : 1.5f) * dt);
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
                        if (forward == 0 && side == 0) continue;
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
            if (!_botWalkTarget.HasValue || _turnRemaining < 5f) return false;
            var remaining = _botWalkTarget.Value - origin;
            var step = Vector3.ClampMagnitude(remaining, Time.deltaTime * 0.22f);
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
                   (_active.Jump(direction, _lanes) || _active.Jump(-direction, _lanes));
        }

        private List<BattleLane> BuildLanes(MRUKRoom room)
        {
            var lanes = new List<BattleLane>();
            foreach (var anchor in room.Anchors)
            {
                if (!RoomSurface.TryGet(anchor, out var rect, out var depth, out var isPlane)) continue;
                var normal = anchor.transform.forward;
                var size = rect.size;
                var tangent = size.x >= size.y ? anchor.transform.right : anchor.transform.up;
                var center = anchor.transform.TransformPoint(new Vector3(rect.center.x, rect.center.y, depth));
                var length = Mathf.Max(size.x, size.y);
                var outline = new List<Vector3>();
                if (isPlane && anchor.PlaneBoundary2D?.Count >= 3)
                {
                    var boundary = RoomSurface.ReadPlaneBoundary(anchor, out _);
                    if (boundary == null) continue;
                    foreach (var point in boundary)
                        outline.Add(anchor.transform.TransformPoint(new Vector3(point.x, point.y, depth)));
                }
                else
                {
                    outline.Add(anchor.transform.TransformPoint(new Vector3(rect.xMin, rect.yMin, depth)));
                    outline.Add(anchor.transform.TransformPoint(new Vector3(rect.xMax, rect.yMin, depth)));
                    outline.Add(anchor.transform.TransformPoint(new Vector3(rect.xMax, rect.yMax, depth)));
                    outline.Add(anchor.transform.TransformPoint(new Vector3(rect.xMin, rect.yMax, depth)));
                }
                var lane = BattleLane.Create(center, tangent, normal,
                    length, anchor.Label.ToString(), Mathf.Min(size.x, size.y), outline);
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
            foreach (var lane in _lanes) if (lane) lane.ShowPreview(true);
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
            ApplyEnvironmentMode();
            if (goToBattleMenu)
            {
                OpenMenu("Площадки готовы. Выбери «Начать бой».");
                if (!_active) RegenerateArena();
            }
            else OpenMenu(added > 0 ? $"Добавлено площадок: {added}." : "Новых площадок нет.", SurfaceMenu, 1);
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
            if (random || _lanes.Any(lane => lane && lane.IsManual))
                return ArenaDeployment.FindRandomPositions(_lanes, _teamSize * 2);
            var pairs = ArenaDeployment.FindPairs(_lanes, _teamSize);
            if (pairs.Count < _teamSize)
            {
                var distributed = ArenaDeployment.FindRandomPositions(_lanes, _teamSize * 2);
                if (distributed.Count > pairs.Count * 2) return distributed;
            }
            return ArenaDeployment.Scatter(pairs).Select(point => (point.Lane, point.Offset, Lateral: 0f)).ToList();
        }

        private void GenerateScannedArena()
        {
            if (_active) { ShowMenu("Сначала заверши текущий бой."); return; }
            var room = _mruk ? ResolveRoomAtHeadset(allowFallback: true) : null;
            if (!room)
            {
                _menuOpen = false;
                StartCoroutine(LoadRoom(forGeneration: true));
                return;
            }
            var lanes = BuildLanes(room);
            if (lanes.Count == 0) { ShowMenu("В скане нет пригодных горизонтальных площадок."); return; }
            ResetMatch();
            ClearScannedLanes();
            _roomCollision.Rebuild(room, lanes.All(lane => lane.MeshSupport));
            _lanes.AddRange(lanes);
            RegenerateArena();
        }

        private void RegenerateArena()
        {
            if (_active) { ShowMenu("Сначала заверши текущий бой."); return; }
            if (!_lanes.Any(lane => lane))
            {
                ShowMenu("Сначала начерти площадку или загрузи комнату.");
                return;
            }
            if (_fighters.Count > 0) ResetMatch();
            _cover.Clear();
            _supplies.Clear();
            _lanes.RemoveAll(lane => !lane);
            if (_preparedDeployment == null || _preparedDeployment.Count == 0 ||
                !ArenaDeployment.CanUsePrepared(_preparedDeployment))
            {
                _preparedDeployment = FindDeployment(random: true);
                RebuildDeploymentMarkers();
            }
            var reserved = _preparedDeployment.Select(point =>
                point.Lane.SurfacePoint(point.Offset, point.Lateral, BattleFighter.StandingHeight)).ToArray();
            _cover.Populate(_lanes, reserved);
            _supplies.Populate(_lanes, animateDrop: false, reserved: reserved);
            LogDeployment("prepared", _preparedDeployment);
            ApplyEnvironmentMode();
            ShowMenu($"Объектов: {_cover.Count} · вариантов: {ArenaObjectCatalog.Entries.Length}.");
        }

        private void ReshuffleArenaFighters()
        {
            if (_active) { ShowMenu("Сначала заверши текущий бой."); return; }
            if (_preparedDeployment == null) { RegenerateArena(); return; }
            var positions = ArenaDeployment.FindRandomPositions(_lanes, _teamSize * 2, _supplies.IsNearPickup);
            if (positions.Count < _preparedDeployment.Count)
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
            Debug.Log($"ROOM_BATTLE_ARENA {stage} requested={_teamSize * 2} assigned={positions.Count} surfaces={string.Join(",", used)}");
        }

        private void RebuildDeploymentMarkers()
        {
            ClearDeploymentMarkers();
            for (var i = 0; i < _preparedDeployment.Count; i++)
            {
                var point = _preparedDeployment[i];
                var marker = RoomBattleArt.AddBillboard(point.Lane.transform.parent,
                    RoomBattleArt.Icon.Crosshair, 0.06f, 14);
                marker.transform.SetPositionAndRotation(point.Lane.SurfacePoint(point.Offset, point.Lateral, 0.012f),
                    Quaternion.LookRotation(-point.Lane.Normal, point.Lane.Tangent));
                marker.color = i % 2 == 0 ? new Color(0.24f, 0.72f, 1f) : new Color(1f, 0.32f, 0.25f);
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
                if (marker) marker.SetActive(_menuOpen && _menuPage == ArenaMenu);
        }

        private void RestartGame()
        {
            _lanes.RemoveAll(lane => !lane);
            if (_preparedDeployment != null && !ArenaDeployment.CanUsePrepared(_preparedDeployment))
            {
                ClearPreparedArena();
                OpenMenu("Расстановка больше не подходит. Перегенерируй арену.",
                    ArenaMenu, Array.IndexOf(ArenaMenu, 17));
                return;
            }
            var prepared = _preparedDeployment != null;
            var positions = _preparedDeployment;
            if (!prepared)
            {
                _cover.SetCollisionEnabled(false);
                try { positions = FindDeployment(_randomDeployment); }
                finally { _cover.SetCollisionEnabled(true); }
            }
            var capacity = positions.Count / 2;
            if (capacity < _teamSize)
            {
                if (capacity == 0 || _confirmedCapacity != capacity)
                {
                    OpenMenu(capacity == 0
                        ? "Нет свободных точек для двух бойцов. Добавь площадку."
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
            if (!prepared)
            {
                _cover.Clear();
                _supplies.Clear();
            }
            BattleProjectile.CancelAll();
            foreach (var fighter in _fighters)
                if (fighter) { fighter.gameObject.SetActive(false); Destroy(fighter.gameObject); }
            _fighters.Clear(); _active = null; _busy = false;
            if (_lanes.Count == 0) { OpenMenu("Сначала загрузите комнату или создайте поверхность"); return; }
            foreach (var lane in _lanes)
            {
                lane.ShowPreview(false);
                lane.ResetGroundDamage();
                lane.ShowManualGround(true);
            }
            for (var i = 0; i < positions.Count; i++)
            {
                var (lane, offset, lateral) = positions[i];
                var team = i % 2;
                var name = team == 0 ? "Синий" : "Красный";
                var color = team == 0 ? new Color(0.15f, 0.55f, 1f) : new Color(1f, 0.25f, 0.18f);
                var fighter = BattleFighter.Create(lane, offset, team, color, $"{name} {i / 2 + 1}", lateral);
                fighter.FatalLanding += OnFatalLanding;
                _fighters.Add(fighter);
            }
            _lastTeamSlot[0] = _lastTeamSlot[1] = -1;
            Array.Clear(_teamTurns, 0, _teamTurns.Length);
            for (var team = 0; team < 2; team++)
            {
                for (var slot = 0; slot < _ammo.GetLength(1); slot++)
                    _ammo[team, slot] = WeaponBalance.Get((WeaponType)slot).ammo;
            }
            if (!prepared)
            {
                var reserved = positions.Select(point =>
                    point.Lane.SurfacePoint(point.Offset, point.Lateral, BattleFighter.StandingHeight)).ToArray();
                _cover.Populate(_lanes, reserved);
                _supplies.Populate(_lanes, reserved: reserved);
            }
            LogDeployment("started", positions);
            BeginTurn(0);
        }

        private float GetWeaponFuse(WeaponType weapon) =>
            weapon == WeaponType.Grenade ? _grenadeFuse : WeaponBalance.Get(weapon).fuse;

        private void Fire(WeaponType weapon, float angle, float speed)
        {
            if (_active.IsJumping) return;
            var profile = WeaponBalance.Get(weapon);
            var unlockTurn = profile.unlockTurn;
            if (_teamTurns[_turnTeam] < unlockTurn)
            {
                if (_turnTeam == 0) OpenWeaponPicker();
                return;
            }
            if (!HasAmmo(_turnTeam, weapon)) return;
            var r = angle * Mathf.Deg2Rad;
            var heading = _turnTeam == 0 ? PlayerAimHeading() : _bot.Heading;
            var direction = (heading * Mathf.Cos(r) + _active.Lane.Normal * Mathf.Sin(r)).normalized;
            var origin = _turnTeam == 0 ? PlayerAimOrigin(heading) : _active.MuzzleInDirection(heading);
            if (profile.placed && !TryFindPlacement(heading, profile.collisionRadius, out origin))
            {
                if (_turnTeam == 0) SetStatus("Выбери свободную поверхность перед бойцом");
                return;
            }
            if (!profile.placed && !ShotCollision.IsMuzzleClear(_active, origin, profile.collisionRadius, _aimHits))
            {
                if (_turnTeam == 0) SetStatus("Ствол перекрыт. Отойди от препятствия.");
                else AdvanceTurn();
                return;
            }
            if (profile.ammo >= 0) _ammo[_turnTeam, (int)weapon]--;
            _canSelectFighter = false;
            _walkVelocity = Vector2.zero;
            _active.PlayAttack(heading, !profile.placed);
            _busy = true;
            if (profile.hitscan)
            {
                BattleAudio.Launch(origin, weapon);
                ShotFlash.Show(RoomBattleArt.GetResourceSprite("WeaponsPack/effects/flash"),
                    origin, 0.075f, 0.08f);
                if (_turnTeam == 0) PulseController(0.85f, 0.34f, 0.06f);
                var damageByFighter = new Dictionary<BattleFighter, int>();
                var aimRotation = Quaternion.LookRotation(direction, _active.Lane.Normal);
                var impactCount = 0;
                for (var round = 0; round < Mathf.Max(1, profile.rounds); round++)
                {
                    var spread = UnityEngine.Random.insideUnitCircle * profile.spread;
                    var shot = aimRotation * Quaternion.Euler(spread.y, spread.x, 0f) * Vector3.forward;
                    if (!ShotCollision.TryFindContact(origin, shot * profile.range, 0f,
                            _active.transform, _aimHits, out var hit)) continue;
                    var fighter = hit.collider.GetComponentInParent<BattleFighter>();
                    if (fighter)
                    {
                        damageByFighter.TryGetValue(fighter, out var damage);
                        damageByFighter[fighter] = damage + profile.damage;
                    }
                    if (impactCount >= 3) continue;
                    impactCount++;
                    ShotFlash.Show("effects/impact", hit.point + hit.normal * 0.005f, 0.09f, 0.18f);
                }
                foreach (var result in damageByFighter)
                {
                    result.Key.Damage(result.Value);
                    result.Key.ApplySlow(profile.slowFactor, profile.slowTurns);
                }
                AdvanceTurn();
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
                AdvanceTurn();
                return;
            }
            var remaining = profile.fragments;
            var fragments = new Collider[remaining];
            var accumulated = new Dictionary<BattleFighter, int>();
            var fragmentType = weapon == WeaponType.ClusterGrenade ? WeaponType.Grenade : WeaponType.Banana;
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
                    if (--remaining == 0) AdvanceTurn();
                });
                for (var j = 0; j < i; j++) Physics.IgnoreCollision(fragments[i], fragments[j]);
            }
            ApplyWeaponBlast(point, profile.radius, profile.damage, accumulated, profile.damageCap);
        }

        private void ApplyWeaponBlast(Vector3 point, float radius, float damage,
            Dictionary<BattleFighter, int> accumulated = null, int cap = 0)
        {
            var pushed = new List<(BattleFighter Fighter, int Damage)>(_fighters.Count);
            foreach (var fighter in _fighters)
            {
                if (!fighter || fighter.Health <= 0) continue;
                var amount = ShotCollision.BlastDamage(point, radius, damage, fighter, _aimHits);
                if (amount == 0) continue;
                if (accumulated != null && cap > 0)
                {
                    accumulated.TryGetValue(fighter, out var previous);
                    amount = Mathf.Min(amount, cap - previous);
                    accumulated[fighter] = previous + amount;
                }
                fighter.Damage(amount);
                if (amount > 0 && fighter.Health > 0) pushed.Add((fighter, amount));
            }
            _cover.ApplyBlast(point, radius, damage);
            foreach (var lane in _lanes)
                if (lane) lane.MarkGroundBlast(point, radius);
            foreach (var (fighter, amount) in pushed)
            {
                Physics.SyncTransforms();
                fighter.PushFromBlast(point, amount);
            }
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

        private void OnDisable() => StopHaptics();
        private void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            _chargeStartedAt = -1f;
            _walkVelocity = Vector2.zero;
            StopHaptics();
        }

        private void OnFatalLanding(BattleFighter fighter)
        {
            if (fighter == _active && !_busy) AdvanceTurn();
        }

        private void AdvanceTurn()
        {
            if (_active) _active.EndCombatTurn();
            var nextTeam = 1 - _turnTeam;
            var next = FindNextFighter(nextTeam);
            var current = FindNextFighter(_turnTeam);
            if (next >= 0 && current >= 0)
            {
                BeginTurn(next);
                return;
            }
            _active = null;
            _busy = false;
            _aimMarker.gameObject.SetActive(false);
            var winner = next >= 0 ? nextTeam : _turnTeam;
            OpenMenu(next < 0 && current < 0 ? "Ничья" :
                $"Победили {(winner == 0 ? "синие" : "красные")}");
        }

        private int FindNextFighter(int team)
        {
            for (var offset = 1; offset <= _fighters.Count; offset++)
            {
                var slot = (_lastTeamSlot[team] + offset) % _fighters.Count;
                var fighter = _fighters[slot];
                if (fighter && fighter.Health > 0 && fighter.Team == team) return slot;
            }
            return -1;
        }

        private void BeginTurn(int slot)
        {
            _chargeStartedAt = -1f;
            _weaponPicker = false;
            _fighterPickerSlot = -1;
            _walkVelocity = Vector2.zero;
            _active = _fighters[slot];
            _active.StartCombatTurn();
            _aimHeading = _active.Facing;
            _turnTeam = _active.Team;
            _teamTurns[_turnTeam]++;
            _canSelectFighter = _turnTeam == 0;
            _lastTeamSlot[_turnTeam] = slot;
            _turnRemaining = TurnDuration;
            var wind = UnityEngine.Random.insideUnitCircle * 0.8f;
            _wind = new Vector3(wind.x, 0f, wind.y);
            _bot.Reset(_difficulty);
            _botTriedRelocation = false;
            _botPlannedWalk = false;
            _botWalkTarget = null;
            _busy = false;
            foreach (var item in _fighters)
                if (item && item.Health > 0) item.SetActive(item == _active);
            if (_turnTeam == 0 && !CanEquip(_weapon)) EquipWeapon(WeaponType.Rocket);
            if (_menuOpen) return;
            if (_turnTeam == 1)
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

        private void OpenFighterPicker()
        {
            _fighterPickerSlot = _fighters.IndexOf(_active);
            if (TryGetControllerTip(out var origin) && TryGetRightControllerRotation(out var rotation) &&
                Physics.Raycast(origin, rotation * Vector3.forward, out var hit, 5f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
            {
                var pointed = hit.collider.GetComponentInParent<BattleFighter>();
                if (pointed && pointed.Team == 0 && pointed.Health > 0 && pointed.Lane)
                    _fighterPickerSlot = _fighters.IndexOf(pointed);
            }
            _walkVelocity = Vector2.zero;
            _menuHorizontalLatched = true;
            _aimMarker.gameObject.SetActive(false);
            ShowFighterPicker();
        }

        private void UpdateFighterPicker()
        {
            if (OVRInput.GetDown(OVRInput.Button.Two) || OVRInput.GetDown(OVRInput.RawButton.RHandTrigger))
            {
                CloseFighterPicker();
                return;
            }
            var input = ReadMenuStick(OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick));
            var step = input.x;
            if (input.y != 0) return;
            if (step != 0)
            {
                for (var i = 1; i <= _fighters.Count; i++)
                {
                    var slot = (_fighterPickerSlot + step * i + _fighters.Count) % _fighters.Count;
                    var fighter = _fighters[slot];
                    if (!fighter || fighter.Team != 0 || fighter.Health <= 0 || !fighter.Lane) continue;
                    _fighterPickerSlot = slot;
                    break;
                }
                ShowFighterPicker();
                return;
            }
            if (!OVRInput.GetDown(OVRInput.Button.One))
            {
                if (_pickerSeconds != Mathf.CeilToInt(_turnRemaining)) ShowFighterPicker();
                return;
            }
            var selected = _fighters[_fighterPickerSlot];
            if (!selected || !selected.Lane || selected.Health <= 0) return;
            _active = selected;
            _active.StartCombatTurn();
            _aimHeading = _active.Facing;
            _lastTeamSlot[0] = _fighterPickerSlot;
            CloseFighterPicker();
        }

        private void ShowFighterPicker()
        {
            _pickerSeconds = Mathf.CeilToInt(_turnRemaining);
            var selected = _fighters[_fighterPickerSlot];
            foreach (var item in _fighters)
                if (item && item.Health > 0) item.SetActive(item == selected);
            var roster = _fighters.Where(fighter => fighter && fighter.Health > 0 && fighter.Team == 0 && fighter.Lane)
                .Select(fighter =>
                {
                    var row = $"{fighter.DisplayName} · {fighter.Health} HP{(fighter == _active ? " · сейчас ходит" : "")}";
                    return fighter == selected ? HighlightMenuRow(row) : row;
                });
            SetStatus($"ВЫБОР БОЙЦА · {_pickerSeconds} с\n{string.Join("\n", roster)}\nПравый стик ←→ · A: выбрать · B: отмена");
        }

        private void CloseFighterPicker()
        {
            _fighterPickerSlot = -1;
            foreach (var fighter in _fighters)
                if (fighter && fighter.Health > 0) fighter.SetActive(fighter == _active);
            if (_active && _active.Lane) UpdateAimMarker();
            RefreshStatus();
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
            if (_pickerSeconds != Mathf.CeilToInt(_turnRemaining)) ShowWeaponPicker();
        }

        private bool CanEquip(WeaponType weapon) =>
            HasAmmo(0, weapon) && _teamTurns[0] >= WeaponBalance.Get(weapon).unlockTurn;

        private void ShowWeaponPicker()
        {
            _pickerSeconds = Mathf.CeilToInt(_turnRemaining);
            var index = (int)_pendingWeapon;
            var profile = WeaponBalance.Get(_pendingWeapon);
            for (var i = 0; i < _weaponTiles.Length; i++)
            {
                var available = CanEquip((WeaponType)i);
                _weaponTiles[i].color = i == index ? (available ? Color.cyan : new Color(1f, 0.58f, 0.29f)) :
                    available ? Color.white : new Color(0.44f, 0.47f, 0.51f);
            }
            var mode = profile.placed ? "Установка" : profile.hitscan ? "Прямой выстрел" : "Снаряд";
            var details = $"Урон {profile.damage} HP · {(profile.hitscan ? "дальность" : "радиус")} {(profile.hitscan ? profile.range : profile.radius):0.##} м";
            if (profile.placed || BattleProjectile.IsTimedGrenade(_pendingWeapon))
                details += $" · {GetWeaponFuse(_pendingWeapon):0.#} с";
            if (profile.fragments > 0) details += $"\nОсколки: {profile.fragments} × {profile.fragmentDamage} HP";
            var action = !HasAmmo(0, _pendingWeapon) ? "Нет боеприпасов" :
                !CanEquip(_pendingWeapon) ? $"Доступно с хода {profile.unlockTurn}" : "RT: экипировать";
            SetStatus($"ОРУЖИЕ · {_pickerSeconds} с\n{WeaponWithAmmo(_pendingWeapon)}\n{mode} · {details}\nНаведи на иконку · {action} · B: закрыть");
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

        private bool TryFindPlacement(Vector3 heading, float radius, out Vector3 position)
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

        private void UpdateAimMarker()
        {
            if (_active == null || !_aimMarker) return;
            var r = _aimAngle * Mathf.Deg2Rad;
            var heading = PlayerAimHeading();
            var origin = PlayerAimOrigin(heading);
            var direction = (heading * Mathf.Cos(r) + _active.Lane.Normal * Mathf.Sin(r)).normalized;
            var profile = WeaponBalance.Get(_weapon);
            if (!profile.placed && !ShotCollision.IsMuzzleClear(_active, origin, profile.collisionRadius, _aimHits))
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
                count = 0;
            }
            else if (BattleProjectile.IsTimedGrenade(_weapon))
            {
                impact = PredictGrenade(origin, velocity, radius);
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
                _blastPreview.enabled = _showTrajectory && hasImpact && !profile.hitscan && profile.radius > 0f;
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
            if (_showTrajectory && _trajectory)
            {
                _trajectory.positionCount = count;
                for (var i = 0; i < count; i++) _trajectory.SetPosition(i, _trajectoryPoints[i]);
            }
            RoomBattleArt.FaceCamera(_aimMarker.transform, Vector3.up);
        }

        private Vector3 PredictGrenade(Vector3 position, Vector3 velocity, float radius)
        {
            var acceleration = WeaponBalance.Acceleration(_weapon, _wind);
            var fuse = GetWeaponFuse(_weapon);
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
            _savedShotSpeeds[(int)_weapon] = _shotSpeed;
            _weapon = weapon;
            var profile = WeaponBalance.Get(weapon);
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
            if (_fighterPickerSlot >= 0) CloseFighterPicker();
            _walkVelocity = Vector2.zero;
            _confirmMatchAction = false;
            _weaponPicker = false;
            _confirmedCapacity = 0;
            _menuOpen = true;
            if (_aimMarker) _aimMarker.gameObject.SetActive(false);
            SetMenuPage(page ?? MainMenu, message, index);
        }

        private void SetMenuPage(int[] page, string message = null, int index = 0)
        {
            _confirmRemoveSurface = false;
            if (_menuPage == MainMenu && page != MainMenu) _mainMenuIndex = _menuIndex;
            _menuPage = page;
            _menuIndex = Mathf.Clamp(index, 0, VisibleMenuCount() - 1);
            _menuHorizontalLatched = true;
            ShowDeploymentMarkers();
            var showSurfaces = page == SurfaceMenu || page == ArenaMenu || !_active;
            foreach (var lane in _lanes) if (lane) lane.ShowPreview(showSurfaces);
            ShowMenu(message);
        }

        private void CloseMenu()
        {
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
            if (_menuPage == ArenaMenu)
            {
                SetMenuPage(SurfaceMenu, index: Array.IndexOf(SurfaceMenu, 15));
                return;
            }
            if (_menuPage != MainMenu)
            {
                SetMenuPage(MainMenu, index: _mainMenuIndex);
                return;
            }
            if (ActiveFighterLostSurface())
            {
                OpenRoomLoadFailure("Quest больше не видит площадку активного бойца.", 1);
                return;
            }
            if (!_active)
            {
                ShowMenu("Сначала запусти бой или создай поверхность");
                return;
            }
            ResumeFight();
        }

        private void ResumeFight()
        {
            _confirmMatchAction = false;
            _menuOpen = false;
            foreach (var lane in _lanes) if (lane) lane.ShowPreview(false);
            if (_turnTeam == 0 && !_busy) UpdateAimMarker();
            if (_turnTeam == 1) SetStatus($"Ход бота: {_active.DisplayName}");
            else RefreshStatus();
        }

        private void UpdateMenu()
        {
            if (OVRInput.GetDown(OVRInput.Button.Two)) { CloseMenu(); return; }
            var confirmButton = OVRInput.GetDown(OVRInput.Button.One);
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
                var selectionConfirm = confirmButton || OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger);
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
            var confirm = step == 0 && (confirmButton || OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger));
            var item = _menuPage[_menuIndex];
            if (IsConfigurableMenuItem(item) ? step == 0 : !confirm) return;
            if (_busy && item != 9 && item != 10)
            {
                ShowMenu("Дождись окончания выстрела или заверши бой.");
                return;
            }
            switch (item)
            {
                case 0:
                    if (_lanes.Count == 0) { SetMenuPage(SurfaceMenu, "Загрузи комнату или нарисуй площадку."); break; }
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
                case 3: EnterManualSetup(); break;
                case 4: CycleWeapon(step); ShowMenu(); break;
                case 5:
                    _difficulty = Mathf.Clamp(_difficulty + step, 0, DifficultyNames.Length - 1);
                    PlayerPrefs.SetInt(DifficultyKey, _difficulty);
                    PlayerPrefs.Save();
                    _bot.Reset(_difficulty);
                    ShowMenu();
                    break;
                case 6:
                    var size = Mathf.Clamp(_teamSize + step, 1, MaxTeamSize);
                    if (size == _teamSize) break;
                    var refreshArena = _menuPage == ArenaMenu && _preparedDeployment != null;
                    ClearPreparedArena();
                    _teamSize = size;
                    PlayerPrefs.SetInt(TeamSizeKey, _teamSize);
                    PlayerPrefs.Save();
                    if (refreshArena) RegenerateArena();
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
                case 12: SetMenuPage(FightMenu); break;
                case 13: SetMenuPage(SurfaceMenu); break;
                case 15: SetMenuPage(ArenaMenu); break;
                case 16: GenerateScannedArena(); break;
                case 17: RegenerateArena(); break;
                case 18: ReshuffleArenaFighters(); break;
                case 19:
                    SetRealityMode(step > 0);
                    if (!_lanes.Any(lane => lane) && !_mixedReality) CreateVirtualArena();
                    else ShowMenu();
                    break;
                case 20: CreateVirtualArena(); break;
                case 14:
                    if (_fighters.Count > 0) { ShowMenu("Сначала выбери «Завершить бой»."); break; }
                    _manualSurfaceSelection = 0;
                    _manualHeightLatched = true;
                    UpdateManualSurfaceSelection(0, false);
                    break;
                case 11:
                    if (_randomDeployment != (step > 0)) ClearPreparedArena();
                    _randomDeployment = step > 0;
                    PlayerPrefs.SetInt(RandomDeploymentKey, _randomDeployment ? 1 : 0);
                    PlayerPrefs.Save();
                    ShowMenu();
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
        }

        private void UpdateManualSurfaceSelection(int step, bool confirm, Vector2 adjustment = default, bool planar = false)
        {
            var manual = _lanes.Where(lane => lane && lane.IsManual).ToArray();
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
                CloseManualSurfaceSelection("Площадка убрана.");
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
            foreach (var lane in _lanes) if (lane) lane.ShowPreview(true);
            ShowMenu(message);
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
            if (Mathf.Abs(stick.y) > Mathf.Abs(stick.x))
                return new Vector2Int(0, ReadHorizontalStep(stick.y));
            return new Vector2Int(ReadHorizontalStep(stick.x), 0);
        }

        private int VisibleMenuCount() => _menuPage == MainMenu && !_active
            ? MainMenu.Length - 1 : _menuPage.Length;

        private static bool IsConfigurableMenuItem(int item) => (item >= 4 && item <= 8) || item == 11 || item == 19;

        private static string HighlightMenuRow(string row) => $"<color=#79EFFF>› {row}</color>";

        private void ShowConfirmation(string title, string description)
        {
            _menuHorizontalLatched = true;
            SetStatus($"{title}\n{description}\n\nA: подтвердить · B: отменить");
        }

        private void EndMatch()
        {
            ResetMatch();
            OpenMenu("Бой завершён");
        }

        private bool ActiveFighterLostSurface() =>
            !ReferenceEquals(_active, null) && (!_active || !_active.Lane);

        private void ResetMatch()
        {
            foreach (var lane in _lanes)
                if (lane) lane.ShowManualGround(false);
            _preparedDeployment = null;
            ClearDeploymentMarkers();
            _chargeStartedAt = -1f;
            BattleProjectile.CancelAll();
            _busy = false;
            foreach (var fighter in _fighters)
                if (fighter) { fighter.gameObject.SetActive(false); Destroy(fighter.gameObject); }
            _fighters.Clear();
            _active = null;
            _weaponPicker = false;
            _fighterPickerSlot = -1;
            _walkVelocity = Vector2.zero;
            _cover.Clear();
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
                    6 => $": {_teamSize}",
                    7 => _showTrajectory ? ": вкл." : ": выкл.",
                    8 => $": {_grenadeFuse} с",
                    11 => _randomDeployment ? ": вкл." : ": выкл.",
                    19 => _mixedReality ? ": MR" : ": VR",
                    _ => ""
                };
                var label = item == 9 && _menuPage == MainMenu ? "Вернуться в бой" : MenuItems[item];
                if (item == 0 && _active) label = "Начать новый бой";
                var row = $"{label}{value}";
                return i == _menuIndex ? $"<color=#F4DB86><b>›  {row}</b></color>" : $"<color=#E2EFF2>{row}</color>";
            });
            var title = _menuPage == ArenaMenu ? "ГЕНЕРАЦИЯ АРЕНЫ" : _menuPage == SurfaceMenu ? "ПЛОЩАДКИ" :
                _menuPage == FightMenu ? "НАСТРОЙКИ БОЯ" : "WORMS ZM MR";
            var available = _lanes.Count(lane => lane);
            var manual = _lanes.Count(lane => lane && lane.IsManual);
            var mesh = _menuPage == ArenaMenu ? _lanes.Count(lane => lane && lane.MeshSupport) : 0;
            var state = _menuPage == ArenaMenu
                ? $"Плоскости: {available - manual - mesh} · 3D-сетка: {mesh} · бой {_teamSize}×{_teamSize}"
                : _menuPage == SurfaceMenu
                ? $"Голубые из скана: {available - manual} · зелёные вручную: {manual}"
                : $"{(_mixedReality ? "MR" : "VR")} · площадок: {available}";
            if (_menuPage == ArenaMenu && _preparedDeployment != null)
            {
                var occupied = _preparedDeployment.Select(point => point.Lane).Distinct().Count();
                state += $"\nМест: {_preparedDeployment.Count}/{_teamSize * 2} · задействовано площадок: {occupied}";
            }
            var action = IsConfigurableMenuItem(_menuPage[_menuIndex])
                ? "←/→: изменить"
                : _menuPage[_menuIndex] == 9 ? "A/RT: вернуться" : "A/RT: выбрать";
            SetStatus($"<color=#F4DB86><b>{title}</b></color>\n<color=#A9CECA>{state}</color>{(string.IsNullOrEmpty(message) ? "" : $"\n{message}")}\n\n{string.Join("\n", lines)}\n\n<color=#A9CECA>↑/↓: выбор · {action} · B: назад</color>");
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
                if (lane && lane.IsManual) continue;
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
            for (var i = 0; i < _weaponTiles.Length; i++)
            {
                var profile = WeaponBalance.Get((WeaponType)i);
                var tile = new GameObject(profile.name).AddComponent<SpriteRenderer>();
                tile.transform.SetParent(_weaponGrid, false);
                tile.transform.localPosition = new Vector3((i % WeaponGridColumns - 2) * WeaponTileSpacing,
                    -(i / WeaponGridColumns) * WeaponTileSpacing, 0f);
                tile.sprite = RoomBattleArt.GetResourceSprite("WeaponsPack/" + profile.icon) ??
                              RoomBattleArt.GetResourceSprite("MenuIcons/crosshair");
                tile.transform.localScale = Vector3.one * 0.062f;
                tile.sortingOrder = 3;
                _weaponTiles[i] = tile;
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
                !_menuOpen && !_sceneLoading && !_manualSetup && !_weaponPicker && _fighterPickerSlot < 0;
            if (!_walkArrow.enabled) return;
            var normal = _active.Lane.Normal;
            _walkArrowMaterial.color = _active.Team == 0 ? new Color(0.32f, 0.92f, 1f) : new Color(1f, 0.63f, 0.27f);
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

        private void SetRealityMode(bool mixedReality)
        {
            _mixedReality = mixedReality;
            PlayerPrefs.SetInt(MixedRealityKey, mixedReality ? 1 : 0);
            PlayerPrefs.Save();
            EnsurePassthrough();
            ApplyEnvironmentMode();
        }

        private void ApplyEnvironmentMode()
        {
            foreach (var lane in _lanes)
                if (lane) lane.SetVirtualGround(!_mixedReality);
            _roomCollision.SetVisible(!_mixedReality);
        }

        private void CreateVirtualArena()
        {
            if (_active || _fighters.Count > 0)
            {
                ShowMenu("Сначала заверши текущий бой.");
                return;
            }
            // Preserve drawn/scanned surfaces; creating another arena must not erase them.
            ClearPreparedArena();
            _lanes.RemoveAll(lane => !lane);
            var head = _rig ? _rig.centerEyeAnchor : Camera.main?.transform;
            var forward = head ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            var center = (head ? head.position : Vector3.up * 1.6f) + forward * 1.5f - Vector3.up * 0.75f;
            if (!_virtualArena)
            {
                _virtualArena = BattleLane.Create(center, forward, Vector3.up, 1.4f, "VR", 2.2f, isManual: true);
                _lanes.Add(_virtualArena);
            }
            SetRealityMode(false);
            OpenMenu("Виртуальная арена готова. Можно начать бой.", ArenaMenu);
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
            var showLogo = _menuOpen && _menuPage == MainMenu && !_confirmMatchAction && _menuLogo.sprite;
            var logoSpace = showLogo ? 0.095f : 0f;
            var showGrid = _weaponPicker && !_menuOpen && !_sceneLoading && _active;
            if (_weaponGrid.gameObject.activeSelf != showGrid) _weaponGrid.gameObject.SetActive(showGrid);
            var showButtons = _active && !_menuOpen && !_manualSetup && !_sceneLoading && !_weaponPicker && _fighterPickerSlot < 0;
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
                var showBackdrop = _menuOpen || _manualSetup || _sceneLoading || _weaponPicker || _fighterPickerSlot >= 0;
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
            if (_trajectory) _trajectory.enabled = showWeapon && _showTrajectory && !_weaponPicker && _fighterPickerSlot < 0;
            if (_blastPreview && (!showWeapon || !_showTrajectory || _weaponPicker || _fighterPickerSlot >= 0)) _blastPreview.enabled = false;
            var showIcon = showMenuIcon || (showWeapon && _fighterPickerSlot < 0);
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
            if (_active.IsWalking)
            {
                SetStatus($"Ход: {_active.DisplayName}  HP {_active.Health}   {Mathf.CeilToInt(_turnRemaining)} с", log: false);
                return;
            }
            var right = _rig && _rig.centerEyeAnchor ? _rig.centerEyeAnchor.right : Vector3.right;
            var forward = Vector3.Cross(right, Vector3.up).normalized;
            var lateral = Vector3.Dot(_wind, right);
            var depth = Vector3.Dot(_wind, forward);
            var direction = Mathf.Abs(lateral) > Mathf.Abs(depth)
                ? (lateral > 0f ? "вправо" : "влево")
                : (depth > 0f ? "вперёд" : "назад");
            var windLabel = _wind.magnitude < 0.05f ? "штиль" : $"{direction} {_wind.magnitude:0.0} м/с²";
            var selectionHint = _canSelectFighter ? "\nПравый хват: сменить бойца до движения" : "";
            var profile = WeaponBalance.Get(_weapon);
            var power = Mathf.RoundToInt(Mathf.InverseLerp(profile.minSpeed, profile.maxSpeed, CurrentShotSpeed()) * 100f);
            var controls = profile.placed
                ? $"R-стик ↔: выбрать место · RT: поставить\nДо взрыва: {profile.fuse:0.#} с"
                : profile.hitscan
                    ? $"R-стик: прицел · RT: огонь\nУгол {_aimAngle:0}° · дальность {profile.range:0.##} м"
                    : $"R-стик: прицел · держи RT, отпусти для выстрела\nЛевый хват + RT: быстрый выстрел\n{(_chargeStartedAt >= 0f ? "Заряд" : "Сила")} {power}% · угол {_aimAngle:0}° · ветер: {windLabel}";
            SetStatus($"Ход: {_active.DisplayName}  HP {_active.Health}   {Mathf.CeilToInt(_turnRemaining)} с\nОружие: {WeaponWithAmmo()}\nL-стик: ход относительно взгляда · A: прыжок\n{controls}{selectionHint}", log: false);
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
