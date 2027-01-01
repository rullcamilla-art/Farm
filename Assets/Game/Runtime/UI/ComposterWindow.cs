using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Shape = Farm.GardenGraphic.Shape;
using static Farm.CompostKind;

namespace Farm
{
    internal sealed class ComposterWindow : GardenWindow
    {
        FarmHud hud;
        Field field;
        Composter machine;
        ShopWindow shop;
        MeshFilter model;
        Mesh modelMesh;
        Camera cameraView;
        RectTransform entry, shade, panel, scroll;
        Text sign;
        int selected;
        CompostKind tab = Seed;
        readonly Text[] timers = new Text[3];
        readonly RectTransform[] bars = new RectTransform[3];
        int ready;
        double nextTick;
        bool choosingFertilizer;
        public bool HasWindow => shade;
        public bool IsOpen => HasWindow && !choosingFertilizer;
        internal RectTransform Entry => entry;
        static double Now => FarmClock.Seconds;

        public void Bind(FarmHud owner, Field state, ShopWindow market, Font face, Camera view, Transform bed)
        {
            hud = owner;
            field = state;
            machine = field.Composter;
            shop = market;
            font = face;
            cameraView = view;
            model = ComposterView.Create(bed);
            modelMesh = model.sharedMesh;
            entry = Node(transform, "Composter", 0, 0, 160, 183);
            entry.SetAsFirstSibling();
            var hit = entry.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var button = entry.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(Open);
            var plate = Box(entry, "Sign", 0, -70, 160, 41, Honey, 20);
            sign = Label(plate, "", 0, 1, 150, 34, 19, Ink);
            ShowEntry(true);
        }

        void OnDestroy()
        {
            if (modelMesh) Destroy(modelMesh);
        }

        public bool Hit(Vector2 point) => entry.gameObject.activeSelf &&
            RectTransformUtility.RectangleContainsScreenPoint(entry, point);

        public void ShowEntry(bool visible)
        {
            bool owned = machine.Level > 0;
            model.gameObject.SetActive(owned);
            entry.gameObject.SetActive(owned && visible);
            if (!owned || !visible) return;
            float pixels = cameraView.pixelHeight / (2 * cameraView.orthographicSize);
            entry.position = cameraView.WorldToScreenPoint(model.transform.position) + Vector3.up * (.36f * pixels);
            entry.localScale = Vector3.one * (pixels / (78 * transform.lossyScale.y));
            if (Now < nextTick) return;
            nextTick = Now + .25;
            int count = ReadyCount();
            sign.text = count > 0 ? $"Готово · {count}" : "Компостер";
        }

        int ReadyCount()
        {
            int count = 0;
            foreach (var bin in machine.Bins)
                if (bin.Ready(Now)) count++;
            return count;
        }

        void Open()
        {
            if (HasWindow) return;
            hud.CancelTool();
            nextTick = 0;
            OpenShade("Compost");
            SelectBin(selected);
        }

        void OpenShade(string name)
        {
            shade = Box(transform, name, 0, 0, 0, 0, new Color32(19,38,25,170), 0, Shape.Flat, true);
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
        }

        internal void ChooseFertilizer(int plot)
        {
            double now = Now;
            if (HasWindow || !machine.CanApply(plot, now)) return;
            choosingFertilizer = true;
            OpenShade("Fertilizer");
            panel = Box(shade, "Panel", 0, 0, 580, 320, Cream, 30);
            var plant = field.PlantedAt(plot);
            bool allPlots = machine.Current.AllPlots;
            if (!allPlots) Produce(panel, plant, -230, 93, 65);
            Label(panel, allPlots ? "Все грядки" : plant.Crop.Name, -17, 114, 322, 38, 29, Ink);
            Label(panel, "Выберите перегной", -17, 80, 322, 33, 22, Pine);
            ActionButton(panel, "Close", "×", 239, 109, 49, 48, Toast, Close);
            Option(Seed, 9, machine.Seeds);
            Option(Fruit, -94, machine.Fruits);
            Fit();

            void Option(CompostKind kind, int y, int count)
            {
                var row = Box(panel, $"Stock{kind}", 0, y, 520, 92, StockColor(kind), 17, Shape.Flat);
                Label(row, StockTitle(kind, count), -85, 21, 308, 32, 21, Ink, TextAnchor.MiddleLeft);
                Label(row, Effect(kind), -85, -17, 308, 46, 17, Pine, TextAnchor.MiddleLeft);
                ActionButton(row, kind.ToString(), "Внести", 176, 0, 128, 51, Green, () =>
                {
                    bool applied = machine.Apply(plot, kind, Now);
                    Close();
                    string success = allPlots ? "Перегной внесён на все подходящие грядки" : "Перегной внесён";
                    hud.BalanceStatus(applied ? success : "Растение уже нельзя удобрить");
                }, machine.CanApply(plot, kind, now));
            }
        }

