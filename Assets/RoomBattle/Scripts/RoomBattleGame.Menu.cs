using System;
using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        private const float StepEdge = 0.235f;
        private float RowPitch => _menuPage==MainMenu ? .066f : .052f;
        private bool LaunchMenu => _menuPage==MainMenu || _menuPage==ArenaMenu ||
            _menuPage==StandardPage || _menuPage==AdvancedPage;

        private int _helpTopic;
        private static readonly string[] HelpTopics={ "Основы", "Арсенал", "Прицел", "Выстрел", "Приёмы" };

        private string HelpText() => _helpTopic switch
        {
            0=>_desktop ?
                "A/D   ·   ходьба, в 3D клавиши WASD\nПробел   ·   прыжок по ходу движения\nTab   ·   сменить кота до выстрела\nКолесо   ·   масштаб, зажми для сдвига\nF   ·   к бойцу       Home   ·   всё поле\nP   ·   пауза       Esc дважды   ·   пас\nОставь на поле свою команду." :
                "Левый стик   ·   ходьба\nA   ·   прыжок по ходу движения\nY   ·   сменить кота до выстрела\nНажми левый стик для окна бойца.\nНажми правый стик для обзора.\nMenu   ·   пауза     B дважды   ·   пас\nОставь на поле свою команду.",
            1=>_desktop ?
                "Q   ·   открыть арсенал\nF1–F8   ·   перейти к разделу\nКолесо или A/D   ·   листать страницы\n1–0 или щелчок   ·   взять оружие\nУстановку выбирай над зарядами.\nФорма полёта зависит от установки.\nЦветной знак показывает эффект." :
                "LT   ·   открыть арсенал\nX и Y   ·   менять разделы\nЛевый стик   ·   листать страницы\nЛуч и RT   ·   взять оружие\nУстановку выбирай над зарядами.\nФорма полёта зависит от установки.\nЦветной знак показывает эффект.",
            2=>_desktop ?
                "↑ ↓   ·   угол      Alt   ·   мышь\nCtrl   ·   точная настройка\nЛКМ   ·   удержи для заряда и отпусти\nПКМ   ·   отменить заряд или захват\nR   ·   следующая доступная цель\nShift + ← →   ·   сила или наклон\nShift + ↑ ↓   ·   запал или шаг залпа" :
                "Правый стик   ·   угол или метка\nПравый хват   ·   точная настройка\nRT   ·   удержи для заряда и отпусти\nB   ·   отменить заряд или захват\nX   ·   следующая доступная цель\nЛевый хват и ← →   ·   сила или наклон\nЛевый хват и ↑ ↓   ·   запал или шаг",
            3=>_desktop ?
                "Shift и ЛКМ   ·   второй режим ствола\n↑ ↓   ·   вести очередь по цели\nЛКМ в полёте   ·   один манёвр\nНазвание команды видно на панели.\nКрасная линия предупреждает о своих.\nУкрытия сдерживают взрыв.\nЗа щитом кот теряет меньше HP." :
                "Левый хват и RT   ·   второй режим\nПравый стик   ·   вести очередь\nRT в полёте   ·   один манёвр\nНазвание команды видно на панели.\nКрасная линия предупреждает о своих.\nУкрытия сдерживают взрыв.\nЗа щитом кот теряет меньше HP.",
            _=>"Рука титана   ·   выбери врага, затем\nукажи, куда его бросить.\nРикошет от стены обходит укрытие.\nПримани котов красной точкой к мине.\nМороз тушит огонь. Кувалда бьёт\nсильнее по замороженной цели.\nСверхновая оставляет ход на побег."
        };

        private Sprite MenuItemIcon(int item)
        {
            if (!_menuAtlas) CreateMenuAtlas();
            if (item is 34 or 47 or 90 or 91) return _infoGlyph;
            if (item==72) return _chartGlyph;
            if (item==82) return _exitGlyph;
            string icon=item switch {
                12 or 53 or 54 or 55 or 56 or 83 => "users",
                13 or 16 or 48 or 71 or 80 => "layers",
                18 => "shuffle", 20 => "timer", 21 => "crosshair",
                _ => item<MenuIconNames.Length ? MenuIconNames[item] : "settings"
            };
            return RoomBattleArt.GetResourceSprite("MenuIcons/"+icon);
        }
        private Transform _menuSurface, _homeArt;
        private SpriteRenderer _menuPlate, _menuArt;
        private TextMesh _heading, _description, _instructions;
        private readonly SpriteRenderer[] _strips = new SpriteRenderer[10];
        private readonly SpriteRenderer[] _rowIcons = new SpriteRenderer[10];
        private readonly TextMesh[] _names = new TextMesh[10], _values = new TextMesh[10];
        private float _topRow, _stickUntil, _panelScale;
        private int _lastHover = -1;
        private bool _placePanel = true, _sidePanel;
        private Vector3 _menuOrigin, _menuForward;
        private bool ShowMenuArt => (_menuPage==CatsPage || _menuPage==MainMenu && _lanes.Count==0)
            && (!_desktop || _desktop.aspect>=1.36f);
        private bool InspectingBoard => _menuPage == ArenaMenu && LeftGrip;

        private void CreateMenuRows()
        {
            if (!_menuAtlas) CreateMenuAtlas();
            _menuSurface = new GameObject("Меню").transform;
            _menuSurface.SetParent(_status.transform,false);
            SpriteRenderer Plate(int order)
            {
                var s = new GameObject("Панель").AddComponent<SpriteRenderer>();
                s.transform.SetParent(_menuSurface,false);
                s.sprite = _panelSprite;
                s.sortingOrder = order;
                return s;
            }
            TextMesh Text(TextAnchor anchor)
            {
                var t = new GameObject("Текст").AddComponent<TextMesh>();
                t.transform.SetParent(_menuSurface,false);
                t.anchor = anchor;
                t.alignment = anchor == TextAnchor.MiddleRight ? TextAlignment.Right : TextAlignment.Left;
                t.fontSize = 60;
                t.characterSize = 0.005f;
                t.GetComponent<Renderer>().sortingOrder = 5;
                return t;
            }
            _menuPlate = Plate(0);
            _menuPlate.sprite=_nightPlate;
            _focusPaw=MenuStamp(_menuSurface,_pawPrint,6,DuskHoney);
            _menuArt = Plate(3);
            _heading = Text(TextAnchor.MiddleLeft);
            _description = Text(TextAnchor.MiddleLeft);
            _instructions = Text(TextAnchor.MiddleLeft);
            for (int i=0;i<_strips.Length;i++)
            {
                _strips[i] = Plate(2);
                _rowIcons[i] = Plate(4);
                _rowIcons[i].transform.localScale = Vector3.one*.034f;
                _names[i] = Text(TextAnchor.MiddleLeft);
                _values[i] = Text(TextAnchor.MiddleRight);
            }
        }

        private static void Put(TextMesh t, string value, float x, float y, float width, float scale, Color color)
        {
            t.transform.localPosition = new Vector3(x,y,-0.005f);
            t.text = value;
            t.color = color;
            float w = t.GetComponent<Renderer>().localBounds.size.x;
            t.transform.localScale = Vector3.one * Mathf.Min(scale, width / Mathf.Max(0.001f,w));
        }

        private void DrawMenu(string title,string subtitle,string[] labels,string[] values,bool dialog=false)
        {
            if (!_menuSurface) CreateMenuRows();
            if (!_launchBusy && !_sceneLoading && _loadPanel && _loadPanel.gameObject.activeSelf)
                _loadPanel.gameObject.SetActive(false);
            if (!_status.gameObject.activeSelf) _status.gameObject.SetActive(true);
            bool opening=dialog || !_menuSurface.gameObject.activeSelf || _drawnPage==null;
            int highlight=dialog ? 0 : _menuIndex;
            if (_homeArt && (_menuPage==CatsPage || _menuPage==MainMenu)) ShowCats();
            bool dock = _menuPage == ArenaMenu || _menuPage == PauseMenu || _menuPage == DrawnEditMenu || _menuPage == EditMenu;
            if (!_menuSurface.gameObject.activeSelf || dock != _sidePanel) _placePanel = true;
            _sidePanel = dock;
            _menuSurface.gameObject.SetActive(true);
            _statusRenderer.enabled = false;
            if (_statusBackdrop) _statusBackdrop.gameObject.SetActive(false);
            _weaponGrid.gameObject.SetActive(false);
            _battleButtons.gameObject.SetActive(false);
            _menuLogo.gameObject.SetActive(false);
            _weaponIcon.gameObject.SetActive(false);
            if (_trajectory) _trajectory.enabled = false;
            if (_blastPreview) _blastPreview.enabled = false;
            if (_menuPage == PauseMenu && string.IsNullOrEmpty(subtitle))
            {
                Array.Clear(_alive,0,_alive.Length);
                foreach (var f in _fighters) if (f && f.Health>0) _alive[f.Team]++;
                for (int i=0;i<teamCount;i++) subtitle += (i==0 ? "" : i%4==0 ? "\n" : "   ·   ")+Teams[i]+" "+_alive[i];
            }
            subtitle = WrapLines(subtitle ?? "",40);
            int lines = string.IsNullOrEmpty(subtitle) ? 0 : subtitle.Split('\n').Length;
            float height = 0.144f + lines * 0.031f + labels.Length * RowPitch;
            // При переключении режима держим верхнюю строку на месте под лучом.
            float shift=_menuPage==LocalFightMenu ? .5f*RowPitch : 0f;
            float top = height/2+shift;
            _menuPlate.transform.localPosition=Vector3.up*shift;
            _topRow = top-0.108f-lines*0.031f;
            _panelScale = Mathf.Min(dock ? 0.86f : 1f, 0.585f/height);
            _menuPlate.transform.localScale = new Vector3(.676f,height/_nightPlate.bounds.size.y,1f);
            Color teal=DuskMint, gold=DuskHoney;
            Put(_heading,"<b>"+title+"</b>",-.279f,top-.045f,.45f,1.33f,DuskPaper);
            Put(_description,subtitle,-0.282f,top-0.074f-lines*0.0155f,
                _menuPage==MainMenu || _menuPage==CatsPage ? .463f : .565f,.88f,teal);
            int selected = _menuPage[_menuIndex];
            bool island = selected == 80 || _menuPage == SidePage && _sideIndex >= IslandCatalog.FirstMap;
            _menuArt.sprite = island ? IslandCatalog.Get(1003 + 15*(Mathf.Max(0,_sideIndex-IslandCatalog.FirstMap)%4)).Sprite :
                _menuPage == MainMenu || _menuPage==CatsPage ? CatCatalog.Image(_menuPage==CatsPage?_captain:_crew[0]) : _menuIcon;
            if (_menuArt.sprite)
            {
                var size = _menuArt.sprite.bounds.size;
                _artScale = Vector3.one * Mathf.Min(0.108f/size.x,0.064f/size.y);
                _menuArt.transform.localPosition = new Vector3(0.245f,top-(_menuPage==MainMenu||_menuPage==CatsPage?.075f:.046f),-0.003f);
            }
            for (int i=0;i<_strips.Length;i++)
            {
                bool used = i<labels.Length;
                _names[i].gameObject.SetActive(used);
                _values[i].gameObject.SetActive(used);
                _strips[i].gameObject.SetActive(used);
                bool withIcon=used && !dialog && (LaunchMenu || _menuPage==InfoMenu || _menuPage==PauseMenu) && !IsConfigurableMenuItem(_menuPage[i]);
                _rowIcons[i].gameObject.SetActive(withIcon);
                if (!used) continue;
                bool focus = i == highlight;
                int item = dialog ? (i==0 ? selected : 9) : _menuPage[i];
                bool locked = BlockedReason(item) != null;
                bool adjust = IsConfigurableMenuItem(item);
                float y = _topRow-i*RowPitch;
                _strips[i].transform.localPosition = new Vector3(0,y,-0.001f);
                _strips[i].transform.localScale = new Vector3(.609f,(RowPitch-.006f)/_ticket.bounds.size.y,1);
                _strips[i].sprite = _ticket;
                bool start=LaunchMenu && item==0;
                _strips[i].color = focus ? (locked ? new Color(.45f,.55f,.65f) : gold) :
                    start ? new Color(.084f,.51f,.51f,1f) : new Color(.45f,.68f,.89f,locked ? .035f : i%2==0 ? .12f : .075f);
                Color color = focus ? (Color)DuskInk :
                    locked ? new Color(.58f,.67f,.78f) : (Color)DuskPaper;
                if (withIcon)
                {
                    _rowIcons[i].sprite=MenuItemIcon(item);
                    _rowIcons[i].transform.localPosition=new Vector3(-.26f,y,-.003f);
                    _rowIcons[i].color=focus || locked ? color : start ? Color.white : teal;
                }
                string name = focus || start ? "<b>"+labels[i]+"</b>" : labels[i];
                bool summary=withIcon && values[i].Length>0;
                float labelWidth=adjust ? .296f : summary ? .294f : withIcon ? .44f : .533f;
                Put(_names[i],(adjust ? "‹   " : "")+name,withIcon ? -.225f : -.273f,y,
                    labelWidth,_menuPage==MainMenu ? 1.12f : 1.02f,color);
                string hint=dialog ? values[i] : adjust || summary ? values[i]+"   ›" :
                    start ? (_desktop ? "Enter" : "A / RT") : item==9 || item==82 ? "" : "›";
                Put(_values[i],hint,.276f,y,summary ? .19f : .25f,start ? .86f : .98f,
                    locked || focus || start ? color : teal);
            }
            string help = dialog ? (_desktop ? "Можно выбрать мышью" : "Наведи луч и нажми RT") :
                BlockedReason(selected) ?? (selected==12 ? "Режим, карта, отряд и сложность" :
                selected==51 ? "Команды, правила матча и управление" :
                selected==54 ? (_desktop ? "A/D  сменить режим    Enter  следующий" : "Стик ‹ ›   или   A  сменить режим") :
                _menuPage==HelpMenu ? (_desktop ? "A/D  листать     Esc  назад" : "Левый стик  листать     B  назад") :
                selected==90 ? "Приёмы, управление и результаты боёв" :
                selected == 81 ?
                (_desktop ? "В бою  ·  колесо мыши    F  к бойцу    Home  обзор" : "Дистанция до новой боковой карты") :
                _menuPage == ArenaMenu ?
                (_desktop ? "Shift  ·  осмотреть поле" : "Левый хват  ·  осмотреть поле") :
                _menuPage==MainMenu ? (_desktop ? "W/S  выбор     Enter  открыть" : "Луч + RT   или   стик + A") :
                _desktop ? "W/S  выбор     A/D  изменить     Enter     Esc" :
                IsConfigurableMenuItem(selected) ? "‹  ›  изменить      A  выбрать      B  назад" :
                "Луч + RT  выбрать      B  назад");
            Put(_instructions,help,-0.28f,top-height+0.035f,0.56f,0.83f,teal);
            _lastStatus = title+" "+subtitle+" · "+labels[highlight]+" "+values[highlight];
            Debug.Log("ROOM_BATTLE: "+_lastStatus.Replace('\n',' '));
            PositionMenu();
            _valueScale=_values[highlight].transform.localScale;
            BeginMenuMotion(opening,highlight);
        }

        private static string WrapLines(string value,int limit)
        {
            var lines = value.Split('\n');
            for (int i=0;i<lines.Length;i++)
            {
                int start=0;
                while (lines[i].Length-start>limit)
                {
                    int split = lines[i].LastIndexOf(' ',start+limit,limit);
                    if (split<=start) break;
                    lines[i]=lines[i].Remove(split,1).Insert(split,"\n");
                    start=split+1;
                }
            }
            return string.Join("\n",lines);
        }

        private void HideMenuRows()
        {
            if (!_menuSurface || !_menuSurface.gameObject.activeSelf) return;
            _menuSurface.gameObject.SetActive(false);
            _statusRenderer.enabled = true;
        }

        private void PositionMenu()
        {
            _menuSurface.localScale = InspectingBoard ? Vector3.zero : Vector3.one;
            bool showcase = ShowMenuArt;
            if (showcase && !_homeArt) { CreateHomeArt(); ShowCats(); _menuSettled=false; }
            if (_homeArt && _homeArt.gameObject.activeSelf != showcase) _homeArt.gameObject.SetActive(showcase);
            var eye = _rig ? _rig.centerEyeAnchor : RoomBattleArt.View?.transform;
            if (!eye) return;
            _status.transform.localScale = Vector3.one * _panelScale;
            if (!_placePanel && !_desktop && (_menuOrigin-eye.position).sqrMagnitude<0.09f &&
                Vector3.Dot(_menuForward,eye.forward)>0.80f) return;
            _placePanel=false;
            _menuOrigin = eye.position;
            _menuForward = eye.forward;
            float screenHalf = _desktop ? .91f*Mathf.Tan(_desktop.fieldOfView*.5f*Mathf.Deg2Rad)*_desktop.aspect : .91f;
            var offset = _sidePanel ? (_desktop ? Mathf.Clamp(.307f-screenHalf,-.51f,0f) : -.355f) : 0f;
            if (showcase)
            {
                float scale = _desktop ? Mathf.Min(1f,(screenHalf-.33f)/.53f) : .74f;
                offset = -.39f*scale;
                _homeArt.localScale = Vector3.one*scale;
                _homeArt.localPosition = new Vector3(.34f+.434f*scale,.012f,0);
            }
            var center = eye.position + eye.forward*(showcase && !_desktop?1.14f:.91f) + eye.right*offset + eye.up*(_sidePanel ? 0.196f : -0.015f);
            _status.transform.SetPositionAndRotation(center,_desktop ? eye.rotation : Quaternion.LookRotation(center-eye.position,eye.up));
        }

        private int PointedRow(out float x, int? count=null)
        {
            x=0f;
            if (!TryPointAtPanel(_status.transform,out var point) || Mathf.Abs(point.x)>0.305f) return -1;
            int row = Mathf.RoundToInt((_topRow-point.y)/RowPitch);
            if (row<0 || row>=(count ?? VisibleMenuCount())) return -1;
            if (count.HasValue && Mathf.Abs(point.y-(_topRow-row*RowPitch))>(RowPitch-.006f)*.5f)
                return -1;
            x=point.x;
            ShowPanelPointer(_status.transform,point);
            return row;
        }
    }
}
