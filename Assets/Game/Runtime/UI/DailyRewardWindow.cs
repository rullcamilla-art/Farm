using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Shape = Farm.GardenGraphic.Shape;

namespace Farm
{
    public sealed class DailyRewardWindow : GardenWindow
    {
        FarmHud hud;
        Field field;
        RectTransform entry, alert, shade, panel;
        int displayedDate;
        internal bool IsOpen => shade;

        internal void Bind(FarmHud owner, Field state, Font face, RectTransform seeds)
        {
            hud = owner;
            field = state;
            font = face;
            entry = ActionButton(transform, "DailyRewards", "Награды", 0, 0, 170, 53, Honey, Open);
            entry.anchorMin = seeds.anchorMin;
            entry.anchorMax = seeds.anchorMax;
            entry.anchoredPosition = seeds.anchoredPosition + new Vector2(-10, -70);
            entry.SetAsFirstSibling();
            entry.GetChild(0).GetComponent<RectTransform>().anchoredPosition = new Vector2(18, 1);
            Icon(entry, Shape.Sun, -54, 1, 44);
            alert = Box(entry, "Available", 72, 18, 28, 28, Hex(0xCA4327), 14);
            Label(alert, "!", 0, 1, 22, 24, 20, Cream);
            ShowEntry(!field.Guided);
        }

        internal bool Hit(Vector2 point) => entry.gameObject.activeSelf &&
            RectTransformUtility.RectangleContainsScreenPoint(entry, point);

        internal void ShowEntry(bool visible)
        {
            entry.gameObject.SetActive(visible);
            if (visible) alert.gameObject.SetActive(field.Daily.Available(FarmClock.LocalDay));
        }

        void Open()
        {
            if (IsOpen || field.Guided || hud.InTournament) return;
            hud.CancelTool();
            shade = Box(transform, "DailyCalendar", 0, 0, 0, 0, new Color32(19,38,25,170), 0, Shape.Flat, true);
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            Refresh();
        }

        internal void Close()
        {
            Remove(shade);
            shade = panel = null;
        }

        void Update()
        {
            if (!IsOpen) return;
            if (displayedDate != FarmClock.LocalDay) Refresh();
            Fit();
        }

        void Fit()
        {
            var size = shade.rect.size;
            panel.localScale = Vector3.one * Mathf.Min(1, size.x / (panel.rect.width + 30), size.y / (panel.rect.height + 30));
        }

        internal void Refresh(string receipt = null)
        {
            if (!IsOpen) return;
            Remove(panel);
            displayedDate = FarmClock.LocalDay;
            int current = field.Daily.Day(displayedDate);
            bool ready = field.Daily.Available(displayedDate);
            panel = Box(shade, "Panel", 0, 0, 974, 462, Cream, 34);
            var title = Box(panel, "Title", 0, 188, 440, 62, Pine, 30, Shape.Flat);
            Icon(title, Shape.Sun, -185, 0, 54);
            Label(title, "Ежедневные награды", 18, 1, 370, 45, 31, Cream);
            ActionButton(panel, "Close", "×", 440, 184, 50, 50, Toast, Close);
            Label(panel, "Забирайте награду каждый день. После пропуска серия начнётся заново.",
                0, 128, 910, 34, 20, Ink);
            for (int day = 1; day <= DailyReward.Days; day++)
                Card(day, current, ready);

            string info = receipt ?? (ready
                ? $"Семена выбираются случайно из доступных на вашем уровне · Ур. {field.Level}"
                : displayedDate < field.Daily.LastDate ? "Награда уже получена. Проверьте дату устройства."
                : current == DailyReward.Days ? "Все награды получены! Завтра начнётся новая серия."
                : "Сегодняшняя награда получена. Следующая откроется в полночь.");
            Label(panel, info, 0, -103, 905, 59, 21, Pine).name = "Info";
            if (ready)
                ActionButton(panel, "Claim", "Забрать", 0, -176, 296, 67, Green, Claim);
            else
                ActionButton(panel, "Done", "Готово", 0, -176, 246, 64, Honey, Close);
            Fit();
        }

        void Card(int day, int current, bool ready)
        {
            var reward = field.DailyRewards[day - 1];
            bool active = current == day && ready;
            bool claimed = day < current || day == current && !ready;
            float x = (day - 4) * 132;
            var card = Box(panel, $"Day{day}", x, 20, 122, 172,
                active ? Honey : claimed ? Hex(0xCAE89C) : Toast, 20);
            Label(card, $"День {day}", 0, 61, 110, 30, 20, Ink);
            var badge = Node(card, "Icon", 0, 14, 54, 54).gameObject.AddComponent<Badge>();
            badge.SetKind(reward.Seeds ? Badge.Kind.Seed : Badge.Kind.Clock);
            badge.raycastTarget = false;
            int count = reward.Count(field.OpenPlotsAt(field.Level));
            Label(card, $"{(reward.Seeds ? "Семена" : "Часы")} ×{count}", 0, -29, 112, 30, 18, Ink);
            if (active || claimed)
            {
                var status = Box(card, "Status", 0, -60, 106, 28, Pine, 14, Shape.Flat);
                Label(status, claimed ? "Получено" : "Сегодня", 0, 0, 98, 25, 16, Cream);
            }
            else if (day == current + 1 && !ready)
                Label(card, "Завтра", 0, -60, 108, 25, 16, Pine);
        }

        void Claim()
        {
            int today = FarmClock.LocalDay;
            if (today != displayedDate || !field.Daily.Available(today))
            {
                Refresh();
                return;
            }
            int clocks = field.Clocks;
            if (!field.TryClaimDailyReward(today, out var seeds))
            {
                Refresh("Недостаточно места для награды");
                return;
            }
            hud.Refresh();
            string items = seeds == null ? $"Часы ×{field.Clocks - clocks}" :
                string.Join("   ·   ", seeds.Select(s => $"{s.Variety.Crop.Name} ×{s.Count}"));
            Refresh("Получено   " + items);
        }
    }
}
