using System;
using UnityEngine;

namespace RoomBattle
{
    internal sealed class WeaponBalance : ScriptableObject
    {
        [Serializable]
        internal sealed class Profile
        {
            public string name, icon;
            public int damage, ammo, rounds;
            public float radius, speedMultiplier, collisionRadius, fuse, range, spread;
            public float minSpeed, maxSpeed;
            public bool ballistic, hitscan, placed;
            public float slowFactor;
            public int slowTurns;
            public int fragments, fragmentDamage, damageCap;
            public int unlockTurn;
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
                _instance = CreateInstance<WeaponBalance>();
                _instance._profiles = parsed.weapons;
            }
            return _instance._profiles[(int)type];
        }

        public static Vector3 Acceleration(WeaponType type, Vector3 wind) =>
            Get(type).ballistic ? Physics.gravity + wind : Vector3.zero;
    }
}
