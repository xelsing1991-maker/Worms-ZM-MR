using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        // Координаты общей нижней панели. Границы кнопок одновременно задают их область нажатия.
        private const float DockWidth=1.36f, DockHeight=.092f, DrawerTop=.281f;
        private static readonly Rect ArmoryRect=new(.345f,-.033f,.186f,.066f);
        private static readonly Rect PauseRect=new(.542f,-.033f,.125f,.066f);
        private Sprite _dockShape;
        private SpriteRenderer _hpFill,_powerFill,_powerTrack;
        private TextMesh _dockName,_dockHealth,_dockTurn,_dockClock,_dockWeapon,_dockInfo,
            _dockAim,_dockHint,_dockMessage,_armoryLabel,_dockCancel;
        private static readonly Color DockQuiet=new Color32(184,210,226,255);
        private static readonly Color DockAlert=new Color32(255,137,108,255);
        private string _combatNotice, _flightCommand;
        private WeaponType? _playedWeapon;
        private int _allyLoss, _fuseTenths=-1;
        private bool _dockDirty=true;
        private int _dockSeconds=-1,_dockHp=-1,_dockShield=-1,_matchSecondsLeft=-1;
        private BattleFighter _dockOwner;
        private Vector3 _drawerEye,_drawerForward;
        private float _drawerOpened;

        private SpriteRenderer DockPlate(Transform parent,Rect area,int order,Color tint)
        {
            var plate=MenuStamp(parent,_dockShape,order,tint);
            plate.drawMode=SpriteDrawMode.Sliced;
            plate.size=area.size;
            plate.transform.localPosition=area.center;
            return plate;
        }

        private TextMesh DockType(Transform parent,bool bold=true)
        {
            var t=DisplayType(parent,"",0,.1f,1f,DuskPaper,6);
            t.fontSize=72;
            t.richText=false;
            t.fontStyle=bold ? FontStyle.Bold : FontStyle.Normal;
            return t;
        }

        // Размер не зависит от длины соседних подписей. Длинное имя ужимается только в своей колонке.
        private static void DockText(TextMesh t,string value,float x,float y,float width,float height,Color tint)
        {
            t.transform.localPosition=new Vector3(x,y,-.005f);
            t.color=tint;
            if (t.text!=value) t.text=value;
            if (string.IsNullOrEmpty(value)) return;
            var bounds=t.GetComponent<Renderer>().localBounds.size;
            t.transform.localScale=Vector3.one*Mathf.Min(width/Mathf.Max(.001f,bounds.x),
                height/Mathf.Max(.001f,bounds.y));
        }

        private void CreateCombatDock()
        {
            var texture=_focusSprite.texture;
            _dockShape=Sprite.Create(texture,_focusSprite.rect,Vector2.one*.5f,800f,0,
                SpriteMeshType.FullRect,new Vector4(12,12,12,12));
            var root=_battleButtons;
            DockPlate(root,new Rect(-DockWidth/2,-DockHeight/2,DockWidth,DockHeight),-3,
                new Color32(14,26,50,239));
            DockPlate(root,new Rect(-.394f,-.035f,.002f,.07f),0,new Color32(69,94,122,230));
            DockPlate(root,new Rect(-.27f,-.035f,.002f,.07f),0,new Color32(69,94,122,230));
            var heart=MenuStamp(root,CombatIcons.Get(CombatMark.Heal),3,Color.white);
            heart.transform.localPosition=new Vector3(-.638f,.006f,0);
            heart.transform.localScale=Vector3.one*.047f;
            _dockName=DockType(root);
            _dockHealth=DockType(root);
            _dockTurn=DockType(root);
            _dockClock=DockType(root,false);
            _dockWeapon=DockType(root);
            _dockInfo=DockType(root,false);
            _dockAim=DockType(root);
            _dockHint=DockType(root,false);
            _dockMessage=DockType(root);
            _dockCancel=DockType(root,false);
            DockText(_dockCancel,_desktop ? "ПКМ · отменить заряд" : "B · отменить заряд",.505f,0,.305f,.028f,DockQuiet);
            DockPlate(root,new Rect(-.658f,-.035f,.244f,.008f),0,new Color32(56,76,101,255));
            _hpFill=DockPlate(root,new Rect(-.658f,-.035f,.244f,.008f),1,DuskMint);
            _powerTrack=DockPlate(root,new Rect(.126f,-.036f,.198f,.006f),0,new Color32(56,76,101,255));
            _powerFill=DockPlate(root,new Rect(.126f,-.036f,.198f,.006f),1,DuskHoney);
            _weaponIcon.transform.SetParent(root,false);
            _weaponIcon.transform.localPosition=new Vector3(-.209f,0,-.002f);
            _weaponIcon.sortingOrder=2;
            _armoryButton=DockPlate(root,ArmoryRect,1,DuskHoney);
            _pauseButton=DockPlate(root,PauseRect,1,new Color32(45,69,101,255));
            _armoryLabel=DockType(_armoryButton.transform);
            DockText(DockType(_pauseButton.transform),"Пауза",0,0,.103f,.029f,DuskPaper);
        }

        private static void Meter(SpriteRenderer fill,float left,float width,float fraction)
        {
            float length=width*Mathf.Clamp01(fraction);
            fill.enabled=length>.0001f;
            if (!fill.enabled) return;
            fill.size=new Vector2(length,fill.size.y);
            fill.transform.localPosition=new Vector3(left+length*.5f,fill.transform.localPosition.y,0);
        }

        private void PlaceCombatDock(Transform head)
        {
            var root=_status.transform;
            if (_weaponPicker) FrameDrawer();
            if (_desktop)
            {
                const float depth=.24f;
                float half=depth*Mathf.Tan(_desktop.fieldOfView*.5f*Mathf.Deg2Rad);
                float scale=2f*half*Mathf.Min(1.02f,.96f*_desktop.aspect/DockWidth);
                root.localScale=Vector3.one*scale;
                root.SetPositionAndRotation(head.position+head.forward*depth-
                    head.up*(half*.966f-DockHeight*scale*.5f),head.rotation);
            }
            else if (!_weaponPicker || _drawerForward==Vector3.zero ||
                (head.position-_drawerEye).sqrMagnitude>.09f || Vector3.Dot(head.forward,_drawerForward)<.76f)
            {
                // На время выбора фиксируем лоток в пространстве, чтобы он не уходил от луча при наклоне головы.
                _drawerEye=head.position;
                _drawerForward=head.forward;
                var position=head.position+head.forward*.91f-head.up*.39f;
                root.localScale=Vector3.one*.81f;
                root.SetPositionAndRotation(position,Quaternion.LookRotation(position-head.position,head.up));
            }
            if (_weaponPicker)
            {
                float slide=1f-Mathf.SmoothStep(0f,1f,(Time.unscaledTime-_drawerOpened)/.13f);
                _weaponGrid.localPosition=new Vector3(0,-.033f*slide,-.004f);
            }
        }

        // Та же плоскость взгляда, что и у BattleFighter.PlaceBadge. На Quest лоток может быть наклонён.
        private Rect CombatDockBounds(Transform eye)
        {
            if (!_battleButtons || !_battleButtons.gameObject.activeInHierarchy) return default;
            var root=_battleButtons;
            float top=_weaponPicker ? DrawerTop+_weaponGrid.localPosition.y : DockHeight*.5f;
            float bottom=-DockHeight*.5f;
            var min=new Vector2(float.MaxValue,float.MaxValue);
            var max=new Vector2(float.MinValue,float.MinValue);
            for (int i=0;i<4;i++)
            {
                var point=root.TransformPoint(new Vector3((i%2-.5f)*DockWidth,i<2 ? bottom : top,0));
                var local=eye.InverseTransformPoint(point);
                if (local.z<.01f) return default;
                Vector2 projected=new Vector2(local.x,local.y)/local.z;
                min=Vector2.Min(min,projected);
                max=Vector2.Max(max,projected);
            }
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y+.007f);
        }

        private void DockWeaponArt(WeaponType type)
        {
            if (_displayedWeapon!=type || !_weaponIcon.sprite)
            {
                _displayedWeapon=type;
                CatArmory.SetIcon(_weaponIcon,type,Color.white);
            }
            bool special=WeaponBalance.Get(type).Special;
            _hudAttack.gameObject.SetActive(!special);
            if (!special) _hudAttack.sprite=CombatIcons.Get(CombatIcons.Attack(type));
            var size=_weaponIcon.sprite.bounds.size;
            _weaponIcon.transform.localScale=Vector3.one*Mathf.Min(.078f/size.x,.061f/size.y);
        }

        private void UpdateCombatDock()
        {
            int seconds=Mathf.Max(0,Mathf.CeilToInt(_turnRemaining));
            int left=Mathf.Max(0,Mathf.CeilToInt(matchSeconds-_elapsed));
            bool ready=HumanTurn && !_busy && !_active.IsJumping && _chargeStartedAt<0;
            if (_armoryButton.gameObject.activeSelf!=ready) _armoryButton.gameObject.SetActive(ready);
            bool charging=_chargeStartedAt>=0 && !_busy;
            if (_dockCancel.gameObject.activeSelf!=charging) _dockCancel.gameObject.SetActive(charging);
            bool pause=!_busy && _chargeStartedAt<0;
            if (_pauseButton.gameObject.activeSelf!=pause) _pauseButton.gameObject.SetActive(pause);
            bool changed=_dockOwner!=_active;
            if (changed || _dockHp!=_active.Health || _dockShield!=_active.Shield)
            {
                _dockOwner=_active;
                _dockHp=_active.Health;
                _dockShield=_active.Shield;
                float fraction=_dockHp/(float)Mathf.Max(1,_active.MaxHealth);
                var team=Color.Lerp(Colors[_active.Team],Color.white,.4f);
                DockText(_dockName,_active.DisplayName,-.511f,.021f,.19f,.027f,team);
                DockText(_dockHealth,_dockShield>0 ? $"{_dockHp}   Щит {_dockShield}" : $"{_dockHp} / {_active.MaxHealth}",-.511f,-.01f,.19f,.031f,
                    fraction<=.25f ? DockAlert : (Color)DuskPaper);
                Meter(_hpFill,-.658f,.244f,fraction);
                _hpFill.color=fraction<=.25f ? DockAlert : team;
            }
            if (changed || _dockSeconds!=seconds || _matchSecondsLeft!=left)
            {
                _dockSeconds=seconds;
                _matchSecondsLeft=left;
                DockText(_dockTurn,$"{seconds} с",-.332f,.014f,.109f,.039f,seconds<=7 ? DockAlert : (Color)DuskHoney);
                DockText(_dockClock,_sudden ? "Финал" : Clock(left),-.332f,-.022f,.106f,.024f,left<=30 ? DockAlert : DockQuiet);
            }
            var command=HumanTurn && _phase==Phase.Action && _active.Health>0 ? BattleProjectile.FlightCommand : null;
            bool steering=HumanTurn && _volley!=null && CanSweep(_volleyType);
            int tenths=BattleProjectile.FuseTenths;
            if (!_dockDirty && !changed && command==_flightCommand && _fuseTenths==tenths) return;
            _fuseTenths=tenths;
            _flightCommand=command;
            _dockDirty=false;
            DockText(_armoryLabel,_weaponPicker ? "Свернуть" : _desktop ? "Оружие  Q" : "Оружие  LT",
                0,0,.162f,.029f,DuskInk);
            bool message=!_weaponPicker && (!HumanTurn || _busy || !string.IsNullOrEmpty(_combatNotice));
            bool result=message && _playedWeapon.HasValue && _busy && !_betweenTurns;
            _dockMessage.gameObject.SetActive(message && !result);
            _weaponIcon.gameObject.SetActive(!message || result);
            _dockWeapon.gameObject.SetActive(!message || result);
            _dockInfo.gameObject.SetActive(!message || result);
            if (!result)
            {
                _dockAim.gameObject.SetActive(!message && !_weaponPicker);
                _dockHint.gameObject.SetActive(!message && !_weaponPicker);
            }
            _powerTrack.enabled=_powerFill.enabled=false;
            if (result)
            {
                var shot=_playedWeapon.Value;
                DockWeaponArt(shot);
                int damage=Mathf.Max(0,_active.Score-_scoreAtStart);
                DockText(_dockWeapon,WeaponName(shot),.014f,.016f,.331f,.032f,DuskPaper);
                DockText(_dockInfo,steering ? $"Очередь  {_round} / {_volley.rounds}" : _combatNotice ?? "Ход продолжается",.014f,-.017f,.33f,.027f,DockQuiet);
                string cue=command==null ? "" : (_desktop ? "ЛКМ  " : "RT  ")+command;
                if (steering) cue=_desktop ? "↑ ↓  Вести огонь" : "Стик · вести огонь";
                string total=damage>0 ? $"Урон  {damage}" : "";
                if (_healedByShot>0) total+=total.Length>0 ? $"  ·  +{_healedByShot} HP" : $"Лечение  +{_healedByShot}";
                if (_allyLoss>0) total+=(total.Length>0 ? "  ·  " : "")+$"Своим  {_allyLoss}";
                if (tenths>=0)
                    cue=(cue.Length==0 ? "Взрыв через " : cue+"  ·  ")+$"{tenths*.1f:0.0} с";
                _dockAim.gameObject.SetActive(cue.Length>0);
                _dockHint.gameObject.SetActive(total.Length>0);
                if (cue.Length>0)
                {
                    DockText(_dockAim,cue,.423f,total.Length>0 ? .017f : 0f,.406f,.033f,DuskMint);
                }
                if (total.Length>0)
                {
                    DockText(_dockHint,total,.423f,cue.Length>0 ? -.018f : 0f,.418f,.033f,
                        _allyLoss>0 ? DockAlert : damage==0 ? (Color)DuskMint : (Color)DuskHoney);
                }
                return;
            }
            if (message)
            {
                DockText(_dockMessage,_combatNotice ?? (_busy ? "Итоги хода" : "Бот выбирает действие"),
                    .039f,0,.56f,.039f,DuskPaper);
                return;
            }
            var type=_weaponPicker ? _pendingWeapon : _weapon;
            var p=WeaponBalance.Get(type);
            DockWeaponArt(type);
            DockText(_dockWeapon,p.name,-.022f,.016f,.262f,.032f,DuskPaper);
            string ammo=Unlimited || p.ammo<0 ? "∞" : _ammo[_turnTeam,(int)type].ToString();
            if (_weaponPicker)
            {
                DockText(_dockInfo,AttackHint(p),-.022f,-.017f,.265f,.026f,DuskMint);
                return;
            }
            string info=$"Запас  {ammo}";
            if (p.hitscan && p.Alternate!=null)
                info+=_previewAlt ? "   ◆ "+p.Alternate :
                    type==WeaponType.Shotgun && _active.Frozen ? "   Лапы скованы" :
                    (_desktop ? "   Shift · " : "   Л. хват · ")+p.Alternate;
            if (p.Targeted && !p.Special) info+="   "+StrikeOptions(p);
            if (CanTuneFuse(type)) info+=$"   {(_desktop ? "Shift" : "Л. хват")} ↕ {GetWeaponFuse(type):0.0} с";
            if (p.ballistic && _wind.magnitude>=.05f && (!CanTuneFuse(type) || !LeftGrip))
            {
                var right=_rig && _rig.centerEyeAnchor ? _rig.centerEyeAnchor.right : Vector3.right;
                float lateral=Vector3.Dot(_wind,right),depth=Vector3.Dot(_wind,Vector3.Cross(right,Vector3.up));
                string arrow=Mathf.Abs(lateral)>Mathf.Abs(depth) ? (lateral>0?"→":"←") : (depth>0?"↑":"↓");
                info+=CanTuneFuse(type) ? $"   {arrow}{_wind.magnitude:0.0}" : $"   Ветер {arrow} {_wind.magnitude:0.0} м/с²";
            }
            DockText(_dockInfo,info,-.022f,-.017f,.262f,.026f,_previewAlt && p.hitscan ? (Color)DuskMint : DockQuiet);
            if (p.Special)
            {
                string aimText=_aimBlocked ? _cast.Error : _grab ? "Бросок" :
                    p.Type==WeaponType.Waygates ? _gateEntry.HasValue ? "2 / 2   Выход" : "1 / 2   Вход" :
                    p.Type==WeaponType.SkipFish ? $"Отскоков  {_cast.Reflections}" :
                    _cast.Unit ? _cast.Unit.DisplayName : p.Type==WeaponType.Prism ?
                    $"Отражений  {_cast.Reflections}" : $"До {p.range:0.##} м";
                string control=PickingSecondPoint ? (_desktop ? "ПКМ · отмена" : "B · отмена") :
                    _friendlyAim ? "Свои в зоне" : p.Type==WeaponType.GravityGlove ? "Захвати врага" :
                    _castHits.Count>0 && _castHits[0].Damage!=0 && !_aimBlocked ?
                    RelicImpactHint() :
                    _desktop ? "Мышь / стрелки" : "Луч / стик";
                DockText(_dockAim,aimText,.225f,.017f,.203f,.03f,_aimBlocked ? DockAlert : (Color)DuskHoney);
                DockText(_dockHint,control,.225f,-.017f,.206f,.025f,_friendlyAim ? DockAlert : (Color)DuskMint);
                return;
            }
            bool power=!p.Targeted && !p.hitscan && !p.placed;
            float fractionPower=power ? Mathf.InverseLerp(p.minSpeed,p.maxSpeed,CurrentShotSpeed()) : 0f;
            string aim=p.Targeted ? $"{p.StrikeMode} × {p.strikes}" : p.placed ?
                $"{GetWeaponFuse(type):0.#} с  ·  {_placementReach*100:0} см" : _fineAim ? $"{_aimAngle:0.0}°" : $"{_aimAngle:0}°";
            if (power)
            {
                aim+=$"    {Mathf.RoundToInt(fractionPower*100)}%";
                _powerTrack.enabled=true;
                Meter(_powerFill,.126f,.198f,fractionPower);
            }
            else if (p.hitscan && _directRange>0) aim+=$"   {_directRange:0.00} м";
            string hint=_fineAim ? "Точный прицел" : "";
            if (_aimBlocked) hint=p.Targeted ? "Нужна суша" : p.placed ? "Нет опоры" : "Ствол перекрыт";
            else if (_friendlyAim) hint=PreviewVisible && _atRisk>0 ? $"Свои  ≈−{_atRisk} HP" : "Свои в зоне";
            else if (_chargeStartedAt>=0) hint=_desktop ? "Отпусти ЛКМ" : "Отпусти RT";
            else if (p.hitscan && _salvePreview)
                hint=_predictedHealing>0 ? $"+{_predictedHealing} HP · снять лёд" : "Снять замедление";
            else if (p.hitscan && PreviewVisible && _directHits>0)
            {
                int count=ShotCount(p,_previewAlt);
                hint=(count>1 ? $"{_directHits}/{count}  ·  " : _pinPreview ? "Скован · " : "")+
                    (_directDamage>0 ? $"−{_directDamage} HP" : "Щит");
            }
            else if (_previewAlt && p.hitscan) hint=AlternateHint(type);
            else if (p.hitscan && !_fineAim) hint=_desktop ? "R  ·  взять цель" : "X  ·  взять цель";
            else if (p.flight==FlightKind.Magnet)
                hint=(_desktop ? "R  ·  " : "X  ·  ")+(_magnetLock ? _magnetLock.DisplayName : "Выбрать цель");
            else if (PreviewVisible && (_predictedLoss>0 || _predictedHealing>0))
                hint=(_predictedLoss>0 ? $"≈−{_predictedLoss}" : "")+
                     (_predictedHealing>0 ? (_predictedLoss>0 ? " / " : "≈")+$"+{_predictedHealing}" : "")+" HP";
            else if (p.Targeted && !_fineAim) hint=_desktop ? "R · сменить цель" : "X · сменить цель";
            else if (power && _manualPower && !_pressToFire) hint=_desktop ? "ПКМ · заряд" : "B · заряд";
            DockText(_dockAim,aim,.225f,hint.Length>0 ? .018f : .005f,.2f,.032f,DuskHoney);
            DockText(_dockHint,hint,.225f,power ? -.013f : -.017f,.206f,.025f,
                _aimBlocked || _friendlyAim ? DockAlert : (Color)DuskMint);
        }
        private string RelicImpactHint()
        {
            var hit=_castHits[0];
            if (hit.Damage<0) return $"+{-hit.Damage} HP";
            int amount=hit.Unit.HealthLoss(hit.Damage);
            if (amount==0) return hit.Unit.Shield>0 ? "Щит" : "Девятая жизнь";
            return _castHits.Count>1 ? $"Целей {_castHits.Count}  ·  −{amount} HP" : $"−{amount} HP";
        }
    }
}
