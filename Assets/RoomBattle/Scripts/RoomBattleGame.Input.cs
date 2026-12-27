using UnityEngine;
using UnityEngine.XR;
using Meta.XR.MRUtilityKit;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        private Camera _desktop;
        private bool _pointAim, _handoff;
        private float _trackingLostAt = -1;
        private float _vibration = 1f, _deadZone = 0.15f;

#if UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void DesktopTestSession()
        {
            if (Application.isBatchMode) UnityEngine.XR.Management.XRGeneralSettings.Instance = null;
        }
#endif

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        private static void StartOptionalOpenXR()
        {
            var settings = UnityEngine.XR.Management.XRGeneralSettings.Instance;
            if (!settings || settings.InitManagerOnStart || Application.isBatchMode) return;
            if (!System.Array.Exists(System.Environment.GetCommandLineArgs(), arg =>
                string.Equals(arg,"-openxr",System.StringComparison.OrdinalIgnoreCase))) return;
            var manager = settings.Manager;
            if (!manager || manager.activeLoader) return;
            manager.automaticLoading = manager.automaticRunning = false;
            manager.InitializeLoaderSync();
            if (!manager.activeLoader)
            {
                Debug.LogWarning("OpenXR недоступен. Игра продолжится на мониторе.");
                return;
            }
            manager.StartSubsystems();
            Application.quitting += manager.DeinitializeLoader;
        }
