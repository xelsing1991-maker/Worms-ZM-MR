using System;
using UnityEngine;
using Random=UnityEngine.Random;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        private static readonly int[] CatsPage={ 88,84,85,86,89,87,6,0,9 };
        private readonly int[] _crew=new int[5];
        private int _slot;
        private int _captain => _crew[_slot];
        private CatCatalog.Cat Captain => CatCatalog.Data.assets[_captain];
        private bool _randomSquad;
        private CatAvatar2D _hero, _rival;
        private Transform _duel, _card, _logoTop, _logoBase;
        private TextMesh _catName, _catJob;
        private Sprite _teamFlag;

        private Sprite TeamFlag()
        {
            if(_teamFlag) return _teamFlag;
            const int size=96;
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,false);
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                float u=Mathf.Abs(x-47.5f);
                bool face=u*u+(y-49)*(y-49)*1.36f<1400;
                bool ears=y>58 && y<90 && u<35 && u>(y-54)*.82f;
                bool eyes=Mathf.Abs(u-15)<4 && y>45 && y<56;
                bool pointer=y>=4 && y<=25 && u<(y-3)*.65f;
                if(((face||ears)&&!eyes)||pointer) pixels[y*size+x]=Color.white;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
            return _teamFlag=Sprite.Create(texture,new Rect(0,0,size,size),Vector2.one*.5f,size);
        }

        private void LoadSquad()
        {
            var data=CatCatalog.Data;
            for(int i=0;i<5;i++)
            {
                string id=PlayerPrefs.GetString("Cats.Member"+i,data.assets[i].id);
                int index=Array.FindIndex(data.assets,a=>a.id==id);
                _crew[i]=index<0?i:index;
            }
            _randomSquad=PlayerPrefs.GetInt("Cats.Random",0)==1;
        }

        private void ChooseCat(int item,int step)
        {
            if(item==83){ _slot=0; EnterPage(CatsPage); return; }
            int pick=_captain;
            switch(item)
            {
                case 88: _slot=(_slot+step+5)%5; break;
                case 84: pick=(_captain+5*step+50)%50; break;
                case 85: pick=(_captain+step+50)%50; break;
                case 86: _randomSquad=!_randomSquad; break;
                case 87: pick=(_captain+Random.Range(1,50))%50; break;
            }
            if(item==89)
            {
                for(int i=0;i<5;i++) _crew[i]=pick/5*5+(pick+i)%5;
                _slot=0;
                _randomSquad=false;
            }
            if(item is 84 or 85 or 87)
            {
                int old=Array.IndexOf(_crew,pick);
                if(old>=0) _crew[old]=_captain;
                _crew[_slot]=pick;
                _randomSquad=false;
            }
            if(item!=88)
            {
                for(int i=0;i<5;i++) PlayerPrefs.SetString("Cats.Member"+i,CatCatalog.Data.assets[_crew[i]].id);
                PlayerPrefs.SetInt("Cats.Random",_randomSquad?1:0);
                PlayerPrefs.Save();
            }
            ShowMenu();
        }

        private int[] DeployCats(int count)
        {
            var result=new int[count];
            var deck=new int[50];
            for(int start=0;start<count;start+=50)
            {
                for(int i=0;i<50;i++)
                {
                    int r=Random.Range(0,i+1);
                    deck[i]=deck[r];
                    deck[r]=i;
                }
                if(start==0 && !_randomSquad && _mode!=Mode.Spectator)
                    for(int i=0;i<5;i++)
                    {
                        int seat=_playerTeam+i*teamCount;
                        if(seat>=Mathf.Min(count,50)) break;
                        int old=Array.IndexOf(deck,_crew[i]);
                        (deck[old],deck[seat])=(deck[seat],deck[old]);
                    }
                Array.Copy(deck,0,result,start,Mathf.Min(50,count-start));
            }
            return result;
        }

        private TextMesh DisplayType(Transform parent,string label,float y,float width,float scale,Color color,int order)
        {
            var t=new GameObject("Display").AddComponent<TextMesh>();
            t.transform.SetParent(parent,false);
            t.fontSize=110;
            t.characterSize=.005f;
            t.anchor=TextAnchor.MiddleCenter;
            t.alignment=TextAlignment.Center;
            t.fontStyle=FontStyle.Bold;
            t.GetComponent<Renderer>().sortingOrder=order;
            Put(t,label,0,y,width,scale,color);
            return t;
        }

        private void CreateHomeArt()
        {
            _homeArt=new GameObject("CATS ARMAGEDON").transform;
            _homeArt.SetParent(_menuSurface,false);
            Transform Node(string label)
            {
                var node=new GameObject(label).transform;
                node.SetParent(_homeArt,false);
                return node;
            }
            _duel=Node("Дуэль");
            // На заставке след полёта связывает оба острова под заголовком.
            for (int i=0;i<_duelTrail.Length;i++)
            {
                float t=(i+1f)/(_duelTrail.Length+1f);
                var star=MenuStamp(_duel,_spark,2,DuskHoney);
                star.transform.localPosition=new Vector3(Mathf.Lerp(-.15f,.158f,t),
                    .062f+.095f*4f*t*(1f-t),0f);
                _duelTrail[i]=star;
            }
            _card=Node("Боец");
            SpriteRenderer Piece(Transform root,int id,float x,float y,float width,int order,bool flip=false)
            {
                var art=new GameObject("Остров").AddComponent<SpriteRenderer>();
                art.sprite=IslandCatalog.Get(id).Sprite;
                art.sortingOrder=order;
                art.flipX=flip;
                art.transform.SetParent(root,false);
                art.transform.localScale=Vector3.one*(width/art.sprite.bounds.size.x);
                art.transform.localPosition=new Vector3(x,y,0);
                return art;
            }
            Piece(_duel,1076,-.295f,-.015f,.22f,0);
            Piece(_duel,1015,-.194f,-.192f,.407f,1);
            Piece(_duel,1083,-.338f,-.114f,.083f,4);
            Piece(_duel,1016,.20f,-.133f,.334f,1,true);
            Piece(_card,1015,0,-.17f,.52f,1);
            _hero=CatAvatar2D.Create(_homeArt,_captain);
            _rival=CatAvatar2D.Create(_duel,41);
            _rival.Preview(41,.192f,false,9,WeaponType.HeavyRocket);
            _rival.transform.localPosition=new Vector3(.20f,-.118f,-.004f);
            Color cream=DuskPaper, honey=DuskHoney;
            Color shadow=DuskInk;
            Transform Logo(string label,float y,float width,float size,Color color)
            {
                var word=new GameObject(label).transform;
                word.SetParent(_duel,false);
                word.localPosition=Vector3.up*y;
                DisplayType(word,label,-.016f,width,size,shadow,3);
                DisplayType(word,label,-.007f,width,size,new Color(.63f,.28f,.14f),4);
                DisplayType(word,label,0,width,size,color,5);
                return word;
            }
            _logoTop=Logo("CATS",.351f,.34f,2.7f,cream);
            _logoBase=Logo("ARMAGEDON",.242f,.655f,2.3f,honey);
            _catName=DisplayType(_card,"",.345f,.64f,1.8f,cream,6);
            _catJob=DisplayType(_card,"",.272f,.63f,.83f,honey,6);
        }

        private void ShowCats()
        {
            bool card=_menuPage==CatsPage;
            _duel.gameObject.SetActive(!card);
            _card.gameObject.SetActive(card);
            int index=card?_captain:_crew[0];
            _hero.transform.localPosition=card?new Vector3(0,-.125f,-.006f):new Vector3(-.185f,-.156f,-.006f);
            _hero.Preview(index,card?.319f:.225f,true,card?12:19);
            if(!card) return;
            var squad=CatCatalog.Data.categories[_captain/5];
            ColorUtility.TryParseHtmlString(squad.color,out var color);
            Put(_catName,Captain.name_ru,0,.332f,.64f,1.46f,Color.white);
            Put(_catJob,squad.name_ru+"   /   "+Captain.role_ru,0,.276f,.655f,.84f,color);
        }
    }
}