        public void Close()
        {
            Remove(shade);
            shade = panel = scroll = null;
            choosingFertilizer = false;
            nextTick = 0;
        }

        void SelectBin(int index)
        {
            selected = Math.Min(index, machine.Bins.Count - 1);
            scroll = null;
            Refresh();
        }

        static string TimeLeft(double seconds)
        {
            int total = (int)Math.Ceiling(seconds);
            return $"{total/60}:{total%60:00}";
        }

        void Update()
        {
            if (!HasWindow) return;
            Fit();
            if (choosingFertilizer || Now < nextTick) return;
            if (ready != ReadyCount()) Refresh();
            else UpdateTimers();
        }

        void Fit()
        {
            var size = ((RectTransform)transform).rect.size;
            panel.localScale = Vector3.one * Mathf.Min(1, size.x/(panel.rect.width + 30), size.y/(panel.rect.height + 30));
        }

        void UpdateTimers()
        {
            double now = Now;
            nextTick = now + .2;
            for (int i = 0; i < machine.Bins.Count; i++)
            {
                var bin = machine.Bins[i];
                if (!bin.Full || bin.Ready(now)) continue;
                double left = bin.Remaining(now);
                timers[i].text = $"Осталось {TimeLeft(left)}";
                bars[i].sizeDelta = new Vector2(Mathf.Max(10, 308 * (1 - (float)left/bin.Duration)), 12);
            }
        }

        public void Refresh()
        {
            if (!IsOpen) return;
            Remove(panel);
            selected = Math.Min(selected, machine.Bins.Count - 1);
            if (machine.Bins[selected].Kind != None) tab = machine.Bins[selected].Kind;
            ready = ReadyCount();
            panel = Box(shade, "Panel", 0, 0, 1000, 674, Cream, 30);
            Fit();
            Label(panel, $"Компостер  ·  Ур. {machine.Level}", -278, 286, 380, 52, 33, Ink);
            Label(panel, $"Цикл {TimeLeft(machine.Current.Seconds)}   ·   1 порция", 42, 285, 250, 40, 20, Pine);
            if (machine.Next != null)
                ActionButton(panel, "Upgrade", $"Улучшить · {field.ShopPrice(machine.Next.Price)} мон.", 275, 286, 212, 48, Honey,
                    () => { Close(); shop.OpenComposter(); });
            else Label(panel, "Макс. уровень", 275, 286, 210, 40, 20, Pine);
            ActionButton(panel, "Close", "×", 440, 286, 52, 50, Toast, Close);
            for (int i = 0; i < machine.Bins.Count; i++) DrawBin(i);
            for (int i = machine.Bins.Count; i < machine.Rules.Tiers[^1].Slots; i++)
            {
                int tier = Array.FindIndex(machine.Rules.Tiers, t => t.Slots > i) + 1;
                var locked = Box(panel, $"Locked{i}", -286, 175 - 128*i, 360, 110, Hex(0xEFE2BE), 18, Shape.Flat);
                Label(locked, $"Отсек {i+1}", 0, 17, 308, 32, 21, Ink);
                Label(locked, $"Откроется на ур. {tier} компостера", 0, -17, 308, 30, 17, Pine);
            }
            DrawSource();
            DrawStock(Seed, -235, machine.Seeds);
            DrawStock(Fruit, 235, machine.Fruits);
            string instruction = machine.Current.AllPlots
                ? "Нажмите на растущее растение. Одна порция удобрит все подходящие грядки."
                : "Нажмите на растущее растение на ферме, чтобы внести одну порцию.";
            Label(panel, instruction, 0, -302, 940, 34, 18, Pine);
            UpdateTimers();
        }

        void DrawBin(int i)
        {
            var bin = machine.Bins[i];
            var row = Box(panel, $"Bin{i}", -286, 175 - 128*i, 360, 114, i == selected ? Hex(0xD6E99A) : Toast,
                18, Shape.Panel, true);
            Listen(row, () => SelectBin(i));
            string kind = bin.Kind == None ? "Пусто" : bin.Kind == Seed ? "Семена" : "Плоды";
            Label(row, $"Отсек {i+1}  ·  {kind}", -28, 29, 250, 34, 22, Ink, TextAnchor.MiddleLeft);
            if (i == selected)
            {
                Box(row, "Leaf", 131, 27, 38, 38, Hex(0x498333), 0, Shape.Leaf).GetComponent<GardenGraphic>().variant = -40;
                Box(row, "Leaf", 112, 23, 24, 24, Hex(0x77AC35), 0, Shape.Leaf).GetComponent<GardenGraphic>().variant = 42;
            }
            if (bin.Ready(Now))
            {
                ActionButton(row, "Collect", "Забрать перегной", 0, -15, 308, 49, Green, () =>
                {
                    if (machine.Collect(i, Now)) SelectBin(i);
                });
                return;
            }
            int capacity = bin.Kind == None ? machine.Current.Capacity : bin.Capacity;
            timers[i] = Label(row, $"Вес  {bin.Fill} / {capacity}", 0, -3, 308, 27, 18, Pine, TextAnchor.MiddleLeft);
            Box(row, "Track", 0, -30, 308, 12, Hex(0xB39362), 6, Shape.Flat);
            float width = Mathf.Max(10, 308f * bin.Fill/capacity);
            bars[i] = Box(row, "Progress", -154, -30, width, 12, bin.Full ? Pine : Hex(0x599735), 6, Shape.Flat);
            bars[i].pivot = new Vector2(0, .5f);
            bars[i].gameObject.SetActive(bin.Fill > 0);
        }

