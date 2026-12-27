using System;
using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        private const int MaxTeams = 8;
        private enum Mode { Classic, Local, Practice, Spectator, RandomWeapon }
        private enum Placement { Room, Table, Floor }
        private static readonly string[] ModeNames = { "Против ИИ", "Передача шлема", "Тир", "Наблюдатель", "Случайное оружие" };
        private static readonly string[] PlacementNames = { "Вся комната", "Стол", "Пол" };
        private static readonly int[] SessionMenu = { 56, 55, 59, 11, 9 };
        private static readonly int[] ComfortMenu = { 62, 63, 64, 65, 66, 76, 78, 79, 67, 9 };
        private static readonly int[] MapOptionsMenu = { 61, 69, 70, 9 };
        private Mode _mode;
        private string ModeTitle => _desktop && _mode == Mode.Local ? "За одним ПК" : ModeNames[(int)_mode];
        private Placement _placement;
        private int _playerTeam, _vibrationIndex, _zoneIndex, _soundIndex, _flashIndex, _openingRule;
        private bool _endlessAmmo, _shortPath, _debug;
        private bool HumanTurn => _mode == Mode.Local || (_mode != Mode.Spectator && _turnTeam == _playerTeam);
        private bool Unlimited => _endlessAmmo || _mode == Mode.Practice;
        private int FirstTeam => _mode == Mode.Practice || _openingRule == 0 ? _playerTeam :
            _openingRule == 1 ? 0 : UnityEngine.Random.Range(0, teamCount);
        private int _mapSeed;
        private const string SettingsPrefix = "RoomBattle.";
        private static int Setting(string name, int fallback, int min, int max) =>
            Mathf.Clamp(PlayerPrefs.GetInt(SettingsPrefix + name, fallback), min, max);

        private void LoadRules()
        {
            _mode = (Mode)Setting("Mode",0,0,ModeNames.Length-1);
            teamCount = Setting("Teams", teamCount, 2, MaxTeams);
            _playerTeam = Setting("SideTeam",0,0,teamCount-1);
            initialHealth = Setting("HP",initialHealth,25,300);
            _endlessAmmo = Setting("Infinite",0,0,1) != 0;
            _openingRule = Setting("First",0,0,2);
            _placement = (Placement)Setting("Placement",0,0,2);
            _pointAim = Setting("PointAim",0,0,1) != 0;
            _shortPath = Setting("ShortPath",0,0,1) != 0;
            _zoneIndex = Setting("Zone",1,0,4);
            _vibrationIndex = Setting("Haptic",4,0,4);
            _soundIndex = Setting("Sound",4,0,4);
            _flashIndex = Setting("Flash",4,0,4);
            _language = Setting("Banter",0,0,2);
            _speechIndex = Setting("Speech",4,0,4);
            _viewPreset = Setting(_desktop ? "DesktopPlan" : "IslandDistance", 1, 0, 2);
            ApplyComfort();
        }

        private void ApplyComfort()
        {
            _vibration = _vibrationIndex * 0.25f;
            _deadZone = 0.10f + _zoneIndex * 0.05f;
            BattleAudio.Volume = _soundIndex * 0.25f;
            if (_speaker) _speaker.volume = BattleAudio.Volume * _speechIndex * 0.25f;
            ShotFlash.Intensity = _flashIndex * 0.25f;
        }

        private static int Cycle(int value, int step, int count) => (value + step + count) % count;

        private void ChangeRule(int item, int step)
        {
            void Save(string key, int value) => PlayerPrefs.SetInt(SettingsPrefix + key,value);
            switch (item)
            {
                case 53: EnterPage(SessionMenu); return;
                case 54:
                    _mode = (Mode)Cycle((int)_mode, step, ModeNames.Length);
                    Save("Mode",(int)_mode);
                    // Строка режима остаётся под указкой при скрытии сложности ботов.
                    if (_menuPage==FightMenu || _menuPage==LocalFightMenu)
                        _menuPage=StandardPage;
                    break;
                case 55: _playerTeam = Cycle(_playerTeam,step,teamCount); Save("SideTeam",_playerTeam); break;
                case 56:
                    teamCount = Mathf.Clamp(teamCount+step,2,MaxTeams);
                    _playerTeam = Mathf.Min(_playerTeam,teamCount-1);
                    Save("Teams",teamCount);
                    Save("SideTeam",_playerTeam);
                    if (_arenaSource == ArenaSource.Range && _preparedDeployment!=null) CreateRange(keepMenu:true);
                    else if (_preparedDeployment != null) { ClearPreparedArena(); RegenerateArena(false); }
                    break;
                case 57: initialHealth = Mathf.Clamp(initialHealth+25*step,25,300); Save("HP",initialHealth); break;
                case 58: _endlessAmmo = !_endlessAmmo; Save("Infinite",_endlessAmmo?1:0); break;
                case 59: _openingRule = Cycle(_openingRule,step,3); Save("First",_openingRule); break;
                case 60: _placement = (Placement)Cycle((int)_placement,step,3); Save("Placement",(int)_placement); break;
                case 61: landscape.seed = Mathf.Max(0, landscape.seed+step); break;
                case 62: _pointAim = !_pointAim; Save("PointAim",_pointAim?1:0); break;
                case 63: _zoneIndex = Mathf.Clamp(_zoneIndex+step,0,4); Save("Zone",_zoneIndex); break;
                case 64: _vibrationIndex = Mathf.Clamp(_vibrationIndex+step,0,4); Save("Haptic",_vibrationIndex); break;
                case 65: _soundIndex = Mathf.Clamp(_soundIndex+step,0,4); Save("Sound",_soundIndex); break;
                case 66: _flashIndex = Mathf.Clamp(_flashIndex+step,0,4); Save("Flash",_flashIndex); break;
                case 67: _debug = !_debug; _sampleAt = Time.realtimeSinceStartupAsDouble; _frameCount=0; break;
                case 76: _quality=Cycle(_quality,step,QualityCount); ApplyQuality(); Save("Quality",_quality); break;
                case 78:
                    _language=Cycle(_language,step,3);
                    if (_caption) _caption.gameObject.SetActive(false);
                    _captionUntil = 0f;
                    Save("Banter",_language);
                    break;
                case 79: _speechIndex = Mathf.Clamp(_speechIndex+step,0,4); Save("Speech",_speechIndex); break;
                case 77:
                    _cover.ThemeId = Cycle(_cover.ThemeId,step,ArenaCover.ThemeNames.Length);
                    if (_menuPage == EditMenu && _preparedDeployment != null) { RegenerateArena(false,true); return; }
                    break;
                case 68: EnterPage(ComfortMenu); return;
                case 69: SaveRecipe(); return;
                case 70: LaunchFromMenu(item); return;
                case 71: EnterPage(MapOptionsMenu); return;
                case 72: ShowMenu(BattleRecords.Summary); return;
                case 81:
                    _viewPreset = Cycle(_viewPreset,step,3);
                    Save(_desktop ? "DesktopPlan" : "IslandDistance",_viewPreset);
                    break;
            }
            ApplyComfort();
            PlayerPrefs.Save();
            ShowMenu();
        }

        private string RuleValue(int item) => item switch
        {
            54 => ": " + ModeTitle,
            55 => ": " + Teams[_playerTeam],
            56 => ": " + teamCount,
            57 => ": " + initialHealth,
            58 => Unlimited ? ": без лимита" : ": ограничены",
            59 => _mode == Mode.Practice || _openingRule == 0 ? ": моя команда" : _openingRule == 1 ? ": синие" : ": случайно",
            60 => ": " + PlacementNames[(int)_placement],
            61 => landscape.seed == 0 ? ": случайно" : ": " + landscape.seed,
            62 => _pointAim ? ": рукой" : ": стиком",
            63 => $": {_deadZone:P0}",
            64 => $": {_vibration:P0}",
            65 => $": {BattleAudio.Volume:P0}",
            66 => $": {ShotFlash.Intensity:P0}",
            67 => _debug ? ": вкл." : ": выкл.",
            76 => ": " + QualityNames[_quality],
            77 => ": " + ArenaCover.ThemeNames[_cover.ThemeId],
            78 => _language==0 ? ": русский" : _language==1 ? ": English" : ": выкл.",
            79 => $": {_speechIndex*0.25f:P0}",
            81 => _viewPreset == 0 ? ": общий" : _viewPreset == 1 ? ": средний" : ": крупный",
            _ => ""
        };

        private void SelectTeammate()
        {
            var slot = FindNextFighter(_turnTeam);
            if (slot < 0 || _fighters[slot] == _active || _fighters[slot].IsJumping) return;
            _active.SetActive(false);
            // Переключение бойца не расходует ход заморозки или замедления.
            _active = _fighters[slot];
            _manualLock=_sighted=null;
            _assistRotation=null;
            _lastTeamSlot[_turnTeam] = slot;
            _active.StartCombatTurn();
            _active.SetActive(true);
            if (_desktop && _zoom > 1f && _frameWidth > 0) FocusDesktopFighter();
            _aimHeading = _active.Facing;
            _passUntil = 0f;
            _walkVelocity = Vector2.zero;
            UpdateAimMarker();
            RefreshStatus();
        }
    }
}
