using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        private void PreviewTrick(WeaponBalance.Profile p,Color color)
        {
            var type=p.Type;
            var dest=_cast.End;
            LineRenderer Line(int count,float size=.0037f,bool loop=false)
            {
                var l=Beam(_guides,_guideCount++,count,color,size);
                l.loop=loop;
                return l;
            }
            void Segment(Vector3 a,Vector3 b)
            {
                var line=Line(2);
                line.SetPosition(0,a);
                line.SetPosition(1,b);
            }
            void Circle(Vector3 at,float radius,float width=.0035f)
            {
                if (_guideCount>=_guides.Length) return;
                DrawRadius(Line(radius<.15f ? 18 : 40,width,true),at,radius);
            }
            bool side=_active.Lane.SideView;
            if (_routeCount>0)
            {
                for (int i=0;i<_routeCount;i++)
                {
                    var route=_routes[i];
                    var line=Line(route.Count,i==0 ? .0045f : .0027f);
                    for (int j=0;j<route.Count;j++) line.SetPosition(j,route.Points[j]);
                    for (int j=0;j<route.Bounces;j++) Circle(route.Points[route.Skips[j]],.031f);
                    if (p.radius>0f && !route.Water && (i==0 || _fineAim || _routeCount==2)) Circle(route.Last,p.radius);
                }
            }
            else if (_blocks>0)
            {
                for (int i=0;i<_blocks;i++)
                {
                    var center=_blockCenter[i];
                    var size=_blockSize[i]*.5f;
                    var outline=Line(4,.0042f,true);
                    for (int c=0;c<4;c++)
                    {
                        var local=Vector3.right*(c<2 ? -size.x : size.x)+
                            (c==0 || c==3 ? -1 : 1)*(side ? Vector3.up*size.y : Vector3.forward*size.z);
                        outline.SetPosition(c,center+_cast.Rotation*local);
                    }
                }
            }
            else if (type==WeaponType.Waygates)
            {
                Circle(dest,.091f);
                if (_gateEntry.HasValue)
                {
                    Circle(_cast.Other,.091f);
                    Segment(_cast.Other,dest);
                }
            }
            else if (type==WeaponType.ArcFence || type==WeaponType.Rewind)
            {
                Segment(dest,_cast.Other);
                Circle(_cast.Other,.06f);
                Circle(dest,.06f);
            }
            else if (type==WeaponType.Surf)
            {
                var a=_cast.Origin;
                Vector3 high=side ? Vector3.up*p.radius : Vector3.Cross(_cast.Heading,Vector3.up)*.22f;
                if (!side) { a-=high; dest-=high; high*=2; }
                Segment(a,a+high);
                Segment(a+high,dest+high);
                Segment(dest+high,dest);
                Segment(a,dest);
            }
            else if (type==WeaponType.Claws)
            {
                Segment(_cast.Origin,_cast.Other);
                Circle(_cast.Other,.041f);
            }
            else
            {
                if (p.radius>0f) Circle(dest,p.radius);
                if (type is WeaponType.GiantPaw or WeaponType.Sunbeam)
                    Segment(_cast.Origin,dest);
                if (type==WeaponType.GravityWell) Circle(dest,.32f,.0028f);
                if (type==WeaponType.NineLives) Circle(dest,.067f);
            }
            foreach (var h in _castHits)
            {
                if (_guideCount>=_guides.Length-1) break;
                var point=h.Unit.transform.position;
                Circle(point,.061f);
                if (type==WeaponType.GravityWell || type==WeaponType.RedDot) Segment(point,dest);
            }
        }
    }
}
