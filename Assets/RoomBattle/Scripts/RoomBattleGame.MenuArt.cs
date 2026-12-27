using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        private static readonly Color32 DuskInk = new(18,30,57,255);
        private static readonly Color32 DuskPaper = new(255,244,218,255);
        private static readonly Color32 DuskHoney = new(255,196,81,255);
        private static readonly Color32 DuskMint = new(141,235,216,255);
        private Texture2D _menuAtlas;
        private Sprite _nightPlate, _ticket, _pawPrint, _spark, _infoGlyph, _exitGlyph, _chartGlyph;
        private SpriteRenderer _focusPaw;
        private int[] _drawnPage;
        private int _drawnRow=-1;
        private float _openedAt, _selectedAt;
        private bool _menuSettled;
        private Vector3 _artScale, _valueScale;
        private string _lastChoice;
        private readonly SpriteRenderer[] _duelTrail = new SpriteRenderer[9];

        // Панель, плашка, след лапы и звезда используют одну текстуру на весь сеанс.
        private void CreateMenuAtlas()
        {
            const int w=384, h=272;
            var pixels=new Color32[w*w];
            Color32 sky=new(32,56,94,253), night=new(16,28,55,254);
            Color32 trim=new(83,137,156,255), seam=new(10,18,40,255);
            for (int y=0;y<h;y++)
            {
                Color32 fill=Color32.Lerp(night,sky,(float)y/h);
                for (int x=0;x<w;x++)
                {
                    int dx=Mathf.Min(x,w-1-x), dy=Mathf.Min(y,h-1-y);
                    int edge=Mathf.Min(Mathf.Min(dx,dy),dx+dy-14);
                    if (edge<0) continue;
                    Color32 c=edge<2 ? seam : edge==2 ? trim : fill;
                    if (edge>=3 && y>h-7 && x>17 && x<96) c=DuskHoney;
                    if (edge>=3 && y>h-7 && (x>100 && x<109 || x>113 && x<118)) c=DuskMint;
                    if (edge>=3 && y<20 && y<5+Mathf.Abs((x+15)%46-23)*.54f) c=seam;
                    pixels[y*w+x]=c;
                }
            }

            // Срезы справа и слева сохраняют чёткий контур при разной высоте строк.
            for (int y=0;y<40;y++)
            for (int x=0;x<w;x++)
            {
                int dx=Mathf.Min(x,w-1-x), dy=Mathf.Min(y,39-y);
                if (dx+dy<7) continue;
                byte v=(byte)(y<3 ? 188 : y>37 ? 255 : 228+y*23/40);
                pixels[(y+278)*w+x]=new Color32(v,v,v,255);
            }

            static float Pad(float x,float y,float a,float b,float rx,float ry)
            {
                float u=(x-a)/rx,v=(y-b)/ry;
                return 1f-u*u-v*v;
            }
            for (int y=0;y<56;y++)
            for (int x=0;x<56;x++)
            {
                float u=Mathf.Abs(x-27.5f);
                float paw=Mathf.Max(Pad(u,y,0,18,13,12),Pad(u,y,9,13,9,8));
                paw=Mathf.Max(paw,Pad(u,y,7,42,6,9));
                paw=Mathf.Max(paw,Pad(u,y,20,32,5.6f,7.5f));
                pixels[(324+y)*w+x]=new Color(1,1,1,Mathf.Clamp01(paw*6f));
                float a=Mathf.Sqrt(u/26f)+Mathf.Sqrt(Mathf.Abs(y-27.5f)/26f);
                pixels[(324+y)*w+x+64]=new Color(1,1,1,Mathf.Clamp01((1.12f-a)*12f));
                // Три знака в свободной строке атласа. Обводка читается даже в компактном меню.
                float v=y-27.5f;
                bool ring=Mathf.Abs(Mathf.Sqrt(u*u+v*v)-21.3f)<2.45f;
                bool dot=u*u+(v-10f)*(v-10f)<10f;
                bool stem=u<2.8f && v>=-11f && v<=3f;
                if (ring || stem || dot) pixels[(324+y)*w+x+128]=Color.white;
                bool door=(x>=6 && x<=10 && Mathf.Abs(v)<22f) ||
                    (x>=6 && x<=31 && Mathf.Abs(Mathf.Abs(v)-19.5f)<2.4f);
                bool arrow=x>=18 && x<=51 && Mathf.Abs(v)<2.4f ||
                    x>=35 && x<=51 && Mathf.Abs(49-x-Mathf.Abs(v))<3f;
                if (door || arrow) pixels[(324+y)*w+x+192]=Color.white;
                if (y>=6 && (x>=6 && x<=15 && y<25 || x>=23 && x<=32 && y<48 ||
                    x>=40 && x<=49 && y<35)) pixels[(324+y)*w+x+256]=Color.white;
            }

            _menuAtlas=new Texture2D(w,w,TextureFormat.RGBA32,false) {
                name="Сумерки", wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Bilinear
            };
            _menuAtlas.SetPixels32(pixels);
            _menuAtlas.Apply(false,true);
            Sprite Cut(int x,int y,int width,int height) => Sprite.Create(_menuAtlas,
                new Rect(x,y,width,height),Vector2.one*.5f,width,0,SpriteMeshType.FullRect);
            _nightPlate=Cut(0,0,w,h);
            _ticket=Cut(0,278,w,40);
            _pawPrint=Cut(0,324,56,56);
            _spark=Cut(64,324,56,56);
            _infoGlyph=Cut(128,324,56,56);
            _exitGlyph=Cut(192,324,56,56);
            _chartGlyph=Cut(256,324,56,56);
        }

        private void DisposeMenuArt()
        {
            if (_nightPlate) Destroy(_nightPlate);
            if (_ticket) Destroy(_ticket);
            if (_pawPrint) Destroy(_pawPrint);
            if (_spark) Destroy(_spark);
            if (_infoGlyph) Destroy(_infoGlyph);
            if (_exitGlyph) Destroy(_exitGlyph);
            if (_chartGlyph) Destroy(_chartGlyph);
            if (_menuAtlas) Destroy(_menuAtlas);
            if (_loadPanel) Destroy(_loadPanel.gameObject);
        }

        private static SpriteRenderer MenuStamp(Transform parent, Sprite sprite, int order, Color tint)
        {
            var stamp=new GameObject("Знак").AddComponent<SpriteRenderer>();
            stamp.transform.SetParent(parent,false);
            stamp.sprite=sprite;
            stamp.sortingOrder=order;
            stamp.color=tint;
            return stamp;
        }

        private void BeginMenuMotion(bool opening,int row)
        {
            bool pageChanged=opening || _drawnPage!=_menuPage;
            if (pageChanged) _openedAt=Time.unscaledTime;
            var choice=_values[row].text;
            if (pageChanged || _drawnRow!=row || _lastChoice!=choice) _selectedAt=Time.unscaledTime;
            _lastChoice=choice;
            _drawnPage=_menuPage;
            _drawnRow=row;
            _menuSettled=false;
            TickMenuMotion();
        }

        // Двигаются только рисунки. Геометрия кнопок и плоскость указки остаются неподвижны.
        private void TickMenuMotion()
        {
            if (_menuSettled || _drawnRow<0 || _drawnRow>=_strips.Length || InspectingBoard) return;
            bool animate=_flashIndex>0;
            float age=animate ? Time.unscaledTime-_openedAt : 2f;
            float elapsed=animate ? Time.unscaledTime-_selectedAt : 2f;
            float t=Mathf.Clamp01(elapsed/.16f);
            float settle=(1-t)*(1-t);
            float enter=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(age/.23f));
            float y=_topRow-_drawnRow*RowPitch;
            _focusPaw.transform.localPosition=new Vector3(-.311f-.012f*settle,y,-.007f);
            _focusPaw.transform.localRotation=Quaternion.Euler(0,0,18f+12f*settle);
            _focusPaw.transform.localScale=Vector3.one*(.037f-.011f*settle);
            _menuArt.transform.localScale=_artScale*(.78f+.22f*enter);
            _values[_drawnRow].transform.localScale=_valueScale*(1f-.095f*settle);
            _strips[_drawnRow].transform.localScale=new Vector3(.609f-.01f*settle,
                (RowPitch-.006f)/_ticket.bounds.size.y*(1f-.12f*settle),1f);

            bool duel=_duel && _duel.gameObject.activeInHierarchy;
            _menuSettled=elapsed>=.16f && age>=(duel?.78f:.23f);
            if (!duel) return;
            _logoTop.localScale=Vector3.one*Mathf.SmoothStep(.84f,1f,age/.28f);
            _logoBase.localScale=Vector3.one*Mathf.SmoothStep(.84f,1f,(age-.08f)/.29f);
            float travel=Mathf.Clamp01((age-.12f)/.66f);
            for (int i=0;i<_duelTrail.Length;i++)
            {
                var mark=_duelTrail[i];
                float f=(i+1f)/(_duelTrail.Length+1f);
                float weight=Mathf.Clamp01(1f-Mathf.Abs(f-travel)*6f);
                float size=(i==4 ? .031f : .017f)+.014f*weight;
                mark.transform.localScale=Vector3.one*size;
                mark.color=new Color(1f,.85f,.48f,Mathf.Clamp01((travel-f)*14f)*(.60f+.37f*weight));
            }
        }
    }
}