#endif

        private void Awake()
        {
#if UNITY_EDITOR || UNITY_STANDALONE
            if (XRSettings.isDeviceActive && !Application.isBatchMode) return;
            var rig = FindFirstObjectByType<OVRCameraRig>();
            if (rig) rig.transform.root.gameObject.SetActive(false);
            var room = FindFirstObjectByType<MRUK>();
            if (room) room.gameObject.SetActive(false);
            _desktop = new GameObject("CATS ARMAGEDON", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            _desktop.tag = "MainCamera";
            ResetDesktopView();
            _desktop.nearClipPlane = 0.02f;
            _desktop.fieldOfView = 58;
            _desktop.clearFlags = CameraClearFlags.SolidColor;
            _desktop.backgroundColor = new Color(0.055f, 0.085f, 0.14f);
#endif
        }

        private int _viewPreset;
        private Vector3 _frameCenter, _pan, _previousPointer;
        private float _frameWidth, _frameHeight, _frameDepth, _zoom = 1f;
        private float _drawerLift;

        private void ResetDesktopView()
        {
            _frameWidth = _drawerLift = 0f;
            _trackingPan=Vector3.zero;
            _desktop.transform.SetPositionAndRotation(new Vector3(0,1.6f,0), Quaternion.Euler(8,0,0));
        }

        private void FrameDesktopArena(bool overview=false)
        {
            ResetDesktopView();
            if (_arenaSource is not (ArenaSource.Side or ArenaSource.Range or ArenaSource.Virtual)) return;
            var lane = _lanes.Find(IsSelected);
            if (!lane) return;
            bool side = lane.SideView;
            bool volume = _arenaSource == ArenaSource.Virtual;
            // Обзор охватывает воду, реальную вершину и подписи над бойцами.
            float top=Mathf.Max(.72f,lane.SidePeak)+.33f;
            float bottom=-waterBelowFloor-.18f;
            _drawerLift=0f;
            _frameCenter = lane.transform.position + Vector3.up * (side ? (top+bottom)*.5f : .19f);
            _frameWidth = volume ? lane.Width : lane.Length;
            float depth = volume ? lane.Length : lane.Width;
            _frameHeight = side ? top-bottom : .86f + depth * .62f;
            _frameDepth = side ? .03f : depth * .405f;
            _desktop.transform.rotation = Quaternion.Euler(side ? 4f : 35f,0,0);
            _zoom = side && !overview ? (_viewPreset == 0 ? 1f : _viewPreset == 1 ? 1.42f : 1.95f) : 1f;
            _pan = Vector3.zero;
            PlaceDesktopCamera();
        }

        private float FrameHalfHeight => _arenaSource==ArenaSource.Side
            ? Mathf.Max((_frameHeight-waterBelowFloor-.18f)/1.255f, _frameWidth/(1.92f*_desktop.aspect))
            : Mathf.Max(_frameHeight/1.52f, _frameWidth/(1.84f*_desktop.aspect));

        // Только камера монитора. Открытый лоток оставляет кромку суши над вкладками.
        private void FrameDrawer()
        {
            if (!_desktop || _arenaSource!=ArenaSource.Side || _frameWidth<=0f) return;
            float half=FrameHalfHeight/_zoom;
            var floor=_frameCenter-Vector3.up*(_frameHeight*.5f-waterBelowFloor-.18f);
            var anchor=_zoom>1.05f && _active ? _active.transform.position-Vector3.up*.067f : floor;
            var offset=Vector3.Dot(_frameCenter+_pan-anchor,_desktop.transform.up);
            var target=Mathf.Clamp(offset-.263f*half,0f,.52f*half);
            _drawerLift=target*Mathf.SmoothStep(0f,1f,(Time.unscaledTime-_drawerOpened)/.13f);
            PlaceDesktopCamera();
        }

        private void PlaceDesktopCamera()
        {
            float halfHeight=FrameHalfHeight;
            float distance = halfHeight / Mathf.Tan(_desktop.fieldOfView * .5f * Mathf.Deg2Rad);
            _desktop.transform.position = _frameCenter + _pan + _trackingPan - _desktop.transform.up*_drawerLift - _desktop.transform.forward * (_frameDepth + distance / _zoom);
        }

        private void FocusDesktopFighter()
        {
            _pan = Vector3.ProjectOnPlane(_active.transform.position - _frameCenter,_desktop.transform.forward);
            ClampDesktopView();
        }

        private void UpdateDesktopView()
        {
            if (_frameWidth <= 0f) return;
            var eye = _desktop.transform;
            if (_drawerLift>0f)
                _drawerLift=Mathf.MoveTowards(_drawerLift,0f,FrameHalfHeight*Time.unscaledDeltaTime*3.4f);
            var tracked=BattleProjectile.Tracked;
            Vector3 offset=Vector3.zero;
            if(tracked && _zoom>1f)
                offset=Vector3.ProjectOnPlane(tracked.position-_frameCenter,eye.forward)-_pan;
            _trackingPan=Vector3.Lerp(_trackingPan,offset,1-Mathf.Exp(-Time.unscaledDeltaTime*(tracked?8f:4f)));
            var pointer = Input.mousePosition;
            var scroll = Input.mouseScrollDelta.y;
            var plane = new Plane(eye.forward,_frameCenter);
            Vector3 AtPointer(Vector3 pixel)
            {
                var ray = _desktop.ScreenPointToRay(pixel);
                return plane.Raycast(ray,out float d) ? ray.GetPoint(d) : _frameCenter;
            }
            if (Input.GetKeyDown(KeyCode.Home)) { _trackingPan=Vector3.zero; _zoom = 1f; _pan = Vector3.zero; }
            else if (Input.GetKeyDown(KeyCode.F))
            {
                _zoom = Mathf.Max(_zoom,2.4f);
                FocusDesktopFighter();
                return;
            }
            else if (scroll != 0f)
            {
                var anchor = AtPointer(pointer);
                _zoom = Mathf.Clamp(_zoom * Mathf.Pow(1.16f,scroll),1f,4f);
                PlaceDesktopCamera();
                _pan += anchor - AtPointer(pointer);
            }
            else if (Input.GetMouseButton(2) && !Input.GetMouseButtonDown(2))
                _pan += AtPointer(_previousPointer) - AtPointer(pointer);
            else if (_arenaSource==ArenaSource.Side && _zoom>1f && !tracked &&
                _active && (_active.IsWalking || _active.IsJumping) && !Input.GetMouseButton(2))
            {
                // На крупном плане двигаем камеру только у края, не сбивая ручное наведение.
                var focus=_active.transform.position+Vector3.up*.07f;
                var screen=_desktop.WorldToViewportPoint(focus);
                if (screen.z>0f)
                {
                    var safe=new Vector3(Mathf.Clamp(screen.x,.19f,.81f),Mathf.Clamp(screen.y,.24f,.74f),screen.z);
                    _pan+=Vector3.ProjectOnPlane(focus-_desktop.ViewportToWorldPoint(safe),eye.forward);
                }
            }
            _previousPointer = pointer;
            ClampDesktopView();
        }

        private void ClampDesktopView()
        {
            var eye = _desktop.transform;
            float limit = 1f - 1f/_zoom;
            float x = Mathf.Clamp(_pan.x,-_frameWidth*.5f*limit,_frameWidth*.5f*limit);
            float y = Mathf.Clamp(Vector3.Dot(_pan,eye.up),-_frameHeight*.5f*limit,_frameHeight*.5f*limit);
            _pan = eye.right*x + eye.up*y;
            PlaceDesktopCamera();
        }

        private Material _sky, _previousSky;
        private void SetSky()
        {
            if (_sky) return;
            var skyShader = Resources.Load<Shader>("Twilight");
            if (!skyShader || !skyShader.isSupported) return;
            _previousSky = RenderSettings.skybox;
            _sky = new Material(skyShader);
            RenderSettings.skybox = _sky;
            TintSky();
        }

        private int SkyRegion => _arenaSource==ArenaSource.Side && _builtSide>=IslandCatalog.FirstMap ?
            (_builtSide-IslandCatalog.FirstMap)%4 : 0;

        private void TintSky()
        {
            if (!_sky || _mixedReality) return;
            int region=SkyRegion;
            var (night,sky,haze,hills,light)=region switch {
                1 => (new Vector3(.135f,.075f,.246f),new Vector3(.72f,.30f,.35f),
                    new Vector3(1f,.73f,.31f),new Vector3(.55f,.265f,.35f),new Vector3(-.44f,.224f,1f)),
                2 => (new Vector3(.016f,.056f,.172f),new Vector3(.115f,.435f,.67f),
                    new Vector3(.51f,.82f,.91f),new Vector3(.245f,.423f,.59f),new Vector3(.51f,.366f,1f)),
                3 => (new Vector3(.072f,.025f,.126f),new Vector3(.45f,.142f,.322f),
                    new Vector3(1f,.384f,.155f),new Vector3(.42f,.156f,.32f),new Vector3(.085f,.297f,1f)),
                _ => (new Vector3(.033f,.064f,.175f),new Vector3(.31f,.44f,.69f),
                    new Vector3(.97f,.54f,.42f),new Vector3(.30f,.31f,.52f),new Vector3(-.095f,.322f,1f))
            };
            Vector4 orb=light.normalized;
            orb.w=region;
            _sky.SetVector("_Night",night);
            _sky.SetVector("_SkyTint",sky);
            _sky.SetVector("_Haze",haze);
            _sky.SetVector("_Hills",hills);
            _sky.SetVector("_Orb",orb);
            _sky.SetFloat("_Flat",_desktop ? 1f : 0f);
        }

        private bool Press(OVRInput.Button button)
        {
            if (!_desktop) return OVRInput.GetDown(button);
            return button switch
            {
                OVRInput.Button.One => Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space),
                OVRInput.Button.Two => Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1),
                OVRInput.Button.Three => Input.GetKeyDown(KeyCode.X),
                OVRInput.Button.Four => Input.GetKeyDown(KeyCode.Y),
                OVRInput.Button.Start => Input.GetKeyDown(KeyCode.P),
                _ => false
            };
        }

        private bool TriggerDown => _desktop ? Input.GetMouseButtonDown(0) : OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger);
        private bool TriggerUp => _desktop ? Input.GetMouseButtonUp(0) : OVRInput.GetUp(OVRInput.RawButton.RIndexTrigger);
        private bool LeftGrip =>
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            _photoGrip ||
#endif
            (_desktop ? Input.GetKey(KeyCode.LeftShift) : OVRInput.Get(OVRInput.RawButton.LHandTrigger));
        private bool RightGrip => _desktop ? Input.GetKey(KeyCode.LeftControl) : OVRInput.Get(OVRInput.RawButton.RHandTrigger);
        private bool SwitchFighter => _desktop ? Input.GetKeyDown(KeyCode.Tab) : Press(OVRInput.Button.Four);
        private bool Armory => _desktop ? Input.GetKeyDown(KeyCode.Q) : OVRInput.GetDown(OVRInput.RawButton.LIndexTrigger);
        private Vector2 LeftStick => _desktop ? DesktopMove() :
            OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick);
        private Vector2 RightStick => _desktop ? new Vector2(Axis(KeyCode.LeftArrow, KeyCode.RightArrow), Axis(KeyCode.DownArrow, KeyCode.UpArrow)) :
            OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick);
        private static Vector2 DesktopMove()
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard=UnityEngine.InputSystem.Keyboard.current;
            if(keyboard!=null)
                return new Vector2((keyboard.dKey.isPressed?1:0)-(keyboard.aKey.isPressed?1:0),
                    (keyboard.wKey.isPressed?1:0)-(keyboard.sKey.isPressed?1:0));
