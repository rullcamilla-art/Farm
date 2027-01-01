using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Farm.TutorialProgress;
using static Farm.ProduceIcon;

namespace Farm
{
    [DefaultExecutionOrder(100)]
    internal sealed class FarmTutorial : GardenWindow
    {
        readonly struct Tip
        {
            public readonly string Text;
            public readonly RectTransform Target;
            public readonly int Plot;
            public readonly TutorialProgress Lesson;

            public Tip(string text, RectTransform target = null, int plot = -1, TutorialProgress lesson = None)
            {
                Text = text;
                Target = target;
                Plot = plot;
                Lesson = lesson;
            }
        }

        FarmHud hud;
        Field field;
        StorageWindow storage;
        ShopWindow shop;
        TournamentWindow tournament;
        ComposterWindow composter;
        Camera view;
        Transform[] beds;
        RectTransform root, card, arrow, shopEntry, brushEntry, clockEntry, action, confirm;
        TutorialMask mask;
        CanvasGroup inputGate;
        Text message, actionText;
        EventSystem events;
        bool navigation, confirming;
        internal int AllowedPlot { get; private set; } = -1;
        internal RectTransform AllowedTarget { get; private set; }
        TutorialProgress currentLesson;
        CropType pea;

        internal void Bind(FarmHud owner, Field state, Font face, Camera camera, Transform[] plots, StorageWindow stock,
            ShopWindow market, TournamentWindow battle, ComposterWindow compost, RectTransform marketEntry,
            RectTransform brush, RectTransform clock)
        {
            hud = owner;
            field = state;
            font = face;
            view = camera;
            beds = plots;
            storage = stock;
            shop = market;
            tournament = battle;
            composter = compost;
            shopEntry = marketEntry;
            brushEntry = brush;
            clockEntry = clock;
            pea = field.Crops.Single(c => c.Icon == Pea);
            root = Node(transform, "Tutorial", 0, 0, 0, 0);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            inputGate = gameObject.AddComponent<CanvasGroup>();
            inputGate.blocksRaycasts = !field.Guided;
            mask = root.gameObject.AddComponent<TutorialMask>();
            arrow = Node(root, "Arrow", 0, 0, 34, 36);
            Label(arrow, "▼", 0, 0, 34, 34, 28, Honey).gameObject.AddComponent<Outline>().effectColor = Ink;
            card = Box(root, "Instruction", 0, 0, 646, 74, Pine, 14, hit: true);
            message = Label(card, "", 0, 0, 470, 58, 21, Cream, TextAnchor.MiddleLeft);
            message.rectTransform.anchorMin = Vector2.zero;
            message.rectTransform.anchorMax = Vector2.one;
            action = ActionButton(card, "Continue", "Пропустить", 0, 0, 119, 40, Honey, OnAction);
            action.anchorMin = action.anchorMax = new Vector2(1, .5f);
            action.anchoredPosition = new Vector2(-73, 0);
            actionText = action.GetComponentInChildren<Text>();
            confirm = ActionButton(card, "Skip", "Пропустить", 0, 0, 119, 40, Toast, Skip);
            confirm.anchorMin = confirm.anchorMax = new Vector2(1, .5f);
            confirm.anchoredPosition = new Vector2(-202, 0);
            root.gameObject.SetActive(false);
        }

        internal bool Hit(Vector2 point) => card && card.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint(card, point);
        internal bool AllowsPlot(int plot) => !confirming && plot >= 0 && plot == AllowedPlot;

        void OnAction()
        {
            if (currentLesson != None) field.CompleteTutorial(currentLesson);
            else confirming = !confirming;
        }

        void Skip()
        {
            if (!confirming || field.CurrentTournament != null) return;
            field.CompleteTutorial(Skipped);
            hud.CancelTool();
            hud.Refresh();
        }

