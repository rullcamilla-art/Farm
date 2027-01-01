using UnityEngine;
using UnityEngine.UI;
using Shape = Farm.GardenGraphic.Shape;

namespace Farm
{
    internal sealed class LeagueWindow : GardenWindow
    {
        Field field;
        FarmHud hud;
        RectTransform entry, shade, panel;
        GardenGraphic icon;
        Text title;
        internal bool IsOpen => shade;

        internal void Bind(FarmHud owner, Field state, Font face, RectTransform shop)
        {
            hud = owner;
            field = state;
            font = face;
            entry = ActionButton(transform, "Leagues", "", 0, 0, 186, 54, Cream, Open);
            entry.anchorMin = shop.anchorMin;
            entry.anchorMax = shop.anchorMax;
            entry.anchoredPosition = shop.anchoredPosition + new Vector2(-9, -134);
            entry.SetAsFirstSibling();
            title = entry.GetChild(0).GetComponent<Text>();
            title.rectTransform.anchoredPosition = new Vector2(20, 1);
            title.rectTransform.sizeDelta = new Vector2(130, 42);
            icon = LeagueBadge(entry, 0, -63, 1, 44);
            Refresh();
            ShowEntry(!field.Guided);
        }

        internal bool Hit(Vector2 point) => entry.gameObject.activeSelf &&
            RectTransformUtility.RectangleContainsScreenPoint(entry, point);

        internal void ShowEntry(bool visible) => entry.gameObject.SetActive(visible && field.CurrentLeague != null);

        void Open()
        {
            if (IsOpen || field.Guided || hud.InTournament) return;
            hud.CancelTool();
            shade = Box(transform, "LeagueWindow", 0, 0, 0, 0, new Color32(19,38,25,170), 0, Shape.Flat, true);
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
            if (IsOpen) Fit();
        }

        void Fit()
        {
            var size = shade.rect.size;
            panel.localScale = Vector3.one * Mathf.Min(1, size.x / 970, size.y / 656);
        }

        internal void Refresh()
        {
            var current = field.CurrentLeague;
            if (current == null) return;
            title.text = current.Name;
            icon.variant = (int)current.Icon;
            icon.SetVerticesDirty();
            if (!IsOpen) return;

            Remove(panel);
            panel = Box(shade, "Panel", 0, 0, 940, 626, Cream, 34);
            Label(panel, "Рейтинговые лиги", -227, 260, 406, 52, 34, Pine, TextAnchor.MiddleLeft);
            var score = Box(panel, "Score", 221, 260, 302, 50, Pine, 25, Shape.Flat);
            Label(score, $"Рейтинг {field.Rating}", 0, 0, 278, 42, 24, Cream);
            ActionButton(panel, "Close", "×", 414, 260, 54, 54, Toast, Close);

            Label(panel, "Лига", -286, 201, 202, 32, 19, Ink);
            Label(panel, "Рост за раунд", -88, 201, 146, 32, 18, Ink);
            Label(panel, "Скидка", 42, 201, 98, 32, 18, Ink);
            Label(panel, "Мутация", 148, 201, 108, 32, 18, Ink);
            Label(panel, "За открытие", 317, 201, 206, 32, 18, Ink);
            League next = null;
            for (int i = 0; i < field.Leagues.Count; i++)
            {
                var league = field.Leagues[i];
                if (league.Threshold > field.Rating && next == null) next = league;
                var row = Box(panel, "League" + (i + 1), 0, 142 - i * 82, 880, 76,
                    league == current ? Hex(0xD5EF9E) : Hex(0xFFFAE9), 18, Shape.Flat);
                LeagueBadge(row, (int)league.Icon, -395, 0, 64);
                Label(row, league.Name, -260, 13, 196, 32, 23, Pine, TextAnchor.MiddleLeft);
                string threshold = $"от {league.Threshold}" + (league == current ? "  ·  Вы здесь" : "");
                Label(row, threshold, -260, -15, 196, 26, 17, Ink, TextAnchor.MiddleLeft);
                Label(row, $"{league.Minutes} мин", -88, 0, 136, 44, 21, Pine);
                Label(row, $"{league.Discount}%", 42, 0, 92, 44, 21, Pine);
                Label(row, $"+{league.MutationBonus} п.п.", 148, 0, 108, 44, 20, Pine);
                if (league.SeedCount == 0)
                {
                    Label(row, "-", 317, 0, 100, 46, 22, Ink);
                    continue;
                }
                Produce(row, league.Reward, 242, 0, 48);
                bool received = (field.Profile.leagueAwards & league.Flag) != 0;
                Label(row, $"{league.Reward.Name} ×{league.SeedCount}", 348, received ? 12 : 0,
                    154, 34, 20, Ink, TextAnchor.MiddleLeft);
                if (received) Label(row, "Получено", 348, -15, 154, 26, 16, Pine, TextAnchor.MiddleLeft);
            }

            string goal = next == null ? "Вы в высшей лиге" :
                $"До лиги «{next.Name}» осталось {next.Threshold - field.Rating} очк.";
            Label(panel, goal, 0, -258, 850, 46, 24, Pine);
            Fit();
        }
    }
}
