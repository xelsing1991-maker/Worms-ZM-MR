using System.Collections.Generic;
using UnityEngine;

namespace RoomBattle
{
    internal sealed partial class ArenaCover
    {
        // От края к краю: подход, основной силуэт, седловина, вторая высота, спуск.
        private static readonly int[][] Districts = {
            new[] { 0,4,6,7,5 }, new[] { 7,1,11,23,17 }, new[] { 17,21,6,37,7 },
            new[] { 11,2,12,3,17 }, new[] { 7,19,11,26,17 }, new[] { 4,5,7,0,17 },
            new[] { 10,14,13,35,16 }, new[] { 0,27,6,24,5 }, new[] { 17,25,10,38,39 },
            new[] { 7,9,20,30,17 }
        };

        // Центр главной вершины, ширина её подножия, относительная высота второго гребня.
        private static readonly (float Peak,float Foot,float Ridge)[] Profiles = {
            (0.36f,0.31f,0.64f), (0.24f,0.25f,0.88f), (0.31f,0.28f,0.96f),
            (0.41f,0.23f,0.62f), (0.44f,0.32f,0.46f), (0.28f,0.36f,0.41f),
            (0.35f,0.29f,0.83f), (0.25f,0.26f,0.93f), (0.39f,0.25f,0.72f),
            (0.32f,0.28f,0.78f)
        };

