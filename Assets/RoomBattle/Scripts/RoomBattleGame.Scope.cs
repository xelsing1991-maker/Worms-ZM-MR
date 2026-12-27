using UnityEngine;
using UnityEngine.XR;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        Camera _lens;
        Transform _monitor;
        RenderTexture _lensImage;
        Material _lensMaterial;
        bool _overview;
        float _renderAt;
        Vector3 _trackingPan;
        float _measureAt;
        int _frames, _slowFrames;
        float _longestFrame;

        // Экран остаётся в пространстве рядом с полем. Позиция и FOV шлема всегда определяются XR.
        void ToggleScope(bool overview)
        {
            if(_monitor && _monitor.gameObject.activeSelf && _overview==overview)
            {
                _monitor.gameObject.SetActive(false);
                return;
            }
            if(!_lens)
            {
                _lens=new GameObject("Объектив").AddComponent<Camera>();
                _lens.enabled=false;
                _lens.stereoTargetEye=StereoTargetEyeMask.None;
                _lens.orthographic=true;
                _lens.allowHDR=false;
                _lens.allowMSAA=false;
                _lens.useOcclusionCulling=false;
                _lens.clearFlags=CameraClearFlags.SolidColor;
                _lens.backgroundColor=new Color(.054f,.062f,.13f);
                _lens.cullingMask=~(1<<5);
                _lensImage=new RenderTexture(640,360,16,RenderTextureFormat.ARGB32);
                _lens.targetTexture=_lensImage;
                _lens.aspect=16f/9f;
                _monitor=GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
                _monitor.gameObject.layer=5;
                _monitor.name="Обзор";
                _monitor.GetComponent<Collider>().enabled=false;
                _lensMaterial=new Material(Shader.Find("Sprites/Default")) {mainTexture=_lensImage};
                _monitor.GetComponent<Renderer>().sharedMaterial=_lensMaterial;
                _monitor.localScale=new Vector3(.43f,.242f,1);
                foreach(var t in _status.GetComponentsInChildren<Transform>(true)) t.gameObject.layer=5;
            }
            _overview=overview;
            _monitor.gameObject.SetActive(true);
            var head=_rig.centerEyeAnchor;
            var center=head.position+head.forward*.95f+head.right*.31f+head.up*.225f;
            _monitor.SetPositionAndRotation(center,Quaternion.LookRotation(center-head.position,head.up));
            _lens.transform.rotation=Quaternion.LookRotation(
                Vector3.ProjectOnPlane(head.forward,Vector3.up).normalized+Vector3.down*(_active.Lane.SideView?.09f:.56f),Vector3.up);
            _renderAt=0;
        }

        private readonly Rect[] _badges=new Rect[MaxTeams*MaxTeamSize];
        private void LateUpdate()
        {
            if (_fighters.Count>0 && RoomBattleArt.View)
            {
                var eye=RoomBattleArt.View.transform;
                int count=0;
                Rect dock=CombatDockBounds(eye);
                if (_active && !_active.Removed) _active.PlaceBadge(eye,_badges,ref count,dock);
                foreach(var f in _fighters)
                    if(f && !f.Removed && f!=_active && count<_badges.Length)
                        f.PlaceBadge(eye,_badges,ref count,dock);
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            if(Application.isFocused && XRSettings.isDeviceActive && Time.timeScale>0f)
            {
                float now=Time.realtimeSinceStartup;
                if(_measureAt==0) { _measureAt=now; _frames=0; _longestFrame=0; _slowFrames=0; }
                else
                {
                    _longestFrame=Mathf.Max(_longestFrame,Time.unscaledDeltaTime);
                    if(Time.unscaledDeltaTime>.021f) _slowFrames++;
                    _frames++;
                }
                if(now-_measureAt>=5)
                {
                    Debug.Log($"CATS_FRAME fps={_frames/(now-_measureAt):F1} live={_fighters.Count} menu={_menuOpen} slow={_slowFrames} maxMs={1000*_longestFrame:F1} scope={(_monitor && _monitor.gameObject.activeSelf)} managedMB={UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong()/1048576}");
                    _measureAt=now;
                    _frames=0; _longestFrame=0; _slowFrames=0;
                }
            }
            else _measureAt=0;
#endif
            if(_desktop) return;
            if(!_rig || !_active || _menuOpen || _sceneLoading || _handoff)
            {
                if(_monitor && _monitor.gameObject.activeSelf) _monitor.gameObject.SetActive(false);
                return;
            }
            if(!_weaponPicker)
            {
                if(OVRInput.GetDown(OVRInput.Button.PrimaryThumbstick)) ToggleScope(false);
                if(OVRInput.GetDown(OVRInput.Button.SecondaryThumbstick)) ToggleScope(true);
            }
            if(!_monitor || !_monitor.gameObject.activeSelf) return;
            if(_weaponPicker) { _monitor.gameObject.SetActive(false); return; }
            if(Time.unscaledTime<_renderAt) return;
            var gaze=_rig.centerEyeAnchor;
            var toScreen=_monitor.position-gaze.position;
            if(Vector3.Dot(toScreen.normalized,gaze.forward)<.38f)
            {
                _renderAt=Time.unscaledTime+.12f;
                return;
            }
            var lane=_active.Lane;
            var center=_active.transform.position+Vector3.up*.056f;
            float radius=.215f;
            if(_overview)
            {
                var bounds=new Bounds(center,Vector3.one*.25f);
                foreach(var f in _fighters) if(f && !f.Removed) bounds.Encapsulate(f.transform.position);
                foreach(var l in _lanes)
                {
                    if(!l || !IsSelected(l)) continue;
                    if (l.SideView)
                    {
                        bounds.Encapsulate(l.transform.position+l.Normal*(l.SidePeak+.19f));
                        bounds.Encapsulate(l.transform.position-l.Normal*waterBelowFloor);
                    }
                    bounds.Encapsulate(l.transform.position+l.Tangent*l.Length*.5f);
                    bounds.Encapsulate(l.transform.position-l.Tangent*l.Length*.5f);
                    bounds.Encapsulate(l.transform.position+l.transform.right*l.Width*.5f);
                    bounds.Encapsulate(l.transform.position-l.transform.right*l.Width*.5f);
                }
                center=bounds.center;
                var extent=bounds.extents;
                radius=.23f+Mathf.Max(extent.y,Mathf.Max(extent.x,extent.z)*.59f);
            }
            else if(BattleProjectile.Tracked) center=BattleProjectile.Tracked.position;
            else if(_busy && BattleProjectile.InFlight && WeaponBalance.Get(HumanTurn?_weapon:_bot.Weapon).Targeted)
            {
                var strike=WeaponBalance.Get(HumanTurn?_weapon:_bot.Weapon);
                center=_lastImpact;
                radius=strike.radius+strike.spacing*(strike.strikes/2)*.58f;
            }
            else if(HumanTurn && !_busy && _aimMarker && _aimMarker.gameObject.activeSelf)
            {
                var p=WeaponBalance.Get(_weapon);
                if (p.Targeted || _weapon==WeaponType.Sniper || _magnetLock)
                {
                    center=_magnetLock ? _magnetLock.transform.position : _aimMarker.transform.position;
                    radius=p.Targeted ? Mathf.Max(.23f,p.radius+p.spacing*(p.strikes/2)*.58f) :
                        _weapon==WeaponType.Sniper ? .15f : .23f;
                }
            }
            var target=center-_lens.transform.forward*15;
            _lens.orthographicSize=radius;
            _lens.transform.position=_renderAt==0?target:Vector3.Lerp(_lens.transform.position,target,.52f);
            _lens.Render();
            bool moving=BattleProjectile.InFlight || _active.IsJumping || _active.IsWalking || _busy;
            _renderAt=Time.unscaledTime+(moving ? 1f/24f : 1f/12f);
        }

        void DisposeScope()
        {
            if(_lens) { _lens.targetTexture=null; Destroy(_lens.gameObject); }
            if(_monitor) Destroy(_monitor.gameObject);
            if(_lensImage) { _lensImage.Release(); Destroy(_lensImage); }
            if(_lensMaterial) Destroy(_lensMaterial);
        }
    }
}
