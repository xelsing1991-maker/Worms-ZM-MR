using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    // Выборочная оценка при подготовке матча. Узлы — центры капсул, расстояния в метрах.
    internal static class ArenaQuality
    {
        private const int Mask = Physics.DefaultRaycastLayers;
        private const QueryTriggerInteraction Ignore = QueryTriggerInteraction.Ignore;
        private const float Radius = BattleFighter.BodyRadius;
        private static readonly Vector3 Half = Vector3.up * (BattleFighter.StandingHeight - Radius);

        internal static bool Passage(Vector3 a, Vector3 b, bool jump)
        {
            var previous = a;
            int steps = jump ? 10 : Mathf.CeilToInt(Vector3.Distance(a,b)/0.045f);
            for (int i=1; i<=steps; i++)
            {
                float t = (float)i/steps;
                var next = jump ? BattleFighter.JumpPoint(a,b,t) : Vector3.Lerp(a,b,t);
                if (!jump && i<steps)
                {
                    if (!Physics.Raycast(next,Vector3.down,out var hit,0.11f,Mask,Ignore) || hit.normal.y<0.72f)
                        return false;
                    next = hit.point + Vector3.up * BattleFighter.StandingHeight;
                }
                if (!jump && Mathf.Abs(next.y-previous.y)>0.06f) return false;
                var delta = next-previous;
                if (delta.sqrMagnitude>0.000001f && Physics.CapsuleCast(previous-Half,previous+Half,
                    Radius-0.003f,delta.normalized,delta.magnitude,Mask,Ignore)) return false;
                previous=next;
            }
            return true;
        }

        // Свободный коридор для дуги, без привязки к конкретному предмету и ветру.
        private static bool Arc(Vector3 a, Vector3 b)
        {
            var previous=a;
            for (int i=1; i<=8; i++)
            {
                float t=i/8f;
                var p=Vector3.Lerp(a,b,t)+Vector3.up*(1.24f*t*(1f-t));
                if (Physics.Linecast(previous,p,Mask,Ignore)) return false;
                previous=p;
            }
            return true;
        }

        private static bool Reject(string reason)
        {
            Debug.Log($"ROOM_BATTLE_QUALITY rejected={reason}");
            return false;
        }

        internal static bool Accept(List<BattleLane> lanes,
            IReadOnlyList<(BattleLane Lane,float Offset,float Lateral)> starts, int teams, ArenaCover cover)
        {
            if (starts == null || !ArenaDeployment.Ready(starts,teams)) return Reject("spawn");
            float area=0;
            foreach (var lane in lanes)
            {
                if (lane.Relief != null && !lane.Relief.MeshMatches()) return Reject("mesh");
                area+=lane.PlayableArea;
            }
            var points=new List<Vector3>(320);
            float min=float.MaxValue, max=float.MinValue;
            var sums=new float[teams];
            foreach (var s in starts)
            {
                if (!lanes.Contains(s.Lane)) return Reject("bounds");
                var p=s.Lane.StandingPoint(s.Offset,s.Lateral);
                sums[points.Count%teams]+=p.y;
                points.Add(p);
            }
            int n=starts.Count;
            cover.SampleTops(points);
            bool sideView=lanes[0].SideView;
            var sideHits=sideView ? new RaycastHit[48] : null;
            float leftPeak=0f,rightPeak=0f,saddle=float.PositiveInfinity;
            float pitch=sideView ? 0.052f : Mathf.Max(0.105f,Mathf.Sqrt(area/420f));
            var bands=new HashSet<int>();
            int shaped=0, flat=0, incline=0, rounded=0, broken=0, blocked=0;
            var zones=new HashSet<Vector3Int>[4];
            for (int i=0;i<zones.Length;i++) zones[i]=new HashSet<Vector3Int>();
            foreach (var lane in lanes)
            {
                int cols=Mathf.Clamp(Mathf.CeilToInt((lane.MaxDistance-lane.MinDistance)/pitch),1,48);
                if (lane.SideView) cols=Mathf.CeilToInt(lane.Length/pitch);
                var skyline=lane.SideView ? new float[cols] : null;
                int rows=Mathf.Clamp(Mathf.CeilToInt((lane.MaxSide-lane.MinSide)/pitch),1,48);
                for (int x=0;x<cols && points.Count<640;x++)
                for (int z=0;z<rows && points.Count<640;z++)
                {
                    float u=Mathf.Lerp(lane.MinDistance,lane.MaxDistance,(x+0.5f)/cols);
                    float v=Mathf.Lerp(lane.MinSide,lane.MaxSide,(z+0.5f)/rows);
                    var p=lane.StandingPoint(u,v);
                    if (!lane.ContainsSurfacePoint(p)) continue;
                    if (lane.SideView)
                    {
                        var floor=lane.SurfacePoint(u,v,BattleFighter.StandingHeight);
                        skyline[x]=p.y-floor.y;
                        int first=points.Count;
                        if (p.y-floor.y>BattleFighter.BodyHeight && ArenaDeployment.CanStand(floor,lane))
                            points.Add(floor);
                        // Между верхней кромкой и основанием могут быть отдельные проходы.
                        int hits=Physics.RaycastNonAlloc(lane.SurfacePoint(u,v,BattleLane.SideCeiling),
                            -lane.Normal,sideHits,BattleLane.SideCeiling,1<<10,Ignore);
                        for (int h=0;h<hits;h++)
                        {
                            var hit=sideHits[h];
                            if (hit.normal.y<0.72f) continue;
                            var middle=hit.point+lane.Normal*BattleFighter.StandingHeight;
                            if (p.y-middle.y<BattleFighter.BodyHeight) continue;
                            bool duplicate=false;
                            for (int k=first;k<points.Count;k++)
                                if (Mathf.Abs(points[k].y-middle.y)<BattleFighter.BodyHeight) { duplicate=true; break; }
                            if (!duplicate && ArenaDeployment.CanStand(middle,lane)) points.Add(middle);
                        }
                    }
                    if (lane.Relief!=null && lane.Relief.LowerRoute(u,v,out var lower) && p.y-lower.y>BattleFighter.BodyHeight)
                        points.Add(lower);
                    if (!ArenaDeployment.CanStand(p,lane)) { blocked++; continue; }
                    points.Add(p);
                }
                if (skyline!=null)
                {
                    // Среднее по ширине бойца игнорирует узкие швы между спрайтами.
                    float bestDepth=-1f;
                    var smooth=new float[cols];
                    for (int i=1;i<cols-1;i++)
                        smooth[i]=(skyline[i-1]+skyline[i]+skyline[i+1])/3f;
                    float left=0f;
                    for (int i=5;i<cols-5;i++)
                    {
                        left=Mathf.Max(left,smooth[i-4]);
                        float right=0f;
                        for (int j=i+4;j<cols-1;j++) right=Mathf.Max(right,smooth[j]);
                        float depth=Mathf.Min(left,right)-smooth[i];
                        if (depth<=bestDepth) continue;
                        bestDepth=depth;
                        leftPeak=left; rightPeak=right; saddle=smooth[i];
                    }
                    Debug.Log($"ROOM_BATTLE_SKYLINE peaks={leftPeak:F2}/{rightPeak:F2} valley={saddle:F2} depth={bestDepth:F2}");
                    if (bestDepth<BattleFighter.BodyHeight || Mathf.Max(leftPeak,rightPeak)<0.40f)
                        return Reject("flat");
                }
            }
            if (points.Count==n) return Reject("empty");
            int count=points.Count;
            var origin=lanes[0].transform;
            var frame=Quaternion.Inverse(origin.rotation);
            var connected=new bool[count];
            var owners=new int[count];
            var paths=new int[count];
            var queue=new Queue<int>();
            for (int i=0;i<n;i++) { connected[i]=true; owners[i]=1<<(i%teams); queue.Enqueue(i); }
            int reached=0;
            float reach=sideView ? BattleFighter.SideJumpReach : BattleFighter.JumpReach;
            float jumpRise=sideView ? BattleFighter.SideJumpRise : .18f;
            float span=Mathf.Max(reach,pitch*1.48f);
            while (queue.Count>0)
            {
                int from=queue.Dequeue();
                var a=points[from];
                for (int j=n;j<count;j++)
                {
                    if ((owners[j] & owners[from]) == owners[from]) continue;
                    var b=points[j];
                    var d=b-a;
                    float dist=d.x*d.x+d.z*d.z;
                    if (dist>span*span) continue;
                    if (!(Mathf.Abs(d.y)<=Mathf.Max(0.06f,(sideView ? 0.78f : 0.38f)*Mathf.Sqrt(dist)) && Passage(a,b,false)) &&
                        !(dist<=reach*reach && d.y<=jumpRise && d.y>=-(sideView ? BattleFighter.MaxJumpDrop : .29f) && Passage(a,b,true))) continue;
                    var direction = frame*d;
                    int sector = Mathf.Abs(direction.x)>Mathf.Abs(direction.z) ?
                        (direction.x>0 ? 1 : 2) : (direction.z>0 ? 4 : 8);
                    paths[from]|=sector;
                    paths[j]|=sector==1 ? 2 : sector==2 ? 1 : sector==4 ? 8 : 4;
                    owners[j]|=owners[from];
                    if (!connected[j]) reached++;
                    connected[j]=true;
                    queue.Enqueue(j);
                }
            }
            float access=(float)reached/(count-n);
            if (access<0.8f) { Debug.Log($"ROOM_BATTLE_QUALITY access={access:P0}"); return false; }
            int branches=0;
            var sheltered=new HashSet<Vector3Int>();
            var protectedStarts=new float[teams];
            var highGround=new List<Vector3>();

            for (int i=0;i<count;i++)
            {
                if (!connected[i]) continue;
                var p=points[i];
                min=Mathf.Min(min,p.y); max=Mathf.Max(max,p.y);
                var local=frame*(p-origin.position);
                bands.Add(Mathf.RoundToInt(local.y/0.078f));
                var zone=Vector3Int.FloorToInt(local/0.32f);
                int coverSides=0, open=0;
                bool edge=false, bend=false;
                float variation=0;
                for (int axis=0;axis<(lanes[0].SideView ? 1 : 2);axis++)
                {
                    var dir=axis==0 ? origin.forward : origin.right;
                    float sum=0;
                    for (int sign=-1;sign<=1;sign+=2)
                    {
                        var ray=dir*sign;
                        if (Physics.Raycast(p,ray,out var wall,0.48f,Mask,Ignore))
                        { if (wall.distance<0.24f) coverSides++; }
                        else open++;
                        if (!Physics.Raycast(p+ray*0.115f+Vector3.up*0.06f,Vector3.down,out var h,0.24f,Mask,Ignore))
                        { edge=true; continue; }
                        float rise=0.06f+BattleFighter.StandingHeight-h.distance;
                        sum+=rise;
                        variation=Mathf.Max(variation,Mathf.Abs(rise));
                    }
                    if (Mathf.Abs(sum)>0.012f) bend=true;
                }
                if ((paths[i] & (paths[i]-1))!=0) branches++;
                if (i<n && coverSides>0) protectedStarts[i%teams]++;
                if (open>0) highGround.Add(p);
                if (coverSides>=2 || Physics.Raycast(p,Vector3.up,0.27f,Mask,Ignore)) sheltered.Add(zone);
                if (open>0) zones[0].Add(zone);
                if (coverSides>0) zones[1].Add(zone);
                if (edge) zones[2].Add(zone);
                if (variation<0.006f) flat++;
                else if (variation<0.046f) incline++;
                if (bend && variation<0.046f) rounded++;
                if (edge || variation>=0.046f) broken++;
                if (variation>=0.006f || edge) shaped++;
            }
            int direct=0, arcs=0, exposed=0;
            float nearest=float.MaxValue;
            for (int i=0;i<n;i++)
            {
                bool seen=false;
                for (int j=0;j<count;j++)
                {
                    if ((owners[j] & ~(1<<(i%teams)))==0) continue;
                    var a=points[j]; var b=points[i];
                    float distance=Vector3.Distance(a,b);
                    if (j<n) nearest=Mathf.Min(nearest,distance);
                    if (distance<0.28f && j>=n) continue;
                    bool clear=!Physics.Linecast(a,b,Mask,Ignore);
                    if (clear) direct++;
                    bool arc=arcs<2 || !seen ? Arc(a,b) : false;
                    if (arc) arcs++;
                    if (clear || arc) seen=true;
                    if (seen && arcs>=2 && direct>=2 && j>=n) break;
                }
                if (seen) exposed++;
            }
            if (exposed<n) return Reject("isolated");
            foreach (var p in highGround)
                if (p.y>min+(max-min)*0.66f && p.y-min>0.07f)
                    zones[3].Add(Vector3Int.FloorToInt(frame*(p-origin.position)/0.32f));
            int forms=(flat>0?1:0)+(incline>0?1:0)+(rounded>0?1:0)+(broken>0?1:0);
            float relief=(float)shaped/(reached+n);
            float art=6*Mathf.Min(Mathf.Clamp01((max-min)/0.156f),bands.Count/3f)+forms*1.5f+7*Mathf.Clamp01(relief/0.6f)
                +3*Mathf.Min(2,cover.Landmarks);
            float movement=20*access+5*Mathf.Clamp01((float)branches/(reached+n)*3);
            float tactics=2*Mathf.Min(2,zones[0].Count)+Mathf.Min(3,zones[1].Count)+1.5f*Mathf.Min(2,sheltered.Count)
                +Mathf.Min(2,zones[2].Count)+2*Mathf.Min(2,zones[3].Count)+Mathf.Min(2,direct)+Mathf.Min(2,arcs);
            float gap=(Mathf.Max(sums)-Mathf.Min(sums))*teams/n;
            float disparity=(Mathf.Max(protectedStarts)-Mathf.Min(protectedStarts))*teams/n;
            float balance=6*(1-Mathf.Clamp01(gap/Mathf.Max(0.16f,max-min)))+3*(1-disparity)
                +6*Mathf.Clamp01(nearest/0.32f);
            float geometry=10+5f*(count-n)/(count-n+blocked);
            float score=art+movement+tactics+balance+geometry;
            Debug.Log($"ROOM_BATTLE_QUALITY score={score:F2} art={art:F1} movement={movement:F1} tactics={tactics:F1} balance={balance:F1} geometry={geometry:F1} access={access:P0} relief={relief:P0} bands={bands.Count} landmarks={cover.Landmarks} forms={forms} open={zones[0].Count} cover={zones[1].Count} drops={zones[2].Count} high={zones[3].Count} sheltered={sheltered.Count}");
            return score>=85f;
        }
    }
}
