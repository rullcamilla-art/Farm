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
        public const string Mutations = "таблица мутаций.md";
        public const string Folder = "Balance";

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

        public static BalanceTables Read(string directory, IReadOnlyDictionary<string, CropType> crops)
        {
            var mutations = new List<Mutation>();
            var colors = new HashSet<Color32>();
            long bonuses = 0, weights = 0;
            long maxMultiplier = 1;
            foreach (var row in Rows(directory, Mutations, "Мутация", "Вес", "Шанс наследования", "Доп. плоды",
                         "Множитель продажи плода"))
            {
                int weight = row.Number("Вес", 1);
                int extra = row.Number("Доп. плоды", 0);
                weights += weight;
                bonuses += extra;
                if (weights > int.MaxValue || bonuses >= int.MaxValue)
                    throw row.Error("Слишком большая сумма весов или бонусов");
                int multiplier = row.Number("Множитель продажи плода", 1);
                if (maxMultiplier > long.MaxValue / multiplier)
                    throw row.Error("Слишком большой множитель продажи");
                maxMultiplier *= multiplier;
                var color = row.BedColor();
                if (!colors.Add(color)) throw row.Error("Цвет грядки уже занят другой мутацией");
                mutations.Add(new Mutation(row.Id, row.Name("Мутация"), weight, row.Percent("Шанс наследования"),
                    extra, multiplier, color));
            }
            var pool = new MutationPool(mutations.ToArray());
            var tables = new BalanceTables();
            foreach (var row in Rows(directory, Plants, "Растение", "Время роста, с", "Плодов за сбор", "Семян за сбор",
                         "Шанс мутации", "Стоимость покупки семян", "Стоимость продажи плода",
                         "Урон атаки", "Скорость атаки, с/атака", "Время роста в бою, раунды"))
            {
                if (!crops.TryGetValue(row.Id, out var crop))
                    throw row.Error($"Неизвестный ID растения {row.Id}");
                if (crop.MutationPool != null)
                    foreach (string id in crop.MutationPool.Ids)
                        if (pool.Find(id) == null)
                            throw new InvalidDataException($"{Mutations} - нет ID {id}");

                // Harvest rolls once per seed. Refuse accidental unbounded loops.
                tables.changes.Add(crop, new CropType(row.Name("Растение"), row.Growth(),
                    row.Number("Семян за сбор", 1, 10000), row.Number("Плодов за сбор", 1, int.MaxValue - (int)bonuses),
                    row.Percent("Шанс мутации"), crop.Icon, pool, row.Number("Стоимость покупки семян", 1),
                    row.Number("Стоимость продажи плода", 1, (int)Math.Min(int.MaxValue, long.MaxValue / maxMultiplier)),
                    new AttackStats(row.Number("Урон атаки", 1), row.AttackInterval(),
                        row.Number("Время роста в бою, раунды", 0))));
            }
            foreach (var pair in crops)
                if (!tables.changes.ContainsKey(pair.Value))
                    throw new InvalidDataException($"{Plants} - нет ID {pair.Key}");
            return tables;
        }

        public void Apply(Field field, double now)
        {
            field.KeepRipePlants(now);
            ApplyDefinitions();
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

            int i = Array.FindIndex(lines, line => line.Contains("|"));
            if (i < 0 || i + 1 >= lines.Length) throw new InvalidDataException($"{file} - нет таблицы");
            var headers = Cells(lines[i]);
            if (headers.Distinct().Count() != headers.Length || headers.Any(string.IsNullOrEmpty))
                throw new InvalidDataException($"{file} - проверь заголовки");
            foreach (string key in required.Append("ID"))
                if (!headers.Contains(key)) throw new InvalidDataException($"{file} - нет столбца «{key}»");
            var separator = Cells(lines[++i]);
            if (separator.Length != headers.Length || separator.Any(s => !Regex.IsMatch(s, "^:?-+:?$")))
                throw new InvalidDataException($"{file} - проверь разделитель таблицы");

            var ids = new HashSet<string>();
            for (++i; i < lines.Length && !string.IsNullOrWhiteSpace(lines[i]); i++)
            {
                var cells = Cells(lines[i]);
                if (cells.Length != headers.Length)
                    throw new InvalidDataException($"{file}, строка {i + 1} - число ячеек");
                var row = new Row(file, i + 1, headers, cells);
                if (!Regex.IsMatch(row.Id, "^[a-zA-Z0-9_-]+$") || !ids.Add(row.Id))
                    throw row.Error("Проверь ID");
                yield return row;
            }
            if (ids.Count == 0) throw new InvalidDataException($"{file} - нет строк с данными");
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

            public int AttackInterval()
            {
                const string key = "Скорость атаки, с/атака";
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