        void DrawSource()
        {
            var bin = machine.Bins[selected];
            var area = Box(panel, "Source", 195, 47, 540, 370, Toast, 20, Shape.Flat);
            if (bin.Full)
            {
                Icon(area, Shape.Sack, 0, 65, 98);
                string type = bin.Kind == Seed ? "семян" : "плодов";
                Label(area, $"Перегной из {type}", 0, -14, 490, 44, 27, Ink);
                Label(area, bin.Ready(Now) ? "Заберите порцию из отсека." : "Переработка идёт даже при закрытой игре.",
                    0, -67, 470, 68, 20, Pine);
                return;
            }
            void Tab(CompostKind kind, string title, int x)
            {
                ActionButton(area, kind.ToString(), title, x, 143, 242, 48, tab == kind ? Green : Cream,
                    () => { tab = kind; scroll = null; Refresh(); }, bin.Kind == None || bin.Kind == kind);
            }
            Tab(Seed, "Семена", -126);
            Tab(Fruit, "Плоды", 126);
            var storage = tab == Seed ? field.SeedStorage : field.FruitStorage;
            var slots = storage.Slots.OrderBy(s => s.Variety.Crop.UnlockLevel)
                .ThenByDescending(s => s.Variety.Mutations.Count).ThenBy(s => s.Variety.MutationNames, StringComparer.Ordinal).ToArray();
            if (slots.Length == 0)
                Label(area, tab == Seed ? "В хранилище нет семян." : "В хранилище нет плодов.", 0, 0, 440, 78, 22, Ink);
            var (items, top) = ScrollList(area, slots.Length, 3, 488, 78, 65, ref scroll);
            for (int j = 0; j < slots.Length; j++)
            {
                var slot = slots[j];
                var plant = slot.Variety;
                int limit = machine.LoadLimit(selected, tab, slot);
                long weight = machine.Rules.Weight(plant, tab);
                var row = Box(items, $"Item{j}", 0, top-j*78, 488, 72, Hex(0xFFFCED), 14, Shape.Flat);
                Produce(row, plant, -209, 0, 54);
                Label(row, $"{plant.Crop.Name} × {slot.Count}", -60, 16, 226, 30, 20, Ink, TextAnchor.MiddleLeft);
                string detail = plant.Mutations.Count > 0 ? plant.MutationNames : tab == Seed ? "Обычные семена" : "Обычный плод";
                Label(row, detail, -60, -14, 226, 36, 16, Pine, TextAnchor.MiddleLeft);
                Label(row, $"Вес\n{weight}", 83, 0, 54, 60, 17, Pine);
                void Add(int count)
                {
                    if (!machine.Load(selected, tab, slot, count, Now)) return;
                    hud.Refresh();
                    Refresh();
                }
                ActionButton(row, "One", "+1", 140, 0, 54, 46, Green, () => Add(1), limit > 0);
                if (limit > 1) ActionButton(row, "Max", $"+{limit}", 202, 0, 58, 46, Honey, () => Add(limit));
            }
            Label(area, "Заполните отсек для запуска. Лишний вес сгорит.", 0, -150, 505, 44, 17, Pine);
        }

        void DrawStock(CompostKind kind, int x, int count)
        {
            var area = Box(panel, "Stock" + kind, x, -215, 460, 116, StockColor(kind), 18, Shape.Flat);
            Label(area, StockTitle(kind, count), 0, 25, 400, 34, 21, Ink);
            Label(area, Effect(kind), 0, -17, 400, 52, 17, Pine);
        }

        static Color32 StockColor(CompostKind kind) => kind == Seed ? Hex(0xD6E99A) : Hex(0xFFDC97);

        static string StockTitle(CompostKind kind, int count) =>
            $"Перегной из {(kind == Seed ? "семян" : "плодов")}  × {count}";

        string Effect(CompostKind kind) => kind == Seed
            ? $"Мутация +{machine.Rules.Mutation} п. п.\nили наследование +{machine.Rules.Inheritance} п. п."
            : $"Время роста -{machine.Rules.Growth}%\nот полного срока";
    }
}
