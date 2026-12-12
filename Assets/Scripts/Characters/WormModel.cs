using UnityEngine;

namespace RoomBattle
{
    internal sealed class WormModel : MonoBehaviour
    {
        private readonly Transform[] _tail = new Transform[4];
        private Transform _head;
        private Transform _eyes;
        private Transform _marker;
        private float _phase;
        private float _flinch;
        private float _recoil;
        private SpriteRenderer _artwork;
        private Sprite _skin;
        private string _pose;
        private float _fear, _joy, _squash, _roll, _look, _nextLook;
        private bool _victory, _defeated;
        internal void React(bool victory)
        {
            if (victory) _victory = true;
            else _fear = 0.6f;
        }
        internal void Defeat() => _defeated = true;
        internal void Cheer() => _joy = 0.75f;
        internal void PrepareJump() => _squash = 0.15f;
        internal void Land() => _squash = 0.21f;
        private static readonly string[] Skins =
        {
            "alert", "angry", "blue", "builder", "camouflage", "cool", "cowboy", "dizzy",
            "furious", "gentleman", "happy", "idle", "king", "laugh", "pilot", "pirate",
            "red", "scream", "surprised", "viking"
        };

        public static WormModel Create(Transform parent, Color team, int teamIndex)
        {
            var root = new GameObject("Worm model");
            root.transform.SetParent(parent, false);
            var model = root.AddComponent<WormModel>();
            var skin = new Color(1f, 0.47f, 0.36f);
            for (var i = 0; i < model._tail.Length; i++)
            {
                var size = 0.075f - i * 0.011f;
                model._tail[i] = Part(root.transform, "Tail segment",
                    new Vector3(0, -0.065f + size * 0.5f, -0.022f - i * 0.022f),
                    new Vector3(size, size, size * 1.17f), Color.Lerp(skin, new Color(0.75f, 0.22f, 0.22f), i * 0.10f));
            }
            model._head = Part(root.transform, "Body", new Vector3(0, 0.007f, 0.014f),
                new Vector3(0.087f, 0.14f, 0.088f), skin);
            var face = new GameObject("Face").transform;
            face.SetParent(root.transform, false);
            face.localPosition = new Vector3(0, 0.029f, 0.052f);
            model._eyes = face;
            foreach (var side in new[] { -1, 1 })
            {
                Part(face, "Eye", new Vector3(side * 0.016f, 0, 0), new Vector3(0.035f, 0.044f, 0.022f), Color.white);
                Part(face, "Pupil", new Vector3(side * 0.013f, -0.002f, 0.011f),
                    new Vector3(0.012f, 0.018f, 0.007f), new Color(0.11f, 0.07f, 0.05f));
            }
            var mouth = Part(root.transform, "Smile", new Vector3(0, -0.012f, 0.054f),
                new Vector3(0.037f, 0.020f, 0.011f), new Color(0.28f, 0.055f, 0.07f));
            mouth.localRotation = Quaternion.Euler(0, 0, -9);
            Part(root.transform, teamIndex == 0 ? "Helmet" : "Bandana", new Vector3(0, 0.063f, 0.012f),
                new Vector3(0.098f, teamIndex == 0 ? 0.052f : 0.021f, 0.095f), team);
            Part(root.transform, "Team detail", new Vector3(0.024f, 0.066f, 0.051f),
                new Vector3(0.046f, 0.013f, 0.023f), team);
            model._skin = RoomBattleArt.GetPackSprite("characters/" + Skins[Random.Range(0, Skins.Length)]);
            if (model._skin)
            {
                foreach (var renderer in root.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
                model._artwork = RoomBattleArt.AddPackSprite(root.transform,
                    "characters/" + model._skin.name.Substring(model._skin.name.LastIndexOf('/') + 1), 0.17f);
                model._artwork.transform.localPosition = Vector3.up * 0.015f;
                var flag = RoomBattleArt.AddPackSprite(model._artwork.transform,
                    teamIndex == 0 ? "ui/blue_flag" : "ui/red_flag", 0.22f, 1);
                if (teamIndex >= 2) flag.color = team;
                flag.transform.localPosition = new Vector3(0.35f, 0.5f, -0.01f);
            }
            model._phase = Random.value * 6.28f;
            model._nextLook = Time.time + Random.Range(1f, 4f);
            var arrow = RoomBattleArt.GetResourceSprite("MenuIcons/arrow-left");
            if (arrow)
            {
                model._marker = new GameObject("Active marker").transform;
                model._marker.SetParent(parent, false);
                var icon = model._marker.gameObject.AddComponent<SpriteRenderer>();
                icon.sprite = arrow;
                icon.color = team;
                model._marker.localScale = Vector3.one * 0.062f;
            }
            else model._marker = Part(parent, "Active marker", Vector3.up * 0.25f, Vector3.one * 0.016f, team);
            model.SetActiveMarker(false);
            return model;
        }

        public void SetActiveMarker(bool active) => _marker.gameObject.SetActive(active);
        public void Flinch() => _flinch = 1f;
        public void Recoil() => _recoil = 1f;

        public void Animate(float movement, BattleFighter.Motion state)
        {
            var jumping = state is BattleFighter.Motion.Jumping or BattleFighter.Motion.Falling
                or BattleFighter.Motion.Knockback or BattleFighter.Motion.Bouncing or BattleFighter.Motion.Sliding;
            var dt = Time.deltaTime;
            if (_marker.gameObject.activeSelf)
            {
                _marker.localPosition = Vector3.up * (0.25f * BattleFighter.ModelScale + 0.012f * Mathf.Sin(Time.time * 6f));
                RoomBattleArt.FaceCamera(_marker, Vector3.up);
                _marker.Rotate(0, 0, 90);
            }
            if (Time.time >= _nextLook)
            {
                _look = Random.Range(-11f, 11f);
                _nextLook = Time.time + Random.Range(2f, 6f);
            }
            _look = Mathf.MoveTowards(_look, 0f, dt * 10f);
            _fear -= dt;
            _joy -= dt;
            _squash = Mathf.Max(0f, _squash - dt * 1.6f);
            _roll = jumping && state != BattleFighter.Motion.Jumping
                ? Mathf.Min(360f, _roll + dt * 470f) : Mathf.MoveTowardsAngle(_roll, 0, dt * 800f);
            if (!jumping && Mathf.Abs(Mathf.DeltaAngle(_roll, 0)) < 0.1f) _roll = 0f;
            if (_artwork)
            {
                var pose = _defeated ? "animations/defeated" : _victory ? "characters/king" :
                    _joy > 0f ? "characters/happy" : _flinch > 0.05f ? "animations/dizzy_hit" :
                    _recoil > 0.05f ? "animations/fire" : jumping || _fear > 0f ? "animations/scared" : null;
                if (_pose != pose)
                {
                    _pose = pose;
                    _artwork.sprite = pose == null ? _skin : RoomBattleArt.GetPackSprite(pose) ?? _skin;
                }
                var art = _artwork.transform;
                RoomBattleArt.FaceCamera(art, Vector3.up);
                var sign = Vector3.Dot(transform.forward, art.right) >= 0f ? 1f : -1f;
                _artwork.flipX = sign < 0f;
                var wave = Mathf.Sin(_phase);
                var stretch = 1f + wave * 0.035f - _squash - _flinch * 0.16f + (jumping ? 0.10f : 0f);
                art.localScale = new Vector3(1f / stretch, stretch, 1f) * 0.17f;
                art.Rotate(0, 0, _roll + _look + wave * 3f - sign * movement * 12f + (_defeated ? 36f : 0f));
                art.localPosition = Vector3.up * (0.015f + (_victory || _joy > 0f ? Mathf.Abs(wave) * 0.042f : 0f));
            }
            _phase += Time.deltaTime * Mathf.Lerp(3f, 19f, movement);
            _flinch = Mathf.MoveTowards(_flinch, 0f, Time.deltaTime * 5f);
            transform.localRotation = Quaternion.Euler(-12f * _recoil, 0f, 0f);
            _recoil = Mathf.MoveTowards(_recoil, 0f, Time.deltaTime * 7f);
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, Vector3.zero, Time.deltaTime * 1.1f);
            if (_artwork) return;
            for (var i = 0; i < _tail.Length; i++)
            {
                var part = _tail[i];
                var position = part.localPosition;
                position.x = Mathf.Sin(_phase - i * 0.8f) * Mathf.Lerp(0.0015f, 0.012f, movement) * (i + 1) / 4f;
                part.localPosition = position;
            }
            var squash = 1f + (jumping ? 0.09f : Mathf.Sin(_phase) * 0.025f) - _flinch * 0.18f;
            _head.localScale = new Vector3(0.087f / squash, 0.14f * squash, 0.088f);
            var blink = Mathf.Repeat(Time.time + transform.GetInstanceID() * 0.013f, 3.7f);
            _eyes.localScale = new Vector3(1, blink < 0.12f ? 0.12f : 1f - 0.45f * _flinch, 1);
        }

        private static Transform Part(Transform parent, string label, Vector3 position, Vector3 scale, Color color)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            part.name = label;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_Color", color);
            properties.SetColor("_BaseColor", color);
            part.GetComponent<Renderer>().SetPropertyBlock(properties);
            return part.transform;
        }
    }
}