        void OnDisable()
        {
            if (inputGate) inputGate.blocksRaycasts = true;
            if (events) events.sendNavigationEvents = navigation;
            events = null;
            if (root) root.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!field.TutorialEnabled)
            {
                enabled = false;
                return;
            }
            bool guided = field.Guided;
            inputGate.blocksRaycasts = !guided;
            if (guided && !events && EventSystem.current)
            {
                events = EventSystem.current;
                navigation = events.sendNavigationEvents;
                events.sendNavigationEvents = false;
            }
            if (!guided && events)
            {
                events.sendNavigationEvents = navigation;
                events = null;
            }
            var tip = confirming ? new Tip("Закончить обучение без награды?") :
                !guided ? ContextTip() : tournament.IsOpen ? BattleTip() : FarmTip();
            root.gameObject.SetActive(tip.Text != null);
            if (tip.Text == null) return;
            if (root.GetSiblingIndex() != transform.childCount - 1) root.SetAsLastSibling();
            currentLesson = tip.Lesson;
            AllowedPlot = tip.Plot;
            AllowedTarget = tip.Target;
            message.text = tip.Text;
            bool showAction = !guided || field.CurrentTournament == null;
            action.gameObject.SetActive(showAction);
            actionText.text = !guided ? "Понятно" : confirming ? "Продолжить" : "Пропустить";
            confirm.gameObject.SetActive(confirming);
            message.rectTransform.offsetMin = new Vector2(18, 5);
            message.rectTransform.offsetMax = new Vector2(confirming ? -276 : showAction ? -144 : -18, -5);
            message.alignment = showAction ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            mask.raycastTarget = guided && tournament.Run?.Phase != BattlePhase.Fighting;
            var focus = mask.Focus(tip.Target, tip.Plot >= 0 ? beds[tip.Plot] : null, view, confirming);
            Layout(focus);
        }

        Tip FarmTip()
        {
            if (field.CurrentTournament != null)
                return new Tip("Продолжите учебный турнир с того же места.", tournament.Entry);
            if (storage.IsReceipt)
            {
                string text = storage.ShowsMutation ? "У семени появилась мутация. Цветная рамка показывает её вид." :
                    field.Level == 1 ? "Плоды можно продать, а семена посадить снова. Сбор урожая даёт опыт." :
                    !field.HasTutorial(BothCarrotsPlanted) ? "Теперь в магазине доступен горох. Подготовим запас для первого турнира." :
                    field.HasTutorial(PeaPlanted) ? "Семя возвращается в запас. Продадим плод, чтобы купить ещё одно." :
                    "Урожай в хранилище. Соберём достаточно плодов для покупки гороха.";
                return new Tip(text, storage.ConfirmTarget);
            }
            if (tournament.StorageOpen)
                return tournament.TransferTarget
                    ? new Tip("Перенесите в боевой запас 2 семени морковки и 3 семени гороха.", tournament.TransferTarget)
                    : new Tip("Все пять семян готовы. Перейдите к учебному турниру.", tournament.EnterTarget);

            int carrots = 0, peas = 0;
            foreach (var slot in field.SeedStorage.Slots)
            {
                if (slot.Variety.Crop.Icon == Carrot) carrots += slot.Count;
                if (slot.Variety.Crop.Icon == Pea) peas += slot.Count;
            }
            int empty = -1, ripe = -1, growing = -1;
            double now = FarmClock.Seconds;
            for (int i = 0; i < field.Count; i++)
            {
                if (field.IsEmpty(i))
                {
                    if (empty < 0 && field.CanPlant(i)) empty = i;
                    continue;
                }
                if (field.PlantedAt(i).Crop.Icon is not (Carrot or Pea)) continue;
                if (field.Progress(i, now) >= 1)
                {
                    if (ripe < 0) ripe = i;
                }
                else if (growing < 0) growing = i;
            }

            if (hud.UsingClock && growing < 0) hud.CancelTool();
            if (field.TrainingNeed(Pea) <= peas && field.TrainingNeed(Carrot) <= carrots &&
                (field.HasTutorial(PeaPlanted) || field.BattleStorage.Total > 0))
            {
                if (shop.gameObject.activeSelf) return CloseShop("Пять семян собраны. Закройте магазин.");
                return new Tip("Откройте боевой запас. В турнир возьмём 3 горошины и 2 семени морковки.", tournament.StockEntry);
            }
            if (!field.HasTutorial(BothCarrotsPlanted) && carrots > 0 && empty >= 0 && !field.HasTutorial(PeaBought))
                return PlantTip(Carrot, empty);
            if (ripe >= 0 && !hud.UsingClock)
            {
                if (shop.gameObject.activeSelf) return CloseShop("Вернитесь на ферму за урожаем.");
                string text = field.Experience == 0 ? "Соберите первую морковку на выделенной грядке." :
                    field.Level < pea.UnlockLevel ? "Соберите вторую морковку, чтобы открыть горох." :
                    field.PlantedAt(ripe).Crop.Icon == Pea ? "Горох созрел. Соберите его, чтобы получить плод и семя." :
                    "Морковка созрела. Соберите урожай.";
                return new Tip(text, plot: ripe);
            }
            if (growing >= 0)
            {
                if (shop.gameObject.activeSelf) return CloseShop("Вернитесь к растению на ферме.");
                if (field.Clocks == 0) return new Tip("Дождитесь созревания растения. Оно растёт и при закрытой игре.");
                if (!hud.UsingClock)
                    return new Tip(field.Clocks == 15 ? "У вас 15 часов. Выберите часы, чтобы ускорить рост на 10 минут." :
                        "Выберите часы. Каждое применение сокращает ожидание на 10 минут.", clockEntry);
                return new Tip(field.RemainingSeconds(growing, now) <= Field.ClockSeconds
                    ? "Нажмите на грядку. Один час потратится, и растение сразу созреет."
                    : "Примените часы к гороху. Для полного созревания можно использовать их ещё раз.", plot: growing);
            }
            if (field.Harvest > 0)
                return new Tip(shop.gameObject.activeSelf ? $"Продавайте плоды. Семя гороха стоит {field.ShopPrice(pea.SeedPrice)} монет." :
                    "Откройте магазин, чтобы продать урожай.", shop.gameObject.activeSelf ? shop.SaleTarget : shopEntry);
            if (field.CanBuySeed(pea) && peas < field.TrainingNeed(Pea))
                return new Tip($"Купите семя гороха за {field.ShopPrice(pea.SeedPrice)} монет. В запасе {peas} из 3.",
                    shop.gameObject.activeSelf ? shop.PurchaseTarget(Pea) : shopEntry);
            if (shop.gameObject.activeSelf) return CloseShop("Закройте магазин. Вырастим горох, чтобы заработать на ещё одно семя.");
            if (empty >= 0 && (peas > 0 || carrots > 0)) return PlantTip(peas > 0 ? Pea : Carrot, empty);
            return new Tip("Восстановите запас семян на ферме или завершите обучение.");
        }

