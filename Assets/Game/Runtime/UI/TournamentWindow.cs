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
    public sealed partial class TournamentWindow : MonoBehaviour
    {
        static readonly Color32 Cream = Hex(0xFFF2CD), Honey = Hex(0xFFCA47), Ink = Hex(0x53341E),
            Pine = Hex(0x244D38), Green = Hex(0x8ED14A), Toast = Hex(0xF2D899);
        static Color32 Hex(int rgb) => new((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);

        FarmHud hud;
        Field field;
        IReadOnlyDictionary<string,CropType> crops;
        Font font;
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
            entry = ActionButton(transform, "Tournament", "Турнир", 447,46,184,56,Honey, Open);
            entry.anchorMin = entry.anchorMax = new Vector2(.5f,0);
            entry.SetAsFirstSibling();
            entry.GetChild(0).GetComponent<RectTransform>().anchoredPosition = new Vector2(17,0);
            Icon(entry, Shape.Medal,-66,0,45);
        }

        public bool Hit(Vector2 position) => entry.gameObject.activeSelf &&
            RectTransformUtility.RectangleContainsScreenPoint(entry, position);
        public void ShowEntry(bool visible) => entry.gameObject.SetActive(visible);

        void Open()
        {
            if (IsOpen) return;
            hud.CancelTool();
            if (field.CurrentTournament == null && field.Seeds == 0)
            {
                hud.BalanceStatus("Соберите урожай или купите семена");
                return;
            }
            try
            {
                Run = field.CurrentTournament;
                if (Run == null)
                {
                    var rules = TournamentRules.Read(Path.Combine(Application.streamingAssetsPath,FileName), crops);
                    Run = new Tournament(field.SeedStorage, rules, n => UnityEngine.Random.Range(0,n), field.Effects);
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
            hud.Refresh();
        }

        void Fit()
        {
            var size = ((RectTransform)transform).rect.size;
            stage.localScale = Vector3.one * Mathf.Min(size.x/1030f,size.y/780f);
        }

        void Update()
        {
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
            var slots = field.SeedStorage.Slots;
            const int visible = 4;
            float shift=(visible-Math.Min(visible,slots.Count))*47;
            controls = Box(stage,"Packing",0,0,680,686-2*shift,Cream,32);
            Icon(controls,Shape.Sack,-222,283-shift,66);
            Label(controls,"Мешочек семян",-20,285-shift,340,50,33,Ink);
            Box(controls,"Limit",231,284-shift,116,54,Pine,24,Shape.Flat);
            Label(controls,$"{Run.Packed} / {SeedLimit}",231,284-shift,110,48,25,Cream);
            Label(controls,"Берите до 5 семян. Расходуются только высаженные.",0,226-shift,634,34,21,Ink);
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
            Label(controls,$"Продержитесь {Rounds} раундов. У вас {StartingLives} жизни.\nКаждое поражение отнимает одну жизнь.",0,-202+shift,614,52,19,Pine);
            ActionButton(controls,"Cancel","На ферму",-174,-277+shift,238,60,Toast,Close);
            ActionButton(controls,"Enter","К расстановке",118,-277+shift,336,60,Green,NextRound,Run.Packed>0);
        }

        (RectTransform parent,float top) SeedList(RectTransform parent,int count,int visible,float width,float step,float firstY)
        {
            float offset=seedContent ? seedContent.anchoredPosition.y : 0;
            seedContent=null;
            if (count<=visible) return (parent,firstY);
            float height=visible*step;
            var root=Node(parent,"Scroll",0,firstY-(visible-1)*step/2,width+16,height);
            var view=Node(root,"Viewport",-8,0,width,height);
            view.gameObject.AddComponent<Image>().color=Color.clear;
            view.gameObject.AddComponent<RectMask2D>();
            seedContent=Node(view,"Content",0,0,width,count*step);
            seedContent.anchorMin=seedContent.anchorMax=seedContent.pivot=new Vector2(.5f,1);
            if (chosen!=null)
            {
                int index=Run.Bag.ToList().IndexOf(chosen);
                offset=Mathf.Clamp(offset,(index-visible+1)*step,index*step);
            }
            seedContent.anchoredPosition=Vector2.up*Mathf.Clamp(offset,0,(count-visible)*step);

            var track=Box(root,"Track",width/2+3,0,10,height,Toast,5,Shape.Flat,true);
            var handle=Box(track,"Handle",0,0,0,0,Pine,5,Shape.Flat,true);
            var bar=track.gameObject.AddComponent<Scrollbar>();
            bar.navigation=new Navigation {mode=Navigation.Mode.None};
            bar.targetGraphic=handle.GetComponent<GardenGraphic>();
            bar.handleRect=handle;
            bar.direction=Scrollbar.Direction.BottomToTop;
            var scroll=root.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=view;
            scroll.content=seedContent;
            scroll.verticalScrollbar=bar;
            scroll.horizontal=false;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity=step/6;
            return (seedContent,(count-1)*step/2);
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
            var panel = Dialog("Покинуть турнир?","Высаженные семена потрачены.\nПокупки и удобрения исчезнут.");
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
            else if (Run.WonTournament)
                body = (won ? "Финальный бой выигран." : "Финальный бой проигран, но вы выжили.") +
                    $"\nПройдено раундов: {Rounds}. Осталось жизней: {Run.Lives}.";
            else
                body = $"{loss}\nВ раунде {Run.Round} вы потеряли последнюю жизнь.";
            var panel = Dialog(title,body);
            Icon(panel,won || Run.WonTournament ? Shape.Medal : Shape.Sun,0,157,86);
            if (Run.CanAdvance)
                ActionButton(panel,"Continue","К покупкам",0,-93,318,60,Green,NextRound);
            else ActionButton(panel,"Return","На ферму",0,-93,318,60,Honey,Close);
        }

        static string MutationLabel(Variety plant, string fallback) => plant.Mutations.Count switch
        {
            0 => fallback,
            <= 2 => plant.MutationNames,
            _ => $"Мутаций: {plant.Mutations.Count}"
        };

        static string Stats(Variety plant, bool details = false)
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
            string timing = a.Passive ? "" : $"Раз в {s.IntervalMs/1000f:0.###} с · ";
            bool separate = details || s.Poison > 0 || s.LifeSteal > 0 || plant.FertilizerPerRound > 0;
            string growth = s.Growth==0 ? "Сразу" : $"Рост {s.Growth} р.";
            string bonus = plant.FertilizerPerRound > 0
                ? (details ? "\n" : " · ") + $"+{plant.FertilizerPerRound} удобр. за раунд" : "";
            return action + (separate ? "\n" : " · ") + timing + growth + bonus;
        }

        static void Remove(RectTransform rect)
        {
            if (!rect) return;
            rect.gameObject.SetActive(false);
            Destroy(rect.gameObject);
        }

        static RectTransform Node(Transform parent,string name,float x,float y,float width,float height)
        {
            var rect = (RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            rect.SetParent(parent,false);
            rect.anchoredPosition = new Vector2(x,y);
            rect.sizeDelta = new Vector2(width,height);
            return rect;
        }

        static RectTransform Box(Transform parent,string name,float x,float y,float w,float h,Color32 tint,
            float radius=18,Shape shape=Shape.Panel,bool hit=false)
        {
            var rect = Node(parent,name,x,y,w,h);
            var art = rect.gameObject.AddComponent<GardenGraphic>();
            art.shape=shape;
            art.color=tint;
            art.radius=radius;
            art.raycastTarget=hit;
            return rect;
        }

        static RectTransform Icon(Transform parent,Shape shape,float x,float y,float size) =>
            Box(parent,shape.ToString(),x,y,size,size,Color.white,0,shape);

        static RectTransform Produce(Transform parent,Variety plant,float x,float y,float size) =>
            Produce(parent,plant.Crop,x,y,size,plant.IsGolden);

        static RectTransform Produce(Transform parent,CropType crop,float x,float y,float size,bool golden=false)
        {
            if (crop.Art == null)
            {
                var icon = Icon(parent,crop.Icon==ProduceIcon.Cabbage ? Shape.Cabbage : Shape.Carrot,x,y,size);
                icon.GetComponent<GardenGraphic>().golden = golden;
                return icon;
            }
            var rect = Node(parent, crop.Icon.ToString(), x, y, size, size);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = crop.Art.poses;
            image.uvRect = CropArt.Frame(golden ? CropArt.Gold : 0);
            image.raycastTarget = false;
            return rect;
        }

        Text Label(Transform parent,string value,float x,float y,float w,float h,int size,Color32 tint,
            TextAnchor align=TextAnchor.MiddleCenter)
        {
            var node = Node(parent,"Label",x,y,w,h);
            node.gameObject.AddComponent<CanvasRenderer>();
            var label = node.gameObject.AddComponent<Text>();
            label.raycastTarget=false;
            label.font=font;
            label.fontStyle=FontStyle.Bold;
            label.resizeTextForBestFit=true;
            label.resizeTextMinSize=11;
            label.resizeTextMaxSize=label.fontSize=size;
            label.alignment=align;
            label.color=tint;
            label.text=value;
            return label;
        }

        static void Listen(RectTransform rect,Action onClick)
        {
            var button = rect.gameObject.AddComponent<Button>();
            button.navigation = new Navigation {mode=Navigation.Mode.None};
            button.targetGraphic = rect.GetComponent<GardenGraphic>();
            button.onClick.AddListener(()=>onClick());
        }

        RectTransform ActionButton(Transform parent,string name,string text,float x,float y,float w,float h,
            Color32 tint,Action action,bool enabled=true)
        {
            var rect=Box(parent,name,x,y,w,h,enabled ? tint : Hex(0xD6C6A7),Mathf.Min(28,h/2),Shape.Panel,true);
            Listen(rect,action);
            rect.GetComponent<Button>().interactable=enabled;
            Label(rect,text,0,1,w-14,h-8,h>55 ? 23 : 19,Ink);
            return rect;
        }
    }
}