#endif
            return new Vector2(Axis(KeyCode.A,KeyCode.D),Axis(KeyCode.S,KeyCode.W));
        }
        private static int Axis(KeyCode negative, KeyCode positive) =>
            (Input.GetKey(positive) ? 1 : 0) - (Input.GetKey(negative) ? 1 : 0);

        private bool TrackingAvailable()
        {
            if (_desktop || !_rig || !_active || _sceneLoading) return true;
            bool tracked = OVRInput.IsControllerConnected(OVRInput.Controller.RTouch) &&
                OVRInput.GetControllerOrientationTracked(OVRInput.Controller.RTouch) &&
                OVRInput.GetControllerPositionTracked(OVRInput.Controller.RTouch) &&
                (!OVRManager.instance || OVRManager.hasInputFocus && OVRManager.isHmdPresent && OVRManager.instance.isUserPresent);
            if (tracked) { _trackingLostAt = -1; return true; }
            _chargeStartedAt = -1;
            CancelGrab();
            _walkVelocity = Vector2.zero;
            StopHaptics();
            if (_trackingLostAt < 0) _trackingLostAt = Time.unscaledTime;
            if (!_menuOpen && Time.unscaledTime - _trackingLostAt >= 0.35f)
                OpenMenu("Проверь шлем и правый контроллер. A — продолжить.");
            return false;
        }

        private void AimByHand()
        {
            if (!TryGetRightControllerRotation(out var rotation)) return;
            if (_assistRotation.HasValue)
            {
                if ((!_desktop || !Input.GetKeyDown(KeyCode.LeftAlt)) &&
                    Quaternion.Angle(_assistRotation.Value,rotation)<(_desktop ? .64f : 2f)) return;
                _assistRotation=null;
            }
            Vector3 direction = rotation * Vector3.forward;
            var normal = _active.Lane.Normal;
            bool side=_active.Lane.SideView;
            bool straight=WeaponBalance.Get(_weapon).hitscan || _weapon==WeaponType.HeavyRocket;
            if ((side || straight) && TryGetControllerTip(out var tip))
            {
                Vector3 target;
                if (side)
                {
                    var plane=new Plane(_active.Lane.transform.right,_active.transform.position);
                    var ray=new Ray(tip,direction);
                    if (!plane.Raycast(ray,out float distance) || distance>20f) return;
                    target=ray.GetPoint(distance);
                }
                else
                {
                    // На объёмной карте луч выбирает видимую точку, укрытия проверяются от дула.
                    target=ShotCollision.TryFindContact(tip,direction*20f,0f,_active.transform,_aimHits,out var hit)
                        ? hit.point : tip+direction*20f;
                }
                var across=Vector3.ProjectOnPlane(target-_active.transform.position,normal);
                if (across.sqrMagnitude<.0002f) return;
                Vector3 heading=side ? _active.Lane.Tangent*Mathf.Sign(Vector3.Dot(across,_active.Lane.Tangent)) :
                    across.normalized;
                var origin=PlayerAimOrigin(heading);
                if (straight) ShotCollision.AimAt(_active,_weapon,heading,target,out origin);
                var toTarget=target-origin;
                if (toTarget.sqrMagnitude<.0004f || Vector3.Dot(toTarget,heading)<=0f) return;
                direction=toTarget.normalized;
                if (side) _aimHeading=heading;
            }
            var flat = Vector3.ProjectOnPlane(direction, normal);
            if (flat.sqrMagnitude < 0.001f) return;
            float blend = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 16f * AimSensitivity);
            var angle = Mathf.Asin(Mathf.Clamp(Vector3.Dot(direction, normal), -1, 1)) * Mathf.Rad2Deg;
            _aimAngle = Mathf.Lerp(_aimAngle, Mathf.Clamp(angle, -70, 82), blend);
            if (!_active.Lane.SideView)
                _aimHeading = Vector3.Slerp(PlayerAimHeading(), flat.normalized, blend);
        }
    }
}