        Tip CloseShop(string text) => new(text, shop.CloseTarget);

        Tip PlantTip(ProduceIcon crop, int plot)
        {
            string name = crop == Pea ? "гороха" : "морковки";
            if (!storage.IsPlanting)
                return new Tip($"Нажмите на выделенную грядку, чтобы посадить семя {name}.", plot: plot);
            var target = storage.PlantTarget(crop);
            return new Tip(target == storage.ConfirmTarget ? $"Посадите семя {name}." : $"Выберите семя {name}.", target);
        }

        Tip BattleTip()
        {
            var run = tournament.Run;
            if (run.Phase == BattlePhase.Packing)
                return run.Packed < TournamentRules.SeedLimit
                    ? new Tip($"Добавьте семена в мешочек кнопкой «+». Собрано {run.Packed} из 5.", tournament.PackTarget)
                    : new Tip("Мешочек собран. При посадке семена спишутся из боевого запаса.", tournament.ActionTarget("Enter"));
            if (run.Phase == BattlePhase.Fighting)
                return new Tip("Бой идёт автоматически. Скорость можно менять. Побеждает тот, кто первым лишит соперника здоровья.");
            if (run.Phase == BattlePhase.Result)
                return new Tip(run.CanAdvance ? "После боя растения растут, а вы получаете удобрения для покупок." :
                    "Заберите семена для фермы. Следующий турнир будет обычным, на 10 раундов.", tournament.ResultTarget);

            if (run.Round == 3 && run.Rerolls == 0 && run.Funds >= run.RerollPrice)
                return new Tip("Обновите витрину за удобрения. Каждое следующее обновление может стоить дороже.",
                    tournament.ActionTarget("Shop/Reroll"));
            int placed = run.Player.Count(plant => plant != null);
            if (run.Shopping && placed < 4 + run.Round && run.Packed == 0)
            {
                for (int i = 0; i < run.Shop.Count; i++)
                    if (run.Shop[i]?.Icon == Pea && run.Shop[i].BattleBuyPrice <= run.Funds)
                        return new Tip("Купите горох за удобрения. Семена из магазина действуют только в этом турнире.",
                            tournament.ActionTarget("Shop/Buy" + i));
            }
            if (run.Packed > 0)
            {
                int cell = placed switch { 0 => 6, 1 => 7, 2 => 10, 3 => 11, 4 => 12, 5 => 13, _ => 8 };
                return new Tip(tournament.SelectedSeed == Carrot
                    ? "Посадите морковку. Она начнёт атаковать со следующего раунда."
                    : "Посадите горох на нижнем поле. Он атакует уже в этом раунде.", tournament.PlacementTarget(cell));
            }
            if (run.Round == 2 && !run.Frozen && run.CanToggleFreeze(false))
                return new Tip("Заморозьте витрину, чтобы сохранить оставшиеся предложения на следующий раунд.",
                    tournament.ActionTarget("Shop/Freeze"));
            return new Tip(run.Round == 1 ? "Расстановка готова. Начните бой. У вас три жизни, за поражение теряется одна." :
                run.Round == 2 ? "Морковка выросла и теперь тоже атакует. Начните второй бой." :
                "Начните последний учебный бой.", tournament.ActionTarget("Fight"));
        }

