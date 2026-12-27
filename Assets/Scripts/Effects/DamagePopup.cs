using UnityEngine;

namespace RoomBattle
{
    internal sealed class DamagePopup : MonoBehaviour
    {
        private static readonly System.Collections.Generic.Stack<DamagePopup> Idle = new();
        private static readonly System.Collections.Generic.List<DamagePopup> Active = new(24);
        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);
        internal static void ClearAll()
        {
            for (int i=Active.Count-1;i>=0;i--)
                if (Active[i]) Active[i].Recycle();
        }
        private void Recycle()
        {
            _badge = null;
            gameObject.SetActive(false);
            if (Idle.Count<24) Idle.Push(this);
            else Destroy(gameObject);
        }

        private const float Lifetime = .92f;
        private TextMesh _number;
        private SpriteRenderer _reaction, _ribbon;
        private Transform _badge;
        private Vector3 _anchor;
        private float _age;
        private int _delta, _peak;
        private CombatMark _mark;

        // Дробь и частые попадания собираются сразу. Знак показывает самый сильный удар серии.
        internal static void Show(Transform badge, int delta, CombatMark mark,bool lethal=false)
        {
            if (!badge || delta==0) return;
            DamagePopup popup=null;
            int peak=Mathf.Abs(delta);
            foreach (var active in Active)
            {
                if (active._badge!=badge || (active._delta>0)!=(delta>0) || active._age>.52f) continue;
                popup=active;
                delta+=active._delta;
                if (active._peak>peak)
                {
                    mark=active._mark;
                    peak=active._peak;
                }
                break;
            }
            while (!popup && Idle.Count>0) popup=Idle.Pop();
            if (!popup) popup=Create();
            popup._age=0f;
            popup._badge=badge;
            popup._anchor=badge.position;
            popup._delta=delta;
            popup._mark=mark;
            popup._peak=peak;
            popup._reaction.sprite=CombatIcons.Get(mark);
            popup._reaction.color=popup._ribbon.color=Color.white;
            popup._number.text=delta>0 ? $"+{delta}" : delta.ToString();
            popup._number.color=delta>0 ? new Color(.53f,1f,.77f) :
                lethal ? new Color(1f,.57f,.47f) : new Color(1f,.83f,.52f);
            popup.gameObject.SetActive(true);
            float width=popup._number.GetComponent<Renderer>().localBounds.size.x;
            popup._number.transform.localScale=Vector3.one*Mathf.Min(1f,.114f/Mathf.Max(.001f,width));
            popup.Place();
        }

        private static DamagePopup Create()
        {
            var root=new GameObject("Изменение здоровья",typeof(UnityEngine.Rendering.SortingGroup));
            root.GetComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder=30;
            var popup=root.AddComponent<DamagePopup>();
            SpriteRenderer Layer(string name,int order,float x,float size)
            {
                var sr=new GameObject(name).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(root.transform,false);
                sr.transform.localPosition=Vector3.right*x;
                sr.transform.localScale=Vector3.one*size;
                sr.sortingOrder=order;
                return sr;
            }
            popup._ribbon=Layer("Подложка",0,0,.204f);
            popup._ribbon.sprite=RoomBattleArt.GetResourceSprite("HitRibbon");
            popup._reaction=Layer("Результат",1,-.068f,.085f);
            var number=popup._number=new GameObject("Здоровье").AddComponent<TextMesh>();
            number.transform.SetParent(root.transform,false);
            number.transform.localPosition=new Vector3(.018f,.002f,-.002f);
            number.anchor=TextAnchor.MiddleCenter;
            number.fontSize=64;
            number.characterSize=.0082f;
            number.fontStyle=FontStyle.Bold;
            number.GetComponent<Renderer>().sortingOrder=2;
            return popup;
        }

        private void LateUpdate()
        {
            _age+=Time.deltaTime;
            if (_age>=Lifetime) { Recycle(); return; }
            var tint=_number.color;
            tint.a=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.58f,Lifetime,_age));
            _number.color=tint;
            _reaction.color=_ribbon.color=new Color(1f,1f,1f,tint.a);
            Place();
        }

        private void Place()
        {
            var camera=RoomBattleArt.View;
            if (!camera) return;
            var eye=camera.transform;
            if (_badge && _badge.gameObject.activeInHierarchy) _anchor=_badge.position;
            float depth=Vector3.Dot(_anchor-eye.position,eye.forward);
            float scale=Mathf.Clamp(depth/2.26f,.51f,1.32f);
            float rise=Mathf.SmoothStep(0f,.068f,_age/Lifetime);
            float punch=ShotFlash.Intensity*Mathf.Max(0f,1f-_age/.18f);
            transform.localScale=Vector3.one*(scale*(1f+.14f*punch));
            var point=_anchor+eye.up*((.113f+rise)*scale);
            // У тесной группы подписи располагаются ступеньками, не закрывая число HP.
            foreach (var other in Active)
            {
                if (other==this) break;
                if (!other || !other._badge) continue;
                var d=point-other.transform.position;
                if (Mathf.Abs(Vector3.Dot(d,eye.right))<.173f*scale &&
                    Mathf.Abs(Vector3.Dot(d,eye.up))<.075f*scale)
                    point+=eye.up*(.081f*scale-Vector3.Dot(d,eye.up));
            }
            transform.SetPositionAndRotation(point,eye.rotation);
        }
    }
}
