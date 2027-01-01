using System.Collections.Generic;
using UnityEngine;
using Shape = Farm.GardenGraphic.Shape;

namespace Farm
{
    internal sealed class LevelWindow : GardenWindow
    {
        Field field;
        RectTransform shade, panel, scroll;
        internal bool IsOpen => shade;

        internal void Open(Field state, Font face)
        {
            field = state;
            font = face;
            shade = Box(transform, "LevelWindow", 0, 0, 0, 0, new Color32(19,38,25,170), 0, Shape.Flat, true);
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            Refresh();
        }

        internal void Close()
        {
            Remove(shade);
            shade = panel = scroll = null;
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
            bool firstOpen = !panel;
            Remove(panel);
            panel = Box(shade, "Panel", 0, 0, 830, 628, Cream, 34);
            Label(panel, "Уровни фермы", -216, 262, 316, 52, 34, Pine, TextAnchor.MiddleLeft);
            string progress = field.AtMaxLevel ? "Максимум" : $"{field.LevelProgress}/{field.LevelCost} опыта";
            var current = Box(panel, "Current", 145, 262, 334, 48, Pine, 24, Shape.Flat);
            Label(current, $"Ур. {field.Level}  ·  {progress}", 0, 0, 312, 42, 21, Cream);
            ActionButton(panel, "Close", "×", 360, 262, 54, 54, Toast, Close);
            Label(panel, "Уровень", -323, 207, 114, 36, 18, Ink);
            Label(panel, "Открывается", -124, 207, 240, 36, 18, Ink, TextAnchor.MiddleLeft);
            Label(panel, "Опыт с прошлого уровня", 251, 207, 244, 36, 18, Ink);

            const int visible = 7, step = 66;
            var (items, top) = ScrollList(panel, field.MaxLevel, visible, 756, step, 146, ref scroll);
            if (scroll && firstOpen)
                scroll.anchoredPosition = Vector2.up * Mathf.Clamp(field.Level - 3, 0, field.MaxLevel - visible) * step;
            for (int level = 1; level <= field.MaxLevel; level++)
            {
                bool active = level == field.Level;
                var row = Box(items, "Level" + level, 0, top - (level - 1) * step, 752, 58,
                    active ? Hex(0xDBF2B7) : Hex(0xFFFAE9), 18, Shape.Flat);
                var number = Box(row, "Number", -315, 0, 92, 40,
                    active ? Green : level < field.Level ? Pine : Toast, 20, Shape.Flat);
                Label(number, level.ToString(), 0, 0, 86, 38, 23, level < field.Level ? Cream : Ink);
                DrawUnlocks(row, level);
                Label(row, level == 1 ? "Старт" : field.ExperienceForLevel(level).ToString(),
                    259, 0, 186, 44, 21, Pine);
            }
            Fit();
        }

        void DrawUnlocks(RectTransform row, int level)
        {
            var names = new List<string>();
            foreach (var crop in field.Crops)
            {
                if (crop.UnlockLevel != level) continue;
                if (names.Count == 0) Produce(row, crop, -213, 0, 46);
                names.Add(crop.Name);
            }
            int plots = field.OpenPlotsAt(level);
            int added = level == 1 ? 0 : plots - field.OpenPlotsAt(level - 1);
            if (added > 0) names.Add($"+{added} грядок (всего {plots})");
            var tiers = field.Composter.Rules?.Tiers;
            for (int i = 0; tiers != null && i < tiers.Length; i++)
            {
                if (tiers[i].Unlock != level) continue;
                if (names.Count == 0)
                {
                    var icon = Node(row, "Composter", -213, 0, 46, 46).gameObject.AddComponent<Badge>();
                    icon.SetKind(Badge.Kind.Composter);
                    icon.raycastTarget = false;
                }
                names.Add(i == 0 ? "Компостер" : $"Компостер ур. {i + 1}");
            }
            Label(row, names.Count == 0 ? "-" : string.Join(", ", names), -8, 0, 346, 52, 21,
                Ink, TextAnchor.MiddleLeft).name = "Unlocks";
        }
    }
}
