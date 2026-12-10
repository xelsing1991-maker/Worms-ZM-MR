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
                flag.transform.localPosition = new Vector3(0.35f, 0.5f, -0.01f);
            }
            model._marker = Part(root.transform, "Active marker", new Vector3(0, 0.143f, 0),
                Vector3.one * 0.016f, team);
            model.SetActiveMarker(false);
            return model;
        }

        public void SetActiveMarker(bool active) => _marker.gameObject.SetActive(active);
        public void Flinch() => _flinch = 1f;
        public void Recoil() => _recoil = 1f;
        public void SlideFrom(Vector3 offset) => transform.localPosition += offset;

        public void Animate(float movement, bool jumping)
        {
            if (_artwork)
            {
                var pose = _flinch > 0.05f ? "animations/dizzy_hit" :
                    _recoil > 0.05f ? "animations/fire" : jumping ? "animations/scared" : null;
                _artwork.sprite = pose == null ? _skin : RoomBattleArt.GetPackSprite(pose) ?? _skin;
                RoomBattleArt.FaceCamera(_artwork.transform, transform.up);
            }
            _phase += Time.deltaTime * Mathf.Lerp(3f, 19f, movement);
            _flinch = Mathf.MoveTowards(_flinch, 0f, Time.deltaTime * 5f);
            transform.localRotation = Quaternion.Euler(-12f * _recoil, 0f, 0f);
            _recoil = Mathf.MoveTowards(_recoil, 0f, Time.deltaTime * 7f);
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, Vector3.zero, Time.deltaTime * 1.1f);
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
