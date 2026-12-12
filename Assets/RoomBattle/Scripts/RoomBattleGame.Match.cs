using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        private enum Phase { Control, Action, Settling, Loss, Defeat, Intermission }
        private enum SuddenDeath { OneHP, Drain, Flood, OneHPAndFlood }
        [Header("Классический бой")]
        private static readonly string[] TeamNames = { "Синий", "Красный", "Зелёный", "Жёлтый" };
        private static readonly string[] Teams = { "Синие", "Красные", "Зелёные", "Жёлтые" };
        private static readonly Color[] Colors = { new(0.15f, 0.55f, 1f), new(1f, 0.25f, 0.18f),
            new(0.22f, 0.88f, 0.36f), new(1f, 0.82f, 0.18f) };
        private readonly int[] _alive = new int[4];
        [SerializeField, Range(2, 4)] private int teamCount = 2;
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
        private LineRenderer _crest;
        private Vector3[] _wavePoints;
        private Vector3 _waveStart, _waveStep;
        private string _summary;
        private List<(BattleLane Lane, float Offset, float Lateral)> _opening;
        private List<BattleLane> _surfaces;
        private static readonly int[] Results = { 37, 38, 39 };

        private void StartMatch(List<(BattleLane Lane, float Offset, float Lateral)> positions, List<BattleLane> surfaces)
        {
            _opening = positions;
            _surfaces = surfaces;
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
            _waterMaterial = new Material(Shader.Find("Sprites/Default"));
            var renderer = _water.GetComponent<Renderer>();
            renderer.sharedMaterial = _waterMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (surfaces[0].SideView)
            {
                var first=surfaces[0];
                var last=surfaces[surfaces.Count-1];
                _waveStart=first.SurfacePoint(-first.Length*0.5f-0.1f,0f,0f);
                var extent=last.SurfacePoint(last.Length*0.5f+0.1f,0f,0f)-_waveStart;
                int intervals=Mathf.Clamp(Mathf.CeilToInt(extent.magnitude/0.04f),64,512);
                _waveStep=extent/intervals;
                _wavePoints=new Vector3[intervals+1];
                var edge=new GameObject("Water edge");
                edge.transform.SetParent(_water.transform,false);
                _crest=edge.AddComponent<LineRenderer>();
                _crest.useWorldSpace=true;
                _crest.positionCount=_wavePoints.Length;
                _crest.widthMultiplier=0.055f;
                _crest.sharedMaterial=_waterMaterial;
                _crest.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                _crest.receiveShadows=false;
            }
            UpdateWater();
        }

        private void ClearMatchEffects()
        {
            Time.timeScale = 1f;
            if (_water) Destroy(_water);
            _crest=null;
            _wavePoints=null;
            if (_waterMaterial) Destroy(_waterMaterial);
            _cover.Chain.Clear();
            _opening = null;
            _surfaces = null;
            _phase = Phase.Control;
            if (_status) _status.color = Color.white;
        }

        private void UpdateWater()
        {
            _waterY = Mathf.MoveTowards(_waterY, _targetY, riseSpeed * Time.deltaTime);
            var position = _water.transform.position;
            position.y = _waterY + 0.003f * Mathf.Sin(Time.time * 2f);
            _water.transform.position = position;
            if (_crest)
            {
                float phase=Time.time*2.1f;
                float frequency=_waveStep.magnitude*14f;
                for (int i=0;i<_wavePoints.Length;i++)
                {
                    var p=_waveStart+_waveStep*i;
                    p.y=position.y+0.012f*Mathf.Sin(frequency*i+phase)+0.006f*Mathf.Sin(frequency*i*1.7f-phase);
                    _wavePoints[i]=p;
                }
                _crest.SetPositions(_wavePoints);
            }
            _waterMaterial.color = new Color(0.12f, 0.64f, 0.94f, 0.20f + 0.035f * Mathf.Sin(Time.time * 3f));
            foreach (var f in _fighters)
            {
                if (!f || f.Removed) continue;
                f.WaterLevel = _waterY;
                if (f.transform.position.y <= _waterY) f.Submerge(_waterY);
            }
        }

        private void OnDamage(BattleFighter fighter, int amount)
        {
            _lostHP += amount;
            if (!_betweenTurns && _active && _active.Team != fighter.Team && _phase != Phase.Control)
                _active.Score += amount;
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
            if (!_warning && _elapsed >= matchSeconds - 15f)
            {
                _warning = true;
                _warningUntil = Time.time + 1.2f;
                BattleAudio.Warn(_active.transform.position);
            }
            UpdateWater();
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
                    if (!_weaponPicker && (_turnTeam != 0 || _active.IsJumping)) RefreshStatus();
                }
                return false;
            }
            _status.color = Color.white;
            if (_phase == Phase.Action || _phase == Phase.Settling)
            {
                if (Time.time >= _deadline)
                {
                    BattleProjectile.CancelAll();
                    foreach (var f in _fighters)
                        if (f && !f.Removed && f.IsJumping) f.ResolveStall();
                    _deadline = Time.time + 12f;
                    FinishAction();
                }
                if (_retreatUntil > Time.time && _active.Health > 0)
                {
                    if (!_active.IsJumping)
                    {
                        if (_turnTeam == 0)
                        {
                            var step = MovementRelativeToView(ReadMoveStick());
                            if (OVRInput.GetDown(OVRInput.Button.One)) _active.Jump(step, _surfaces);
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
            var next = -1;
            var survivors = 0;
            for (var offset = 1; offset <= teamCount; offset++)
            {
                var slot = FindNextFighter((_turnTeam + offset) % teamCount);
                if (slot < 0) continue;
                if (next < 0) next = slot;
                survivors++;
            }
            if (survivors < 2)
            {
                var best = _fighters[0];
                foreach (var f in _fighters)
                {
                    if (!f) continue;
                    if (f.Score > best.Score) best = f;
                    if (!f.Removed) { f.SetActive(false); f.React(true); }
                }
                var winner = next < 0 ? "Ничья" : $"Победили: {Teams[_fighters[next].Team]}";
                _summary = $"{winner} · {Clock((int)_elapsed)} · ходов {_turnCount}\nВыбыли {_outCount} · потеряно {_lostHP} HP\n" +
                    (best.Score > 0 ? $"Лучший: {best.DisplayName} · урон {best.Score}" : "Урона противнику нет");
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
                _active.EndCombatTurn();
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
            _supplies.CheckSupport(_waterY);
            if (_turnCount % supplyInterval == 0) _supplies.DropOne(_surfaces, _waterY);
            _retreatUntil = -1f;
            BeginTurn(next);
        }

        private static string Clock(int seconds) => $"{seconds / 60:00}:{seconds % 60:00}";
    }
}
