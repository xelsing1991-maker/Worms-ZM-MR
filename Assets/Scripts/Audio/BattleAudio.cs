using UnityEngine;

namespace RoomBattle
{
    internal static class BattleAudio
    {
        // Имена совпадают с WAV в Resources/BattleSfx. Реплики играют по отдельному каналу.
        private enum Fx
        {
            Rocket, Throw, Heavy, Sniper, Minigun, Sawed, Rifle, Smg, Revolver, Shotgun,
            Bow, Slime, Toss, Plant, Comet, Spring, Boost, Flyby, Return, Hop,
            Magnet, Snow, Dive, Wave, Mirror, Bubble, Drill, Salute, Pop, BlastA,
            BlastB, HeavyBlast, Rumble, Ice, Arc, Crack, Metal, Hit, Vortex, Heal,
            Lift, Ring, Splash, Clock, Tick, Open, Back, Equip, Denied, Confirm,
            PawTap, PawLand, PawDrop, PawBump,
            GateFold, BellGlass, CrystalCrack, PawThump, Facet, WardUp, Plop, Winding, ClawRip, Kindle, CatChirp, QuakeCrack, Count
        }

        private static readonly AudioClip[] Clips = new AudioClip[(int)Fx.Count];
        private static readonly float[] Next = new float[(int)Fx.Count];
        private static readonly System.Random Variation = new(27);
        private const int WorldChannels = 8;
        private static readonly AudioSource[] Voices = new AudioSource[WorldChannels+2];
        private static readonly float[] Gains = new float[Voices.Length];
        private static float _volume=1f, _nextBlast, _nextFragment;
        private static bool _alternate;
        private const float BackgroundLimit=.10f;
        private static AudioSource _music, _breeze;
        private static float _fade, _windLevel, _windPan, _nextContact;
        private static bool _playing, _paused;

        internal static float Volume
        {
            get => _volume;
            set
            {
                _volume=Mathf.Clamp01(value);
                MixBackground();
                for (int i=0;i<Voices.Length;i++)
                    if (Voices[i]) Voices[i].volume=Gains[i]*_volume;
            }
        }

        internal static void Prepare(Transform owner)
        {
            for (int i=0;i<Clips.Length;i++)
            {
                if (Clips[i]) continue;
                string path="BattleSfx/"+(Fx)i;
                Clips[i]=Resources.Load<AudioClip>(path);
                if (!Clips[i]) Debug.LogWarning("Не найден звук "+path);
            }
            if (Application.isBatchMode) return;
            if (!_music) _music=Loop(owner,"IslandPatrol");
            if (!_breeze) _breeze=Loop(owner,"CapeBreeze");
        }

        // Два постоянных канала не конкурируют с выстрелами за места в пуле.
        private static AudioSource Loop(Transform owner,string name)
        {
            var clip=Resources.Load<AudioClip>("BattleSfx/"+name);
            if (!clip) { Debug.LogWarning("Не найден фоновый звук "+name); return null; }
            var source=new GameObject(name).AddComponent<AudioSource>();
            source.transform.SetParent(owner,false);
            source.playOnAwake=false;
            source.loop=true;
            source.spatialBlend=0f;
            source.dopplerLevel=0f;
            source.volume=0f;
            source.clip=clip;
            return source;
        }

        private static void MixBackground()
        {
            float gain=BackgroundLimit*_volume*_fade;
            if (_music) _music.volume=gain*.60f;
            if (_breeze)
            {
                _breeze.volume=gain*.40f*_windLevel;
                _breeze.panStereo=_windPan;
                _breeze.pitch=.89f+.21f*_windLevel;
            }
        }

        internal static void Background(bool running,Vector3 relativeWind,Vector3 right)
        {
            if (!_music && !_breeze) return;
            running &= _volume>0f;
            if (!running && !_playing) return;
            if (!_playing)
            {
                if (_music) { if (_paused) _music.UnPause(); else _music.Play(); }
                if (_breeze) { if (_paused) _breeze.UnPause(); else _breeze.Play(); }
                _paused=false;
                _playing=true;
            }
            float dt=Mathf.Min(.1f,Time.unscaledDeltaTime);
            _fade=Mathf.MoveTowards(_fade,running ? 1f : 0f,dt*(running ? 1.5f : 7f));
            // В штиль шум затихает. Направление берём относительно головы или камеры игрока.
            float strength=Mathf.Sqrt(Mathf.Clamp01(relativeWind.magnitude));
            _windLevel=Mathf.MoveTowards(_windLevel,strength,dt*1.35f);
            float pan=Mathf.Clamp(Vector3.Dot(relativeWind,right),-1f,1f)*.52f;
            _windPan=Mathf.Lerp(_windPan,pan,1f-Mathf.Exp(-5f*dt));
            MixBackground();
            if (!running && _fade<=0f) PauseBackground();
        }

