using System.Linq;
using UnityEngine;
using Shape = Farm.GardenGraphic.Shape;

namespace Farm
{
    internal sealed class HandbookWindow : GardenWindow
    {
        FarmHud hud;
        Field field;
        RectTransform entry, shade, panel, scroll, card;
        GardenGraphic[] rows;
        CropType[] crops;
        Mutation[] mutations;
        CropType crop;
        string mutationId;
        internal bool IsOpen => shade;

        internal void Bind(FarmHud owner, Field state, Font face, RectTransform shop)
        {
            hud = owner;
            field = state;
            font = face;
            entry = ActionButton(transform, "Handbook", "Справочник", 0, 0, 186, 53, Honey, Open);
            entry.anchorMin = shop.anchorMin;
            entry.anchorMax = shop.anchorMax;
            entry.anchoredPosition = shop.anchoredPosition + new Vector2(-9, -70);
            entry.SetAsFirstSibling();
            entry.GetChild(0).GetComponent<RectTransform>().anchoredPosition = new Vector2(21, 1);
            Book(entry, -62, 1);
            ShowEntry(!field.Guided);
        }

        static void Book(Transform parent, float x, float y)
        {
            var book = Box(parent, "Book", x, y, 34, 26, Pine, 4, Shape.Flat);
            for (int side = -1; side <= 1; side += 2)
            {
                var page = Box(book, "Page", side * 7.5f, 3, 14, 22, Cream, 3, Shape.Flat);
                page.localRotation = Quaternion.Euler(0, 0, side * 6);
                for (int i = 0; i < 3; i++)
                    Box(page, "Line", 0, 5 - 5 * i, 9, 2, Ink, 1, Shape.Flat);
            }
        }

        internal bool Hit(Vector2 point) => entry.gameObject.activeSelf &&
            RectTransformUtility.RectangleContainsScreenPoint(entry, point);

        internal void ShowEntry(bool visible) => entry.gameObject.SetActive(visible);

        void Open()
        {
            if (IsOpen || field.Guided || hud.InTournament) return;
            hud.CancelTool();
            shade = Box(transform, "HandbookWindow", 0, 0, 0, 0, new Color32(19,38,25,170), 0, Shape.Flat, true);
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            Refresh();
        }

        internal void Close()
        {
            Remove(shade);
            shade = panel = scroll = card = null;
            rows = null;
            crop = null;
            mutationId = null;
        }

        void Update()
        {
            if (IsOpen) Fit();
        }

        void Fit()
        {
            var size = shade.rect.size;
            panel.localScale = Vector3.one * Mathf.Min(1, size.x / (panel.rect.width + 30),
                size.y / (panel.rect.height + 30));
        }

        internal void Refresh()
        {
            if (!IsOpen) return;
            crops = field.Crops.OrderBy(c => c.UnlockLevel).ToArray();
            var pool = crops[0].MutationPool;
            mutations = pool.Ids.Select(pool.Find).ToArray();
            ShowTab(crop != null);
        }

        void ShowTab(bool plants)
        {
            if (plants != (crop != null)) scroll = null;
            Remove(panel);
            card = null;
            panel = Box(shade, "Panel", 0, 0, 1020, 636, Cream, 34);
            Book(panel, -447, 263);
            Label(panel, "Справочник", -318, 263, 210, 48, 32, Pine);
            ActionButton(panel, "Mutations", "Мутации", -10, 263, 210, 60, plants ? Toast : Green, () => ShowTab(false));
            ActionButton(panel, "Plants", "Растения", 214, 263, 210, 60, plants ? Green : Toast, () => ShowTab(true));
            ActionButton(panel, "Close", "×", 453, 263, 54, 54, Toast, Close);

            int count = plants ? crops.Length : mutations.Length;
            int selected = plants ? System.Array.IndexOf(crops, crop)
                : System.Array.FindIndex(mutations, m => m.Id == mutationId);
            rows = new GardenGraphic[count];
            var list = Node(panel, "List", -326, -39, 316, 504);
            var (items, top) = ScrollList(list, count, 7, 300, 72, 216, ref scroll, selected);
            for (int i = 0; i < count; i++)
            {
                int index = i;
                var row = Box(items, "Item" + i, 0, top - 72 * i, 294, 60, Toast, 20, Shape.Panel, true);
                rows[i] = row.GetComponent<GardenGraphic>();
                Listen(row, () => Select(index, plants));
                if (plants)
                {
                    Produce(row, crops[i], -114, 1, 43);
                    Label(row, crops[i].Name, 0, 1, 172, 44, 21, Ink, TextAnchor.MiddleLeft);
                    Label(row, $"Ур. {crops[i].UnlockLevel}", 112, 1, 58, 32, 16, Pine);
                }
                else
                {
                    Swatch(row, mutations[i], -113, 1);
                    Label(row, mutations[i].DisplayName, 22, 1, 216, 44, 21, Ink, TextAnchor.MiddleLeft);
                }
            }
            Select(Mathf.Max(0, selected), plants);
            Fit();
        }

