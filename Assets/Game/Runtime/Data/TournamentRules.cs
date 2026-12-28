using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Farm
{
    public sealed class AttackStats
    {
        public int Damage { get; }
        public int IntervalMs { get; }
        public int Growth { get; }

        public AttackStats(int damage, int intervalMs, int growth)
        {
            if (damage <= 0 || intervalMs <= 0 || growth < 0)
                throw new ArgumentException("Invalid combat stats");
            Damage = damage;
            IntervalMs = intervalMs;
            Growth = growth;
        }
    }

    public sealed class TournamentRules
    {
        public const string FileName = "Tournament.txt";
        public const int Rounds = 3, Cells = 16, SeedLimit = 5, MaxHealth = 200;
        public const int Offers = 5, DroughtStart = 30;
        public static int Income(int wonRound) => wonRound switch { 1 => 10, 2 => 15, _ => 0 };

        readonly Dictionary<CropType, int> prices = new();
        readonly List<Fighter[]>[] boards = Enumerable.Range(0, Rounds).Select(_ => new List<Fighter[]>()).ToArray();
        public int Price(CropType crop) => prices[crop];
        public CropType Offer(Func<int,int> roll) => prices.Keys.ElementAt(roll(prices.Count));
        public IReadOnlyList<Fighter> Enemy(int round, Func<int,int> roll)
        {
            var options = boards[round - 1];
            return Array.AsReadOnly(options[roll(options.Count)]);
        }

        public static TournamentRules Read(string path, IReadOnlyDictionary<string, CropType> crops)
        {
            var config = new TournamentRules();
            int line = 0, index = Cells;
            Fighter[] board = null;
            InvalidDataException Error(string reason) => new($"{path} ({line}) - {reason}");
            CropType Crop(string id)
            {
                if (!crops.TryGetValue(id, out var crop) || crop.Battle == null)
                    throw Error($"Проверьте растение {id} и его боевые параметры");
                return crop;
            }
            foreach (var raw in File.ReadLines(path))
            {
                line++;
                var row = raw.Split('#')[0].Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (row.Length == 0) continue;
                if (index < Cells)
                {
                    if (row.Length != 4) throw Error("Нужны четыре клетки");
                    foreach (var cell in row)
                    {
                        if (cell != ".")
                        {
                            var parts = cell.Split(':');
                            int age = 0;
                            if (parts.Length > 2 || parts.Length == 2 && (!int.TryParse(parts[1], out age) || age < 0))
                                throw Error($"Неверный возраст {cell}");
                            board[index] = new Fighter(Crop(parts[0]), age);
                        }
                        index++;
                    }
                }
                else if (row[0] == "round" && row.Length == 2 && int.TryParse(row[1], out int stage)
                    && stage >= 1 && stage <= Rounds)
                {
                    board = new Fighter[Cells];
                    config.boards[stage - 1].Add(board);
                    index = 0;
                }
                else if (row[0] == "price" && row.Length == 3 && int.TryParse(row[2], out int price)
                    && price > 0 && config.prices.TryAdd(Crop(row[1]), price)) continue;
                else throw Error(raw);
            }
            if (index != Cells || config.boards.Any(list => list.Count == 0))
                throw Error("Для каждого раунда нужно полное поле 4×4");
            foreach (var pair in crops)
                if (!config.prices.ContainsKey(pair.Value)) throw Error($"Нет цены для {pair.Key}");
            return config;
        }
    }
}