        Tip ContextTip()
        {
            if (tournament.IsOpen || tournament.StorageOpen) return default;
            if (composter.IsOpen && !field.HasTutorial(ComposterOwned))
                return new Tip("Заполните отсек семенами или плодами. Заберите перегной и нажмите на растущее растение.", lesson: ComposterOwned);
            if (storage.ShowsMutation && !field.HasTutorial(TutorialProgress.Mutation))
                return new Tip("Цветная рамка отмечает мутацию. Посадите семя, чтобы она проявилась. Потомство может её унаследовать.",
                    lesson: TutorialProgress.Mutation);
            if (hud.WindowOpenForTutorial || hud.Crossing || hud.UsingClock) return default;
            if (!field.HasTutorial(Crossing))
                for (int i = 0; i < field.Count; i++)
                    if (field.HasPartner(i, FarmClock.Seconds))
                        return new Tip("Кисточкой выберите два зрелых растения одного вида с мутациями. Семена получат мутации обоих.",
                            brushEntry, lesson: Crossing);
            if (!field.HasTutorial(ComposterUnlocked) && field.Composter.Level == 0 &&
                field.Composter.Next is { } next && next.Unlock <= field.Level)
                return new Tip("В магазине открылся компостер. Он превращает семена и плоды в перегной.", shopEntry, lesson: ComposterUnlocked);
            if (!field.HasTutorial(ComposterOwned) && field.Composter.Level > 0)
                return new Tip("Заполните отсек компостера. Чтобы внести готовый перегной, нажмите на растущее растение.",
                    composter.Entry, lesson: ComposterOwned);
            return default;
        }

        void Layout(Rect focus)
        {
            Rect bounds = root.rect;
            bool highlighted = focus.width > 0;
            arrow.gameObject.SetActive(highlighted);
            if (tournament.Run is { Training: true, Phase: BattlePhase.Fighting })
            {
                var clock = tournament.ActionTarget("Clock");
                // Follow the scaled battle board and leave room for the medal above the clock.
                card.localScale = Vector3.one * (clock.lossyScale.x / root.lossyScale.x);
                card.sizeDelta = new Vector2(clock.rect.width, 164);
                card.position = clock.TransformPoint(0, clock.rect.yMax + 50 + card.rect.height / 2, 0);
                return;
            }
            card.localScale = Vector3.one;
            float width = Mathf.Min(700, bounds.width - 24);
            float top = bounds.yMax - (hud.WindowOpenForTutorial || tournament.IsOpen ? 7 : 86);
            if (highlighted && focus.yMax + 46 > top - 74 && focus.yMin < top &&
                focus.xMax > -width / 2 && focus.xMin < width / 2)
                top = bounds.yMin + 158;
            card.sizeDelta = new Vector2(width, 74);
            card.anchoredPosition = new Vector2(0, top - 37);
            if (!highlighted) return;
            bool below = focus.yMax + 42 > bounds.yMax;
            float bob = Mathf.Sin(Time.unscaledTime * 5) * 4;
            arrow.localRotation = Quaternion.Euler(0, 0, below ? 180 : 0);
            arrow.anchoredPosition = new Vector2(focus.center.x, below ? focus.yMin - 18 - bob : focus.yMax + 18 + bob);
        }
    }
}