        private static void PauseBackground()
        {
            if (!_playing) return;
            if (_music) _music.Pause();
            if (_breeze) _breeze.Pause();
            _fade=0f;
            _playing=false;
            _paused=true;
            MixBackground();
        }

        internal static void StopAll(bool endMatch=false)
        {
            if (endMatch)
            {
                if (_music) _music.Stop();
                if (_breeze) _breeze.Stop();
                _playing=_paused=false;
                _fade=_windLevel=_windPan=0f;
                MixBackground();
            }
            else PauseBackground();
            foreach (var source in Voices) if (source) source.Stop();
            System.Array.Clear(Next,0,Next.Length);
            _nextBlast=_nextFragment=_nextContact=0f;
        }

        internal static void Warn(Vector3 point) => Play(Fx.Clock,point,.35f,1f,.18f,false);
        internal static void Tick() => Play(Fx.Tick,default,.15f,1f,.09f,false);
        internal static void Open() => Play(Fx.Open,default,.24f,1f,.09f,false);
        internal static void Back() => Play(Fx.Back,default,.23f,1f,.09f,false);
        internal static void Equip() => Play(Fx.Equip,default,.42f,1f,.10f,false);
        internal static void Denied() => Play(Fx.Denied,default,.28f,1f,.22f,false);
        internal static void Confirm() => Play(Fx.Confirm,default,.23f,1f,.14f,false);
        internal static void Hit(Vector3 point) => Play(Fx.Hit,point,.33f,1f,.085f);
        internal static void Splash(Vector3 point) => Play(Fx.Splash,point,.46f,1f,.12f);
        internal static void Pickup(Vector3 point,bool medical) =>
            Play(medical ? Fx.Heal : Fx.Equip,point,.39f,1.14f,.12f);

        internal static void Contact(Vector3 point,float speed,bool wall=false)
        {
            if (speed<.32f || Time.timeScale<=0f || Time.unscaledTime<_nextContact) return;
            _nextContact=Time.unscaledTime+.095f;
            float force=Mathf.InverseLerp(.32f,3.8f,speed);
            Fx sound=wall ? Fx.PawBump : speed<.9f ? Fx.PawTap : speed<2.1f ? Fx.PawLand : Fx.PawDrop;
            Play(sound,point,Mathf.Lerp(.035f,.085f,force),Mathf.Lerp(1.13f,.87f,force),.12f);
        }

        internal static void Bounce(Vector3 point,FlightKind flight)
        {
            var sound=flight switch
            {
                FlightKind.Spring => Fx.Spring, FlightKind.Hopper => Fx.Hop,
                FlightKind.Mirror => Fx.Ice, FlightKind.Falcon => Fx.Boost,
                FlightKind.Magnet => Fx.Magnet, FlightKind.Dive => Fx.Dive,
                FlightKind.Wave => Fx.Wave, FlightKind.Snow => Fx.Snow,
                FlightKind.Return => Fx.Return, _ => Fx.Metal
            };
            Play(sound,point,.21f,1.28f,.135f);
        }

        public static void Launch(Vector3 point, WeaponType weapon)
        {
            var p=WeaponBalance.Get(weapon);
            Fx sound=p.flight switch
            {
                FlightKind.Comet => Fx.Comet, FlightKind.Spring => Fx.Spring,
                FlightKind.Sticky => Fx.Slime, FlightKind.Falcon => Fx.Boost,
                FlightKind.Glider => Fx.Flyby, FlightKind.Return => Fx.Return,
                FlightKind.Hopper => Fx.Hop, FlightKind.Magnet => Fx.Magnet,
                FlightKind.Snow => Fx.Snow, FlightKind.Dive => Fx.Dive,
                FlightKind.Wave => Fx.Wave, FlightKind.Mirror => Fx.Mirror,
                FlightKind.Bubble => Fx.Bubble, FlightKind.Skater => Fx.Drill,
                FlightKind.Salute => Fx.Salute,
                _ => weapon switch
                {
                    WeaponType.Grenade => Fx.Throw, WeaponType.HeavyRocket => Fx.Heavy,
                    WeaponType.Sniper => Fx.Sniper, WeaponType.Minigun => Fx.Minigun,
                    WeaponType.SawedOff => Fx.Sawed, WeaponType.AssaultRifle => Fx.Rifle,
                    WeaponType.SubmachineGun => Fx.Smg, WeaponType.Revolver => Fx.Revolver,
                    WeaponType.Shotgun => Fx.Shotgun, WeaponType.Crossbow => Fx.Bow,
                    WeaponType.SlimeGun => Fx.Slime, WeaponType.Banana => Fx.Toss,
                    WeaponType.SuperBanana => Fx.Salute, WeaponType.ClusterGrenade => Fx.Toss,
                    WeaponType.Dynamite or WeaponType.TimedBomb => Fx.Plant, _ => Fx.Rocket
                }
            };
            float pitch=weapon switch
            {
                WeaponType.ClusterGrenade => .84f, WeaponType.Banana => 1.18f,
                WeaponType.SuperBanana => 1.24f, WeaponType.Dynamite => .78f,
                _ => p.flight==FlightKind.Sticky ? .79f : 1f
            };
            Play(sound,point,p.Targeted ? .50f : .63f,pitch);
            if (weapon==WeaponType.ClusterGrenade) Play(Fx.Metal,point,.26f);
            if (weapon==WeaponType.TimedBomb) Play(Fx.Clock,point,.28f,1.27f);
        }

