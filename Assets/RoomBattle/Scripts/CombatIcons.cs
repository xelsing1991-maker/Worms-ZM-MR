using UnityEngine;

namespace RoomBattle
{
    // Строки CombatMarks.png идут сверху вниз. Нумерация оружия от атласа не зависит.
    internal enum CombatMark
    {
        Impact, Heal, Defeat, Fall, Radius, Range, Bullet, Locked,
        Rocket, Fuse, Scope, Burst, Spread, Bolt, Cluster, Placed,
        Comet, Spring, Sticky, Falcon, Glider, Return, Hopper, Magnet,
        Snow, Dive, Wave, Mirror, Bubble, Skater, Salute, Slime,
        Pulse, Vortex, Frost, Lift, Fan, Echo, Breaker, Ring, Arc, Bloom, Portal, Spark,
        Relic
    }

    internal static class CombatIcons
    {
        private static readonly Sprite[] Cache = new Sprite[32], Sights = new Sprite[24];
        private static readonly Sprite[] Bursts = new Sprite[4];
        private static readonly Sprite[] Seals = new Sprite[12];
        private static Texture2D _sheet, _aimSheet, _burstSheet, _sealSheet;

        private static Sprite Cell(ref Texture2D sheet,string path,Sprite[] cache,int id,int columns=8)
        {
            if (cache[id]) return cache[id];
            if (!sheet) sheet = Resources.Load<Texture2D>(path);
            int cell = sheet.width / columns;
            var rect = new Rect(id%columns*cell, sheet.height-(id/columns+1)*cell, cell, cell);
            return cache[id] = Sprite.Create(sheet,rect,Vector2.one*.5f,cell,0,SpriteMeshType.FullRect);
        }

        internal static Sprite Get(CombatMark mark) => mark>=CombatMark.Relic ?
            CatArmory.Launcher((WeaponType)((int)WeaponType.Portal+(int)mark-(int)CombatMark.Relic)) :
            mark>=CombatMark.Pulse ?
            Cell(ref _sealSheet,"SpellSeals",Seals,(int)mark-(int)CombatMark.Pulse,4) :
            Cell(ref _sheet,"CombatMarks",Cache,(int)mark);

        internal static Color Tint(Payload payload) => payload switch
        {
            Payload.Pulse=>new Color(1f,.32f,.11f),
            Payload.Vortex=>new Color(.83f,.34f,1f),
            Payload.Frost=>new Color(.35f,.86f,1f),
            Payload.Lift=>new Color(1f,.64f,.09f),
            Payload.Fan=>new Color(.78f,1f,.16f),
            Payload.Echo=>new Color(1f,.35f,.62f),
            Payload.Breaker=>new Color(1f,.53f,.12f),
            Payload.Ring=>new Color(.1f,1f,.87f),
            Payload.Arc=>new Color(.28f,.61f,1f),
            Payload.Bloom=>new Color(.27f,1f,.51f),
            _=>new Color(1f,.84f,.38f)
        };

        internal static Sprite Burst(Payload payload)
        {
            int id=payload switch
            {
                Payload.Ring => 0, Payload.Echo => 1, Payload.Lift => 2, Payload.Vortex => 3, _ => -1
            };
            return id>=0 ? Cell(ref _burstSheet,"WeaponBursts",Bursts,id,4) :
                RoomBattleArt.GetResourceSprite("WeaponsPack/"+WeaponBalance.EffectSprite(payload));
        }

        // Порядок ячеек AimMarks.png. Сначала показываем способ наведения.
        private enum Sight
        {
            Rocket, Scope, Spread, Burst, Bolt, Slime, Timer, Placed,
            Above, Below, Carpet, Storm, Lock, Heal, Ring, Blocked,
            Wave, Return, Snow, Dive, Sticky, Cluster, Mirror, Revolver
        }