        void Select(int index, bool plants)
        {
            for (int i = 0; i < rows.Length; i++)
                rows[i].color = i == index ? Green : Toast;
            Remove(card);
            card = Box(panel, "Details", 160, -39, 646, 510, Hex(0xFFFAE9), 23, Shape.Flat);
            crop = plants ? crops[index] : null;
            if (plants) ShowPlant();
            else
            {
                mutationId = mutations[index].Id;
                ShowMutation(mutations[index]);
            }
        }

        static void Swatch(Transform parent, Mutation mutation, float x, float y)
        {
            var rim = Box(parent, "Rim", x, y, 34, 34, Ink, 17, Shape.Flat);
            Box(rim, "BedColor", 0, 0, 29, 29, mutation.BedColor, 15, Shape.Flat);
            Box(rim, "Shine", -5, 6, 8, 5, new Color32(255,255,255,155), 3, Shape.Flat);
        }

        void Heading(string text, float y)
        {
            var strip = Box(card, "Heading", 0, y, 612, 36, Pine, 14, Shape.Flat);
            Label(strip, text, 0, 0, 590, 32, 19, Cream);
        }

        static string Percent(double value) => value > 0 && value < .005 ? "<0,01%" :
            value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + "%";

        void ShowMutation(Mutation mutation)
        {
            Swatch(card, mutation, -277, 218);
            Label(card, mutation.DisplayName, -65, 218, 364, 46, 28, Pine, TextAnchor.MiddleLeft);
            Label(card, $"Вес {mutation.Weight}", 225, 218, 150, 36, 19, Ink, TextAnchor.MiddleRight);
            Label(card, Effect(mutation), 0, 160, 594, 68, 20, Ink, TextAnchor.MiddleLeft).name = "Effect";

            int boosted = Mathf.Min(100, mutation.InheritanceChance + field.Composter.Rules.Inheritance);
            Label(card, $"Наследование {mutation.InheritanceChance}%   ·   С перегноем из семян {boosted}%",
                0, 103, 602, 32, 19, Pine).name = "Inheritance";
            Label(card, "При скрещивании передаются мутации обоих родителей.",
                0, 72, 600, 30, 18, Ink);
            Heading("Шанс этой мутации на одно семя без перегноя", 31);

            int half = (crops.Length + 1) / 2;
            float step = 240f / half;
            for (int i = 0; i < crops.Length; i++)
            {
                var c = crops[i];
                int line = i % half;
                var row = Box(card, "Chance" + i, i < half ? -154 : 154, 1 - (line + .5f) * step,
                    300, step - 1, line % 2 == 0 ? Hex(0xF5E9C7) : Hex(0xFFFAE9), 8, Shape.Flat);
                Produce(row, c, -129, 0, step - 2);
                Label(row, c.Name, -26, 0, 164, step - 2, 18, Ink, TextAnchor.MiddleLeft);
                var chance = c.MutationPool.BaseChancePercent(c, mutation, field.MutationBonus);
                Label(row, c.CanInherit(mutation.Id) ? Percent(chance) : "Недоступно",
                    97, 0, 96, step - 2, 18, Pine, TextAnchor.MiddleRight).name = "Value";
            }
        }

        string Effect(Mutation m) => m.Id switch
        {
            Mutation.Fertility => $"+{m.ExtraFruits} к числу плодов при сборе урожая. Бонус действует и при скрещивании.",
            Mutation.GoldRush => $"Цена золотого плода ×{m.SaleMultiplier}. Если растение созрело до боя, оно приносит +{m.FertilizerPerRound} удобр. перед следующим магазином.",
            Mutation.Spreader => $"Семян за сбор +{m.Power}. При скрещивании бонус действует один раз, даже если он есть у обоих родителей.",
            Mutation.Toxicity => $"Каждый удар даёт +{m.Power} к яду даже по броне. " + Periodic(field.Effects.poison),
            Mutation.Vampire => $"Герой восстанавливает {m.Power}% здоровья, которое противник потерял от прямого удара. Урон по броне не лечит.",
            Mutation.Predator => $"+{m.Power} к урону каждого удара. Бонус прибавляется до усиления от мутации «{crops[0].MutationPool.Find(Mutation.Overexpression).DisplayName}».",
            Mutation.Overexpression => $"Урон и сила способности растут на {m.Power}%. Скорость, шанс ответа и сила других мутаций не меняются.",
            _ => throw new System.ArgumentException(m.Id)
        };

