using UnityEngine;

namespace RoomBattle
{
    internal sealed class RocketSmoke : MonoBehaviour
    {
        private static readonly System.Collections.Generic.Stack<RocketSmoke> Idle = new();
        private static readonly System.Collections.Generic.List<RocketSmoke> Active = new(6);
        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        internal static void ClearAll()
        {
            for (int i=Active.Count-1;i>=0;i--)
            {
                var trail = Active[i];
                if (!trail) continue;
                trail.Detach();
                foreach (var puff in trail._puffs) if (puff) puff.enabled = false;
                trail.Recycle();
            }
        }

        private const float Lifetime = 0.42f;
        private const float Interval = 0.06f;
        private readonly SpriteRenderer[] _puffs = new SpriteRenderer[8];
        private readonly float[] _emittedAt = new float[8];
        private Transform _rocket;
        private float _nextEmission;
        private int _nextPuff;

        public static RocketSmoke Follow(Transform rocket)
        {
            if (!RoomBattleArt.GetPackSprite("effects/smoke_trail")) return null;
            RocketSmoke trail = null;
            while (Idle.Count>0 && !trail) trail = Idle.Pop();
            if (trail)
            {
                trail._rocket = rocket;
                trail._nextEmission = 0;
                trail.gameObject.SetActive(true);
                return trail;
            }
            trail = new GameObject("Rocket smoke").AddComponent<RocketSmoke>();
            trail._rocket = rocket;
            for (var i = 0; i < trail._puffs.Length; i++)
            {
                trail._puffs[i] = RoomBattleArt.AddPackSprite(trail.transform, "effects/smoke_trail", 0.045f, 6);
                trail._puffs[i].enabled = false;
            }
            return trail;
        }

        public void Detach() => _rocket = null;

        private void LateUpdate()
        {
            var now = Time.time;
            if (_rocket && now >= _nextEmission)
            {
                var puff = _puffs[_nextPuff];
                puff.transform.position = _rocket.position;
                puff.enabled = true;
                _emittedAt[_nextPuff] = now;
                _nextPuff = (_nextPuff + 1) % _puffs.Length;
                _nextEmission = now + Interval;
            }

            var visible = false;
            for (var i = 0; i < _puffs.Length; i++)
            {
                var puff = _puffs[i];
                if (!puff.enabled) continue;
                var age = (now - _emittedAt[i]) / Lifetime;
                if (age >= 1f)
                {
                    puff.enabled = false;
                    continue;
                }
                visible = true;
                puff.color = new Color(1f, 1f, 1f, 0.55f * (1f - age));
                puff.transform.localScale = Vector3.one * Mathf.Lerp(0.045f, 0.09f, age);
                RoomBattleArt.FaceCamera(puff.transform, Vector3.up);
            }
            if (!_rocket && !visible) Recycle();
        }

        private void Recycle()
        {
            gameObject.SetActive(false);
            if (Idle.Count<6) Idle.Push(this);
            else Destroy(gameObject);
        }
    }
}
