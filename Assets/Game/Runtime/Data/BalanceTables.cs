using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Farm
{
    public sealed class BalanceTables
    {
        public const string Plants = "Растения.md";
        public const string Levels = "Уровень фермы.md";
        public const string Mutations = "ai-generated/Новые мутации.md";
        public const string Abilities = "ai-generated/Особенности растений.md";
        public const string Folder = "Balance";
        public const string ComposterFile = "Composter.txt";
        CompostRules compost;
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

        public static BalanceTables Read(string directory, IReadOnlyDictionary<string, CropType> crops,
            string streamingAssets = null)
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
            if (required.Count > 0) throw new InvalidDataException($"{Mutations} - нет ID {string.Join(", ", required)}");
            var pool = new MutationPool(mutations.ToArray());
            int extraFruits = pool.Find(Mutation.Fertility).ExtraFruits;
            int extraSeeds = pool.Find(Mutation.Spreader).Power;
            int extraDamage = pool.Find(Mutation.Predator).Power;
            int boost = pool.Find(Mutation.Overexpression).Power;
            var tables = new BalanceTables();
            int previousCost = 0;
            long total = 0;
            foreach (var row in Rows(directory, Levels, "Уровень", "Опыт с прошлого уровня"))
            {
                int level = tables.thresholds.Count + 1;
                if (row.Number("Уровень", 1) != level)
                    throw row.Error($"Ожидался уровень {level}");
                int cost = row.Number("Опыт с прошлого уровня", 0);
                if (level == 1 ? cost != 0 : cost <= previousCost)
                    throw row.Error("Для первого уровня нужно 0 опыта, затем всё больше с каждым уровнем");
                tables.thresholds.Add(total += cost);
                previousCost = cost;
            }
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
                throw new InvalidDataException($"{Abilities} - нужны строки burn и poison");
            foreach (var row in Rows(directory, Plants, "Растение", "Время роста, с", "Плодов за сбор", "Семян за сбор",
                         "Шанс мутации", "Стоимость покупки семян", "Стоимость продажи плода",
                         "Урон атаки", "Скорость атаки, с/атака", "Время роста в бою, раунды",
                         "Уровень для открытия", "опыт при взращивании", "Цена покупки в бою", "Цена продажи в бою"))
            {
                if (!crops.TryGetValue(row.Id, out var crop))
                    throw row.Error($"Неизвестный ID растения {row.Id}");
                if (!abilities.TryGetValue(row.Id, out var ability))
                    throw new InvalidDataException($"{Abilities} - нет ID {row.Id}");
                if (crop.MutationPool != null)
                    foreach (string id in crop.MutationPool.Ids)
                        if (pool.Find(id) == null)
                            throw new InvalidDataException($"{Mutations} - нет ID {id}");

                // Harvest rolls once per seed. Refuse accidental unbounded loops.
                int seeds = row.Number("Семян за сбор", 1, 10000);
                if (seeds + extraSeeds > 10000)
                    throw row.Error($"С учётом мутации «{pool.Find(Mutation.Spreader).DisplayName}» получается больше 10 000 семян");
                int damage = row.Number("Урон атаки", 1);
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
                    battleBuyPrice: row.Number("Цена покупки в бою", 1),
                    battleSellPrice: row.Number("Цена продажи в бою", 0)));
            }
            foreach (var pair in crops)
                if (!tables.changes.ContainsKey(pair.Value))
                    throw new InvalidDataException($"{Plants} - нет ID {pair.Key}");
            if (!tables.changes.Values.Any(c => c.UnlockLevel == 1))
                throw new InvalidDataException($"{Plants} - нужна хотя бы одна культура первого уровня");
            if (streamingAssets != null)
                tables.compost = ReadComposter(streamingAssets, tables.thresholds.Count);
            return tables;
        }

        internal static CompostRules ReadComposter(string directory, int maxLevel)
        {
            var tiers = new List<CompostRules.Tier>();
            foreach (var row in Rows(directory, ComposterFile, "Отсеки", "Уровень фермы", "Цена", "Время, с"))
            {
                if (row.Id != (tiers.Count + 1).ToString()) throw row.Error("Уровни должны идти с 1 по порядку");
                var tier = new CompostRules.Tier(row.Number("Уровень фермы", 1, maxLevel), row.Number("Цена", 1),
                    row.Number("Отсеки", 1, 3), row.Number("Время, с", 1));
                if (tiers.Count > 0 && (tier.Slots < tiers[^1].Slots || tier.Seconds > tiers[^1].Seconds ||
                    tier.Unlock < tiers[^1].Unlock || tier.Slots == tiers[^1].Slots && tier.Seconds == tiers[^1].Seconds))
                    throw row.Error("Улучшение должно добавлять отсеки или сокращать время");
                tiers.Add(tier);
            }
            if (tiers.Count != 3) throw new InvalidDataException($"{ComposterFile} - нужны уровни 1, 2 и 3");
            var rows = Rows(directory, ComposterFile, "Вместимость", "Вес семени", "Вес плода", "За уровень",
                "За мутацию", "Мутация", "Наследование", "Сокращение роста").ToArray();
            if (rows.Length != 1 || rows[0].Id != "base")
                throw new InvalidDataException($"{ComposterFile} - нужна одна строка base");
            var settings = rows[0];
            return new CompostRules(tiers.ToArray(), settings.Number("Вместимость", 1),
                settings.Number("Вес семени", 1), settings.Number("Вес плода", 1), settings.Number("За уровень", 1),
                settings.Number("За мутацию", 1), settings.Percent("Мутация"), settings.Percent("Наследование"),
                settings.Percent("Сокращение роста"));
        }

        public void Apply(Field field, double now)
        {
            field.KeepRipePlants(now);
            if (compost != null) field.Composter.Configure(compost);
            field.Effects = (Burn, Poison);
            ApplyDefinitions();
            field.ApplyLevels(thresholds);
        }

        public void ApplyDefinitions()
        {
            foreach (var pair in changes) pair.Key.ApplyBalance(pair.Value);
        }

        static string[] Cells(string line) => line.Trim().TrimStart('\uFEFF').Trim('|')
            .Split('|').Select(cell => cell.Trim()).ToArray();

        static IEnumerable<Row> Rows(string directory, string file, params string[] required)
        {
            string[] lines;
            try
            {
                lines = File.ReadAllLines(Path.Combine(directory, file), new UTF8Encoding(false, true));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is DecoderFallbackException)
            {
                throw new InvalidDataException($"{file} - ошибка чтения", ex);
            }

            int i = Array.FindIndex(lines, line => line.Contains("|") && Cells(line).Contains(required[0]));
            if (i < 0 || i + 1 >= lines.Length) throw new InvalidDataException($"{file} - нет таблицы со столбцом «{required[0]}»");
            var headers = Cells(lines[i]);
            if (headers.Distinct().Count() != headers.Length || headers.Any(string.IsNullOrEmpty))
                throw new InvalidDataException($"{file} - проверь заголовки");
            bool hasIds = file != Levels;
            foreach (string key in hasIds ? required.Append("ID") : required)
                if (!headers.Contains(key)) throw new InvalidDataException($"{file} - нет столбца «{key}»");
            var separator = Cells(lines[++i]);
            if (separator.Length != headers.Length || separator.Any(s => !Regex.IsMatch(s, "^:?-+:?$")))
                throw new InvalidDataException($"{file} - проверь разделитель таблицы");

            var ids = new HashSet<string>();
            int firstRow = i + 1;
            for (++i; i < lines.Length && !string.IsNullOrWhiteSpace(lines[i]); i++)
            {
                var cells = Cells(lines[i]);
                if (cells.Length != headers.Length)
                    throw new InvalidDataException($"{file}, строка {i + 1} - число ячеек");
                var row = new Row(file, i + 1, headers, cells);
                if (hasIds && (!Regex.IsMatch(row.Id, "^[a-zA-Z0-9_-]+$") || !ids.Add(row.Id)))
                    throw row.Error("Проверь ID");
                yield return row;
            }
            if (i == firstRow) throw new InvalidDataException($"{file} - нет строк с данными");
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
                if (name.Length == 0 || name.Contains('[') || name.Contains(']')) throw Error(column);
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
                    throw Error(key);
                return (int)(seconds * 1000);
            }

            public double Growth()
            {
                const string key = "Время роста, с";
                if (!double.TryParse(this[key].Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture, out double value) || !(value >= 0.1) || double.IsInfinity(value))
                    throw Error(key);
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
