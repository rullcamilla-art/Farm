using System;
using UnityEngine;
using UnityEngine.UI;
using Shape = Farm.GardenGraphic.Shape;

namespace Farm
{
    internal sealed class TelevisionWindow : GardenWindow
    {
        FarmHud hud;
        Field field;
        Television tv;
        Camera view;
        MeshFilter model;
        Mesh mesh;
        RectTransform entry, shade, panel;
        int clockViews, seedViews;
        bool ready;
        internal bool IsOpen => shade;

        internal void Bind(FarmHud owner, Field state, Font face, Camera cameraView, Transform bed)
        {
            hud = owner;
            field = state;
            tv = field.Television;
            font = face;
            view = cameraView;
            model = TelevisionView.Create(bed);
            mesh = model.sharedMesh;
            entry = Box(transform, "Television", 0, 0, 160, 182, Color.clear, 0, Shape.Flat, true);
            entry.SetAsFirstSibling();
            Listen(entry, Open);
            var sign = Box(entry, "Sign", 0, -70, 158, 41, Honey, 20);
            Label(sign, "Телевизор", 0, 1, 150, 34, 19, Ink);
            ShowEntry(!field.Guided);
        }

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
        }

        internal bool Hit(Vector2 point) => entry.gameObject.activeSelf &&
            RectTransformUtility.RectangleContainsScreenPoint(entry, point);

        internal void ShowEntry(bool visible)
        {
            entry.gameObject.SetActive(visible);
            if (!visible) return;
            float pixels = view.pixelHeight / (2 * view.orthographicSize);
            entry.position = view.WorldToScreenPoint(model.transform.position) + Vector3.up * (.38f * pixels);
            entry.localScale = Vector3.one * (pixels / (78 * transform.lossyScale.y));
        }

        void Open()
        {
            if (IsOpen || field.Guided || hud.InTournament) return;
            hud.CancelTool();
            shade = Box(transform, "TelevisionMenu", 0, 0, 0, 0, new Color32(19,38,25,170), 0, Shape.Flat, true);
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
            var now = FarmClock.UtcNow().ToLocalTime();
            if (clockViews != tv.Remaining(TvReward.Clocks, now) || seedViews != tv.Remaining(TvReward.Seeds, now) ||
                ready != (tv.Video?.Ready == true)) Refresh();
            Fit();
        }

        void Fit()
        {
            var size = shade.rect.size;
            panel.localScale = Vector3.one * Mathf.Min(1, size.x / 740, size.y / 480);
        }

        internal void Refresh(string receipt = null)
        {
            if (!IsOpen) return;
            var now = FarmClock.UtcNow().ToLocalTime();
            clockViews = tv.Remaining(TvReward.Clocks, now);
            seedViews = tv.Remaining(TvReward.Seeds, now);
            ready = tv.Video?.Ready == true;
            Remove(panel);
            panel = Box(shade, "Panel", 0, 0, 710, 450, Cream, 34);
            var title = Box(panel, "Title", 0, 180, 288, 60, Pine, 30, Shape.Flat);
            Label(title, "Телевизор", 0, 1, 250, 48, 32, Cream);
            ActionButton(panel, "Close", "×", 308, 178, 50, 50, Toast, Close);
            Label(panel, "Выберите награду за просмотр рекламы", 0, 119, 640, 38, 24, Ink);
            Card(TvReward.Clocks, -166, now, clockViews);
            Card(TvReward.Seeds, 166, now, seedViews);
            string info = receipt ?? (tv.Watching ? "Идёт показ рекламы" : !ready ? "Реклама пока недоступна" :
                "Семена выпадают из открытых культур. Редкие чаще выпадают по одному.");
            Label(panel, info, 0, -182, 654, 62, 21, Pine).name = "Info";
            Fit();
        }

        void Card(TvReward reward, int x, DateTime now, int left)
        {
            bool clocks = reward == TvReward.Clocks;
            var card = Box(panel, reward.ToString(), x, -22, 312, 230, Toast, 25);
            var icon = Node(card, "Icon", 0, 72, 54, 54).gameObject.AddComponent<Badge>();
            icon.SetKind(clocks ? Badge.Kind.Clock : Badge.Kind.Seed);
            icon.raycastTarget = false;
            string amount = clocks ? $"Часы ×{Television.ClocksPerView}" : $"Семена ×1-{Television.MaxSeeds}";
            Label(card, amount, 0, 21, 290, 40, 27, Ink);
            string period = clocks ? "за час" : "за сутки";
            Label(card, $"Просмотров {period} · {Television.Limit - left} из {Television.Limit}", 0, -17, 290, 32, 20, Pine);
            ActionButton(card, "Watch", left > 0 ? "Смотреть" : "Лимит исчерпан", 0, -71, 248, 56, Green,
                () => Watch(reward), tv.CanWatch(reward, now));
        }

        void Watch(TvReward reward)
        {
            tv.Watch(reward, (crop, count) =>
            {
                if (!this) return;
                hud.Refresh();
                Refresh(count == 0 ? "Просмотр не засчитан" : $"Получено   {crop?.Name ?? "Часы"} ×{count}");
            });
            if (tv.Watching) Refresh();
        }
    }
}
