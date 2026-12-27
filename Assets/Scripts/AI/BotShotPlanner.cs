using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    internal sealed class BotShotPlanner
    {
        internal const float MinAngle = -70f;
        internal const float MaxAngle = 82f;
        private int _angles;
        private int _speeds;
        private float _friendlyPenalty;
        private readonly RaycastHit[] _hits = new RaycastHit[24];
        private readonly List<Vector3> _headings = new();
        private readonly List<BattleFighter> _targets = new();
        private int _candidate, _direct, _level;
        internal int Checked => _candidate+_direct;
        private static readonly int[] Angles = { 6, 8, 16, 27, 37 };
        private static readonly int[] Speeds = { 4, 5, 10, 16, 20 };
        private static readonly float[] FriendlyCosts = { 0.65f,0.85f,1.25f,1.75f,2.1f };
        private static readonly WeaponType[] Types = (WeaponType[])System.Enum.GetValues(typeof(WeaponType));
        private readonly List<WeaponType> _projectiles = new();
        private readonly List<WeaponType> _directTypes = new();
        private float _bestScore;
        private readonly Dictionary<int,(WeaponType Last,WeaponType Earlier)> _lastUse=new();

        internal void Remember(int team,WeaponType type)
        {
            var earlier=_lastUse.TryGetValue(team,out var record) ? record.Last : type;
            _lastUse[team]=(type,earlier);
        }
        internal void ForgetArsenal() => _lastUse.Clear();
        private float Variety(int team,WeaponType type,float score)
        {
            if (score<=0 || !_lastUse.TryGetValue(team,out var previous)) return score;
            if (type==previous.Last) return score*.66f;
            if (type==previous.Earlier) return score*.86f;
            var flight=WeaponBalance.Get(type).flight;
            return flight!=FlightKind.Classic && flight==WeaponBalance.Get(previous.Last).flight ? score*.83f : score;
        }
        public float Angle { get; private set; }
        public float Speed { get; private set; }
        public Vector3 StrikeFocus { get; private set; }
        public Vector3 Heading { get; private set; }
        public WeaponType Weapon { get; private set; }
        internal bool Alternate { get; private set; }
        public bool HasShot => _bestScore > 0f;

        public void Reset(int difficulty)
        {
            _candidate = _direct = 0;
            Alternate=false;
            _bestScore = 0f;
            _level = Mathf.Clamp(difficulty,0,4);
            _angles = Angles[_level];
            _speeds = Speeds[_level];
            _friendlyPenalty = FriendlyCosts[_level];
        }

        public bool Step(BattleFighter shooter, IReadOnlyList<BattleFighter> fighters, Vector3 wind, RoomBattleGame game)
        {
            if (_candidate == 0 && _direct == 0)
            {
                _projectiles.Clear();
                _directTypes.Clear();
                // По одному доступному эффекту из каждого семейства. Состав меняется от хода к ходу.
                var phase = Random.Range(0,10);
                for (int i=0;i<Types.Length;i++)
                {
                    var type = Types[i];
                    if (i>=17 && type<WeaponType.Portal)
                    {
                        int first = i;
                        int index = (phase+(i-17)/10*3)%10;
                        i += 9;
                        int offset = 0;
                        while (offset<10 && !game.CanEquip(Types[first+(index+offset)%10])) offset++;
                        if (offset==10) continue;
                        type = Types[first+(index+offset)%10];
                    }
                    if (!game.CanEquip(type)) continue;
                    var p = WeaponBalance.Get(type);
                    if (p.Targeted || p.placed || p.hitscan) _directTypes.Add(type);
                    else _projectiles.Add(type);
                }
                _headings.Clear();
                _targets.Clear();
                foreach (var fighter in fighters)
                    if (fighter && fighter.Health > 0 && fighter.Team != shooter.Team) _targets.Add(fighter);
                _targets.Sort((a, b) => (a.transform.position - shooter.transform.position).sqrMagnitude.CompareTo(
                    (b.transform.position - shooter.transform.position).sqrMagnitude));
                foreach (var fighter in _targets)
                {
                    var delta = fighter.transform.position - shooter.transform.position;
                    var flat = Vector3.ProjectOnPlane(delta, shooter.Lane.Normal);
                    if (flat.sqrMagnitude < 0.0001f) continue;
                    var heading = flat.normalized;
                    if (!_headings.Exists(other => Vector3.Dot(other, heading) > 0.998f))
                        _headings.Add(heading);
                    if (_headings.Count >= 4) break;
                }
                if (_headings.Count == 0) _headings.Add(shooter.Facing);
            }
            // Распределяем перебор прямых действий по кадрам.
            var directCount = Mathf.Min(2+2*_level, _targets.Count) * _directTypes.Count;
            double until = Time.realtimeSinceStartupAsDouble + 0.00125;
            for (var n = 0; n < 6 && _direct < directCount && (n==0 || Time.realtimeSinceStartupAsDouble<until); n++, _direct++)
            {
                var target = _targets[_direct / _directTypes.Count];
                var type = _directTypes[_direct % _directTypes.Count];
                var p = WeaponBalance.Get(type);
                if (!game.CanEquip(type)) continue;
                var delta = target.transform.position - shooter.transform.position;
                var heading = Vector3.ProjectOnPlane(delta, shooter.Lane.Normal).normalized;
                if (heading.sqrMagnitude < 0.1f) continue;
                float score, angle;
                bool alternate=false;
                var focus=target.transform.position;
                if (p.Special)
                {
                    if (!game.RateRelic(p,ref focus,out score,out angle,out heading)) continue;
                }
                else if (p.Targeted)
                {
                    if (p.payload==Payload.Ring) focus-=heading*p.RingDistance;
                    if (!game.PlanStrike(p,focus)) continue;
                    score=Evaluate(shooter,fighters,focus,p,game);
                    angle=p.flight==FlightKind.Skater ? -22f : 56f;
                }
                else if (p.placed)
                {
                    if (!game.TryFindPlacement(heading, p.collisionRadius, out var point)) continue;
                    score = Evaluate(shooter, fighters, point, p);
                    angle = 0f;
                }
                else
                {
                    angle=ShotCollision.AimAt(shooter,type,heading,target.transform.position,out var origin);
                    var path=target.transform.position-origin;
                    if (angle<MinAngle || angle>MaxAngle || path.sqrMagnitude>p.range*p.range ||
                        !ShotCollision.IsMuzzleClear(shooter,origin,p.collisionRadius,_hits)) continue;
                    var aim=Quaternion.LookRotation(path,shooter.Lane.Normal);
                    score=game.RateRounds(p,origin,aim,false,_friendlyPenalty);
                    if (_level>0 && type is not (WeaponType.Shotgun or WeaponType.AssaultRifle) &&
                        game.CanSplitBurst(p,heading,angle))
                    {
                        float alt=game.RateRounds(p,origin,aim,true,_friendlyPenalty);
                        if (alt>score) { alternate=true; score=alt; }
                    }
                    if (type==WeaponType.Revolver && _level>=2 && score<=0)
                        alternate=TryBank(game,shooter,target,p,heading,ref score,ref angle);
                }
                score=Variety(shooter.Team,type,score);
                if (angle < MinAngle || angle > MaxAngle || score <= _bestScore) continue;
                _bestScore = score;
                Angle = angle;
                Speed = 0f;
                Weapon = type;
                Alternate=alternate;
                StrikeFocus=focus;
                Heading = heading;
            }
            if (_direct < directCount) return false;
            var gridSize = _angles * _speeds;
            var total = gridSize * _headings.Count * _projectiles.Count;
            for (var budget = 0; budget < 4 && _candidate < total && (budget==0 || Time.realtimeSinceStartupAsDouble<until); budget++, _candidate++)
            {
                var shotIndex = _candidate / _headings.Count;
                var heading = _headings[_candidate % _headings.Count];
                var weapon = _projectiles[shotIndex % _projectiles.Count];
                var index = shotIndex / _projectiles.Count;
                // Чередуем углы и мощность, чтобы ограниченный бюджет не ушёл на один край сетки.
                var angleIndex = (index*7 + _angles/2 + shotIndex%_projectiles.Count*3) % _angles;
                var speedIndex = (index%_angles*3 + index/_angles + shotIndex%_projectiles.Count) % _speeds;
                var angle = Mathf.Lerp(MinAngle, MaxAngle, angleIndex / (float)(_angles - 1));
                var profile = WeaponBalance.Get(weapon);
                var speed = Mathf.Lerp(profile.minSpeed, profile.maxSpeed, (speedIndex == 0 ? _speeds - 1 : speedIndex - 1) / (float)(_speeds - 1));
                var origin = shooter.MuzzleInDirection(heading,angle,weapon);
                if (!ShotCollision.IsMuzzleClear(shooter, origin, profile.collisionRadius, _hits)) continue;
                var radians = angle * Mathf.Deg2Rad;
                var direction = (heading * Mathf.Cos(radians) + shooter.Lane.Normal * Mathf.Sin(radians)).normalized;
                var flight = WeaponFlight.Launch(origin,direction*speed,wind,weapon,shooter,game.GetWeaponFuse(weapon),fighters);
                var point = flight.Predict(shooter.transform,_hits,out _);
                if (flight.Splash) continue;
                var score = Variety(shooter.Team,weapon,Evaluate(shooter, fighters, point, profile));
                if (score <= _bestScore) continue;
                _bestScore = score;
                Angle = angle;
                Speed = speed;
                Weapon = weapon;
                Alternate=false;
                Heading = heading;
            }
            return _candidate >= total || (_candidate > 90 && _bestScore >= 45f) ||
                _candidate >= _angles * 24;
        }

        private bool TryBank(RoomBattleGame game,BattleFighter shooter,BattleFighter target,
            WeaponBalance.Profile p,Vector3 heading,ref float score,ref float pitch)
        {
            // Отражаем цель относительно пола или навеса. Оцениваем обе пули
            // по реальным контактам, так что край платформы может сорвать рикошет.
            var from=shooter.transform.position;
            var to=target.transform.position;
            bool found=false;
            for (int side=-1;side<=1;side+=2)
            {
                if (!ShotCollision.TryFindContact((from+to)*.5f,shooter.Lane.Normal*(side*.93f),
                    0f,shooter.transform,_hits,out var plane,ignoreFighters:true)) continue;
                float height=Vector3.Dot(to-plane.point,plane.normal);
                if (height<=.008f) continue;
                var mirror=to-2f*height*plane.normal;
                float angle=ShotCollision.AimAt(shooter,p.Type,heading,mirror,out var origin);
                if (angle<MinAngle || angle>MaxAngle || !ShotCollision.IsMuzzleClear(shooter,origin,p.collisionRadius,_hits)) continue;
                float r=angle*Mathf.Deg2Rad;
                var orientation=Quaternion.LookRotation(heading*Mathf.Cos(r)+shooter.Lane.Normal*Mathf.Sin(r),shooter.Lane.Normal);
                float rate=game.RateRounds(p,origin,orientation,true,_friendlyPenalty);
                if (rate<=score || rate<=0f) continue;
                score=rate;
                pitch=angle;
                found=true;
            }
            return found;
        }

        private float Evaluate(BattleFighter shooter, IReadOnlyList<BattleFighter> fighters,
            Vector3 point, WeaponBalance.Profile profile, RoomBattleGame salvo = null)
        {
            var score = profile.ammo < 0 ? 0f : -3f;
            foreach (var fighter in fighters)
            {
                if (!fighter || fighter.Health <= 0) continue;
                int amount = 0;
                Vector3 center = point;
                if (salvo)
                {
                    int strongest = 0;
                    for (int i=0;i<profile.strikes;i++)
                    {
                        if (!salvo.StrikeContact(i,out var impact)) continue;
                        int part = ShotCollision.PredictedBlast(impact,profile,fighter,_hits);
                        amount += part;
                        if (part > strongest) { strongest = part; center = impact; }
                    }
                }
                else amount = ShotCollision.PredictedBlast(point,profile,fighter,_hits);
                bool friendly = fighter.Team == shooter.Team;
                if (friendly && profile.payload == Payload.Bloom)
                {
                    score += .7f*Mathf.Min(WeaponBalance.HealLimit,Mathf.Min(amount,fighter.MaxHealth-fighter.Health));
                    continue;
                }
                if (profile.TargetLimit > 0) amount = Mathf.Min(amount,profile.TargetLimit);
                int damage=fighter.HealthLoss(amount);
                float utility=damage+.38f*Mathf.Min(fighter.Shield,amount);
                if (profile.SlowDuration>0 && damage>0 && !fighter.IsSlowed)
                    utility += 6f*profile.SlowDuration*(1f-profile.MoveFactor);
                if (_level >= 2 && damage > 0 && damage >= fighter.Health) utility += 14f;
                if (_level >= 3 && damage > 0 && !friendly)
                {
                    Vector3 push = Vector3.ProjectOnPlane(fighter.transform.position-center,Vector3.up).normalized;
                    if (profile.payload == Payload.Vortex) push = -push;
                    if (!Physics.Raycast(fighter.transform.position+push*0.16f,Vector3.down,0.35f,
                            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) utility += 9f;
                }
                score += friendly ? -_friendlyPenalty * utility : utility;
            }
            return score;
        }

    }
}