        // Контуры из альфа-канала исходных спрайтов после Crop.
        // Тройки: колонка (из 24), нижняя граница и высота (из 48). Проёмы остаются пустыми.
        private static readonly Dictionary<int,byte[]> Bands = new()
        {
            [0] = new byte[] { 0,0,17, 1,0,21, 2,0,22, 3,0,24, 4,0,25, 5,0,24, 6,0,25, 7,0,26, 8,0,28, 9,0,29, 10,0,28, 11,0,27, 12,0,27, 13,0,29, 14,0,32, 15,0,34, 16,0,42, 17,0,44, 18,0,47, 19,0,48, 20,0,47, 21,0,48, 22,0,11, 22,14,33, 23,27,18 }, // 01_terrain_ascending_slope
            [1] = new byte[] { 0,27,6, 1,1,6, 1,11,3, 1,21,15, 2,1,35, 3,1,37, 4,1,37, 5,1,37, 6,1,37, 7,1,37, 8,1,36, 9,0,37, 10,0,7, 10,17,22, 11,1,4, 11,19,21, 12,1,2, 12,21,19, 13,1,2, 13,23,17, 14,1,2, 14,24,17, 15,1,4, 15,23,22, 16,1,6, 16,22,23, 17,1,9, 17,20,26, 18,1,45, 19,1,46, 20,1,47, 21,1,8, 21,24,23, 22,1,4, 22,31,16, 23,38,6 }, // 02_terrain_cave_arch
            [2] = new byte[] { 0,32,7, 1,28,13, 2,24,19, 3,23,20, 4,20,23, 5,18,26, 6,17,28, 7,16,29, 8,11,34, 9,8,39, 10,7,41, 11,3,44, 12,0,47, 13,1,46, 14,4,42, 15,10,35, 16,13,31, 17,15,30, 18,17,28, 19,20,24, 20,24,20, 21,25,18, 22,29,13, 23,34,7 }, // 03_terrain_floating_island
            [3] = new byte[] { 0,13,8, 1,9,20, 2,5,27, 3,0,33, 4,0,34, 5,0,38, 6,0,39, 7,0,40, 8,0,41, 9,0,43, 10,0,45, 11,0,16, 11,23,22, 12,0,14, 12,26,19, 13,0,13, 13,27,18, 14,0,12, 14,30,16, 15,0,13, 15,33,14, 16,0,13, 16,34,13, 17,0,12, 17,35,12, 18,0,11, 18,36,11, 19,0,11, 19,36,11, 20,0,10, 20,35,12, 21,0,10, 21,35,11, 22,0,9, 22,39,6, 23,0,7 }, // 04_terrain_overhang
            [4] = new byte[] { 0,0,6, 0,17,5, 1,0,24, 2,0,26, 3,0,26, 4,0,27, 5,0,26, 6,0,27, 7,0,26, 8,0,25, 9,0,26, 10,0,28, 10,38,3, 11,0,44, 12,0,45, 13,0,45, 14,0,46, 15,0,46, 16,0,47, 17,0,45, 18,0,46, 19,0,48, 20,0,47, 21,0,48, 22,0,13, 22,16,31, 23,1,2, 23,36,9 }, // 05_terrain_two_level_cliff
            [5] = new byte[] { 0,0,7, 0,38,6, 1,0,12, 1,28,18, 2,0,47, 3,0,47, 4,0,47, 5,0,47, 6,0,47, 7,0,47, 8,0,47, 9,0,47, 10,0,46, 11,0,25, 11,36,9, 12,0,23, 13,0,21, 14,0,19, 15,0,19, 16,0,19, 17,0,17, 18,0,16, 19,0,16, 20,0,15, 21,0,13, 22,0,12, 23,0,5 }, // 06_terrain_descending_slope
            [6] = new byte[] { 0,0,20, 0,30,14, 1,0,46, 2,0,47, 3,0,46, 4,0,46, 5,0,42, 6,0,36, 7,0,26, 8,0,22, 9,0,20, 10,0,19, 11,0,19, 12,0,19, 13,0,19, 14,0,20, 15,0,23, 16,0,27, 17,0,37, 18,0,45, 19,0,46, 20,0,46, 21,0,46, 22,0,45, 23,0,16, 23,33,10 }, // 07_terrain_valley
            [7] = new byte[] { 0,0,13, 1,0,19, 2,0,21, 3,0,22, 4,0,23, 5,0,25, 6,0,23, 7,0,24, 8,0,28, 9,0,34, 10,0,38, 11,0,39, 12,0,41, 13,0,45, 14,0,47, 15,0,47, 16,0,46, 17,0,45, 18,0,45, 19,0,39, 20,0,34, 21,0,31, 22,0,25, 23,0,21 }, // 08_terrain_grassy_hill
            [9] = new byte[] { 0,7,4, 1,5,7, 2,3,11, 3,1,13, 4,0,16, 5,0,15, 5,32,6, 6,0,16, 6,34,6, 7,0,16, 7,26,4, 7,35,7, 8,0,16, 8,23,12, 8,36,6, 9,0,17, 9,26,17, 10,0,19, 10,28,14, 11,0,21, 11,31,11, 12,0,21, 12,33,8, 13,0,21, 13,32,13, 14,0,19, 14,31,16, 15,0,48, 16,0,33, 16,36,12, 17,0,29, 17,35,13, 18,0,23, 18,35,7, 18,45,3, 19,0,15, 19,35,7, 20,1,14, 20,34,6, 21,3,11, 21,33,5, 22,5,7, 23,7,4 }, // 10_terrain_palm_island
            [10] = new byte[] { 0,1,12, 0,35,13, 1,0,48, 2,0,48, 3,1,12, 3,21,27, 4,1,29, 4,34,14, 5,1,20, 5,34,14, 6,1,23, 6,34,14, 7,1,12, 7,16,16, 7,34,14, 8,1,12, 8,24,24, 9,1,12, 9,27,21, 10,1,12, 10,19,29, 11,1,27, 11,34,14, 12,1,19, 12,34,14, 13,1,25, 13,34,14, 14,1,12, 14,18,30, 15,1,12, 15,26,22, 16,1,12, 16,24,24, 17,1,12, 17,15,18, 17,34,14, 18,1,22, 18,34,13, 19,1,22, 19,34,13, 20,1,12, 20,15,18, 20,34,14, 21,0,48, 22,0,48, 23,1,12, 23,35,13 }, // 11_structure_metal_beam
            [11] = new byte[] { 0,32,15, 1,1,46, 2,0,47, 3,1,46, 4,13,34, 5,18,29, 6,24,23, 7,30,17, 8,31,16, 9,31,16, 10,31,16, 11,31,16, 12,31,16, 13,31,16, 14,31,16, 15,31,16, 16,30,17, 17,24,23, 18,18,29, 19,13,34, 20,1,47, 21,0,48, 22,1,46, 23,32,15 }, // 12_structure_wood_platform
            [12] = new byte[] { 0,6,11, 0,35,5, 1,5,42, 2,5,42, 3,5,13, 3,31,9, 4,7,9, 4,29,5, 5,5,28, 6,3,9, 6,24,5, 7,2,9, 7,23,4, 8,2,25, 9,1,8, 9,21,4, 10,0,8, 10,20,5, 11,0,8, 11,20,5, 12,0,26, 13,1,8, 13,20,5, 14,1,8, 14,21,4, 15,2,26, 16,3,9, 16,23,5, 17,4,9, 17,24,5, 18,6,9, 18,19,14, 19,7,10, 19,27,7, 20,5,14, 20,31,9, 21,5,42, 22,5,42, 23,6,11, 23,35,5 }, // 13_structure_rope_bridge
            [13] = new byte[] { 0,1,15, 1,0,25, 2,0,27, 3,0,28, 4,6,4, 4,14,14, 5,15,14, 6,16,13, 7,16,12, 8,16,12, 9,16,12, 10,16,12, 11,16,12, 12,16,12, 13,15,15, 14,16,25, 15,16,29, 16,17,29, 17,21,26, 18,34,14, 19,35,12, 20,35,12, 21,35,12, 22,35,12, 23,35,12 }, // 14_structure_industrial_pipe
            [14] = new byte[] { 0,0,5, 0,33,3, 0,44,4, 1,0,48, 2,0,5, 2,8,10, 2,21,27, 3,0,48, 4,0,48, 5,0,4, 5,30,11, 5,43,5, 6,33,7, 6,43,5, 7,33,9, 7,43,5, 8,33,4, 8,39,9, 9,33,4, 9,41,7, 10,33,4, 10,39,9, 11,33,9, 11,43,5, 12,33,6, 12,43,5, 13,33,8, 13,43,5, 14,33,4, 14,38,10, 15,33,4, 15,41,7, 16,33,4, 16,39,9, 17,33,9, 17,43,5, 18,0,4, 18,31,9, 18,43,5, 19,0,48, 20,0,48, 21,0,5, 21,8,9, 21,22,26, 22,0,48, 23,0,5, 23,33,3, 23,44,4 }, // 15_structure_truss_arch
            [16] = new byte[] { 0,0,24, 1,0,25, 2,0,26, 3,0,26, 4,0,26, 5,0,26, 6,0,47, 7,0,48, 8,0,48, 9,0,48, 10,0,48, 11,0,48, 12,1,47, 13,0,48, 14,0,48, 15,0,48, 16,0,48, 17,0,48, 18,0,48, 19,0,27, 20,0,26, 21,0,26, 22,0,26, 23,0,25 }, // 17_prop_wooden_crates
            [17] = new byte[] { 0,2,4, 1,1,11, 2,1,13, 3,1,15, 4,1,18, 5,1,28, 6,1,32, 7,2,34, 8,2,36, 9,2,38, 10,1,42, 11,0,45, 12,0,47, 13,0,48, 14,0,48, 15,0,47, 16,0,46, 17,0,42, 18,1,36, 19,1,21, 20,1,22, 21,1,17, 22,2,11, 22,16,2, 23,2,4 }, // 18_prop_boulder_cluster
            [19] = new byte[] { 0,1,2, 1,1,5, 2,1,9, 3,1,10, 4,1,13, 5,1,11, 6,1,13, 7,0,15, 8,0,17, 9,0,17, 10,0,29, 10,32,6, 11,0,44, 12,0,46, 13,0,48, 14,0,47, 15,0,45, 16,0,39, 16,41,3, 17,0,24, 17,33,5, 18,0,16, 19,1,15, 20,1,12, 21,1,9, 22,1,7, 23,1,3 }, // 20_prop_lighthouse
            [20] = new byte[] { 0,1,7, 1,0,11, 2,0,13, 3,0,14, 4,0,30, 5,0,32, 6,1,33, 7,1,34, 8,0,34, 9,0,34, 10,1,5, 10,16,19, 11,20,17, 12,21,18, 13,0,2, 13,21,17, 14,0,5, 14,20,21, 15,0,6, 15,17,24, 16,0,39, 17,0,47, 18,0,34, 18,40,7, 19,0,33, 19,41,4, 20,0,31, 20,43,2, 21,0,29, 22,0,11, 22,21,5, 23,0,8 }, // 21_grassy_flag_arch
            [21] = new byte[] { 0,0,8, 1,0,11, 2,0,18, 3,0,24, 4,0,26, 5,0,29, 6,0,32, 7,0,28, 8,0,21, 9,0,21, 10,0,18, 11,0,20, 12,0,22, 13,0,23, 14,0,35, 15,0,37, 16,0,40, 17,0,42, 18,0,45, 19,0,16, 19,25,22, 20,0,18, 20,29,19, 21,0,18, 21,34,14, 22,0,10, 22,34,14, 23,0,6, 23,32,13 }, // 22_ice_cliff
            [23] = new byte[] { 0,1,4, 1,0,11, 2,0,15, 3,0,30, 4,0,30, 5,0,31, 6,0,11, 6,17,16, 7,0,7, 7,20,15, 8,0,6, 8,24,14, 9,0,6, 9,26,12, 10,0,6, 10,26,11, 11,0,7, 11,24,13, 12,0,12, 12,21,17, 13,0,40, 14,0,40, 15,0,38, 16,0,48, 17,0,31, 17,33,11, 18,0,30, 18,36,8, 19,0,30, 20,1,32, 21,1,18, 21,24,3, 21,29,4, 22,1,18, 23,3,7 }, // 24_desert_arch
            [24] = new byte[] { 0,0,6, 1,0,15, 2,0,16, 3,0,28, 4,0,31, 5,0,31, 6,0,28, 6,29,3, 7,0,32, 8,11,21, 9,14,34, 10,15,33, 11,15,32, 12,15,13, 12,31,14, 13,15,13, 13,32,10, 14,15,13, 15,13,16, 16,0,31, 16,38,6, 17,0,41, 18,0,41, 19,0,32, 19,38,6, 20,0,32, 21,0,30, 22,0,12, 22,19,6, 23,0,8 }, // 25_industrial_bunker
            [25] = new byte[] { 0,0,10, 1,0,12, 2,0,12, 3,0,14, 3,16,13, 4,0,31, 5,0,32, 6,0,34, 7,0,36, 8,0,36, 9,0,36, 10,0,35, 11,0,34, 12,0,33, 13,0,33, 14,0,31, 15,0,30, 16,0,33, 17,0,38, 18,0,44, 19,0,48, 20,0,17, 20,26,22, 21,0,16, 21,42,5, 22,0,17, 23,0,8 }, // 26_crashed_plane
            [26] = new byte[] { 0,0,4, 1,0,7, 1,21,3, 2,0,9, 2,18,7, 3,0,26, 4,0,26, 5,0,27, 6,0,27, 6,39,2, 7,0,24, 7,34,6, 8,0,23, 8,24,2, 8,27,10, 9,0,21, 9,22,11, 10,0,20, 10,21,8, 11,0,25, 12,0,28, 13,0,18, 13,23,22, 14,0,15, 14,30,3, 14,41,6, 15,0,16, 15,31,13, 16,0,15, 16,31,13, 17,0,15, 17,29,14, 18,0,19, 18,28,14, 19,0,20, 19,28,13, 20,0,19, 20,28,3, 20,33,8, 21,0,19, 21,33,4, 21,39,2, 22,0,5, 22,12,5, 23,0,3, 23,14,2 }, // 27_pirate_shipwreck
            [27] = new byte[] { 0,0,3, 0,7,2, 1,0,21, 2,0,24, 2,36,9, 3,0,46, 4,0,47, 5,0,48, 6,0,45, 7,0,48, 8,0,47, 9,0,46, 10,0,29, 10,36,9, 11,0,31, 12,0,33, 13,0,33, 14,0,36, 15,0,41, 16,0,15, 16,27,14, 17,0,14, 17,29,13, 18,0,43, 19,0,42, 20,0,40, 21,0,10, 21,25,6, 22,0,9, 23,0,4 }, // 28_castle_ruins
            [30] = new byte[] { 0,0,4, 1,0,6, 2,0,13, 3,0,14, 4,0,14, 4,22,2, 5,0,13, 5,17,9, 6,0,12, 6,15,12, 6,39,6, 7,0,10, 7,18,10, 7,37,10, 8,0,18, 8,19,11, 8,34,14, 9,0,43, 10,0,38, 11,0,39, 12,0,41, 13,0,39, 14,0,39, 15,0,41, 16,0,23, 16,25,5, 16,33,10, 17,0,11, 17,34,11, 18,0,13, 18,35,6, 19,0,8, 19,9,3, 20,0,8, 20,9,3, 21,0,14, 22,0,13, 23,1,2, 23,4,8 }, // 31_windmill
            [35] = new byte[] { 0,0,8, 1,0,25, 2,0,26, 3,0,32, 4,0,36, 5,1,2, 5,11,28, 6,15,10, 6,29,13, 7,18,26, 8,18,7, 8,27,10, 8,39,6, 9,18,13, 9,34,12, 10,18,8, 10,40,7, 11,18,30, 12,18,8, 12,41,7, 13,18,13, 13,35,13, 14,18,7, 14,28,9, 14,41,6, 15,18,28, 16,18,10, 16,29,16, 17,17,15, 17,37,7, 18,13,29, 19,1,38, 20,1,35, 21,1,31, 22,1,25, 23,1,8 }, // 36_red_steel_bridge
            [37] = new byte[] { 0,0,7, 1,0,9, 1,14,4, 2,0,11, 2,12,14, 3,0,34, 4,0,43, 5,0,47, 6,0,34, 7,0,33, 8,0,35, 9,0,26, 10,0,35, 11,0,37, 12,0,41, 13,0,42, 14,0,41, 15,0,42, 16,0,41, 17,0,38, 18,0,33, 19,0,33, 20,0,31, 21,0,26, 22,0,18, 23,0,9 }, // 38_snowy_pine_rocks
            [38] = new byte[] { 0,6,5, 1,5,10, 1,24,2, 2,5,30, 3,3,34, 4,2,37, 5,2,37, 6,2,37, 7,2,41, 8,2,42, 9,2,43, 10,2,43, 11,4,41, 12,1,45, 13,1,45, 14,0,46, 15,0,47, 16,0,47, 17,2,46, 18,2,46, 19,1,45, 20,2,18, 20,25,18, 21,3,16, 22,3,9, 23,3,6 }, // 39_toxic_pipe
            [39] = new byte[] { 0,0,5, 1,0,11, 2,0,13, 3,0,13, 4,0,18, 5,0,25, 6,0,29, 7,0,31, 8,0,33, 9,0,33, 10,0,33, 11,0,33, 11,40,6, 12,0,47, 13,0,46, 14,0,31, 14,32,14, 15,0,27, 15,32,11, 16,0,29, 16,34,6, 17,0,29, 18,0,23, 19,0,20, 19,21,2, 20,0,23, 21,0,19, 22,0,8, 23,0,5 }, // 40_space_habitat
        };

