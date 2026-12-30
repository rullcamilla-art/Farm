using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Farm.TournamentRules;
using Shape = Farm.GardenGraphic.Shape;

namespace Farm
{
    public sealed partial class TournamentWindow : GardenWindow
    {

        FarmHud hud;
        Field field;
        IReadOnlyDictionary<string,CropType> crops;
        RectTransform entry, cover, stage, controls, modal;
        int selectedCell = -1;
        RectTransform seedContent;
        Storage.Slot chosen;
        double started;
        public Tournament Run { get; private set; }
        public bool IsOpen => Run != null;

        public void Bind(FarmHud owner, Field state, IReadOnlyDictionary<string,CropType> definitions, Font face)
        {
            hud = owner;
            field = state;
            crops = definitions;
            font = face;
            entry = ActionButton(transform, "Tournament", "", 447,46,184,56,Honey, Open);
            entry.anchorMin = entry.anchorMax = new Vector2(.5f,0);
            entry.SetAsFirstSibling();
            var title = entry.GetChild(0).GetComponent<Text>();
            title.rectTransform.anchoredPosition = new Vector2(17,0);
            title.rectTransform.sizeDelta = new Vector2(132,48);
            title.resizeTextMaxSize = title.fontSize = 19;
            RefreshRating();
            Icon(entry, Shape.Medal,-66,0,45);
            stockEntry = ActionButton(transform,"BattleStorage","Боевой запас",257,46,178,56,Toast,OpenBattleStorage);
            stockEntry.anchorMin = stockEntry.anchorMax = new Vector2(.5f,0);
            stockEntry.SetAsFirstSibling();
        }

        public bool Hit(Vector2 position) => entry.gameObject.activeSelf &&
            (RectTransformUtility.RectangleContainsScreenPoint(entry, position) ||
             RectTransformUtility.RectangleContainsScreenPoint(stockEntry, position));
        public void ShowEntry(bool visible)
        {
            entry.gameObject.SetActive(visible);
            stockEntry.gameObject.SetActive(visible);
        }

        void RefreshRating() => entry.GetChild(0).GetComponent<Text>().text = $"Турнир\nРейтинг {field.Rating}";

