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
        public const int BoardSize = 5, Cells = BoardSize * BoardSize;
        public const int Rounds = 10, StartingLives = 3, SeedLimit = 5, MaxHealth = 200;
        public const int MaxOffers = 6, DroughtStart = 30;
        public static int Income(int round) => round switch
        {
            1 => 10, 2 => 15, >= 3 and < Rounds => 6, _ => 0
        };

        readonly List<CropType> shop = new();
        internal IReadOnlyDictionary<string, CropType> Crops { get; private set; }
        internal IReadOnlyDictionary<CropType, string> Ids { get; private set; }
        readonly List<Fighter[]>[] boards = Enumerable.Range(0, Rounds).Select(_ => new List<Fighter[]>()).ToArray();
        int[] slots, rerolls, returns, lifeReturns;
        internal const int MaxOpponentBonus = 6;
        internal static int RatingPoints(int round) => 4 * (round - Rounds / 2);

        // Use the final opponent adjustment for the whole series, without the life bonus.
        static int RewardRounds(int round, int opponentBonus)
        {
            int count = 0;
            while (count < round && RatingPoints(round - count) + opponentBonus > 0) count++;
            return count;
        }

        internal int SeedReturns(int round, int opponentBonus, int lives)
        {
            int count = RewardRounds(round, opponentBonus);
            if (count == 0) return 0;
            int bonus = round == Rounds && lives > 0 ? lifeReturns[lives - 1] : 0;
            return returns[count - 1] + bonus;
        }

        public int OfferCount(int round) => round < 2 ? 0 : slots[round - 2];
        public int RerollPrice(int used) => rerolls[Math.Min(used, rerolls.Length - 1)];
        internal CropType[] Unlocked(int level) => shop.Where(c => c.UnlockLevel <= level).ToArray();
        public IReadOnlyList<Fighter> Enemy(int round, Func<int,int> roll)
        {
            var options = boards[round - 1];
            return Array.AsReadOnly(options[roll(options.Count)]);
        }

        public static TournamentRules Read(string path, IReadOnlyDictionary<string, CropType> crops)
        {
            var source = new BalanceSource();
            source.Add(FileName, File.ReadAllBytes(path));
            return Parse(source[FileName], crops);
        }

        internal static TournamentRules Parse(string[] lines, IReadOnlyDictionary<string, CropType> crops,
            IReadOnlyDictionary<CropType, CropType> pending = null)
        {
            // Validate against the candidate definitions but bind fighters to stable live identities.
            CropType Definition(CropType crop) => pending == null ? crop : pending[crop];
            var config = new TournamentRules { Crops = crops, Ids = crops.ToDictionary(p => p.Value, p => p.Key) };
            int line = 0, index = Cells;
            Fighter[] board = null;
            InvalidDataException Error(string reason) => new($"{FileName}, строка {line} - {reason}");
            CropType Crop(string id)
            {
                if (!crops.TryGetValue(id, out var crop) || Definition(crop).Battle == null)
                    throw Error($"Проверьте растение {id} и его боевые параметры");
                return crop;
            }
            foreach (var raw in lines)
            {
                line++;
                var row = raw.Split('#')[0].Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (row.Length == 0) continue;
                if (index < Cells)
                {
                    if (row.Length != BoardSize) throw Error($"В строке должно быть {BoardSize} клеток");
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
                                if (Definition(crop).MutationPool?.Find(id) == null || !Definition(crop).CanInherit(id))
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
                else if (row[0] is "slots" or "rerolls" or "returns" or "lifeReturns")
                {
                    int[] Values(int[] existing, int length, int min = 1, int max = int.MaxValue)
                    {
                        if (existing != null) throw Error($"Повтор таблицы {row[0]}");
                        if (length < 1 || row.Length != length + 1)
                            throw Error($"Проверьте таблицу {row[0]}, нужно значений - {length}");
                        var values = new int[length];
                        for (int i = 0; i < length; i++)
                        {
                            if (!int.TryParse(row[i + 1], out int value) || value < min || value > max)
                                throw Error($"Проверьте значение {row[i + 1]} в таблице {row[0]}");
                            values[i] = value;
                            min = value;
                        }
                        return values;
                    }
                    switch (row[0])
                    {
                        case "slots": config.slots = Values(config.slots, Rounds - 1, max: MaxOffers); break;
                        case "rerolls": config.rerolls = Values(config.rerolls, row.Length - 1); break;
                        case "returns": config.returns = Values(config.returns, RewardRounds(Rounds, MaxOpponentBonus)); break;
                        case "lifeReturns": config.lifeReturns = Values(config.lifeReturns, StartingLives, 0); break;
                    }
                }
                else if (row[0] == "offer" && row.Length == 2)
                {
                    var crop = Crop(row[1]);
                    if (config.shop.Contains(crop)) throw Error($"Повтор растения в магазине: {row[1]}");
                    config.shop.Add(crop);
                }
                else throw Error($"Неизвестная команда или неверные аргументы: {raw}");
            }
            if (index != Cells || config.boards.Any(list => list.Count == 0))
                throw Error($"Для каждого раунда нужно полное поле {BoardSize}×{BoardSize}");
            foreach (var pair in crops)
                if (!config.shop.Contains(pair.Value)) throw Error($"Нет растения в магазине: {pair.Key}");
            if (config.slots == null || config.rerolls == null) throw Error("Нужны таблицы slots и rerolls");
            if (config.returns == null || config.lifeReturns == null ||
                config.returns.Last() > int.MaxValue - config.lifeReturns.Last())
                throw Error("Проверьте таблицы returns и lifeReturns для возврата семян");
            if (!config.shop.Any(c => Definition(c).UnlockLevel == 1)) throw Error("Нет семян для первого уровня");
            return config;
        }
    }
}
