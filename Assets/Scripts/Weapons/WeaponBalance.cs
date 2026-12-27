using System;
using UnityEngine;

namespace RoomBattle
{
    internal enum FlightKind { Classic, Comet, Spring, Sticky, Falcon, Glider, Return, Hopper, Magnet, Snow, Dive, Wave, Mirror, Bubble, Skater, Salute }
    internal enum Payload { Classic, Pulse, Vortex, Frost, Lift, Fan, Echo, Breaker, Ring, Arc, Bloom }

    internal sealed class WeaponBalance : ScriptableObject
    {
        internal const float EchoReach = 1.25f, EchoPower = .78f;
        internal const float RingPeak = .65f, RingBand = .35f;
        internal const int HealLimit = 22;
        internal const float StickyDelay = .62f;

        [Serializable]
        internal sealed class Profile
        {
            public string name, icon, label, hint, detail;
            [NonSerialized] internal WeaponType Type;
            public bool Special => Type>=WeaponType.Portal;
            public bool Trick => Type>=WeaponType.Yarn;
            public FlightKind flight;
            public Payload payload;
            public float gravityScale, windScale, drag;
            public int damage, ammo, rounds;
            public float radius, speedMultiplier, collisionRadius, fuse, range, spread;
            public float minSpeed, maxSpeed;
            public bool ballistic, hitscan, placed;
            public float slowFactor;
            public int slowTurns;
            public int fragments, fragmentDamage, damageCap;
            public int unlockTurn;
            public int strikes;
            public float spacing;
            public bool Targeted => Special || flight is FlightKind.Comet or FlightKind.Glider or FlightKind.Skater or FlightKind.Salute;
            public string Alternate => Type switch {
                WeaponType.Sniper=>"Пробитие", WeaponType.Minigun=>"Сведение",
                WeaponType.SawedOff=>"Пуля", WeaponType.AssaultRifle=>"Снос укрытий",
                WeaponType.SubmachineGun=>"В обе стороны", WeaponType.Revolver=>"Рикошет",
                WeaponType.Shotgun=>"Прыжок", WeaponType.Crossbow=>"Пригвоздить",
                WeaponType.SlimeGun=>"Бальзам", _=>null
            };
            public string FlightCommand => flight switch {
                FlightKind.Spring=>"Прыжок", FlightKind.Sticky=>"Подрыв", FlightKind.Falcon=>"Форсаж",
                FlightKind.Return=>"К стрелку", FlightKind.Hopper=>"Разворот", FlightKind.Magnet=>"Рывок к цели",
                FlightKind.Snow=>"Обвал", FlightKind.Dive=>"Пике", FlightKind.Wave=>"Выпрямить",
                FlightKind.Mirror=>"Преломить", FlightKind.Bubble=>"Лопнуть",
                _=>Type switch {
                    WeaponType.Dynamite=>"Подорвать", WeaponType.ClusterGrenade=>"Раскрыть",
                    WeaponType.SuperBanana=>"Разделить", WeaponType.HeavyRocket=>"Удар вниз", _=>null
                }
            };
            public float StrikePower => strikes <= 1 ? 1f : strikes <= 3 ? .70f : strikes <= 5 ? .55f : .46f;
            public int StrikeLimit => damageCap>0 ? damageCap : Mathf.RoundToInt(damage*1.35f);
            public float MoveFactor => flight==FlightKind.Snow ?
                (payload==Payload.Frost ? Mathf.Min(.32f,slowFactor) : .72f) : slowFactor;
            public int SlowDuration => flight==FlightKind.Snow ? Mathf.Max(1,slowTurns) : slowTurns;
            // Урон считается от края корпуса, а целимся в середину бойца.
            public float RingDistance => radius*RingPeak+BattleFighter.BodyRadius;
            public float ImpactPower => damage * StrikePower;
            public float FragmentPower => fragmentDamage * StrikePower;
            public int TargetLimit => Targeted && !Special ? StrikeLimit : damageCap;
            public string StrikeMode => flight switch {
                FlightKind.Comet => "Сверху", FlightKind.Glider => "Полоса",
                FlightKind.Skater => "Снизу", FlightKind.Salute => "По площади", _ => ""
            };
            public bool randomFragments;
            public float fragmentRadius;
        }

