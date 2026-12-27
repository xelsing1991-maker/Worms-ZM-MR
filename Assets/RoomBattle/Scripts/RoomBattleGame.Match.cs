using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        private enum Phase { Control, Action, Settling, Loss, Defeat, Intermission }
        private enum SuddenDeath { OneHP, Drain, Flood, OneHPAndFlood }
        [Header("Классический бой")]
        private static readonly string[] TeamNames = { "Синий", "Красный", "Зелёный", "Жёлтый", "Фиолетовый", "Бирюзовый", "Розовый", "Оранжевый" };
        private static readonly string[] Teams = { "Синие", "Красные", "Зелёные", "Жёлтые", "Фиолетовые", "Бирюзовые", "Розовые", "Оранжевые" };
        private static readonly Color[] Colors = { new(0.15f, 0.55f, 1f), new(1f, 0.25f, 0.18f),
            new(0.22f, 0.88f, 0.36f), new(1f, 0.82f, 0.18f), new(0.65f,0.42f,1f),
            new(0.05f,0.94f,0.92f), new(1f,0.38f,0.76f), new(1f,0.55f,0.12f) };
        private readonly int[] _alive = new int[MaxTeams];
        [SerializeField, Range(2, MaxTeams)] private int teamCount = 2;
        [SerializeField, Range(1, MaxTeamSize)] private int initialTeamSize = 4;
        [SerializeField, Min(1)] private int initialHealth = 100;
        [SerializeField, Min(5)] private int turnSeconds = 45;
        [SerializeField, Min(0)] private float retreatSeconds = 3f;
        [SerializeField, Min(1)] private int matchSeconds = 900;
        [SerializeField] private SuddenDeath suddenDeath = SuddenDeath.OneHPAndFlood;
        [SerializeField, Min(1)] private int healthDrain = 5;
        [SerializeField, Min(0.01f)] private float waterBelowFloor = 0.18f;
        [SerializeField, Min(0.001f)] private float risePerTurn = 0.035f;
        [SerializeField, Min(0.01f)] private float riseSpeed = 0.08f;
        [SerializeField, Min(1)] private int supplyInterval = 3;

        private Phase _phase;
        private float _deadline, _phaseAt, _elapsed, _botReady, _waterY, _targetY;
        private bool _betweenTurns, _sudden, _warning;
        private float _warningUntil;
        private int _turnCount, _lostHP, _outCount, _warnSecond;
        private GameObject _water;
        private Material _waterMaterial;
        private Transform _waterEdge;
        private string _summary, _outcome;
        private List<(BattleLane Lane, float Offset, float Lateral)> _opening;
        private List<BattleLane> _surfaces;
        private static readonly int[] Results = { 37, 38, 39 };

        private void StartMatch(List<(BattleLane Lane, float Offset, float Lateral)> positions, List<BattleLane> surfaces)
        {
            BattleAudio.Confirm();
            _opening = positions;
            _surfaces = surfaces;
            _shots = _turnDamage = _bestDamage = _hits = 0;
            _bot.ForgetArsenal();
            _turnCount = _lostHP = _outCount = 0;
            _elapsed = 0f;
            _sudden = _warning = false;
            var bounds = new Bounds(surfaces[0].transform.position, Vector3.zero);
            foreach (var lane in surfaces)
            {
                foreach (var x in new[] { -1f, 1f })
                foreach (var z in new[] { -1f, 1f })
                    bounds.Encapsulate(lane.SurfacePoint(lane.Length * z * 0.5f, lane.Width * x * 0.5f, 0f));
            }
            _waterY = _targetY = bounds.min.y - waterBelowFloor;
            _water = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _water.name = "Battle water";
            _water.layer = 4;
            _water.GetComponent<Collider>().enabled = false;
            Destroy(_water.GetComponent<Collider>());
            _water.transform.SetPositionAndRotation(new Vector3(bounds.center.x, _waterY, bounds.center.z),
                Quaternion.Euler(90f, 0f, 0f));
            _water.transform.localScale = new Vector3(bounds.size.x + 0.25f, bounds.size.z + 0.25f, 1f);
            _waterMaterial = new Material(Resources.Load<Shader>("Tide"));
            _waterMaterial.SetVector("_Surface",SkyRegion switch {
                1=>new Vector4(.52f,.47f,.70f,1f),
                2=>new Vector4(.21f,.73f,.92f,1f),
                3=>new Vector4(.51f,.28f,.67f,1f),
                _=>new Vector4(.055f,.66f,.79f,1f)
            });
            var renderer = _water.GetComponent<Renderer>();
            renderer.sharedMaterial = _waterMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (surfaces[0].SideView)
            {
                var lane=surfaces[0];
                // Гребень и глубина рисуются на виде сбоку. В MR полоса остаётся у границы стола.
                _water.transform.rotation=Quaternion.LookRotation(Vector3.down,lane.transform.right);
                _water.transform.localScale=new Vector3(lane.Length+.32f,lane.Width+.22f,1);
                var edge=GameObject.CreatePrimitive(PrimitiveType.Quad);
                edge.name="Волны";
                edge.layer=4;
                edge.GetComponent<Collider>().enabled=false;
                Destroy(edge.GetComponent<Collider>());
                _waterEdge=edge.transform;
                _waterEdge.SetParent(transform,false);
                _waterEdge.rotation=Quaternion.LookRotation(Vector3.Cross(lane.Tangent,Vector3.up),Vector3.up);
                _waterEdge.localScale=_desktop ?
                    new Vector3(Mathf.Max(lane.Length*1.6f,11f),2.1f,1f) :
                    new Vector3(lane.Length+.32f,.38f,1f);
                var front=edge.GetComponent<Renderer>();
                front.sharedMaterial=_waterMaterial;
                front.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                front.receiveShadows=false;
            }
            UpdateWater();
        }

        private static readonly int SkyAir=Shader.PropertyToID("_Air");
        private Vector3 _skyDrift;
        private void ClearMatchEffects()
        {
            _skyDrift=Vector3.zero;
            if (_sky) _sky.SetVector(SkyAir,Vector4.zero);
            BattleAudio.StopAll(endMatch:true);
            Time.timeScale = 1f;
            ClearAimPreview();
            CancelVolley();
            CancelTrick();
            _playedWeapon=null;
            ClearFields();
            ClearTracers();
            _cursorOwner=null;
            BattleProjectile.CancelAll();
            RocketSmoke.ClearAll();
            ShotFlash.ClearAll();
            DamagePopup.ClearAll();
            if (_water) Destroy(_water);
            if (_waterEdge) Destroy(_waterEdge.gameObject);
            _waterEdge=null;
            if (_waterMaterial) Destroy(_waterMaterial);
            _cover.Chain.Clear();
            _opening = null;
            _surfaces = null;
            _handoff = false;
            _forcedWeapon = null;
            _phase = Phase.Control;
            if (_status) _status.color = Color.white;
        }

        private void UpdateWater()
        {
            _waterY = Mathf.MoveTowards(_waterY, _targetY, riseSpeed * Time.deltaTime);
            var position = _water.transform.position;
            position.y = _waterY;
            _water.transform.position = position;
            if(_waterEdge)
                _waterEdge.position=position-Vector3.up*(_waterEdge.localScale.y*.42f);
            foreach (var f in _fighters)
            {
                if (!f || f.Removed) continue;
                f.WaterLevel = _waterY;
                if (f.transform.position.y <= _waterY) f.Submerge(_waterY);
            }
        }

        private int _shots, _turnDamage, _bestDamage, _hits, _healedByShot;

        // Считаем только HP, которые вернуло оружие. Подобранные аптечки сюда не входят.
        private void TallyHealing(int restored)
        {
            if (restored<=0) return;
            _healedByShot+=restored;
            _dockDirty=true;
        }

        private void OnDamage(BattleFighter fighter, int amount)
        {
            _lostHP += amount;
            if (_playedWeapon.HasValue && !_betweenTurns && _active)
            {
                if (fighter.Team==_active.Team && (!_fieldOwner || _fieldOwner==_active)) _allyLoss+=amount;
                _dockDirty=true;
            }
            if (_fieldOwner && _fieldOwner!=_active)
            {
                if (_fieldOwner.Team!=fighter.Team) _fieldOwner.Score+=amount;
            }
            else if (!_betweenTurns && _active && _active.Team != fighter.Team && _phase != Phase.Control)
            {
                _active.Score += amount;
                if (HumanTurn)
                {
                    if (_fired && _turnDamage == 0) _hits++;
                    _turnDamage += amount;
                    _bestDamage = Mathf.Max(_turnDamage,_bestDamage);
                }
            }
            if (fighter == _active) _retreatUntil = -1f;
            if (_phase == Phase.Control && (fighter == _active || fighter.Health == 0)) FinishAction();
        }

        private void WaitForRest()
        {
            _phase = Phase.Settling;
            _phaseAt = Time.time + 0.32f;
        }

        private bool TickMatch()
        {
            _elapsed += Time.deltaTime;
            if (_sky && !_mixedReality && _arenaSource==ArenaSource.Side)
            {
                // Накапливаем смещение, чтобы при смене ветра следы не перескакивали.
                float rise=SkyRegion switch { 2=>-.088f, 3=>.073f, 1=>-.013f, _=>.019f };
                _skyDrift+=(_wind*.18f+Vector3.up*rise)*Time.deltaTime;
                _sky.SetVector(SkyAir,new Vector4(_skyDrift.x,_skyDrift.y,_skyDrift.z,1f));
            }
            if (!_warning && _elapsed >= matchSeconds - 15f)
            {
                _warning = true;
                _warningUntil = Time.time + 1.2f;
                BattleAudio.Warn(_active.transform.position);
            }
            UpdateWater();
            if (_fields.Count!=0) TickFields();
            if (_phase == Phase.Control || _retreatUntil > Time.time)
            {
                foreach (var fighter in _fighters)
                    if (fighter && fighter.Health > 0 && !fighter.Pending && !fighter.IsJumping)
                        _ammo[fighter.Team, (int)WeaponType.HeavyRocket] += _supplies.Collect(fighter);
            }
            if (_phase == Phase.Control)
            {
                var seconds = Mathf.CeilToInt(_turnRemaining);
                if (_warnSecond != seconds)
                {
                    _warnSecond = seconds;
                    _status.color = seconds <= 5 ? new Color(1f, 0.5f, 0.25f) : Color.white;
                    if (seconds <= 5 && seconds > 0) BattleAudio.Warn(_active.transform.position);
                    if (!_weaponPicker && (!HumanTurn || _active.IsJumping)) RefreshStatus();
                }
                return false;
            }
            _status.color = Color.white;
            if (_phase == Phase.Action || _phase == Phase.Settling)
            {
                if (Time.time >= _deadline)
                {
                    CancelVolley();
                    CancelTrick();
                    BattleProjectile.CancelAll();
                    if (_supplies.Moving) _supplies.Clear();
                    _retreatUntil = -1;
                    foreach (var f in _fighters)
                        if (f && !f.Removed && f.IsJumping) f.ResolveStall();
                    _deadline = Time.time + 12f;
                    FinishAction();
                }
                if (_volley != null)
                {
                    TickVolley();
                    return true;
                }
                if (_phase==Phase.Action && HumanTurn && _active.Health>0 && TriggerDown &&
                    BattleProjectile.FlightCommand!=null)
                {
                    BattleProjectile.CommandFlight(_active.transform.position);
                    PulseController(.42f,.22f,.055f);
                }
                if (_retreatUntil > Time.time && _active.Health > 0)
                {
                    if (!_active.IsJumping)
                    {
                        if (HumanTurn)
                        {
                            var step = MovementRelativeToView(ReadMoveStick());
                            if (Press(OVRInput.Button.One) || Press(OVRInput.Button.Three)) _active.Jump(step, _surfaces);
                            else WalkPlayer(step);
                        }
                        else
                        {
                            var lane = _active.Lane;
                            var step = -_bot.Heading * (WalkSpeed * Mathf.Min(Time.deltaTime, 0.05f));
                            if (_active.CanWalkTo(_active.transform.position + step))
                                _active.Move(Vector3.Dot(step, lane.Tangent), Vector3.Dot(step, lane.transform.right));
                        }
                    }
                    var seconds = Mathf.CeilToInt(_retreatUntil - Time.time);
                    if (_warnSecond != -seconds)
                    {
                        _warnSecond = -seconds;
                        SetStatus($"Отступление · {seconds} с", false);
                    }
                    _phaseAt = Time.time + 0.3f;
                    return true;
                }
                if (_phase == Phase.Action || BattleProjectile.InFlight) return true;
                if (_cover.Chain.Count > 0)
                {
                    if (Time.time < _phaseAt) return true;
                    var (point, barrel) = _cover.Chain.Dequeue();
                    ShotFlash.Show("effects/explosion_small", point, 0.28f, 0.32f);
                    BattleAudio.Explosion(point, WeaponType.Grenade);
                    ApplyWeaponBlast(point, barrel ? 0.32f : 0.19f, barrel ? 65 : 24);
                    WaitForRest();
                    return true;
                }
                foreach (var f in _fighters)
                    if (f && !f.Removed && f.IsJumping) { _phaseAt = Time.time + 0.28f; return true; }
                if (Time.time < _phaseAt || _supplies.Moving) return true;
                var loss = false;
                foreach (var f in _fighters)
                {
                    if (!f || f.Removed) continue;
                    loss |= f.Pending;
                    f.RevealLoss();
                }
                if (loss)
                {
                    _phase = Phase.Loss;
                    _phaseAt = Time.time;
                    SetStatus("Итоги хода", false);
                    return true;
                }
                CompleteTurn();
                return true;
            }
            if (_phase == Phase.Loss)
            {
                var t = (Time.time - _phaseAt) / 0.55f;
                foreach (var f in _fighters) if (f && !f.Removed) f.CountHealth(t);
                if (t < 1.25f) return true;
                var defeated = false;
                foreach (var f in _fighters)
                    if (f && !f.Removed && f.Health == 0) { f.Defeat(); defeated = true; }
                if (!defeated) CompleteTurn();
                else { _phase = Phase.Defeat; _phaseAt = Time.time + 0.62f; }
                return true;
            }
            if (_phase == Phase.Defeat && Time.time >= _phaseAt)
            {
                foreach (var f in _fighters)
                {
                    if (!f || f.Removed || f.Health > 0) continue;
                    f.RemoveFromBattle();
                    _outCount++;
                    if (f.transform.position.y > _waterY)
                        _cover.Chain.Enqueue((f.transform.position, false));
                }
                _deadline = Time.time + 12f;
                WaitForRest();
            }
            if (_phase == Phase.Intermission && _waterY >= _targetY && Time.time >= _phaseAt)
            {
                _deadline = Time.time + 12f;
                WaitForRest();
            }
            return true;
        }

        private void CompleteTurn()
        {
            // Лечебный заряд может в том же залпе задеть врага. Ждём окончания всех попаданий.
            if (!_betweenTurns && _fired && _healedByShot>0 && _active.Score==_scoreAtStart)
            {
                _fired=false;
                if (HumanTurn) _shots--;
            }
            var next = -1;
            var survivors = 0;
            for (var offset = 1; offset <= teamCount; offset++)
            {
                var slot = FindNextFighter((_turnTeam + offset) % teamCount);
                if (slot < 0) continue;
                if (next < 0) next = slot;
                survivors++;
            }
            if (_mode == Mode.Practice && FindNextFighter(_playerTeam) < 0) { survivors = 0; next = -1; }
            if (survivors < 2)
            {
                var best = _fighters[0];
                foreach (var f in _fighters)
                {
                    if (!f) continue;
                    if (f.Score > best.Score) best = f;
                    if (!f.Removed) { f.SetActive(false); f.React(true); }
                }
                _outcome = next<0 || _mode is Mode.Practice or Mode.Spectator or Mode.Local ? "Итоги боя" :
                    _fighters[next].Team==_playerTeam ? "Победа!" : "Поражение";
                var winner = next < 0 ? (_mode == Mode.Practice ? "Тренировка окончена" : "Ничья") : $"Победили: {Teams[_fighters[next].Team]}";
                _summary = $"{winner} · {Clock((int)_elapsed)} · ходов {_turnCount}\nВыбыли {_outCount} · потеряно {_lostHP} HP\n" +
                    (best.Score > 0 ? $"Лучший: {best.DisplayName} · урон {best.Score}" : "Урона противнику нет");
                for(int side=0;side<teamCount;side++)
                {
                    int total=0, alive=0;
                    foreach(var f in _fighters) if(f && f.Team==side)
                    {
                        total+=f.Score;
                        if(f.Health>0 && !f.Removed) alive++;
                    }
                    _summary+=(side%2==0?"\n":"    ")+Teams[side]+"  "+alive+" в бою · "+total;
                }
                if (_mode is Mode.Classic or Mode.RandomWeapon && !Application.isBatchMode)
                {
                    int damage = 0;
                    foreach (var f in _fighters) if (f && f.Team == _playerTeam) damage += f.Score;
                    BattleRecords.Record(next >= 0 && _fighters[next].Team == _playerTeam, _shots, _hits, damage, _bestDamage);
                }
                if (next>=0) Say(Cue.Victory,_fighters[next].transform.position);
                _active = null;
                _busy = false;
                OpenMenu(page: Results);
                return;
            }
            if (!_betweenTurns && !_sudden && _elapsed >= matchSeconds && Time.time < _warningUntil)
            {
                SetStatus("Скоро внезапная смерть", false);
                WaitForRest();
                return;
            }
            if (!_betweenTurns)
            {
                if (_active.Health==0) Say(Cue.Defeat,_active.transform.position);
                else if (_fired) Say(_active.Score>_scoreAtStart ? Cue.Hit : Cue.Miss,_active.transform.position);
                _active.EndCombatTurn();
                foreach (var member in _fighters)
                    if (member && !member.Removed && member.Team==_turnTeam) member.RememberTurn();
                _active.SetActive(false);
                _betweenTurns = true;
                var first = !_sudden && _elapsed >= matchSeconds;
                _sudden |= first;
                if (_sudden)
                {
                    if (suddenDeath is SuddenDeath.Flood or SuddenDeath.OneHPAndFlood) _targetY += risePerTurn;
                    foreach (var f in _fighters)
                    {
                        if (!f || f.Health <= 0) continue;
                        if (suddenDeath == SuddenDeath.Drain) f.Damage(healthDrain);
                        else if (first && suddenDeath != SuddenDeath.Flood) f.Damage(f.Health - 1);
                    }
                    SetStatus("Внезапная смерть", false);
                    _phase = Phase.Intermission;
                    _phaseAt = Time.time + (first ? 1.2f : 0.2f);
                    return;
                }
            }
            _turnDamage = 0;
            if (_mode == Mode.Practice)
            {
                int player = FindNextFighter(_playerTeam);
                if (player >= 0) next = player;
            }
            _supplies.CheckSupport(_waterY);
            if (_mode != Mode.Practice && _turnCount % supplyInterval == 0) _supplies.DropOne(_surfaces, _waterY);
            _retreatUntil = -1f;
            BeginTurn(next);
        }

        private static string Clock(int seconds) => $"{seconds / 60:00}:{seconds % 60:00}";
    }
}
