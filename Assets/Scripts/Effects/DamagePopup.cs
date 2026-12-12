using UnityEngine;

namespace RoomBattle
{
    internal sealed class DamagePopup : MonoBehaviour
    {
        private const float Lifetime = 0.85f;
        private TextMesh _number;
        private SpriteRenderer _reaction;
        private float _age;

        public static void Show(Vector3 position, int damage, bool defeated)
        {
            var root = new GameObject("Damage popup");
            root.transform.position = position;
            var popup = root.AddComponent<DamagePopup>();
            popup._reaction = RoomBattleArt.AddPackSprite(root.transform,
                defeated ? "animations/defeated" : "animations/dizzy_hit", 0.065f, 20);
            popup._reaction.transform.localPosition = Vector3.left * 0.04f;

            popup._number = new GameObject("Damage number").AddComponent<TextMesh>();
            popup._number.transform.SetParent(root.transform, false);
            popup._number.anchor = TextAnchor.MiddleCenter;
            popup._number.fontSize = 48;
            popup._number.characterSize = 0.008f;
            popup._number.text = $"-{damage}";
            popup._number.color = new Color(1f, 0.72f, 0.27f);
            popup.FaceCamera();
        }

        private void LateUpdate()
        {
            _age += Time.deltaTime;
            if (_age >= Lifetime)
            {
                Destroy(gameObject);
                return;
            }

            transform.position += Vector3.up * (Time.deltaTime * 0.10f);
            var color = _number.color;
            color.a = 1f - Mathf.InverseLerp(0.5f, Lifetime, _age);
            _number.color = color;
            _reaction.color = new Color(1f, 1f, 1f, color.a);
            FaceCamera();
        }

        private void FaceCamera()
        {
            var camera = RoomBattleArt.View;
            if (!camera) return;
            var away = transform.position - camera.transform.position;
            if (away.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(away, camera.transform.up);
        }
    }
}