        private static Sprite Reticle(Sight sight) => Cell(ref _aimSheet,"AimMarks",Sights,(int)sight);
        internal static Sprite Blocked => Reticle(Sight.Blocked);
        internal static Sprite Aim(WeaponType weapon)
        {
            var p=WeaponBalance.Get(weapon);
            if (p.Special) return Reticle(weapon switch {
                WeaponType.Aegis or WeaponType.Lantern or WeaponType.Catnip or WeaponType.NineLives => Sight.Heal,
                WeaponType.Rewind => Sight.Return, WeaponType.Waygates => Sight.Ring,
                WeaponType.Yarn or WeaponType.ClockMouse => Sight.Bolt, WeaponType.SkipFish => Sight.Mirror,
                WeaponType.Claws => Sight.Spread, WeaponType.Toaster => Sight.Cluster,
                WeaponType.GiantPaw or WeaponType.Sunbeam => Sight.Above,
                WeaponType.ArcFence or WeaponType.BoxBridge or WeaponType.IceWall => Sight.Placed,
                WeaponType.GravityWell or WeaponType.Quake => Sight.Storm,
                WeaponType.Volcano => Sight.Below, WeaponType.Surf => Sight.Wave, WeaponType.Nova => Sight.Timer,
                WeaponType.Gust or WeaponType.Maul => Sight.Spread,
                WeaponType.PhaseRay => Sight.Scope, WeaponType.Prism => Sight.Mirror,
                WeaponType.Harpoon => Sight.Bolt, WeaponType.Jetpack => Sight.Above,
                WeaponType.Drill or WeaponType.Barricade or WeaponType.Mine => Sight.Placed,
                WeaponType.FireFlask or WeaponType.Feather => Sight.Storm,
                WeaponType.Portal or WeaponType.Exchange => Sight.Ring,
                _=>Sight.Lock
            });
            return Reticle(Attack(weapon) switch
            {
                CombatMark.Comet => Sight.Above, CombatMark.Skater => Sight.Below,
                CombatMark.Glider => Sight.Carpet, CombatMark.Salute => Sight.Storm,
                CombatMark.Magnet => Sight.Lock, CombatMark.Placed => Sight.Placed,
                _ when p.payload==Payload.Bloom => Sight.Heal,
                _ when p.payload==Payload.Ring => Sight.Ring,
                _ when weapon==WeaponType.Revolver => Sight.Revolver,
                CombatMark.Scope => Sight.Scope, CombatMark.Spread => Sight.Spread,
                CombatMark.Burst => Sight.Burst, CombatMark.Bolt => Sight.Bolt,
                CombatMark.Slime => Sight.Slime, CombatMark.Cluster => Sight.Cluster,
                CombatMark.Wave or CombatMark.Bubble => Sight.Wave,
                CombatMark.Return => Sight.Return, CombatMark.Snow => Sight.Snow,
                CombatMark.Dive => Sight.Dive, CombatMark.Sticky => Sight.Sticky,
                CombatMark.Mirror => Sight.Mirror,
                CombatMark.Fuse or CombatMark.Spring or CombatMark.Hopper => Sight.Timer,
                _ => Sight.Rocket
            });
        }

        internal static CombatMark Damage(WeaponBalance.Profile p)
        {
            if (p==null) return CombatMark.Impact;
            if (p.Special) return (CombatMark)((int)CombatMark.Relic+(int)p.Type-(int)WeaponType.Portal);
            if (p.placed) return CombatMark.Placed;
            if (p.payload!=Payload.Classic)
                return (CombatMark)((int)CombatMark.Pulse+(int)p.payload-1);
            return p.fragments>0 ? CombatMark.Cluster : CombatMark.Impact;
        }

        private static CombatMark FlightMark(FlightKind flight) =>
            (CombatMark)((int)CombatMark.Comet + (int)flight - (int)FlightKind.Comet);

        internal static CombatMark Attack(WeaponType weapon)
        {
            var p = WeaponBalance.Get(weapon);
            if (p.Special) return Damage(p);
            // Пятнадцать семейств идут в порядке FlightKind, начиная с Comet.
            if (p.flight != FlightKind.Classic)
                return FlightMark(p.flight);
            return weapon switch
            {
                WeaponType.Grenade => CombatMark.Fuse,
                WeaponType.Sniper => CombatMark.Scope,
                WeaponType.SawedOff or WeaponType.Shotgun => CombatMark.Spread,
                WeaponType.Crossbow => CombatMark.Bolt,
                WeaponType.SlimeGun => CombatMark.Slime,
                _ when p.placed => CombatMark.Placed,
                _ when p.fragments > 0 => CombatMark.Cluster,
                _ when p.rounds > 1 => CombatMark.Burst,
                _ => CombatMark.Rocket
            };
        }
    }
}
