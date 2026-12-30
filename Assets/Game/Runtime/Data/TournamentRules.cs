using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Farm
{
    public enum BattleAction { Hit, Armor, Ignite, Block, Counter, Cross, Diagonal, Extinguish, BreakArmor }

    public readonly struct Ability
    {
        public readonly BattleAction Action;
        public readonly int Power, Chance;
        public bool Passive => Action is BattleAction.Cross or BattleAction.Diagonal or BattleAction.Counter;
        public bool Friendly => Action is BattleAction.Armor or BattleAction.Extinguish;
        public bool Attacks => Action is BattleAction.Hit or BattleAction.Ignite or BattleAction.BreakArmor;

        public Ability(BattleAction action, int power, int chance = 0)
        {
            if (power < 0 || chance < 0 || chance > 100)
                throw new ArgumentOutOfRangeException(nameof(power));
            Action = action;
            Power = power;
            Chance = chance;
        }
    }

    public sealed class PeriodicStats
    {
        public readonly int Damage, IntervalMs, Ticks;
        public PeriodicStats(int damage, int intervalMs, int ticks)
        {
            if (damage < 1 || intervalMs < 1 || ticks < 1)
                throw new ArgumentException("Invalid periodic damage");
            Damage = damage;
            IntervalMs = intervalMs;
            Ticks = ticks;
        }
    }

    public sealed class AttackStats
    {
        public int Damage { get; }
        public int IntervalMs { get; }
        public int Growth { get; }

        public Ability Ability { get; }
        public int Poison { get; }
        public int LifeSteal { get; }

        public AttackStats(int damage, int intervalMs, int growth, Ability ability = default,
            int poison = 0, int lifeSteal = 0)
        {
            if (damage <= 0 || intervalMs <= 0 || growth < 0 || poison < 0 || lifeSteal < 0 || lifeSteal > 100)
                throw new ArgumentException("Invalid combat stats");
            Poison = poison;
            LifeSteal = lifeSteal;
            Damage = damage;
            IntervalMs = intervalMs;
            Growth = growth;
            Ability = ability;
        }
    }

    public sealed class TournamentRules
    {
        public const string FileName = "Tournament.txt";
        public const int Rounds = 10, StartingLives = 3, Cells = 16, SeedLimit = 5, MaxHealth = 200;
        public const int Offers = 5, DroughtStart = 30;
        // The first two shops can fill the board. Later shops fund replacements and rerolls.
        public static int Income(int round) => round switch
        {
            1 => 10, 2 => 15, >= 3 and < Rounds => 6, _ => 0
        };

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
                            var tokens = cell.Split('+');
                            var parts = tokens[0].Split(':');
                            int age = 0;
                            if (parts.Length > 2 || parts.Length == 2 && (!int.TryParse(parts[1], out age) || age < 0))
                                throw Error($"Неверный возраст {cell}");
                            var crop = Crop(parts[0]);
                            var mutations = tokens.Skip(1).ToArray();
                            foreach (string id in mutations)
                                if (crop.MutationPool?.Find(id) == null || !crop.CanInherit(id))
                                    throw Error($"Недопустимая мутация {id} у растения {parts[0]}");
                            if (mutations.Distinct().Count() != mutations.Length)
                                throw Error($"Повтор мутации в клетке {cell}");
                            board[index] = new Fighter(new Variety(crop, mutations), age);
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
