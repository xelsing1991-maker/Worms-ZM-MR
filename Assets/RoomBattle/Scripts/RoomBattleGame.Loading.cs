using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        private Transform _loadPanel;
        private TextMesh _loadTitle, _loadDetail;
        private CatAvatar2D _loadCat;
        private readonly SpriteRenderer[] _tracks=new SpriteRenderer[6];
        private bool _launchBusy;
        private float _loadStarted, _stepShownAt;
        private string _shownLoadName, _shownLoadStep;
        private string _loadName, _loadStep;
        private Vector3 _loadEye, _loadForward;

        private void CreateLoadingPanel()
        {
            if (!_menuAtlas) CreateMenuAtlas();
            _loadPanel=new GameObject("Подготовка поля",typeof(SortingGroup)).transform;
            _loadPanel.GetComponent<SortingGroup>().sortingOrder=210;
            var panel=MenuStamp(_loadPanel,_nightPlate,0,Color.white);
            panel.transform.localScale=new Vector3(.74f,.294f/_nightPlate.bounds.size.y,1);
            var grass=MenuStamp(_loadPanel,IslandCatalog.Get(1015).Sprite,1,Color.white);
            grass.transform.localPosition=new Vector3(-.226f,-.085f,0f);
            grass.transform.localScale=Vector3.one*(.244f/grass.sprite.bounds.size.x);
            _loadCat=CatAvatar2D.Create(_loadPanel,_crew[0]);
            _loadCat.transform.localPosition=new Vector3(-.235f,-.064f,-.004f);
            _loadTitle=DisplayType(_loadPanel,"",0,.4f,1f,DuskPaper,5);
            _loadDetail=DisplayType(_loadPanel,"",0,.4f,1f,DuskMint,5);
            _loadDetail.fontStyle=FontStyle.Normal;
            for (int i=0;i<_tracks.Length;i++)
            {
                var paw=_tracks[i]=MenuStamp(_loadPanel,_pawPrint,3,DuskHoney);
                paw.transform.localPosition=new Vector3(-.038f+i*.064f,-.075f+(i%2==0?.009f:-.009f),0);
                paw.transform.localRotation=Quaternion.Euler(0,0,i%2==0?-67:-108);
            }
            _loadPanel.gameObject.SetActive(false);
        }

        private void DrawLoading()
        {
            var eye=_rig ? _rig.centerEyeAnchor : RoomBattleArt.View?.transform;
            if (!eye) return;
            if (!_loadPanel) CreateLoadingPanel();
            bool opening=!_loadPanel.gameObject.activeSelf;
            if (opening)
            {
                _loadStarted=Time.unscaledTime;
                _loadPanel.gameObject.SetActive(true);
                _loadCat.Preview(_crew[0],.158f,true,16f);
            }
            if (_status && _status.gameObject.activeSelf) _status.gameObject.SetActive(false);
            // В шлеме табло остаётся в пространстве, пока игрок смотрит на него.
            if (opening || _desktop || (_loadEye-eye.position).sqrMagnitude>.09f ||
                Vector3.Dot(_loadForward,eye.forward)<.80f)
            {
                _loadEye=eye.position;
                _loadForward=eye.forward;
                _loadPanel.SetPositionAndRotation(_loadEye+_loadForward*.94f,eye.rotation);
                _loadPanel.localScale=Vector3.one*(_desktop ? Mathf.Min(1f,_desktop.aspect*1.25f) : .90f);
            }
            string title=_launchBusy ? _loadName : "Комната Quest";
            string detail=_launchBusy ? _loadStep : _lastStatus;
            if (opening || title!=_shownLoadName)
            {
                _shownLoadName=title;
                Put(_loadTitle,title,.122f,.067f,.418f,.93f,DuskPaper);
            }
            // Пропускаем слишком короткие подписи, не задерживая сам переход.
            if (opening || detail!=_shownLoadStep && (!_launchBusy || Time.unscaledTime-_stepShownAt>=.16f))
            {
                _stepShownAt=Time.unscaledTime;
                _shownLoadStep=detail;
                Put(_loadDetail,WrapLines(detail ?? "",31),.122f,.002f,.415f,.50f,DuskMint);
            }
            float elapsed=Time.unscaledTime-_loadStarted;
            float walk=Mathf.Repeat(elapsed*5f,_tracks.Length);
            for (int i=0;i<_tracks.Length;i++)
            {
                float age=Mathf.Repeat(walk-i+.65f,_tracks.Length);
                float glow=_flashIndex==0 ? .7f : Mathf.SmoothStep(0f,1f,age/.65f) *
                    Mathf.SmoothStep(1f,0f,(age-.65f)/3.2f);
                Color color=DuskHoney;
                color.a=.24f+.76f*glow;
                _tracks[i].color=color;
                _tracks[i].transform.localScale=Vector3.one*(.031f+.009f*glow);
            }
        }

        private void HideLoading()
        {
            if (!_loadPanel || !_loadPanel.gameObject.activeSelf) return;
            _loadPanel.gameObject.SetActive(false);
            if (!_status) return;
            _status.gameObject.SetActive(true);
            _placePanel=true;
            UpdateStatusPose();
            if (_menuOpen && _menuSurface && _menuSurface.gameObject.activeSelf && _drawnRow>=0)
                BeginMenuMotion(true,_drawnRow);
        }

        private IEnumerator OpenFirstMenu()
        {
            _launchBusy=true;
            try
            {
                _loadName="CATS ARMAGEDON";
                _loadStep="Готовим меню и арсенал";
                DrawLoading();
                yield return null;
                CreateInterface();
            }
            finally
            {
                _launchBusy=false;
                HideLoading();
            }
        }

        private void LaunchFromMenu(int item)
        {
            if (_launchBusy || _sceneLoading) return;
            StartCoroutine(LaunchSequence(item));
        }

        private IEnumerator LaunchSequence(int item)
        {
            bool play=item is 0 or 37 or 38;
            bool quick=item==0 && ArenaLanes.Count==0;
            bool range=item==73 || quick && _mode==Mode.Practice;
            bool side=item==41 || quick && !range;
            _launchBusy=true;
            try
            {
                _loadName=range ? "Полигон" : side ? SideNames[_sideIndex] :
                    item==31 ? "Объёмная карта" : item==70 ? "Избранная карта" : ArenaName;
                _loadStep=play ? "Готовим бой" : "Готовим поле";
                DrawLoading();
                yield return null;

                if (item==70) { LoadRecipe(); yield break; }
                if (item is 37 or 38)
                {
                    var original=_opening;
                    ResetMatch(true);
                    _preparedDeployment=item==37 ? original : FindDeployment(true);
                    if (_preparedDeployment!=null && _preparedDeployment.Count>0)
                    {
                        var reserved=_preparedDeployment.Select(p=>p.Lane.StandingPoint(p.Offset,p.Lateral)).ToArray();
                        _supplies.Populate(ArenaLanes,reserved:reserved);
                    }
                }
                else
                {
                    if (_fighters.Count>0)
                    {
                        ResetMatch();
                        if (_menuPage==PauseMenu) OpenMenu(page:ArenaMenu);
                    }
                    if (range) CreateRange();
                    else if (side) PlaceSideArena();
                    else if (item==31) PlaceVirtualArena();

                    if (!range && (item==46 || _preparedDeployment==null))
                    {
                        _lanes.RemoveAll(lane => !lane);
                        ClearDeploymentMarkers();
                        foreach (var phase in ArenaSteps(true,false))
                        {
                            _loadStep=phase;
                            DrawLoading();
                            yield return null;
                        }
                        if (quick && _preparedDeployment==null && landscape.seed==0)
                        {
                            _sideIndex=0;
                            _loadName=SideNames[0];
                            int oldScale=_scaleIndex;
                            _scaleIndex=2;
                            landscape.seed=137;
                            try
                            {
                                PlaceSideArena();
                                foreach (var phase in ArenaSteps(true,false))
                                {
                                    _loadStep=phase;
                                    DrawLoading();
                                    yield return null;
                                }
                            }
                            finally { landscape.seed=0; _scaleIndex=oldScale; }
                        }
                        if (_preparedDeployment==null || !play)
                        {
                            ShowPreparedArena();
                            yield break;
                        }
                        ApplyEnvironmentMode();
                    }
                    if (!play || range && _preparedDeployment==null) yield break;
                }

                _loadStep="Выводим отряды на поле";
                DrawLoading();
                yield return null;
                _menuOpen=false;
                RestartGame();
            }
            finally
            {
                _launchBusy=false;
                HideLoading();
            }
        }
    }
}