        // Два источника на действие: жест у стрелка и ответ в мире у выбранной цели.
        internal static void Relic(Vector3 source,Vector3 target,WeaponType type)
        {
            var (cast,impact,pitch)=type switch {
                WeaponType.Portal=>(Fx.GateFold,Fx.Ring,1.15f),
                WeaponType.Exchange=>(Fx.GateFold,Fx.Mirror,.88f),
                WeaponType.SoulBell=>(Fx.BellGlass,Fx.Vortex,.74f),
                WeaponType.Lantern=>(Fx.Bubble,Fx.Heal,.86f),
                WeaponType.GravityGlove=>(Fx.Magnet,Fx.Lift,.79f),
                WeaponType.Hourglass=>(Fx.Clock,Fx.CrystalCrack,.91f),
                WeaponType.Reaper=>(Fx.Flyby,Fx.ClawRip,1.32f),
                WeaponType.Doll=>(Fx.Throw,Fx.Rumble,.63f),
                WeaponType.Aegis=>(Fx.WardUp,Fx.Heal,1.23f),
                WeaponType.Feather=>(Fx.Wave,Fx.Lift,1.35f),
                WeaponType.PhaseRay=>(Fx.Boost,Fx.Arc,1.53f),
                WeaponType.Prism=>(Fx.Facet,Fx.Ring,1.39f),
                WeaponType.Harpoon=>(Fx.Bow,Fx.Metal,.82f),
                WeaponType.Gust=>(Fx.Flyby,Fx.Wave,.79f),
                WeaponType.Maul=>(Fx.PawThump,Fx.Crack,.83f),
                WeaponType.Drill=>(Fx.Drill,Fx.Metal,.76f),
                WeaponType.Jetpack=>(Fx.Rocket,Fx.Boost,1.18f),
                WeaponType.Barricade=>(Fx.Plant,Fx.PawBump,.78f),
                WeaponType.Mine=>(Fx.Metal,Fx.Clock,1.46f),
                WeaponType.FireFlask=>(Fx.Toss,Fx.Kindle,1.21f),
                _=>(Fx.Equip,Fx.Pop,1f)
            };
            Play(cast,source,.47f,pitch);
            Play(impact,target,.34f,Mathf.Lerp(1f,pitch,.65f));
        }

        internal static void Trick(Vector3 point,WeaponType type,bool impact=false)
        {
            var (cast,hit,tone)=type switch {
                WeaponType.Yarn=>(Fx.Return,Fx.PawTap,1.22f),
                WeaponType.ClockMouse=>(Fx.Winding,Fx.BlastB,1.12f),
                WeaponType.GiantPaw=>(Fx.Dive,Fx.PawThump,.79f),
                WeaponType.SkipFish=>(Fx.Toss,Fx.Plop,1.16f),
                WeaponType.Claws=>(Fx.Flyby,Fx.ClawRip,1.21f),
                WeaponType.RedDot=>(Fx.CatChirp,Fx.Pop,1.26f),
                WeaponType.Catnip=>(Fx.CatChirp,Fx.Heal,.90f),
                WeaponType.BoxBridge=>(Fx.Winding,Fx.Plant,.83f),
                WeaponType.NineLives=>(Fx.BellGlass,Fx.WardUp,1.10f),
                WeaponType.Toaster=>(Fx.Spring,Fx.Pop,.91f),
                WeaponType.GravityWell=>(Fx.Vortex,Fx.GateFold,.66f),
                WeaponType.Quake=>(Fx.Rumble,Fx.QuakeCrack,.84f),
                WeaponType.Surf=>(Fx.Wave,Fx.Plop,.73f),
                WeaponType.Sunbeam=>(Fx.Facet,Fx.Kindle,1.26f),
                WeaponType.ArcFence=>(Fx.Magnet,Fx.Arc,1.05f),
                WeaponType.Volcano=>(Fx.QuakeCrack,Fx.BlastB,.88f),
                WeaponType.IceWall=>(Fx.WardUp,Fx.CrystalCrack,.75f),
                WeaponType.Rewind=>(Fx.Clock,Fx.Return,1.04f),
                WeaponType.Nova=>(Fx.BellGlass,Fx.Heavy,.68f),
                WeaponType.Waygates=>(Fx.Ring,Fx.GateFold,1.20f),
                _=>(Fx.Equip,Fx.Pop,1f)
            };
            Play(impact ? hit : cast,point,impact ? .51f : .45f,tone,impact ? .065f : .08f);
        }