        static string Periodic(PeriodicStats stats) =>
            $"Каждое очко наносит {stats.Damage} урона раз в {stats.IntervalMs / 1000d:0.###} с. Всего срабатываний {stats.Ticks}.";

        void Stat(int column, float y, string title, string value)
        {
            float x = column == 0 ? -155 : 155;
            Label(card, title, x - 49, y, 188, 31, 18, Ink, TextAnchor.MiddleLeft);
            Label(card, value, x + 96, y, 100, 31, 19, Pine, TextAnchor.MiddleRight);
        }

        void ShowPlant()
        {
            Produce(card, crop, -265, 211, 76);
            Label(card, crop.Name, -53, 211, 332, 48, 30, Pine, TextAnchor.MiddleLeft);
            Label(card, $"С уровня {crop.UnlockLevel}", 204, 211, 185, 42, 21, Ink, TextAnchor.MiddleRight);
            Heading("Ферма", 152);
            string growthTime = crop.GrowthSeconds % 60 == 0 ? FarmHud.FormatGrowthTime(crop.GrowthSeconds)
                : $"{crop.GrowthSeconds:0.###} с";
            Stat(0, 111, "Время роста", growthTime);
            Stat(1, 111, "Опыт за сбор", $"+{crop.HarvestExperience}");
            Stat(0, 75, "Плодов за сбор", crop.CropYield.ToString());
            Stat(1, 75, "Семян за сбор", crop.SeedYield.ToString());
            Stat(0, 39, "Продажа плода", $"{crop.FruitPrice} мон.");
            Stat(1, 39, "Покупка семени", $"{field.ShopPrice(crop.SeedPrice)} мон.");
            Stat(0, 3, "Шанс мутации", $"{field.MutationChance(crop)}%");
            Stat(1, 3, "С перегноем из семян", $"{Mathf.Min(100, field.MutationChance(crop) + field.Composter.Rules.Mutation)}%");
            var total = crops.Where(c => c.UnlockLevel <= field.Level).Sum(c => c.DailyWeight);
            string chance = crop.UnlockLevel > field.Level ? "Закрыто" : Percent(100d * crop.DailyWeight / total);
            Stat(0, -33, "Вес в наградах", crop.DailyWeight.ToString());
            Stat(1, -33, "Шанс в наградах", chance);
            var plant = new Variety(crop);
            var rules = field.Composter.Rules;
            Stat(0, -69, "В компостер · плод", rules.Weight(plant, CompostKind.Fruit).ToString());
            Stat(1, -69, "В компостер · семя", rules.Weight(plant, CompostKind.Seed).ToString());

            Heading("Турнир", -111);
            var stats = crop.Battle;
            string timing = stats.Ability.Passive ? "Пассивно" : $"Раз в {stats.IntervalMs / 1000d:0.###} с";
            Label(card, $"{timing}   ·   {TournamentWindow.DescribeAction(stats)}", 0, -149, 595, 34, 21, Pine);
            string growth = stats.Growth == 0 ? "Созревает сразу" : $"Рост за {stats.Growth} раундов";
            if (stats.Growth % 100 is not (11 or 12 or 13 or 14))
            {
                if (stats.Growth % 10 == 1) growth = $"Рост за {stats.Growth} раунд";
                if (stats.Growth % 10 is 2 or 3 or 4) growth = $"Рост за {stats.Growth} раунда";
            }
            Label(card, $"{growth}   ·   Покупка {crop.BattleBuyPrice}   ·   Продажа {crop.BattleSellPrice}  (удобрения)",
                0, -185, 598, 30, 18, Ink);
            Label(card, BattleNote(stats.Ability), 0, -222, 595, 39, 17, Ink);
        }

        string BattleNote(Ability ability) => ability.Action switch
        {
            BattleAction.Ignite => Periodic(field.Effects.burn),
            BattleAction.Armor => "Защищает своего героя вместо обычного удара.",
            BattleAction.Extinguish => "Снимает очки поджога со своего героя вместо удара.",
            BattleAction.Block => "Блокирует случайное зрелое растение соперника.",
            BattleAction.Counter => "Возвращает часть потерянного от удара здоровья в виде урона.",
            BattleAction.Cross or BattleAction.Diagonal => "Ускоряет соседей. Бонусы нескольких растений складываются.",
            BattleAction.BreakArmor => "Дополнительный урон действует только на броню.",
            _ => "Обычная атака сначала снимает броню, затем здоровье."
        };
    }
}