        private static readonly Dictionary<int,Rect[]> Contours = new();
        private static Rect[] Contour(int id)
        {
            if (Contours.TryGetValue(id,out var cached)) return cached;
            var data=Bands[id];
            var boxes=new List<Rect>();
            for (int i=0;i<data.Length;i+=3)
            {
                var rect=new Rect(data[i]/24f-0.5f,data[i+1]/48f-0.5f,1f/24f,data[i+2]/48f);
                int last=boxes.Count-1;
                if (last>=0 && boxes[last].y==rect.y && boxes[last].height==rect.height &&
                    Mathf.Abs(boxes[last].xMax-rect.x)<0.0001f)
                {
                    rect.xMin=boxes[last].xMin;
                    boxes[last]=rect;
                }
                else boxes.Add(rect);
            }
            return Contours[id]=boxes.ToArray();
        }

        internal bool ComposeSide(List<BattleLane> lanes,int level,bool fallback,bool raised=true,bool terraces=false,bool upper=false,bool skyline=false)
        {
            if (lanes.Count!=1) return false;
            var lane=lanes[0];
            bool islands = level >= IslandCatalog.FirstMap;
            var theme = islands ? IslandCatalog.District(level-IslandCatalog.FirstMap,fallback) : Districts[level];
            // Песчаные карты используют одну ширину проходов, но противоположные подходы.
            var profile=Profiles[level==15 ? 1 : level%Profiles.Length];
            bool flip=!fallback && Random.value<0.5f;
            if (level==15) flip=!flip;
            float peak=profile.Peak+(fallback ? 0f : Random.Range(-0.027f,0.027f));
            float foot=profile.Foot;
            float west=peak-foot*0.5f, east=peak+foot*0.5f;
            float ridge=Mathf.Max(east+0.205f,0.74f);
            float shoulder=Mathf.Min(0.89f,ridge+0.113f);
            float basin=ridge-0.108f;
            float lift=islands ? (fallback ? 0.68f : Random.Range(0.72f,0.87f)) : fallback ? 0.73f : Random.Range(0.94f,1.08f);
            // Для резервных схем сохраняем прежний профиль склонов и порядок выборки.
            raised &= !fallback;
            if (raised) lift*=islands ? 1.44f : 1.30f;
            int beam=islands ? theme[7] : level is 6 or 8 ? 10 : 11;
            int order=-20;
            float summit=0f;
            if (islands && skyline && level>=IslandCatalog.FirstSky)
            {
                // Каждый пролёт доступен обычной дугой. Под навесами остаётся нижний путь.
                // Стартовые точки, сцепление с поверхностью и качество проверяются как на земле.
                int style=(level-IslandCatalog.FirstMap)%4;
                lift=1f;
                float scale=Mathf.Clamp(lane.Length/5.15f,.88f,1f);
                float rise=Random.Range(.167f,.184f)*scale;
                float crownHeight=.148f+rise*4f;
                float w=style==1 ? .085f : .103f;
                bool Shelf(int art,float u,float span,float height,float tilt=0f) =>
                    Seat(art,u-span*.5f,u+span*.5f,.142f,tilt,tilt==0f,height);
                // Три участка суши с двумя узкими разрывами и длинным прострелом низины.
                if (!Shelf(theme[0],.156f,.312f,.154f) ||
                    !Shelf(theme[2],.500f,.348f,.125f) ||
                    !Shelf(theme[4],.844f,.312f,.154f)) return false;
                for (int wing=0;wing<2;wing++)
                {
                    bool right=wing==1;
                    float Along(float u)=>right ? 1f-u : u;
                    float bias=right ? -.008f : .008f;
                    if (!Shelf(theme[5+wing],Along(.127f+bias),.127f,.148f+rise) ||
                        !Shelf(theme[1+wing],Along(.24f+bias),.088f,.148f+rise*2f,right ? -3f : 3f) ||
                        !Shelf(theme[3+wing],Along(.328f+bias),.080f,.148f+rise*3f) ||
                        !Shelf(theme[wing],Along(.429f+bias),w,crownHeight)) return false;
                    if (style==2 && !right) continue;
                    float start=.322f+bias;
                    int count=style==3 ? 4 : right && style==0 ? 2 : 3;
                    for (int i=0;i<count;i++)
                    {
                        float at=Along(start-i*.086f);
                        bool crest=i+1==count;
                        float width=crest ? style==1 ? .127f : .105f : .076f;
                        if (!Shelf(theme[(i+wing+2)%7],at,width,crownHeight+(i+1)*rise,
                            !crest && i==1 ? right ? 3f : -3f : 0f)) return false;
                    }
                }
                if (style==2)
                {
                    // Полка над левой лестницей ведёт к консоли, которая прикрывает центр.
                    if (!Shelf(theme[5],.328f,.077f,crownHeight+rise) ||
                        !Shelf(theme[3],.237f,.086f,crownHeight+2f*rise) ||
                        !Shelf(theme[0],.145f,.095f,crownHeight+3f*rise) ||
                        !Shelf(theme[0],.345f,.081f,crownHeight+3f*rise) ||
                        !Shelf(theme[4],.655f,.081f,crownHeight+3f*rise) ||
                        !Shelf(beam,.50f,.225f,crownHeight+3f*rise)) return false;
                }
                lane.SidePeak=summit;
                return summit>1f;
            }
            // Запасной маршрут. Два ступенчатых холма из тех же разрушаемых объектов.
            // Каждая ступень ниже максимального подъёма, между гребнями есть проход.
            if (terraces || skyline)
            {
                lift=1f;
                int baseLeft=islands ? theme[5] : 0;
                int baseRight=islands ? theme[6] : 5;
                if (upper || skyline)
                {
                    if (!Seat(baseLeft,0f,.12f,.14f,1f) ||
                        !Seat(theme[0],.12f,.458f,.285f,-3f) ||
                        !Seat(theme[2],.458f,.556f,.155f,3f) ||
                        !Seat(theme[4],.556f,.88f,.28f,4f) ||
                        !Seat(baseRight,.88f,1f,.14f,-2f)) return false;
                    Seat(theme[1],.154f,.426f,.147f,2f);
                    Seat(theme[3],.593f,.842f,.139f,-4f);
                    Seat(baseLeft,.191f,.391f,.145f,-3f);
                    Seat(baseRight,.63f,.803f,.14f,3f);
                    Seat(theme[2],.228f,.351f,.144f,0f,true);
                    if (level%2==0) Seat(theme[1],.266f,.316f,.12f,0f,true);
                    else Seat(theme[4],.666f,.758f,.142f,-2f);
                    if (skyline)
                    {
                        // На обычных островах второй этаж поднимается от вершин существующих холмов.
                        // Не меняем их нижние проходы и не дублируем схему небесных островов.
                        float At(float u)
                        {
                            float x=(u-.5f)*lane.Length*(flip ? -1f : 1f);
                            return Vector3.Dot(lane.GroundPoint(x,0)-lane.transform.position,lane.Normal);
                        }
                        float left=At(.294f),right=At(.71f);
                        bool inner=level<14;
                        float step=.171f;
                        for (int j=0;j<3;j++)
                        {
                            float u=.294f+(inner ? .077f+.067f*j : -.092f-.078f*j);
                            float v=.71f+(inner ? -.084f-.065f*j : .098f+.075f*j);
                            float w=inner ? .031f : j==0 ? .034f : .039f;
                            if (j==2 && inner)
                            {
                                Seat(theme[2],.466f,.534f,.141f,0f,true,Mathf.Min(left,right)+step*3);
                                break;
                            }
                            Seat(theme[j],u-w,u+w,.137f,0f,true,left+step*(j+1));
                            Seat(theme[4-j],v-w,v+w,.137f,0f,true,right+step*(j+1));
                        }
                    }
                    lane.SidePeak=summit;
                    return summit>(skyline ? 1f : .58f);
                }
                if (!Seat(baseLeft,0f,.16f,.14f,3f) ||
                    !Seat(theme[0],.16f,.41f,.254f,-2f) ||
                    !Seat(theme[2],.41f,.597f,.133f,2f) ||
                    !Seat(theme[4],.597f,.85f,.25f,3f) ||
                    !Seat(baseRight,.85f,1f,.14f,-3f)) return false;
                Seat(theme[1],.198f,.378f,.135f,3f);
                Seat(theme[3],.642f,.812f,.13f,-3f);
                Seat(baseLeft,.239f,.339f,.127f,0f,true);
                Seat(baseRight,.682f,.77f,.105f,0f,true);
                lane.SidePeak=summit;
                return summit>=.4f;
            }
            // Нижний слой: две опоры разной ширины, открытая ложбина и пологие края.
            if (!Seat(islands ? theme[5] : 0,0f,west,0.24f,5f) ||
                !Seat(theme[0],west,east,0.43f,-3f) ||
                !Seat(theme[2],east,basin,0.21f,-6f) ||
                !Seat(theme[4],basin,shoulder,0.33f,4f) ||
                !Seat(islands ? theme[6] : 5,shoulder,1f,0.19f,-4f)) return false;

            // Второй слой смещён относительно швов основания. По краям остаются уступы.
            float crown=peak+(fallback ? 0.013f : Random.Range(-0.025f,0.035f));
            if (!Seat(theme[1],crown-foot*0.39f,crown+foot*0.43f,0.52f,level%2==0 ? 11f : -9f) ||
                !Seat(theme[3],ridge-0.114f,ridge+0.081f,0.48f*profile.Ridge,-12f)) return false;

            // Наклонный подход, короткий козырёк над впадиной и верхняя площадка.
            Seat(beam,west-0.087f,crown-foot*0.35f,0.105f,27f);
            Seat(beam,crown+foot*0.4f,Mathf.Min(basin+0.035f,east+0.10f),0.105f,-23f);
            if (!fallback)
            {
                if (raised)
                {
                    // Низкие ступени под вершинами оставляют край для приземления.
                    // Основание, спрайт и физический контур ставятся вместе.
                    float step=.145f/lift;
                    int shelf=islands ? theme[5] : 7;
                    Seat(shelf,crown-foot*.28f,crown+foot*.29f,step,0f,flat:true);
                    if (profile.Ridge>.60f)
                        Seat(islands ? theme[5] : 17,ridge-.091f,ridge+.067f,step,0f,flat:true);
                }
                int cap=islands ? theme[8] : level switch { 4=>16, 6=>13, 7=>24, 8=>39, 9=>37, 3=>2, _=>17 };
                if (islands) Seat(cap,crown-0.042f,crown+0.042f,0.35f,0f);
                else Seat(cap,crown-0.062f,crown+0.084f,0.32f,-15f);
                if (profile.Ridge>0.75f) Seat(beam,ridge-0.08f,ridge+0.055f,0.14f,13f);
            }
            lane.SidePeak=summit;
            return summit>=(fallback ? 0.45f : islands ? 0.56f : 0.73f);

            // Опускаем каждый предмет целиком, до первого касания любой части его контура.
            // Наклон одинаков у рисунка, опор и фрагментов после разрушения.
            bool Seat(int id,float start,float end,float targetHeight,float tilt,bool flat=false,float shelfTop=0f)
            {
                start=Mathf.Max(0f,start);
                end=Mathf.Min(1f,end);
                float span=(end-start)*lane.Length;
                if (span<0.12f) return false;
                var entry=IslandCatalog.Get(id);
                var sprite=entry.Sprite;
                if (!sprite) return false;
                float angle=flat ? 0f : fallback ? tilt*0.45f : tilt+Random.Range(-3f,3f);
                float cos=Mathf.Cos(angle*Mathf.Deg2Rad);
                float sin=Mathf.Abs(Mathf.Sin(angle*Mathf.Deg2Rad));
                float aspect=sprite.bounds.size.y/sprite.bounds.size.x;
                float height=Mathf.Min(targetHeight*lift,span*aspect/(cos+aspect*sin));
                float width=(span-height*sin-0.004f)/cos;
                if (islands && id>1075) width=Mathf.Min(width,height/aspect);
                if (width<(islands ? 0.065f : 0.095f)) return false;
                var rotation=Quaternion.LookRotation(flip ? lane.transform.right : -lane.transform.right,lane.Normal)
                    *Quaternion.Euler(0f,0f,angle);
                float x=((start+end)*0.5f-0.5f)*lane.Length*(flip ? -1f : 1f);
                var center=lane.SurfacePoint(x,0f,0f);
                var size=new Vector3(width,height,0.142f);
                var contour=islands ? entry.Collision : Contour(id);
                float y=float.NegativeInfinity;
                const float above=BattleLane.SideCeiling+0.6f;
                foreach (var rect in contour)
                {
                    var offset=rotation*new Vector3(rect.center.x*width,rect.center.y*height,0f);
                    var half=new Vector3(rect.width*width,rect.height*height,size.z)*0.5f;
                    y=Mathf.Max(y,half.x*sin+half.y*cos-Vector3.Dot(offset,lane.Normal));
                    if (Physics.BoxCast(center+offset+lane.Normal*above,half,-lane.Normal,out var hit,
                        rotation,above+0.6f,1<<10,QueryTriggerInteraction.Ignore))
                        y=Mathf.Max(y,above-hit.distance);
                }
                float halfSpan=(height*cos+width*sin)*.5f;
                if (shelfTop>0f) y=Mathf.Max(y,shelfTop-halfSpan);
                float top=y+halfSpan;
                if (top>(raised ? BattleLane.SideCeiling-.25f : 1.55f)) return false;
                var part=AddObject(lane,entry,sprite,size,center+lane.Normal*(y+0.0005f),rotation,contour);
                part.GetComponentInChildren<SpriteRenderer>().sortingOrder=order++;
                // Контур площадки ступенчатый. Закрываем просвет под зданием опорами
                // за склоном, не расширяя коллизию для пуль и прохода бойцов.
                if (id is >=1091 and <=1105)
                {
                    bool stone=id is 1093 or 1096 or 1098;
                    var deck=IslandCatalog.Get(stone ? 1064 : 1062).Sprite;
                    if (deck)
                    {
                        var baseArt=new GameObject("Основание").AddComponent<SpriteRenderer>();
                        baseArt.sprite=deck;
                        baseArt.sortingOrder=-25;
                        baseArt.transform.SetParent(part.transform,false);
                        float h=Mathf.Min(.10f,width*.38f)/height;
                        baseArt.transform.localScale=new Vector3(1.04f/deck.bounds.size.x,h/deck.bounds.size.y,1f);
                        baseArt.transform.localPosition=Vector3.down*(.5f+.34f*h);
                    }
                }
                if (width>=0.48f) Landmarks++;
                summit=Mathf.Max(summit,top);
                Physics.SyncTransforms();
                return true;
            }
        }
    }
}
