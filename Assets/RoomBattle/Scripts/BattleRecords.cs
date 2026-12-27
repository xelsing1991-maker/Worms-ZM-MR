using System;
using System.IO;
using UnityEngine;

namespace RoomBattle
{
    internal static class BattleStorage
    {
        private static string PathFor(string key) => Path.Combine(Application.persistentDataPath, key + ".json");

        internal static bool Save(string key, string json)
        {
            var path = PathFor(key);
            try
            {
                Directory.CreateDirectory(Application.persistentDataPath);
                using (var stream = File.Create(path+".tmp"))
                {
                    byte[] data = System.Text.Encoding.UTF8.GetBytes(json);
                    stream.Write(data, 0, data.Length);
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(path+".tmp", path, path+".bak");
                else File.Move(path+".tmp", path);
                return true;
            }
            catch (Exception e) { Debug.LogWarning("Не удалось сохранить " + key + " · " + e.Message); return false; }
        }

        internal static T Read<T>(string key, Func<T,bool> valid) where T : class
        {
            var path = PathFor(key);
            foreach (var file in new[] {path,path+".bak"})
            {
                if (!File.Exists(file)) continue;
                try
                {
                    var value = JsonUtility.FromJson<T>(File.ReadAllText(file));
                    if (value != null && valid(value)) return value;
                }
                catch (Exception e) { Debug.LogWarning("Ошибка чтения " + key + " · " + e.Message); }
            }
            return null;
        }
    }

    [Serializable]
    internal sealed class BattleRecords
    {
        public int version = 1, games, wins, shots, hits, damage, best;
        private static BattleRecords Load() => BattleStorage.Read<BattleRecords>("career", r => r.version == 1) ?? new BattleRecords();
        internal static void Record(bool won, int shots, int hits, int damage, int best)
        {
            var r = Load();
            r.games++;
            if (won) r.wins++;
            r.shots += shots;
            r.hits += hits;
            r.damage += damage;
            r.best = Mathf.Max(best,r.best);
            BattleStorage.Save("career",JsonUtility.ToJson(r));
        }
        internal static string Summary
        {
            get
            {
                var r = Load();
                return $"Бои с ИИ · {r.games}   Победы · {r.wins}\nПопадания · {r.hits}/{r.shots}   Урон · {r.damage}   Рекорд · {r.best}";
            }
        }
    }

    public sealed partial class RoomBattleGame
    {
        [Serializable]
        private sealed class Recipe
        {
            public int version = 1, seed, side, scale, size, layout, density, teams, fighters, theme;
            public bool random;
        }
        private Recipe _currentRecipe;
        private void RememberRecipe()
        {
            _currentRecipe = new Recipe { seed = _mapSeed, side = _arenaSource == ArenaSource.Side ? _builtSide : -1,
                scale = _scaleIndex, size = _virtualSize, layout = (int)landscape.layout, density = _densityIndex,
                teams = teamCount, fighters = _teamSize, random = _randomDeployment, theme = _cover.ThemeId };
        }
        private void SaveRecipe()
        {
            ShowMenu(_currentRecipe != null && BattleStorage.Save("map",JsonUtility.ToJson(_currentRecipe))
                ? "Сохранены параметры генерации и команд." : "Сначала создай новую карту.");
        }
        private void LoadRecipe()
        {
            var map = BattleStorage.Read<Recipe>("map", r => r.version == 1 && r.seed != 0 &&
                r.side >= -1 && r.side < SideNames.Length && r.scale >= 0 && r.scale < ArenaScales.Length &&
                r.theme >= 0 && r.theme < ArenaCover.ThemeNames.Length &&
                r.layout >= 0 && r.layout < LayoutNames.Length && r.density is >= 0 and <= 2 &&
                r.size is >= 0 and <= 2 && r.teams is >= 2 and <= MaxTeams && r.fighters is >= 0 and <= MaxTeamSize);
            if (map == null) { ShowMenu("Нет сохранённой карты или файл повреждён."); return; }
            landscape.seed = map.seed;
            landscape.layout = (ArenaRelief.Layout)map.layout;
            _densityIndex = map.density;
            _cover.ThemeId = map.theme;
            _scaleIndex = map.scale;
            _virtualSize = map.size;
            _teamSize = map.fighters;
            teamCount = map.teams;
            _playerTeam = Mathf.Min(_playerTeam,teamCount-1);
            _randomDeployment = map.random;
            if (map.side < 0) CreateVirtualArena();
            else { _sideIndex = map.side; CreateSideArena(); }
        }
    }
}
