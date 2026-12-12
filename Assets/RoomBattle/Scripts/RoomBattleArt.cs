using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    public static class RoomBattleArt
    {
        public enum Icon { BlueSoldier, Launcher, RedSoldier, Rocket, Explosion, Crosshair, Grenade }
        private static readonly Dictionary<Icon, Sprite> Cache = new();
        private static readonly Dictionary<string, Sprite> PackCache = new();

        public static Sprite Get(Icon icon)
        {
            if (Cache.TryGetValue(icon, out var sprite)) return sprite;
            var resource = icon switch
            {
                Icon.Crosshair => "ui/crosshair",
                Icon.Explosion => "effects/explosion_medium",
                Icon.Rocket => "effects/projectile",
                Icon.Grenade => "weapons/grenade",
                _ => null
            };
            sprite = resource == null ? null : GetPackSprite(resource);
            if (sprite)
            {
                Cache[icon] = sprite;
                return sprite;
            }
            if (icon == Icon.Grenade) return Get(Icon.Explosion);
            var texture = Resources.Load<Texture2D>("RoomBattleAtlas");
            if (!texture) return null;
            var cellWidth = texture.width / 3f;
            var cellHeight = texture.height / 2f;
            var index = (int)icon;
            var column = index % 3;
            var rowFromTop = index / 3;
            var rect = new Rect(column * cellWidth, (1 - rowFromTop) * cellHeight, cellWidth, cellHeight);
            sprite = Sprite.Create(texture, rect, new Vector2(0.5f, 0.5f), 512f, 0, SpriteMeshType.FullRect);
            sprite.name = icon.ToString();
            Cache[icon] = sprite;
            return sprite;
        }

        public static Sprite GetPackSprite(string path) => GetResourceSprite("RoomWormsSprites/" + path);

        public static Sprite GetResourceSprite(string path)
        {
            if (PackCache.TryGetValue(path, out var sprite)) return sprite;
            var texture = Resources.Load<Texture2D>(path);
            if (!texture) return null;
            sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                Vector2.one * 0.5f, Mathf.Max(texture.width, texture.height), 0, SpriteMeshType.FullRect);
            sprite.name = path;
            PackCache[path] = sprite;
            return sprite;
        }

        public static SpriteRenderer AddBillboard(Transform parent, Icon icon, float size, int order = 0)
            => AddSprite(parent, Get(icon), size, order);

        public static SpriteRenderer AddPackSprite(Transform parent, string path, float size, int order = 0)
            => AddSprite(parent, GetPackSprite(path), size, order);

        private static SpriteRenderer AddSprite(Transform parent, Sprite sprite, float size, int order)
        {
            var go = new GameObject(sprite ? sprite.name : "Sprite");
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * size;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        private static Camera _view;
        internal static Camera View => _view ? _view : (_view = Camera.main);

        public static void FaceCamera(Transform target, Vector3 up)
        {
            var camera = View;
            if (!camera) return;
            var towardCamera = Vector3.ProjectOnPlane(camera.transform.position - target.position, up);
            if (towardCamera.sqrMagnitude > 0.001f) target.rotation = Quaternion.LookRotation(towardCamera.normalized, up);
        }
    }
}
