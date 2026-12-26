using System;
using System.Collections.Generic;
using System.Linq;

namespace MexicoPlus.Core
{
    public sealed class RoomInfo
    {
        public RoomInfo(long id, string levelName, double levelElevation, double x, double y, string currentNumber)
        { Id = id; LevelName = levelName; LevelElevation = levelElevation; X = x; Y = y; CurrentNumber = currentNumber; }
        public long Id { get; }
        public string LevelName { get; }
        public double LevelElevation { get; }
        public double X { get; }
        public double Y { get; }
        public string CurrentNumber { get; }
    }

    public sealed class RoomNumber
    {
        public RoomNumber(RoomInfo room, string number) { Room = room; Number = number; }
        public RoomInfo Room { get; }
        public string Number { get; }
    }

    public static class RoomNumbering
    {
        /// <summary>
        /// Numérote niveau par niveau (du plus bas au plus haut), par rangées de haut en bas puis de gauche à droite.
        /// Format : préfixe + rang du niveau + numéro à 2 chiffres. Coordonnées et tolérance en mètres.
        /// </summary>
        public static IReadOnlyList<RoomNumber> Plan(IEnumerable<RoomInfo> rooms, string prefix, int firstLevelIndex, double rowTolerance)
        {
            if (rowTolerance <= 0) throw new ArgumentException("Tolérance de rangée : valeur positive.");
            var result = new List<RoomNumber>();
            var levelIndex = firstLevelIndex;
            foreach (var level in rooms.GroupBy(r => new { r.LevelElevation, r.LevelName })
                                       .OrderBy(g => g.Key.LevelElevation).ThenBy(g => g.Key.LevelName, StringComparer.Ordinal))
            {
                var rows = new List<List<RoomInfo>>();
                foreach (var room in level.OrderByDescending(r => r.Y).ThenBy(r => r.X))
                {
                    var row = rows.LastOrDefault();
                    if (row == null || row[0].Y - room.Y > rowTolerance) rows.Add(row = new List<RoomInfo>());
                    row.Add(room);
                }
                var n = 1;
                foreach (var room in rows.SelectMany(r => r.OrderBy(x => x.X)))
                    result.Add(new RoomNumber(room, (prefix ?? "").Trim() + levelIndex + (n++).ToString("00")));
                levelIndex++;
            }
            return result;
        }
    }
}