        [Serializable]
        private sealed class Document
        {
            public Profile[] weapons;
        }

        private static WeaponBalance _instance;
        private Profile[] _profiles;

        public static Profile Get(WeaponType type)
        {
            if (!_instance)
            {
                var source = Resources.Load<TextAsset>("WEAPONS_BALANCE");
                if (!source) throw new InvalidOperationException("WEAPONS_BALANCE.json is missing");
                var parsed = JsonUtility.FromJson<Document>(source.text);
                if (parsed?.weapons == null || parsed.weapons.Length != Enum.GetValues(typeof(WeaponType)).Length)
                    throw new InvalidOperationException("Weapon balance must contain one profile per weapon");
                for (int i=0;i<parsed.weapons.Length;i++)
                {
                    var p = parsed.weapons[i];
                    p.Type=(WeaponType)i;
                    if (p.Special)
                    {
                        if (p.range<=0 || p.ammo<1 || string.IsNullOrEmpty(p.label) || string.IsNullOrEmpty(p.hint))
                            throw new InvalidOperationException($"Некорректный предмет {p.Type}");
                        continue;
                    }
                    if (i<17) continue;
                    if ((int)p.flight != (i-17)/10+1 || (int)p.payload != (i-17)%10+1 ||
                        (p.Targeted && (p.strikes<1 || p.strikes>7 || p.spacing<=0f)) ||
                        p.minSpeed >= p.maxSpeed || p.radius <= 0f || p.fuse <= 0f || p.damage <= 0)
                        throw new InvalidOperationException($"Некорректный профиль оружия {i}");
                }
                Debug.Log($"ROOM_BATTLE_ARSENAL profiles={parsed.weapons.Length} new={parsed.weapons.Length-17}");
                _instance = CreateInstance<WeaponBalance>();
                _instance._profiles = parsed.weapons;
            }
            return _instance._profiles[(int)type];
        }

        internal static readonly string[] MotionNames = {
            "Классика", "Метеор · удар сверху", "Пружина · отскакивает", "Липучка · прилипает",
            "Акула · набирает скорость", "Десант · ковровый налёт", "Бумеранг · возвращается", "Кузнечик · до 4 отскоков",
            "Магнит · захват цели", "Снежкомёт · растёт и замедляет", "Сокол · пикирует", "Волна · летит змейкой",
            "Призма · до 3 рикошетов", "Пузырь · всплывает", "Бур · удар из-под земли", "Армагеддон · метеоритный дождь"
        };

        internal static readonly string[] EffectNames = {
            "", "Отбрасывает врагов", "Стягивает к центру", "Замедляет", "Подбрасывает вверх", "Разлетается на осколки",
            "Взрывается дважды", "Ломает укрытия", "Урон по ободу, центр пуст", "До двух скачков по врагам", "Лечит своих, ранит врагов"
        };

        internal static readonly string[] Charges = {
            "", "Удар", "Вихрь", "Мороз", "Подброс", "Осколки", "Дуплет", "Пробой", "Кольцо", "Молния", "Лечение"
        };

        internal static string EffectSprite(Payload effect) => effect switch
        {
            Payload.Pulse => "effects/explosion_large",
            Payload.Frost => "effects/ice_shards",
            Payload.Fan => "effects/rocks",
            Payload.Breaker => "effects/crater",
            Payload.Arc => "effects/electricity", Payload.Bloom => "effects/hearts",
            _ => "effects/explosion_medium"
        };

        public static Vector3 Acceleration(WeaponType type, Vector3 wind)
        {
            var p = Get(type);
            if (!p.ballistic) return Vector3.zero;
            return p.flight == FlightKind.Classic ? Physics.gravity + wind :
                Physics.gravity * p.gravityScale + wind * p.windScale;
        }
    }
}