        void Open()
        {
            if (IsOpen) return;
            hud.CancelTool();
            if (field.CurrentTournament == null && field.BattleStorage.Total == 0)
            {
                OpenBattleStorage();
                return;
            }
            try
            {
                Run = field.CurrentTournament;
                if (Run == null)
                {
                    var rules = TournamentRules.Read(Path.Combine(Application.streamingAssetsPath,FileName), crops);
                    Run = new Tournament(field, rules, n => UnityEngine.Random.Range(0,n));
                    field.SetTournament(Run);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
            {
                Debug.LogWarning(ex.Message);
                hud.BalanceStatus("Проверьте таблицу растений и поля турнира", true);
                return;
            }
            seedContent = null;
            ownShop = false;
            selectedCell = -1;
            chosen = null;
            cover = Box(transform,"Battle",0,0,0,0,Color.white,0,Shape.Meadow,true);
            cover.anchorMin = Vector2.zero;
            cover.anchorMax = Vector2.one;
            stage = Node(cover,"Stage",0,0,1030,780);
            Fit();
            if (Run.Phase == BattlePhase.Packing) PackScreen();
            else
            {
                BuildBoards();
                chosen = Run.Bag.FirstOrDefault();
                if (Run.Phase == BattlePhase.Planning) Plan();
                else
                {
                    ShowFight();
                    if (Run.Phase == BattlePhase.Result) Result();
                }
            }
        }

        void Close()
        {
            if (!IsOpen || !Run.Finish()) return;
            field.SetTournament(null);
            Run = null;
            Remove(cover);
            cover = stage = controls = modal = null;
            RefreshRating();
            hud.Refresh();
        }

        void Fit()
        {
            var size = ((RectTransform)transform).rect.size;
            stage.localScale = Vector3.one * Mathf.Min(size.x/1030f,size.y/780f);
        }

        void Update()
        {
            if (StorageOpen) FitStorage();
            if (!IsOpen) return;
            Fit();
            if (Run.Phase == BattlePhase.Fighting)
            {
                Run.AdvanceTo((int)Math.Min(60000,(Time.timeAsDouble-started)*1000));
                UpdateCombat();
                if (Run.Phase == BattlePhase.Result) Result();
                return;
            }
            if (Keyboard.current?.escapeKey.wasPressedThisFrame != true) return;
            if (modal && Run.Phase == BattlePhase.Planning) Dismiss();
            else if (Run.Phase == BattlePhase.Packing) Close();
            else if (Run.Phase == BattlePhase.Planning) ConfirmLeave();
        }

        void PackScreen()
        {
            Remove(controls);
            var slots = field.BattleStorage.Slots;
            const int visible = 4;
            float shift=(visible-Math.Min(visible,slots.Count))*47;
            controls = Box(stage,"Packing",0,0,680,686-2*shift,Cream,32);
            Icon(controls,Shape.Sack,-222,283-shift,66);
            Label(controls,"Мешочек семян",-20,285-shift,340,50,33,Ink);
            Box(controls,"Limit",231,284-shift,116,54,Pine,24,Shape.Flat);
            Label(controls,$"{Run.Packed} / {SeedLimit}",231,284-shift,110,48,25,Cream);
            Label(controls,"До 5 семян из боевого запаса. Списание при посадке.",0,226-shift,634,34,21,Ink);
            var (items,top)=SeedList(controls,slots.Count,visible,616,94,147-shift);
            for (int i=0;i<slots.Count;i++)
            {
                var slot = slots[i];
                var plant = slot.Variety;
                int count = Run.Selected(slot);
                var row = Box(items,"Seed"+i,0,top-i*94,616,86,count>0 ? Hex(0xD6E99A) : Toast,16,Shape.Flat);
                Produce(row,plant,-262,0,68);
                Label(row,plant.Crop.Name+"   × "+slot.Count,-65,29,308,26,21,Ink,TextAnchor.MiddleLeft);
                Label(row,plant.Mutations.Count==0 ? "Обычные семена" : plant.MutationNames,-65,2,308,28,16,Pine,TextAnchor.MiddleLeft);
                Label(row,Stats(plant),-65,-27,308,30,16,Ink,TextAnchor.MiddleLeft);
                ActionButton(row,"Minus","-",124,0,53,52,Cream,()=>{ Run.Pack(slot,false); PackScreen(); },count>0);
                Label(row,count.ToString(),190,0,58,50,25,Ink);
                ActionButton(row,"Plus","+",254,0,53,52,Honey,()=>{ Run.Pack(slot,true); PackScreen(); },
                    count<slot.Count && Run.Packed<SeedLimit);
            }
            Label(controls,$"Ваш рейтинг {Run.StartRating}   ·   {Rounds} раундов   ·   {StartingLives} жизни\nКаждое поражение отнимает одну жизнь.",0,-202+shift,614,52,19,Pine);
            ActionButton(controls,"Cancel","На ферму",-174,-277+shift,238,60,Toast,Close);
            ActionButton(controls,"Enter","К расстановке",118,-277+shift,336,60,Green,NextRound,Run.Packed>0);
        }

        (RectTransform parent,float top) SeedList(RectTransform parent,int count,int visible,float width,float step,float firstY)
        {
            int index=chosen==null ? -1 : Run.Bag.ToList().IndexOf(chosen);
            return ScrollList(parent,count,visible,width,step,firstY,ref seedContent,index);
        }


        void NextRound()
        {
            if (!Run.NextRound()) return;
            if (sunlight) Remove(sunlight.rectTransform);
            Dismiss();
            seedContent = null;
            chosen = Run.Bag.FirstOrDefault();
            selectedCell = -1;
            BuildBoards();
            Plan();
        }

        void Dismiss()
        {
            Remove(modal);
            modal = null;
        }

        RectTransform Dialog(string title,string body)
        {
            Dismiss();
            modal = Box(stage,"Modal",0,0,6000,4000,new Color32(19,38,25,165),0,Shape.Flat,true);
            var panel = Box(modal,"Dialog",0,0,580,310,Cream,28);
            Label(panel,title,0,82,536,57,34,Ink);
            Label(panel,body,0,4,516,86,22,Pine);
            return panel;
        }

        void ConfirmLeave()
        {
            var panel = Dialog("Покинуть турнир?",
                $"Потраченные семена, покупки и удобрения пропадут.\nРейтинг {Run.StartRating} → {Run.StartRating - Run.SurrenderCost}");
            ActionButton(panel,"Leave","На ферму",-130,-93,225,56,Toast,Close);
            ActionButton(panel,"Stay","Остаться",130,-93,225,56,Green,Dismiss);
        }

        void Result()
        {
            RefreshLives();
            bool won = Run.Fight.Won;
            bool tie = Run.Fight.PlayerHp == 0 && Run.Fight.EnemyHp == 0;
            string title = Run.WonTournament ? "Победа в турнире!" : !Run.CanAdvance ? "Турнир окончен"
                : won ? "Раунд выигран!" : "Раунд проигран";
            string loss = tie ? "Оба потеряли всё здоровье." : "Соперник победил.";
            string body;
            if (Run.CanAdvance)
            {
                string bonus = Run.GoldIncome > 0 ? $" (за золото +{Run.GoldIncome})" : "";
                string status = won ? $"Осталось жизней: {Run.Lives}" : $"{loss} Осталось жизней: {Run.Lives}";
                body = $"{status}\nУдобрения +{Run.RoundIncome}{bonus}\nРастения выросли на один раунд.";
            }
            else
            {
                string outcome = Run.WonTournament
                    ? $"Пройдено раундов {Rounds}   ·   Осталось жизней {Run.Lives}"
                    : $"Последняя жизнь потеряна в раунде {Run.Round}.";
                int change = field.Rating - Run.StartRating;
                body = $"{outcome}\nРейтинг {field.Rating} ({change:+0;-0;0})";
                // A result saved before ratings existed has no points to break down.
                if (change == Run.RoundPoints + Run.OpponentBonus + Run.LifeBonus)
                    body += $"\nРаунд {Run.RoundPoints:+0;-0;0}   ·   Соперники {Run.OpponentBonus:+0;-0;0}   ·   Жизни {Run.LifeBonus:+0;-0;0}";
                else if (field.Rating == 0) body += "\nРейтинг не опускается ниже нуля.";
            }
            var panel = Dialog(title,body);
            Icon(panel,won || Run.WonTournament ? Shape.Medal : Shape.Sun,0,157,86);
            if (Run.CanAdvance)
                ActionButton(panel,"Continue","К покупкам",0,-93,318,60,Green,NextRound);
            else ActionButton(panel,"Return","На ферму",0,-93,318,60,Honey,Close);
        }

        static string MutationLabel(Variety plant, string fallback) => plant.Mutations.Count switch
        {
            0 => fallback,
            1 => plant.MutationNames,
            _ => $"Мутаций: {plant.Mutations.Count}"
        };

        static string Stats(Variety plant, bool details = false, long? intervalMs = null)
        {
            var s = plant.Battle;
            var a = s.Ability;
            string action = a.Action switch
            {
                BattleAction.Armor => $"Броня +{a.Power}",
                BattleAction.Ignite => $"Урон {s.Damage}, поджог +{a.Power}",
                BattleAction.Extinguish => $"Тушит {a.Power} очк. поджога",
                BattleAction.Block => $"Блокировка на {a.Power/1000f:0.###} с",
                BattleAction.Counter => $"Ответ {a.Power}% урона, шанс {a.Chance}%",
                BattleAction.Cross => $"+{a.Power}% скорости крестом",
                BattleAction.Diagonal => $"+{a.Power}% скорости по диагонали",
                BattleAction.BreakArmor => $"Урон {s.Damage}, +{a.Power}% по броне",
                _ => $"Урон {s.Damage}"
            };
            if (s.Poison > 0) action += $" · яд +{s.Poison}";
            if (s.LifeSteal > 0) action += $" · лечение {s.LifeSteal}%";
            string timing = a.Passive ? "" : $"Раз в {(intervalMs ?? s.IntervalMs)/1000.0:0.###} с · ";
            bool separate = details || s.Poison > 0 || s.LifeSteal > 0 || plant.FertilizerPerRound > 0;
            string growth = s.Growth==0 ? "Сразу" : $"Рост {s.Growth} р.";
            string bonus = plant.FertilizerPerRound > 0
                ? (details ? "\n" : " · ") + $"+{plant.FertilizerPerRound} удобр. за раунд" : "";
            return action + (separate ? "\n" : " · ") + timing + growth + bonus;
        }

    }
}
