using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    internal sealed class ShotFlash : MonoBehaviour
    {
        private const int MaxIdle = 12;
        private static readonly Stack<ShotFlash> Idle = new();
        private SpriteRenderer _renderer;
        private float _expires;

        public static void Show(string spritePath, Vector3 position, float size, float duration)
            => Show(RoomBattleArt.GetPackSprite(spritePath), position, size, duration);

        public static void Show(Sprite sprite, Vector3 position, float size, float duration)
        {
            if (!sprite) return;
            ShotFlash flash = null;
            while (Idle.Count > 0 && !flash) flash = Idle.Pop();
            if (!flash)
            {
                var go = new GameObject("Shot effect");
                flash = go.AddComponent<ShotFlash>();
                flash._renderer = go.AddComponent<SpriteRenderer>();
            }
            flash.transform.position = position;
            flash.transform.localScale = Vector3.one * size;
            flash._renderer.sprite = sprite;
            flash._renderer.sortingOrder = 12;
            flash._expires = Time.time + duration;
            RoomBattleArt.FaceCamera(flash.transform, Vector3.up);
            flash.gameObject.SetActive(true);
        }

        private void LateUpdate()
        {
            if (Time.time < _expires)
            {
                RoomBattleArt.FaceCamera(transform, Vector3.up);
                return;
            }
            gameObject.SetActive(false);
            if (Idle.Count < MaxIdle) Idle.Push(this);
            else Destroy(gameObject);
        }
    }
}
