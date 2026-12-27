#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        // Отдельный пакетный запуск для локальных кадров магазина без интерфейса редактора.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RenderStorePhotos()
        {
            if (!Application.isBatchMode || !System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a == "-room-photos")) return;
            var game = FindFirstObjectByType<RoomBattleGame>();
            if (game) game.StartCoroutine(game.StorePhotos());
            else Application.Quit(1);
        }

        private bool _photoGrip;
        private IEnumerator StorePhotos()
        {
            yield return null;
            var directory = Path.GetFullPath(Path.Combine(Application.dataPath,"..","..","preview","0.7.0"));
            Directory.CreateDirectory(directory);
            _desktop.aspect = 16f/9f;
            yield return null;
            yield return new WaitForSecondsRealtime(.95f);
            Capture("Menu");
            SetMenuPage(CatsPage);
            yield return new WaitForSecondsRealtime(.35f);
            Capture("Squad");
            SetMenuPage(ControlsMenu);
            yield return new WaitForSecondsRealtime(.35f);
            Capture("Controls");
            _helpTopic=3;
            SetMenuPage(HelpMenu);
            yield return new WaitForSecondsRealtime(.32f);
            Capture("Handbook");
            _helpTopic=0;
            SetMenuPage(MainMenu);
            _viewPreset = _playerTeam = _openingRule = 0;
            teamCount = 2;
            _teamSize = 4;
            _mode = Mode.Classic;
            _randomDeployment=false;
            _showTrajectory=true;
            _shortPath=false;
            UnityEngine.Random.InitState(170300751);
            _scaleIndex = 2;
            landscape.seed = 170300751;
            _sideIndex = 10;
            CreateSideArena();
            yield return null;
            yield return new WaitForSecondsRealtime(.45f);
            Capture("Setup");
            RestartGame();
            if (!_active && _confirmedCapacity > 0) RestartGame();
            if (!_active) { Application.Quit(1); yield break; }
            yield return null;
            yield return null;
            yield return new WaitForSecondsRealtime(.6f);
            Capture("Island");
            OpenWeaponPicker();
            yield return new WaitForSecondsRealtime(.16f);
            Capture("Arsenal");
            _pendingWeapon=WeaponType.Revolver;
            ShowWeaponPicker();
            yield return null;
            Capture("Sidearms");
            _pendingWeapon=WeaponType.SuperBanana;
            ShowWeaponPicker();
            yield return null;
            Capture("Special");
            _pendingWeapon=WeaponType.GravityGlove;
            ShowWeaponPicker();
            yield return new WaitForSecondsRealtime(.18f);
            Capture("Relics");
            _pendingWeapon=WeaponType.Prism;
            ShowWeaponPicker();
            yield return new WaitForSecondsRealtime(.18f);
            Capture("Tools");
            _pendingWeapon=WeaponType.SkipFish;
            ShowWeaponPicker();
            yield return new WaitForSecondsRealtime(.18f);
            Capture("Mischief");
            _pendingWeapon=WeaponType.Volcano;
            ShowWeaponPicker();
            yield return new WaitForSecondsRealtime(.18f);
            Capture("Elements");
            _pendingWeapon=WeaponType.MagnetArc;
            ShowWeaponPicker();
            yield return null;
            yield return null;
            Capture("Loads");
            _pendingWeapon=WeaponType.ReturnFrost;
            ShowWeaponPicker();
            yield return new WaitForSecondsRealtime(.18f);
            Capture("Throws");
            _pendingWeapon=WeaponType.MagnetArc;
            ShowWeaponPicker();
            ConfirmWeapon();
            yield return new WaitForSecondsRealtime(.42f);
            _zoom = 3.2f;
            FocusDesktopFighter();
            yield return null;
            yield return null;
            Capture("Close");
            _desktop.transform.position=_active.transform.position-_desktop.transform.forward*.45f+_desktop.transform.up*.035f;
            Capture("Cat");
            EquipWeapon(WeaponType.Sniper);
            UpdateAimMarker();
            RefreshStatus();
            yield return new WaitForSecondsRealtime(.42f);
            _desktop.transform.position=_active.transform.position-_desktop.transform.forward*.45f+_desktop.transform.up*.035f;
            Capture("Sniper");
            EquipWeapon(WeaponType.HeavyRocket);
            _aimAngle=6f;
            UpdateAimMarker();
            RefreshStatus();
            yield return new WaitForSecondsRealtime(.42f);
            _desktop.transform.position=_active.transform.position-_desktop.transform.forward*.45f+_desktop.transform.up*.035f;
            Capture("Heavy");
            _zoom=1;
            _pan=Vector3.zero;
            PlaceDesktopCamera();
            OpenWeaponPicker();
            _pendingWeapon=WeaponType.SaluteArc;
            ShowWeaponPicker();
            yield return new WaitForSecondsRealtime(.16f);
            Capture("Armageddon");
            ConfirmWeapon();
            yield return new WaitForSecondsRealtime(.4f);
            Capture("StormAim");
            // Воспроизводим залп через те же Fire и FixedUpdate, что и при обычной игре.
            Time.captureDeltaTime=1f/60f;
            yield return ShootPhoto("Thunder",WeaponType.SaluteArc,.32f,.21f);
            RestartGame();
            yield return new WaitForSeconds(.4f);
            if (_active)
                yield return ShootPhoto("Meteor",WeaponType.SalutePulse,.56f,.265f);
            RestartGame();
            yield return new WaitForSeconds(.4f);
            if (_active)
            {
                EquipWeapon(WeaponType.GravityGlove);
                _zoom=2.1f;
                SelectStrikeFocus(WeaponBalance.Get(_weapon));
                _pan=Vector3.ProjectOnPlane((_cursor+_active.transform.position)*.5f+Vector3.up*.12f-_frameCenter,_desktop.transform.forward);
                ClampDesktopView();
                Fire(_weapon,0f,0f);
                yield return new WaitForSeconds(.38f);
                Capture("ThrowAim");
                if (_grab)
                {
                    Fire(_weapon,0f,0f);
                    yield return new WaitForSeconds(.19f);
                    Capture("Throw");
                }
            }
            RestartGame();
            yield return new WaitForSeconds(.4f);
            if (_active)
            {
                EquipWeapon(WeaponType.DiveFrost);
                _zoom=1.5f;
                _pan=Vector3.ProjectOnPlane(_active.transform.position+_active.Facing*.48f+
                    Vector3.up*.29f-_frameCenter,_desktop.transform.forward);
                ClampDesktopView();
                _aimAngle=52f;
                _shotSpeed=4.2f;
                UpdateAimMarker();
                RefreshStatus();
                yield return new WaitForSeconds(.24f);
                Fire(_weapon,_aimAngle,_shotSpeed);
                yield return new WaitForSeconds(.205f);
                Capture("Falcon");
                if (BattleProjectile.FlightCommand!=null)
                {
                    BattleProjectile.CommandFlight(_active.transform.position);
                    yield return new WaitForSeconds(.105f);
                    Capture("Dive");
                }
            }
            foreach (var item in new[] { WeaponType.Aegis, WeaponType.FireFlask })
            {
                RestartGame();
                yield return new WaitForSeconds(.4f);
                if (!_active) continue;
                EquipWeapon(item);
                SelectStrikeFocus(WeaponBalance.Get(item));
                _zoom=2.6f;
                _pan=Vector3.ProjectOnPlane((_active.transform.position+_cursor)*.5f-_frameCenter,_desktop.transform.forward);
                ClampDesktopView();
                RefreshStatus();
                UpdateAimMarker();
                if (_aimBlocked) continue;
                Fire(item,0f,0f);
                yield return new WaitForSeconds(item==WeaponType.Aegis ? .255f : .45f);
                Capture(item==WeaponType.Aegis ? "Shield" : "Fire");
            }
            // Крупные планы для галереи магазина. Используются обычные управление и камера игрока.
            foreach (var item in new[] { WeaponType.GiantPaw, WeaponType.GravityWell, WeaponType.SkipFish,
                WeaponType.Volcano, WeaponType.Surf, WeaponType.Toaster, WeaponType.Nova, WeaponType.Sunbeam })
            {
                RestartGame();
                yield return new WaitForSeconds(.38f);
                if (!_active) continue;
                EquipWeapon(item);
                SelectStrikeFocus(WeaponBalance.Get(item));
                _zoom=item==WeaponType.Surf ? 1.25f : item==WeaponType.GravityWell ? 2.26f : 1.72f;
                bool moving=item is WeaponType.Surf or WeaponType.Toaster or WeaponType.SkipFish;
                var center=moving ? (_active.transform.position+_cursor)*.5f : _cursor;
                _pan=Vector3.ProjectOnPlane(center+Vector3.up*(item==WeaponType.Surf ? -.16f : .155f)-
                    _frameCenter,_desktop.transform.forward);
                ClampDesktopView();
                RefreshStatus();
                UpdateAimMarker();
                yield return new WaitForSeconds(.2f);
                if (_aimBlocked) continue;
                if (item is WeaponType.SkipFish or WeaponType.Volcano or WeaponType.Toaster)
                    Capture(item+"Aim");
                Fire(item,0f,0f);
                float delay=item switch {
                    WeaponType.GiantPaw=>.59f, WeaponType.GravityWell=>.193f, WeaponType.Surf=>.38f,
                    WeaponType.SkipFish=>.201f, WeaponType.Volcano=>.562f, WeaponType.Sunbeam=>.411f,_=>.31f
                };
                yield return new WaitForSeconds(delay);
                Capture(item.ToString());
            }
            ResetMatch();
            _sideIndex=12;
            CreateSideArena();
            if (_preparedDeployment!=null)
            {
                RestartGame();
                if (!_active && _confirmedCapacity>0) RestartGame();
                if (_active)
                {
                    yield return new WaitForSeconds(.46f);
                    EquipWeapon(WeaponType.Prism);
                    SelectStrikeFocus(WeaponBalance.Get(_weapon));
                    // Ищем настоящий рикошет по сопернику для кадра, без перестановки бойцов.
                    int best=-1;
                    for (int i=-72;i<=72;i++)
                    {
                        var aim=_active.transform.position+_active.Facing*.44f+Vector3.up*(i*.012f);
                        if (!PlanRelic(WeaponBalance.Get(_weapon),aim) || !_cast.Unit ||
                            _cast.Unit.Team==_active.Team || _cast.Reflections<=best) continue;
                        best=_cast.Reflections;
                        _cursor=aim;
                        if (best==3) break;
                    }
                    _zoom=1.28f;
                    FocusDesktopFighter();
                    UpdateAimMarker();
                    RefreshStatus();
                    yield return new WaitForSeconds(.24f);
                    Capture("Glacier");
                    Fire(_weapon,0f,0f);
                    yield return new WaitForSeconds(.055f);
                    Capture("Prism");
                    foreach (var gun in new[] { WeaponType.Revolver, WeaponType.Shotgun, WeaponType.Minigun })
                    {
                        RestartGame();
                        yield return new WaitForSeconds(.4f);
                        if (!_active) continue;
                        EquipWeapon(gun);
                        _photoGrip=true;
                        _zoom=2.2f;
                        _aimHeading=_active.Facing;
                        _aimAngle=gun==WeaponType.Shotgun ? -23f : gun==WeaponType.Minigun ? -3.4f : -7.5f;
                        _pan=Vector3.ProjectOnPlane(_active.transform.position+_active.Facing*.48f+
                            Vector3.up*.21f-_frameCenter,_desktop.transform.forward);
                        ClampDesktopView();
                        UpdateAimMarker();
                        RefreshStatus();
                        yield return new WaitForSeconds(.26f);
                        Capture(gun+"Aim");
                        Fire(gun,_aimAngle,0f);
                        _photoGrip=false;
                        yield return new WaitForSeconds(gun==WeaponType.Revolver ? .05f : .171f);
                        Capture(gun+"Action");
                    }
                }
            }
            // Обзор небесных островов с обычной расстановкой команд.
            for (int island=IslandCatalog.FirstSky;island<SideNames.Length;island++)
            {
                ResetMatch();
                _sideIndex=island;
                _zoom=1f;
                _pan=Vector3.zero;
                CreateSideArena();
                if (_preparedDeployment==null) continue;
                RestartGame();
                if (!_active && _confirmedCapacity>0) RestartGame();
                if (!_active) continue;
                EquipWeapon((island-IslandCatalog.FirstSky) switch {
                    0=>WeaponType.Yarn,1=>WeaponType.GiantPaw,2=>WeaponType.Aegis,_=>WeaponType.SalutePulse
                });
                RefreshStatus();
                UpdateAimMarker();
                yield return new WaitForSeconds(.48f);
                Capture("Sky"+(island-IslandCatalog.FirstSky+1));
            }
            Time.captureDeltaTime=0f;
            Debug.Log($"CATS_CAPTURE live={_fighters.Count} memoryMB={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576}");
            Application.Quit();

            IEnumerator ShootPhoto(string name,WeaponType type,float before,float after)
            {
                EquipWeapon(type);
                SelectStrikeFocus(WeaponBalance.Get(type));
                _zoom=1.45f;
                _pan=Vector3.ProjectOnPlane(_cursor+Vector3.up*.29f-_frameCenter,_desktop.transform.forward);
                ClampDesktopView();
                UpdateAimMarker();
                RefreshStatus();
                yield return new WaitForSeconds(.3f);
                Fire(type,56f,0f);
                yield return new WaitForSeconds(before);
                Capture(name);
                yield return new WaitForSeconds(after);
                Capture(name+"Hit");
            }

            void Capture(string name)
            {
                var oldTarget = _desktop.targetTexture;
                var oldActive = RenderTexture.active;
                var target = RenderTexture.GetTemporary(1920,1080,24);
                var pixels = new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                try
                {
                    _desktop.targetTexture = target;
                    _desktop.Render();
                    RenderTexture.active = target;
                    pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                    File.WriteAllBytes(Path.Combine(directory,name+".png"),pixels.EncodeToPNG());
                }
                finally
                {
                    _desktop.targetTexture = oldTarget;
                    RenderTexture.active = oldActive;
                    RenderTexture.ReleaseTemporary(target);
                    Destroy(pixels);
                }
            }
        }
    }
}
#endif
