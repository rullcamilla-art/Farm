using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Farm
{
    public sealed class BalanceTables
    {
        public const string Plants = "Растения.md";
        public const string Rewards = "Ежедневные награды.md";
        public const string Leagues = "Рейтинг.md";
        readonly List<League> leagues = new();
        public const string Levels = "Уровень фермы.md";
        public const string Mutations = "ai-generated/Новые мутации.md";
        public const string Abilities = "ai-generated/Особенности растений.md";
        public const string Folder = "Balance";
        public const string ComposterFile = "Компостер.md";
        public const string HumusFile = "Перегной.md";
        CompostRules compost;
        readonly List<DailyReward> rewards = new();
        public PeriodicStats Burn { get; private set; }
        public PeriodicStats Poison { get; private set; }

        // A build inside the project shares the vault. A distributed copy is self-contained.
        public static string DirectoryFor(string dataPath, bool editor)
        {
            var root = Directory.GetParent(dataPath);
            var project = editor ? root : root.Parent;
            if (editor || (project != null && File.Exists(Path.Combine(project.FullName, "Assets", "Scenes", "Farm.unity"))))
                return Path.GetFullPath(Path.Combine(project.FullName, "..", "Документация"));
            return Path.Combine(dataPath, "StreamingAssets", Folder);
        }

        readonly Dictionary<CropType, CropType> changes = new();
        readonly List<long> thresholds = new();
        int ninePlotsLevel, fullFieldLevel;

        public static BalanceTables Read(string directory, IReadOnlyDictionary<string, CropType> crops,
            string streamingAssets = null)
            => Parse(BalanceSource.Local(directory, streamingAssets, false), crops, streamingAssets != null, false);

        public TournamentRules Tournament { get; private set; }

        public static BalanceTables Parse(BalanceSource source, IReadOnlyDictionary<string, CropType> crops)
            => Parse(source, crops, true, true);

        static BalanceTables Parse(BalanceSource directory, IReadOnlyDictionary<string, CropType> crops,
            bool includeCompost, bool includeTournament)
        {
            var mutations = new List<Mutation>();
            var colors = new HashSet<Color32>();
            var required = new HashSet<string> { Mutation.Fertility, Mutation.GoldRush, Mutation.Spreader,
                Mutation.Toxicity, Mutation.Vampire, Mutation.Predator, Mutation.Overexpression };
            long weights = 0;
            foreach (var row in Rows(directory, Mutations, "Мутация", "Сила", "Вес", "Шанс наследования", "Цвет грядки",
                         "Удобрений за раунд"))
            {
                if (!required.Remove(row.Id)) throw row.Error($"Неизвестный ID мутации {row.Id}");
                int power = row.Id switch
                {
                    Mutation.Fertility => row.Number("Сила", 0, int.MaxValue - 1),
                    Mutation.GoldRush => row.Number("Сила", 1),
                    Mutation.Spreader => row.Number("Сила", 0, 9999),
                    Mutation.Vampire => row.Percent("Сила"),
                    Mutation.Overexpression => row.Number("Сила", 0, 10000, true),
                    _ => row.Number("Сила", 0)
                };
                int weight = row.Number("Вес", 1);
                weights += weight;
                if (weights > int.MaxValue) throw row.Error("Слишком большая сумма весов");
                var color = row.BedColor();
                if (!colors.Add(color)) throw row.Error("Цвет грядки уже занят другой мутацией");
                int fertilizer = row.Number("Удобрений за раунд", 0, row.Id == Mutation.GoldRush ? int.MaxValue : 0);
                mutations.Add(new Mutation(row.Id, row.Name("Мутация"), weight, row.Percent("Шанс наследования"),
                    row.Id == Mutation.Fertility ? power : 0, row.Id == Mutation.GoldRush ? power : 1, color, power, fertilizer));
            }
            if (required.Count > 0) throw TableError(directory, Mutations, "Мутация", $"нет ID {string.Join(", ", required)}");
            var pool = new MutationPool(mutations.ToArray());
            int extraFruits = pool.Find(Mutation.Fertility).ExtraFruits;
            int extraSeeds = pool.Find(Mutation.Spreader).Power;
            int extraDamage = pool.Find(Mutation.Predator).Power;
            int boost = pool.Find(Mutation.Overexpression).Power;
            var tables = new BalanceTables();
            foreach (var row in Rows(directory, Leagues, "Лига", "Иконка", "Рейтинг от", "Минут за раунд",
                         "Скидка", "Мутация, п.п.", "ID растения", "Семян"))
            {
                int id = row.Number("ID", 1, 5);
                if (id != tables.leagues.Count + 1) throw row.Error("Нужны ID от 1 до 5 по порядку");
                int threshold = row.Number("Рейтинг от", 0);
                if (id == 1 ? threshold != 0 : threshold <= tables.leagues[^1].Threshold)
                    throw row.Error("Пороги должны расти, начиная с нуля");
                var icon = row.Name("Иконка") switch
                {
                    "Семечко" => LeagueIcon.Seed,
                    "Росток" => LeagueIcon.Sprout,
                    "Бутон" => LeagueIcon.Bud,
                    "Цветение" => LeagueIcon.Bloom,
                    "Золотой урожай" => LeagueIcon.Harvest,
                    _ => throw row.Error("Неизвестная иконка лиги")
                };
                int count = row.Number("Семян", 0, 10000);
                string cropId = row.Name("ID растения");
                CropType reward = null;
                if (count == 0 ? cropId != "-" : !crops.TryGetValue(cropId, out reward))
                    throw row.Error("Укажите ID растения из таблицы растений или - при нуле семян");
                tables.leagues.Add(new League(id, row.Name("Лига"), icon, threshold,
                    row.MinutesPerRound(),
                    row.Percent("Скидка"), row.Percent("Мутация, п.п."), reward, count));
            }
            if (tables.leagues.Count != 5) throw TableError(directory, Leagues, "Лига", "нужно пять лиг");
            int previousCost = 0;
            long total = 0;
            int previousPlots = 4;
            foreach (var row in Rows(directory, Levels, "Уровень", "Опыт с прошлого уровня", "Грядок"))
            {
                int level = tables.thresholds.Count + 1;
                if (row.Number("Уровень", 1) != level)
                    throw row.Error($"Ожидался уровень {level}");
                int cost = row.Number("Опыт с прошлого уровня", 0);
                if (level == 1 ? cost != 0 : cost <= previousCost)
                    throw row.Error("Для первого уровня нужно 0 опыта, затем всё больше с каждым уровнем");
                int plots = row.Number("Грядок", 4, 16);
                if (plots != previousPlots)
                {
                    if (level > 1 && previousPlots == 4 && plots == 9) tables.ninePlotsLevel = level;
                    else if (previousPlots == 9 && plots == 16) tables.fullFieldLevel = level;
                    else throw row.Error("Число грядок должно расти по этапам 4, 9, 16");
                    previousPlots = plots;
                }
                tables.thresholds.Add(total += cost);
                previousCost = cost;
            }
            if (previousPlots != 16)
                throw TableError(directory, Levels, "Грядок", "нужны оба расширения поля до 9 и 16 грядок");
            var abilities = new Dictionary<string, Ability>();
            foreach (var row in Rows(directory, Abilities, "Действие", "Сила", "Шанс ответа"))
            {
                if (!crops.ContainsKey(row.Id)) throw row.Error($"Неизвестный ID растения {row.Id}");
                abilities.Add(row.Id, row.ReadAbility());
            }
            foreach (var row in Rows(directory, Abilities, "Урон за очко", "Интервал, с", "Число срабатываний"))
            {
                var stats = new PeriodicStats(row.Number("Урон за очко", 1), row.Milliseconds("Интервал, с"),
                    row.Number("Число срабатываний", 1));
                switch (row.Id)
                {
                    case "burn": tables.Burn = stats; break;
                    case "poison": tables.Poison = stats; break;
                    default: throw row.Error($"Неизвестный ID эффекта {row.Id}");
                }
            }
            if (tables.Burn == null || tables.Poison == null)
                throw TableError(directory, Abilities, "Урон за очко", "нужны строки burn и poison");
            foreach (var row in Rows(directory, Rewards, "День", "Награда", "4 грядки", "9 грядок", "16 грядок"))
            {
                if (row.Number("День", 1, DailyReward.Days) != tables.rewards.Count + 1)
                    throw row.Error("Дни должны идти по порядку с 1 по 7");
                bool seeds = row.Name("Награда") switch
                {
                    "Семена" => true,
                    "Часы" => false,
                    _ => throw row.Error("Награда - Семена или Часы")
                };
                tables.rewards.Add(new DailyReward(seeds, row.Number("4 грядки", 1, 10000),
                    row.Number("9 грядок", 1, 10000), row.Number("16 грядок", 1, 10000)));
            }
            if (tables.rewards.Count != DailyReward.Days)
                throw TableError(directory, Rewards, "День", "нужны награды на все 7 дней");
            long dailyWeights = 0, battlePoolTotal = 0;
            foreach (var row in Rows(directory, Plants, "Растение", "Время роста, с", "Плодов за сбор", "Семян за сбор",
                         "Вес ежедневной награды", "Вес семени в компостере", "Вес плода в компостере",
                         "Шанс мутации", "Стоимость покупки семян", "Стоимость продажи плода",
                         "Урон атаки", "Скорость атаки, с/атака", "Время роста в бою, раунды",
                         "Уровень для открытия", "опыт при взращивании", "Цена покупки в бою", "Цена продажи в бою",
                         "Пул боевого магазина"))
            {
                if (!crops.TryGetValue(row.Id, out var crop))
                    throw row.Error($"Неизвестный ID растения {row.Id}");
                if (!abilities.TryGetValue(row.Id, out var ability))
                    throw TableError(directory, Abilities, "Действие", $"нет ID {row.Id}");
                if (crop.MutationPool != null)
                    foreach (string id in crop.MutationPool.Ids)
                        if (pool.Find(id) == null)
                            throw TableError(directory, Mutations, "Мутация", $"нет ID {id}");

                // Harvest rolls once per seed. Refuse accidental unbounded loops.
                int seeds = row.Number("Семян за сбор", 1, 10000);
                if (seeds + extraSeeds > 10000)
                    throw row.Error($"С учётом мутации «{pool.Find(Mutation.Spreader).DisplayName}» получается больше 10 000 семян");
                int damage = row.Number("Урон атаки", 1);
                int battlePool = row.Number("Пул боевого магазина", 0);
                battlePoolTotal += battlePool;
                if (battlePoolTotal > int.MaxValue) throw row.Error("Слишком большой суммарный пул боевого магазина");
                int dailyWeight = row.Number("Вес ежедневной награды", 0);
                dailyWeights += dailyWeight;
                if (dailyWeights > int.MaxValue) throw row.Error("Слишком большая сумма весов ежедневных наград");
                if (ability.Attacks && Variety.Boost((long)damage + extraDamage, boost) > int.MaxValue ||
                    Variety.Boost(ability.Power, boost) > int.MaxValue)
                    throw row.Error("Слишком большой урон или сила особенности с учётом мутаций");
                tables.changes.Add(crop, new CropType(row.Name("Растение"), row.Growth(),
                    seeds, row.Number("Плодов за сбор", 1, int.MaxValue - extraFruits),
                    row.Percent("Шанс мутации"), crop.Icon, pool, row.Number("Стоимость покупки семян", 1),
                    row.Number("Стоимость продажи плода", 1),
                    new AttackStats(damage, row.Milliseconds("Скорость атаки, с/атака"),
                        row.Number("Время роста в бою, раунды", 0), ability),
                    unlockLevel: row.Number("Уровень для открытия", 1, tables.thresholds.Count),
                    harvestExperience: row.Number("опыт при взращивании", 1),
                    battleBuyPrice: row.Number("Цена покупки в бою", 1), battlePool: battlePool,
                    battleSellPrice: row.Number("Цена продажи в бою", 0), dailyWeight: dailyWeight,
                    compostSeedWeight: row.Number("Вес семени в компостере", 1),
                    compostFruitWeight: row.Number("Вес плода в компостере", 1)));
            }
            foreach (var pair in crops)
                if (!tables.changes.ContainsKey(pair.Value))
                    throw TableError(directory, Plants, "Растение", $"нет ID {pair.Key}");
            if (!tables.changes.Values.Any(c => c.UnlockLevel == 1 && c.DailyWeight > 0))
                throw TableError(directory, Plants, "Растение", "нужна культура первого уровня с положительным весом ежедневной награды");
            if (includeCompost)
                tables.compost = ReadComposter(directory, tables.thresholds.Count);
            if (includeTournament)
                tables.Tournament = TournamentRules.Parse(directory[TournamentRules.FileName], crops, tables.changes);
            return tables;
        }

        internal static CompostRules ReadComposter(string directory, int maxLevel)
        {
            var source = new BalanceSource();
            source.ReadFile(directory, ComposterFile);
            source.ReadFile(directory, HumusFile);
            return ReadComposter(source, maxLevel);
        }

        static CompostRules ReadComposter(BalanceSource directory, int maxLevel)
        {
            var tiers = new List<CompostRules.Tier>();
            foreach (var row in Rows(directory, ComposterFile, "Отсеки", "Уровень фермы", "Цена, монеты",
                         "Время цикла, с", "Вес для старта", "Грядки за порцию"))
            {
                if (row.Id != (tiers.Count + 1).ToString()) throw row.Error("Уровни должны идти с 1 по порядку");
                bool allPlots = row.Name("Грядки за порцию") switch
                {
                    "Одна" => false,
                    "Все" => true,
                    _ => throw row.Error("Грядки за порцию - Одна или Все")
                };
                var tier = new CompostRules.Tier(row.Number("Уровень фермы", 1, maxLevel), row.Number("Цена, монеты", 1),
                    row.Number("Отсеки", 1, 3), row.Number("Время цикла, с", 1), row.Number("Вес для старта", 1), allPlots);
                if (tiers.Count > 0)
                {
                    var previous = tiers[^1];
                    if (tier.Unlock - previous.Unlock < 2)
                        throw row.Error("Между открытиями компостера нужен хотя бы один уровень фермы");
                    if (tier.Slots < previous.Slots || tier.Seconds > previous.Seconds ||
                        tier.Capacity > previous.Capacity || previous.AllPlots && !tier.AllPlots)
                        throw row.Error("Отсеки, время, порог веса и охват не должны ухудшаться при прокачке");
                    if (tier.Slots == previous.Slots && tier.Seconds == previous.Seconds &&
                        tier.Capacity == previous.Capacity && tier.AllPlots == previous.AllPlots)
                        throw row.Error("Каждая ступень должна давать улучшение");
                }
                tiers.Add(tier);
            }
            if (tiers.Count != 5) throw TableError(directory, ComposterFile, "Отсеки", "нужны уровни с 1 по 5");
            var rows = Rows(directory, ComposterFile, "Вес за мутацию").ToArray();
            if (rows.Length != 1 || rows[0].Id != "base")
                throw rows[rows.Length > 1 ? 1 : 0].Error("нужна одна строка base");

            const string mutation = "Бонус к мутации, п. п.";
            const string inheritance = "Бонус к наследованию, п. п.";
            const string growth = "Сокращение роста, %";
            var effects = new Dictionary<string, Row>();
            foreach (var row in Rows(directory, HumusFile, mutation, inheritance, growth))
            {
                if (row.Id != "seed" && row.Id != "fruit")
                    throw row.Error($"Неизвестный вид перегноя {row.Id}");
                effects.Add(row.Id, row);
            }
            if (!effects.TryGetValue("seed", out var seed) || !effects.TryGetValue("fruit", out var fruit))
                throw TableError(directory, HumusFile, mutation, "нужны строки seed и fruit");
            seed.Number(growth, 0, 0, true);
            fruit.Number(mutation, 0, 0, true);
            fruit.Number(inheritance, 0, 0, true);
            return new CompostRules(tiers.ToArray(), rows[0].Number("Вес за мутацию", 0),
                seed.Percent(mutation), seed.Percent(inheritance), fruit.Percent(growth));
        }

        public void Apply(Field field, double now)
        {
            field.KeepRipePlants(now);
            field.DailyRewards = rewards;
            field.Leagues = leagues;
            if (compost != null) field.Composter.Configure(compost);
            field.Effects = (Burn, Poison);
            ApplyDefinitions();
            field.ApplyLevels(thresholds, ninePlotsLevel, fullFieldLevel);
        }

        public void ApplyDefinitions()
        {
            foreach (var pair in changes) pair.Key.ApplyBalance(pair.Value);
        }

        static string[] Cells(string line) => line.Trim().TrimStart('\uFEFF').Trim('|')
            .Split('|').Select(cell => cell.Trim()).ToArray();

        static InvalidDataException TableError(BalanceSource source, string file, string column, string reason)
        {
            int header = Array.FindIndex(source[file], s => s.Contains('|') && Cells(s).Contains(column));
            return new InvalidDataException($"{file}, строка {Math.Max(1, header + 1)} - {reason}");
        }

        static IEnumerable<Row> Rows(BalanceSource directory, string file, params string[] required)
        {
            string[] lines = directory[file];

            int i = Array.FindIndex(lines, line => line.Contains("|") && Cells(line).Contains(required[0]));
            if (i < 0)
            {
                int candidate = Array.FindIndex(lines, line => line.Contains('|') && Cells(line).Intersect(required).Any());
                throw new InvalidDataException($"{file}, строка {Math.Max(1, candidate + 1)} - нет таблицы со столбцом «{required[0]}»");
            }
            InvalidDataException Error(string reason) => new($"{file}, строка {i + 1} - {reason}");
            if (i + 1 >= lines.Length) throw Error("нет разделителя таблицы");
            var headers = Cells(lines[i]);
            if (headers.Distinct().Count() != headers.Length || headers.Any(string.IsNullOrEmpty))
                throw Error("пустой или повторный заголовок");
            bool hasIds = file != Levels && file != Rewards;
            foreach (string key in hasIds ? required.Append("ID") : required)
                if (!headers.Contains(key)) throw Error($"нет столбца «{key}»");
            var separator = Cells(lines[++i]);
            if (separator.Length != headers.Length || separator.Any(s => !Regex.IsMatch(s, "^:?-+:?$")))
                throw Error("проверь разделитель таблицы");

            var ids = new HashSet<string>();
            int firstRow = i + 1;
            for (++i; i < lines.Length && !string.IsNullOrWhiteSpace(lines[i]); i++)
            {
                var cells = Cells(lines[i]);
                if (cells.Length != headers.Length)
                    throw new InvalidDataException($"{file}, строка {i + 1} - число ячеек");
                var row = new Row(file, i + 1, headers, cells);
                if (hasIds && !Regex.IsMatch(row.Id, "^[a-zA-Z0-9_-]+$")) throw row.Error($"Недопустимый ID «{row.Id}»");
                if (hasIds && !ids.Add(row.Id)) throw row.Error($"Повтор ID {row.Id}");
                yield return row;
            }
            if (i == firstRow) throw Error("нет строк с данными");
        }

        sealed class Row
        {
            readonly string location;
            readonly string[] headers, cells;
            string this[string key] => cells[Array.IndexOf(headers, key)];
            public string Id => this["ID"];

            public Row(string file, int line, string[] headers, string[] cells)
            {
                location = $"{file}, строка {line}";
                this.headers = headers;
                this.cells = cells;
            }

            public InvalidDataException Error(string message) => new($"{location} - {message}");

            public Color32 BedColor()
            {
                const string key = "Цвет грядки";
                if (!headers.Contains(key)) return Mutation.DefaultColor(Id);
                string value = this[key].ToLowerInvariant().Replace('ё', 'е');
                switch (value)
                {
                    case "фиолетовый": return Mutation.Purple;
                    case "золотой": return Mutation.Gold;
                    case "красный": return new Color32(255, 65, 65, 255);
                    case "оранжевый": return new Color32(255, 128, 24, 255);
                    case "желтый": return new Color32(255, 245, 60, 255);
                    case "зеленый": return new Color32(72, 230, 93, 255);
                    case "голубой": return new Color32(63, 209, 255, 255);
                    case "синий": return new Color32(53, 105, 255, 255);
                    case "розовый": return new Color32(255, 108, 183, 255);
                    case "белый": return new Color32(255, 255, 255, 255);
                }
                if (value.Length == 7 && value[0] == '#' && ColorUtility.TryParseHtmlString(value, out var color))
                    return color;
                throw Error("Цвет грядки - укажите название цвета или #RRGGBB");
            }

            public string Name(string column)
            {
                string name = this[column];
                if (name.StartsWith("[[") && name.EndsWith("]]")) name = name[2..^2].Trim();
                if (name.Length == 0 || name.Contains('[') || name.Contains(']')) throw Error($"{column} - проверь название и скобки");
                return name;
            }

            public Ability ReadAbility()
            {
                var action = this["Действие"] switch
                {
                    "Удар" => BattleAction.Hit,
                    "Броня" => BattleAction.Armor,
                    "Поджог" => BattleAction.Ignite,
                    "Блокировка" => BattleAction.Block,
                    "Ответ" => BattleAction.Counter,
                    "Ускорение крестом" => BattleAction.Cross,
                    "Ускорение по диагонали" => BattleAction.Diagonal,
                    "Тушение" => BattleAction.Extinguish,
                    "Бонус по броне" => BattleAction.BreakArmor,
                    _ => throw Error($"Неизвестное действие для {Id}")
                };
                int power = action switch
                {
                    BattleAction.Hit => Number("Сила", 0, 0),
                    BattleAction.Block => Milliseconds("Сила"),
                    BattleAction.Cross or BattleAction.Diagonal or BattleAction.Counter or
                        BattleAction.BreakArmor => Number("Сила", 0, 10000, true),
                    _ => Number("Сила", 0)
                };
                int chance = Percent("Шанс ответа");
                if (action != BattleAction.Counter && chance != 0)
                    throw Error("Шанс ответа задаётся только для действия «Ответ»");
                return new Ability(action, power, chance);
            }

            public int Milliseconds(string key)
            {
                if (!decimal.TryParse(this[key].Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture, out decimal seconds) || seconds < .001m ||
                    seconds > int.MaxValue / 1000m || seconds * 1000 != decimal.Truncate(seconds * 1000))
                    throw Error($"{key} - требуется положительное время с точностью до миллисекунд");
                return (int)(seconds * 1000);
            }

            public double MinutesPerRound()
            {
                const string key = "Минут за раунд";
                if (!double.TryParse(this[key].Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture, out double value) || !(value >= 0 && value <= int.MaxValue / TournamentRules.Rounds))
                    throw Error($"{key} - требуется неотрицательное число до {int.MaxValue / TournamentRules.Rounds}");
                return value;
            }

            public double Growth()
            {
                const string key = "Время роста, с";
                if (!double.TryParse(this[key].Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture, out double value) || !(value >= 0.1) || double.IsInfinity(value))
                    throw Error($"{key} - требуется число от 0,1");
                return value;
            }

            public int Percent(string key) => Number(key, 0, 100, true);

            public int Number(string key, int min, int max = int.MaxValue, bool percent = false)
            {
                string value = this[key];
                if (percent && value.EndsWith("%")) value = value[..^1].TrimEnd();
                if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int number)
                    || number < min || number > max)
                    throw Error($"{key} ({min}-{max})");
                return number;
            }
        }
    }
}
