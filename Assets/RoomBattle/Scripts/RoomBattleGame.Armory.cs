using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        private readonly SpriteRenderer[] _tileMarks = new SpriteRenderer[PageSize];
        private readonly SpriteRenderer[] _flightMarks = new SpriteRenderer[PageSize];
        private readonly TextMesh[] _tilePower = new TextMesh[PageSize];
        private SpriteRenderer _hudAttack, _hitMark, _reachMark;
        private TextMesh _drawerTitle,_drawerHelp;
        private const float SlotPitch=.118f;
        private static readonly int[] SectionPages={0,2,3,4,10,15,19,20};
        private static readonly string[] SectionNames={"Базовые","Реликвии","Техника","Броски","Полёт","Залпы","Коты","Стихии"};
        // Второй ряд делит броски, полёт и залпы по носителю. При переходе между
        // стволами сохраняем заряд и не меняем выбранный слот без подтверждения.
        private readonly SpriteRenderer[] _carrierPlates=new SpriteRenderer[6],_carriers=new SpriteRenderer[6];
        private readonly TextMesh[] _carrierNames=new TextMesh[6];
        private static readonly string[] CarrierNames={ "", "Метеор","Пружина","Липучка","Акула",
            "Десант","Бумеранг","Кузнечик","Магнит","Снежкомёт","Сокол","Волна","Призма","Пузырь","Бур","Армагеддон" };
        private static int CarrierCount(int group) => group is >=3 and <=5 ? SectionPages[group+1]-SectionPages[group] : 0;
        private static Rect CarrierRect(int i,int count)
        {
            float pitch=(count==2 ? .458f : .94f)/count;
            return new Rect(-.666f+i*pitch,.174f,pitch-.005f,.041f);
        }

        private void DrawCarrierTabs(int group,int page)
        {
            int count=group==0 ? 2 : CarrierCount(group);
            _drawerTitle.gameObject.SetActive(count==0);
            _drawerHelp.gameObject.SetActive(count==0 || group==0);
            for (int i=0;i<_carrierPlates.Length;i++)
            {
                bool used=i<count;
                var chip=_carrierPlates[i];
                chip.gameObject.SetActive(used);
                if (!used) continue;
                int at=SectionPages[group]+i;
                var flight=WeaponBalance.Get(PageHeads[at]).flight;
                var rect=CarrierRect(i,count);
                chip.size=rect.size;
                chip.transform.localPosition=rect.center;
                chip.color=page==at ? (Color)DuskHoney : new Color32(33,51,75,255);
                var shot=_carriers[i];
                var symbol=i==0 ? WeaponType.Rocket : WeaponType.ClusterGrenade;
                shot.sprite=group==0 ? CatArmory.Launcher(symbol) : CatArmory.Shot(flight);
                shot.transform.localPosition=new Vector3(-rect.width*.5f+.026f,0f,-.004f);
                shot.transform.localScale=Vector3.one*.034f;
                string title=group==0 ? (i==0 ? "Основные" : "Спецоружие") : CarrierNames[(int)flight];
                DockText(_carrierNames[i],title,.019f,0f,rect.width-.057f,.024f,
                    page==at ? DuskInk : DuskPaper);
            }
        }

        private bool PointAtCarrier(int group,Vector2 point)
        {
            int count=group==0 ? 2 : CarrierCount(group);
            for (int i=0;i<count;i++)
            {
                if (!CarrierRect(i,count).Contains(point)) continue;
                if (TriggerDown) ChangeWeaponPage(SectionPages[group]+i-ArmoryPage);
                return true;
            }
            return false;
        }

        private readonly SpriteRenderer[] _sectionPlates=new SpriteRenderer[SectionPages.Length];
        private readonly TextMesh[] _sectionTexts=new TextMesh[SectionPages.Length];
        private static Rect SectionRect(int i) => new Rect(-.666f+i*.1675f,.222f,.160f,.047f);
        private static int ArmorySection(int page)
        {
            for (int i=SectionPages.Length-1;i>=1;i--) if (page>=SectionPages[i]) return i;
            return 0;
        }

        private void SelectSection(int index)
        {
            int group=(index+SectionPages.Length)%SectionPages.Length;
            int slot=CarrierCount(group)>0 && CarrierCount(ArmorySection(ArmoryPage))>0 ?
                (int)_pendingWeapon-PageStart(ArmoryPage) : 0;
            _pendingWeapon=(WeaponType)(PageStart(SectionPages[group])+slot);
            BattleAudio.Tick();
            ShowWeaponPicker();
            PulseController(.25f,.095f,.028f);
        }

        private static Rect SlotRect(int i,int length) =>
            new Rect((i-length*.5f)*SlotPitch+.003f,.055f,SlotPitch-.006f,.111f);

        private static Rect PageRect(int index) =>
            new Rect(index==0 ? -.667f : .598f,.055f,.069f,.111f);
        private TextMesh _hitValue, _reachValue, _extraEffect;

        private void CreateArmoryMarks()
        {
            _hudAttack=MenuStamp(_weaponIcon.transform,CombatIcons.Get(CombatIcons.Attack(_weapon)),4,Color.white);
            _hudAttack.transform.localPosition=new Vector3(-.395f,.23f,-.004f);
            _hudAttack.transform.localScale=Vector3.one*.39f;

            SpriteRenderer Mark(CombatMark icon) => MenuStamp(_weaponGrid,CombatIcons.Get(icon),6,Color.white);
            DockPlate(_weaponGrid,new Rect(-DockWidth/2,.043f,DockWidth,DrawerTop-.043f),-2,
                new Color32(19,35,62,249));
            for (int i=0;i<SectionPages.Length;i++)
            {
                _sectionPlates[i]=DockPlate(_weaponGrid,SectionRect(i),1,DuskInk);
                _sectionTexts[i]=DockType(_weaponGrid);
            }
            for (int i=0;i<_carrierPlates.Length;i++)
            {
                var rect=CarrierRect(i,_carrierPlates.Length);
                var plate=_carrierPlates[i]=DockPlate(_weaponGrid,rect,1,DuskInk);
                _carriers[i]=MenuStamp(plate.transform,null,4,Color.white);
                _carrierNames[i]=DockType(plate.transform);
            }
            _drawerTitle=DockType(_weaponGrid);
            _drawerHelp=DockType(_weaponGrid,false);
            _hitMark=Mark(CombatMark.Impact);
            _reachMark=Mark(CombatMark.Radius);
            _hitValue=DockType(_weaponGrid);
            _reachValue=DockType(_weaponGrid);
            _extraEffect=DockType(_weaponGrid);
            _extraEffect.fontStyle=FontStyle.Normal;
            for (int i=0;i<PageSize;i++)
            {
                _tileMarks[i]=Mark(CombatMark.Impact);
                _flightMarks[i]=MenuStamp(_weaponTiles[i].transform,null,4,Color.white);
                _tilePower[i]=DockType(_weaponGrid);
            }
        }

        // Урон одного попадания на оптимальной дистанции. Залп не умножает урон по одной цели без ограничения.
        private static string MainHit(WeaponBalance.Profile p)
        {
            if (p.Special && p.damage==0) return p.Type switch {
                WeaponType.Aegis=>"Щит 32", WeaponType.Lantern=>"+30", WeaponType.Barricade=>"55 HP",
                WeaponType.Feather=>"Высота", WeaponType.BoxBridge=>"5 × 22", WeaponType.Catnip=>"+12",
                WeaponType.NineLives=>"1 HP", WeaponType.Rewind=>"+30", WeaponType.RedDot=>"Бег",
                WeaponType.IceWall=>"3 × 36", WeaponType.Waygates=>"Перенос", _=>"Ход"
            };
            if (p.Trick) return p.Type switch {
                WeaponType.Yarn=>"12–24", WeaponType.SkipFish=>"25–46", WeaponType.Toaster=>"26×2",
                WeaponType.Volcano=>"24×5", WeaponType.Sunbeam=>"20×3", _=>p.damage.ToString()
            };
            int power=Mathf.RoundToInt(p.ImpactPower);
            int count=p.Targeted ? p.strikes : p.rounds;
            return count>1 ? $"{power}×{count}" : power.ToString();
        }

        private static string SecondaryHit(WeaponBalance.Profile p)
        {
            if (p.Special) return p.detail;
            float power=p.ImpactPower;
            string note="";
            if (p.fragments>0)
                note=$"{p.fragments} оск. по {Mathf.RoundToInt(p.FragmentPower)}";
            else if (p.payload==Payload.Echo)
                note=$"Повтор до {Mathf.RoundToInt(power*WeaponBalance.EchoPower)}";
            else if (p.payload==Payload.Bloom)
                note=$"Своим до +{Mathf.Min(WeaponBalance.HealLimit,Mathf.RoundToInt(power)*Mathf.Max(1,p.strikes))}";
            else if (p.payload==Payload.Ring)
                note=p.Targeted ? $"Пик урона на {p.RingDistance:0.00} м от центра" :
                    $"Взрыв в {p.RingDistance:0.00} м от врага";
            else if (p.SlowDuration>0)
                note=$"Скорость −{Mathf.RoundToInt((1f-p.MoveFactor)*100)}% на {p.SlowDuration} х.";
            else if (p.hitscan)
                note=$"Урон на {p.range:0.##} м · {ShotCollision.DirectDamage(p,p.range)} за попадание";
            else if (p.flight==FlightKind.Sticky)
                note=$"После прилипания до {WeaponBalance.StickyDelay:0.##} с";
            int cap=p.TargetLimit;
            if (cap>0 && (p.strikes>1 || p.fragments>0 || p.payload==Payload.Echo &&
                Mathf.RoundToInt(power)+Mathf.RoundToInt(power*WeaponBalance.EchoPower)>cap))
                note+=(note.Length>0 ? "   ·   " : "")+$"Лимит {cap} на цель";
            return note;
        }

        private void DrawWeaponTile(int i,WeaponType type,bool chosen,int length)
        {
            int id=(int)type;
            var p=WeaponBalance.Get(type);
            bool ready=CanEquip(type);
            var area=SlotRect(i,length);
            var center=area.center;
            var slot=_slots[i];
            slot.transform.localPosition=center;
            slot.size=area.size;
            slot.color=chosen ? new Color32(41,78,101,255) :
                ready ? new Color32(34,55,83,255) : new Color32(24,40,65,255);

            var tile=_weaponTiles[i];
            CatArmory.SetTile(tile,type,ready ? Color.white : new Color(.55f,.61f,.69f));
            var bounds=tile.sprite.bounds.size;
            bool pair=p.flight is not (FlightKind.Classic or FlightKind.Salute);
            bool composite=p.flight!=FlightKind.Classic;
            float size=Mathf.Min((pair ? .053f : .098f)/bounds.x,.057f/bounds.y);
            tile.transform.localPosition=new Vector3(center.x+(pair ? .021f : 0f),center.y,-.002f);
            tile.transform.localScale=Vector3.one*size;
            var flight=_flightMarks[i];
            flight.gameObject.SetActive(pair);
            if (pair)
            {
                flight.sprite=CatArmory.Shot(p.flight);
                flight.transform.localPosition=new Vector3(-.046f/size,.001f/size,-.04f);
                flight.transform.localScale=Vector3.one*(.043f/size);
                flight.color=tile.color;
            }

            int turns=_mode==Mode.Practice ? 0 : p.unlockTurn-_teamTurns[_turnTeam];
            string stock=turns>0 ? $"+{turns} х." : Unlimited || _ammo[_turnTeam,id]<0 ? "∞" : "×"+_ammo[_turnTeam,id];
            DockText(_stock[i],stock,center.x+.030f,center.y+.040f,.041f,.022f,
                ready ? (Color)DuskMint : DockQuiet);
            var mark=_tileMarks[i];
            mark.gameObject.SetActive(!ready);
            mark.sprite=CombatIcons.Get(CombatMark.Locked);
            mark.transform.localPosition=new Vector3(center.x-.036f,center.y+.04f,-.004f);
            mark.transform.localScale=Vector3.one*.023f;
            string key=_desktop ? ((i+1)%10).ToString() : MainHit(p);
            DockText(_tilePower[i],ready ? key : "",center.x-.028f,center.y+.040f,.046f,.021f,
                chosen ? (Color)DuskHoney : DockQuiet);
            string title=p.Special ? p.label : composite ? WeaponBalance.Charges[(int)p.payload] : ShortWeaponNames[id];
            DockText(_slotLabels[i],title,center.x,center.y-.039f,.104f,.023f,
                chosen ? (Color)DuskHoney : ready ? (Color)DuskPaper : DockQuiet);
        }

        private void DrawDrawerHeading(int page,WeaponBalance.Profile p)
        {
            int section=ArmorySection(page);
            for (int i=0;i<SectionPages.Length;i++)
            {
                var rect=SectionRect(i);
                _sectionPlates[i].color=i==section ? (Color)DuskMint : new Color32(38,59,86,255);
                var title=_desktop ? $"F{i+1}  {SectionNames[i]}" : SectionNames[i];
                DockText(_sectionTexts[i],title,rect.center.x,rect.center.y,.149f,.0255f,i==section ? DuskInk : DuskPaper);
            }
            DrawCarrierTabs(section,page);
            if (CarrierCount(section)>0) return;
            string group=page==0 ? "Базовое оружие" : page==1 ? "Спецоружие" :
                page==2 ? "Магические реликвии" : page==3 ? "Техника и ловушки" :
                page==19 ? "Кошачьи хитрости" : page==20 ? "Власть стихий" :
                WeaponBalance.MotionNames[(int)p.flight];
            DockText(_drawerTitle,$"{page+1}/{ArmoryPages}   {group}",-.435f,.195f,.453f,.027f,DuskHoney);
            string help=!CanEquip(_pendingWeapon) ? (_forcedWeapon.HasValue ? "Случайный выбор" :
                !HasAmmo(_turnTeam,_pendingWeapon) ? "Боезапас исчерпан" : "Пока закрыто") :
                _desktop ? "A/D · страницы     1–0 · выбор" : "Стик · листать    X/Y · разделы";
            DockText(_drawerHelp,help,.476f,.195f,.367f,.024f,CanEquip(_pendingWeapon) ? DockQuiet : DockAlert);
        }

        private string AttackHint(WeaponBalance.Profile p)
        {
            if (p.flight==FlightKind.Salute) return p.payload switch {
                Payload.Pulse=>"От центра · разбрасывает",
                Payload.Vortex=>"От краёв · стягивает",
                Payload.Frost=>"Волна холода по линии",
                Payload.Lift=>"По очереди подбрасывает",
                Payload.Fan=>"Пять кассет с осколками",
                Payload.Echo=>"Каждый удар повторяется",
                Payload.Breaker=>"Вскрывает полосу грунта",
                Payload.Ring=>"Обод бьёт, центр безопасен",
                Payload.Arc=>"Цепная молния зигзагом",
                Payload.Bloom=>"Лечит своих, ранит врагов",
                _=>p.name
            };
            if (p.Special) return p.hint;
            if (p.flight!=FlightKind.Classic)
            {
                string detail=p.FlightCommand!=null ? SecondaryHit(p) : "";
                return detail.Length>0 ? detail : WeaponBalance.EffectNames[(int)p.payload];
            }
            return _pendingWeapon switch
            {
                WeaponType.Rocket => "Летит по дуге с учётом ветра",
                WeaponType.Grenade => $"Таймер {GetWeaponFuse(WeaponType.Grenade):0.##} с · отскок",
                WeaponType.HeavyRocket => "Летит прямо, ветер не влияет",
                WeaponType.Sniper => "Один точный выстрел",
                WeaponType.Minigun => $"Очередь · {p.rounds} пуль с разбросом",
                WeaponType.SawedOff => $"Веер из {p.rounds} дробин",
                WeaponType.AssaultRifle => $"Очередь · {p.rounds} пуль с отдачей",
                WeaponType.SubmachineGun => $"{p.rounds} пуль зигзагом",
                WeaponType.Revolver => "Два выстрела с отдачей",
                WeaponType.Shotgun => "Два ствола · отбрасывает",
                WeaponType.Crossbow => "Болт замедляет цель",
                WeaponType.SlimeGun => "Слизь сковывает движение",
                WeaponType.Banana => "Разлёт при ударе",
                WeaponType.SuperBanana => "Случайный разлёт при ударе",
                WeaponType.ClusterGrenade => $"Отскок · распад через {p.fuse:0.#} с",
                WeaponType.Dynamite => $"Ломает укрытия через {p.fuse:0.#} с",
                WeaponType.TimedBomb => $"Отбрасывает через {p.fuse:0.#} с",
                _ => p.name
            };
        }

        private static string AlternateHint(WeaponType type) => type switch {
            WeaponType.Sniper=>"Стена до 18 см",
            WeaponType.Minigun=>"Кучнее · до 3×20",
            WeaponType.SawedOff=>"Одна пуля · до 40",
            WeaponType.AssaultRifle=>"Укрытия ×3",
            WeaponType.SubmachineGun=>"6 вперёд · 6 назад",
            WeaponType.Revolver=>"От стены · до 18×2",
            WeaponType.Shotgun=>"Отбросит назад",
            WeaponType.Crossbow=>"Прижми к стене",
            WeaponType.SlimeGun=>"+18 HP союзнику",
            _=>""
        };

        private void DrawWeaponDetails(WeaponBalance.Profile p)
        {
            _selection.size=SlotRect(0,PageSize).size+Vector2.one*.008f;
            _reachMark.sprite=CombatIcons.Get(p.hitscan || p.Special ? CombatMark.Range : CombatMark.Radius);
            _hitMark.sprite=CombatIcons.Get(CombatIcons.Damage(p));
            _hitMark.transform.localPosition=new Vector3(.139f,.017f,-.004f);
            _reachMark.transform.localPosition=new Vector3(.139f,-.017f,-.004f);
            _hitMark.transform.localScale=_reachMark.transform.localScale=Vector3.one*.03f;
            DockText(_hitValue,(p.Special && p.damage==0 ? "" : "Урон ")+MainHit(p),.243f,.017f,.16f,.027f,DuskHoney);
            string distance=(p.hitscan || p.Special ? "Дальность " : "Радиус ")+(p.hitscan || p.Special ? p.range : p.radius).ToString("0.##")+" м";
            DockText(_reachValue,distance,.243f,-.017f,.16f,.025f,DuskMint);
            string extra=SecondaryHit(p);
            if (extra.Length==0) extra=p.Targeted ? $"{p.StrikeMode} × {p.strikes}" :
                p.ballistic ? "Учитывай ветер" : p.placed ? "Установка на поверхности" : "Прямая траектория";
            if (p.FlightCommand!=null && CanEquip(_pendingWeapon))
            {
                string key=_desktop ? "ЛКМ" : "RT";
                string command=p.Type==WeaponType.Dynamite ? $"{key} через 0,65 с · подрыв" :
                    $"{key} в полёте · {p.FlightCommand}";
                if (p.flight!=FlightKind.Classic || extra=="Учитывай ветер") extra=command;
                else DockText(_drawerHelp,command,.476f,.195f,.367f,.024f,DuskMint);
            }
            if (p.hitscan && p.Alternate!=null && CanEquip(_pendingWeapon))
            {
                string key=_desktop ? "Shift" : "Л. хват";
                DockText(_drawerHelp,$"{key} · {p.Alternate} · {AlternateHint(p.Type)}",.476f,.195f,.367f,.024f,DuskMint);
            }
            bool shelf=p.flight!=FlightKind.Classic;
            bool locked=shelf && !CanEquip(_pendingWeapon);
            if (locked) extra=_forcedWeapon.HasValue ? "Случайный выбор" : !HasAmmo(_turnTeam,_pendingWeapon) ?
                "Заряды закончились" : $"Доступно с хода {p.unlockTurn}";
            DockText(_extraEffect,extra,shelf ? .47f : .042f,.195f,shelf ? .37f : .47f,.025f,
                locked ? DockAlert : p.FlightCommand!=null ? (Color)DuskMint : (Color)DuskPaper);
        }
    }
}