        public static void Explosion(Vector3 point,WeaponType weapon,bool fragment=false,bool repeat=false)
        {
            float now=Time.unscaledTime;
            if (fragment)
            {
                if (now<_nextFragment || now<_nextBlast) return;
                _nextFragment=now+.10f;
                Play(Fx.Pop,point,.25f,1.23f);
                return;
            }
            if (now<_nextBlast) return;
            _nextBlast=now+.065f;
            var p=WeaponBalance.Get(weapon);
            bool salvo=p.strikes>1;
            bool heavy=weapon is WeaponType.HeavyRocket or WeaponType.Dynamite or WeaponType.SuperBanana;
            _alternate=!_alternate;
            Fx blast=heavy || repeat && !salvo ? Fx.HeavyBlast : salvo ? Fx.Pop : _alternate ? Fx.BlastA : Fx.BlastB;
            float gain=salvo ? .34f : heavy ? .69f : .56f;
            if (p.payload!=Payload.Classic) gain*=.71f;
            Play(blast,point,gain,repeat ? .83f : Mathf.Clamp(1.16f-p.radius*.36f,.88f,1.08f));

            // У специальных зарядов полёт слышен на старте, действие заряда — в точке удара.
            Fx layer=p.payload switch
            {
                Payload.Pulse => Fx.Rumble, Payload.Vortex => Fx.Vortex,
                Payload.Frost => Fx.Ice, Payload.Lift => Fx.Lift,
                Payload.Fan => Fx.Metal, Payload.Echo => repeat ? Fx.Rumble : Fx.Ring,
                Payload.Breaker => Fx.Crack, Payload.Ring => Fx.Ring,
                Payload.Arc => Fx.Arc, Payload.Bloom => Fx.Heal,
                _ => Fx.Count
            };
            if (layer!=Fx.Count)
                Play(layer,point,salvo?.22f:.41f,repeat ? .82f : p.payload==Payload.Echo ? 1.24f : 1f,.115f);
        }

        private static void Play(Fx sound,Vector3 point,float gain,float pitch=1f,float gap=.035f,bool spatial=true)
        {
            int id=(int)sound;
            if (_volume<=0f || !Clips[id] || Time.unscaledTime<Next[id]) return;
            // Два места оставляем для таймера и меню, чтобы их не прерывал залп.
            int first=spatial ? 0 : WorldChannels;
            int end=spatial ? WorldChannels : Voices.Length;
            int slot=first;
            for (int i=first;i<end;i++)
            {
                if (!Voices[i] || !Voices[i].isPlaying) { slot=i; break; }
                if (Gains[i]<Gains[slot]) slot=i;
            }
            var source=Voices[slot];
            if (source && source.isPlaying && spatial && Gains[slot]>gain) return;
            if (!source)
            {
                source=Voices[slot]=new GameObject(spatial ? "Звук боя" : "Звук меню").AddComponent<AudioSource>();
                source.playOnAwake=false;
                source.dopplerLevel=0f;
                source.rolloffMode=AudioRolloffMode.Linear;
                source.minDistance=.7f;
                source.maxDistance=11f;
                source.spatialBlend=spatial ? 1f : 0f;
            }
            Next[id]=Time.unscaledTime+gap;
            source.transform.position=point;
            source.clip=Clips[id];
            Gains[slot]=gain;
            source.volume=gain*_volume;
            source.pitch=pitch*(spatial ? .96f+(float)Variation.NextDouble()*.08f : 1f);
            source.Play();
        }
    }
}
