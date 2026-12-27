using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    internal sealed class ShotFlash : MonoBehaviour
    {
        internal static float Intensity = 1f;
        private const int MaxIdle = 16;
        private static readonly List<ShotFlash> Active = new(36);
#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
        internal static int Shown;
#endif
        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);
        private static readonly Stack<ShotFlash> Idle = new();
        private SpriteRenderer _renderer;
        private float _expires, _duration, _size;
        private Vector3 _drift;
        private Payload _shape;
        private Quaternion? _plane;
        private bool _seal;

        internal static void Seal(WeaponBalance.Profile p,Vector3 position,float size,float duration,bool portal=false)
        {
            Show(CombatIcons.Get(portal ? CombatMark.Portal : CombatIcons.Damage(p)),position,
                size,duration,p.payload,seal:true);
        }

        public static void Show(string spritePath, Vector3 position, float size, float duration)
            => Show(RoomBattleArt.GetPackSprite(spritePath), position, size, duration);

        public static void Show(Sprite sprite, Vector3 position, float size, float duration, Payload shape=Payload.Classic, Quaternion? plane=null,bool seal=false)
        {
            if (!sprite || Intensity<=0f) return;
            // При каскаде попаданий сначала ограничиваем мелкие частицы и дым.
            if (Active.Count>=36 || Active.Count>=20 && (duration>=.5f || size<.09f)) return;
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
#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
            Shown++;
#endif
            flash._renderer.color = new Color(1f,1f,1f,Intensity);
            flash._renderer.sortingOrder=seal ? 5 : 12;
            flash._duration = Mathf.Max(0.01f,duration);
            flash._expires = Time.time + flash._duration;
            flash._size = size;
            flash._shape=shape;
            flash._seal=seal;
            flash._drift = seal ? Vector3.zero : shape==Payload.Lift ? Vector3.up*size*.85f :
                duration>=0.5f ? Vector3.up*0.12f : Vector3.zero;
            flash._plane=plane;
            if (plane.HasValue) flash.transform.rotation=plane.Value;
            else RoomBattleArt.FaceCamera(flash.transform, Vector3.up);
            flash.gameObject.SetActive(true);
        }

        internal static void Splash(Vector3 surface,float size)
        {
            BattleAudio.Splash(surface);
            Show(RoomBattleArt.GetResourceSprite("WeaponsPack/effects/water_splash"),
                surface+Vector3.up*(size*.16f),size,.52f);
        }

        private void LateUpdate()
        {
            if (Time.time < _expires)
            {
                float progress = Mathf.Clamp01(1f-(_expires-Time.time)/_duration);
                float scale=_seal ? Mathf.Lerp(.44f,1f,Mathf.SmoothStep(0f,1f,progress*3.4f)) :
                    _shape switch
                {
                    Payload.Vortex => Mathf.Lerp(1f,.34f,progress),
                    Payload.Ring => Mathf.Lerp(.92f,1f,Mathf.Clamp01(progress*5f)),
                    Payload.Echo => Mathf.Lerp(.27f,1.12f,Mathf.Sqrt(progress)),
                    _ => Mathf.Lerp(.65f,1.12f,Mathf.Sqrt(progress))
                };
                transform.localScale = Vector3.one * (_size * scale);
                transform.position += _drift*Time.deltaTime;
                _renderer.color = new Color(1,1,1,Intensity*(1f-Mathf.SmoothStep(0f,1f,progress)));
                if (_plane.HasValue) transform.rotation=_plane.Value;
                else RoomBattleArt.FaceCamera(transform, Vector3.up);
                if (_seal)
                    transform.localRotation*=Quaternion.Euler(0,0,_shape==Payload.Vortex ? 120f*progress : -18f*(1-progress));
                else if (_shape==Payload.Vortex || _shape==Payload.Ring)
                    transform.localRotation*=Quaternion.Euler(0,0,progress*(_shape==Payload.Vortex ? 210f : -45f));
                return;
            }
            Recycle();
        }

        internal static void ClearAll()
        {
            for (int i=Active.Count-1;i>=0;i--)
                if (Active[i]) Active[i].Recycle();
        }

        private void Recycle()
        {
            gameObject.SetActive(false);
            if (Idle.Count < MaxIdle) Idle.Push(this);
            else Destroy(gameObject);
        }
    }
}
