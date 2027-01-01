using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static Farm.TournamentRules;
using Shape = Farm.GardenGraphic.Shape;

namespace Farm
{
    public sealed partial class TournamentWindow
    {
        sealed class Bed
        {
            public RectTransform Root, Plant, Progress, Shot;
            public RawImage Pose;
            public Text Growth, Status;
            public Fighter Content;
        }

        readonly Bed[] beds = new Bed[Cells*2];
        readonly Text[] health = new Text[2], hits = new Text[2];
        readonly Text[] armor = new Text[2], burn = new Text[2], poison = new Text[2];
        readonly RectTransform[] bars = new RectTransform[2];
        readonly int[] lastHp = new int[2], hitAt = new int[2];
        RectTransform boards;
        Text banner, timer, drought;
        GardenGraphic sunlight;
        readonly RectTransform[] hearts = new RectTransform[StartingLives];

        void BuildBoards()
        {
            Remove(boards);
            boards = Node(stage,"Arena",0,0,350,770);
            for (int side=0;side<2;side++)
            {
                bool ally = side==0;
                int dir = ally ? -1 : 1;
                var frame = Box(boards,ally ? "Player" : "Enemy",0,dir*179,314,307,Hex(0xE2A55E),22);
                for (int j=0;j<4;j++)
                {
                    float x = j%2==0 ? -148 : 148, y = j<2 ? -140 : 140;
                    for (int k=0;k<3;k++)
                    {
                        var leaf=Box(frame,"Leaf",x+Mathf.Sign(x)*9,y+k*12-12,44,44,
                            k%2==0 ? Hex(0x67AF39) : Hex(0xA3D14A),0,Shape.Leaf);
                        leaf.GetComponent<GardenGraphic>().variant = (k*36+25)*(int)Mathf.Sign(x);
                    }
                    Icon(frame,Shape.Flower,x+Mathf.Sign(x)*10,y,25);
                }
                const float center = (BoardSize-1)*.5f;
                const float scale = 296f / (BoardSize*74);
                for (int cell=0;cell<Cells;cell++)
                {
                    int index = cell;
                    float x=(cell%BoardSize-center)*74*scale, y=(center-cell/BoardSize)*72*scale;
                    var bed = new Bed();
                    beds[side*Cells+cell] = bed;
                    bed.Root = Box(frame,"Bed"+cell,x,y,70,68,Hex(0xB96C3D),12,Shape.Plot,ally);
                    bed.Root.localScale = Vector3.one * scale;
                    bed.Root.GetComponent<GardenGraphic>().variant=cell+side;
                    if (ally) Listen(bed.Root,()=>ClickCell(index));
                }
                var header = Box(boards,"Health"+side,0,dir*359,324,44,Pine,21,Shape.Flat);
                Icon(header,Shape.Heart,-140,0,30);
                string name = ally ? $"Вы {Run.StartRating}" :
                    Run.HasPlayerOpponent ? $"Игрок {Run.OpponentRating}" : "Соперник";
                Label(header,name,-73,0,99,36,18,Cream,TextAnchor.MiddleLeft);
                Box(header,"Track",66,0,175,29,Hex(0x442A22),13,Shape.Flat);
                var fill = bars[side] = Box(header,"Fill",-19,0,170,24,ally ? Hex(0x68B539) : Hex(0xD9563D),12,Shape.Flat);
                fill.pivot=new Vector2(0,.5f);
                health[side] = Label(header,$"{MaxHealth} / {MaxHealth}",66,0,160,29,17,Color.white);
                var outline = health[side].gameObject.AddComponent<Outline>();
                outline.effectColor = new Color32(38,23,11,190);
                lastHp[side]=MaxHealth;
                hitAt[side]=-2000;
                hits[side] = Label(boards,"",0,dir*285,150,48,32,Color.white);
                hits[side].gameObject.AddComponent<Outline>().effectColor = Ink;
            }
            Box(boards,"Ribbon",0,0,292,41,Pine,20,Shape.Flat);
            banner = Label(boards,"Расстановка",0,0,282,37,21,Cream);
        }

        void RefreshBeds(CombatSide preview = null)
        {
            for(int i=0;i<beds.Length;i++)
            {
                var bed=beds[i];
                var fighter=i<Cells ? Run.Player[i] : Run.Enemy[i-Cells];
                var plot = bed.Root.GetComponent<GardenGraphic>();
                var target = i<Cells ? preview?[i] : null;
                bool affected = preview != null && i<Cells && (fighter==null || target?.Ability.Passive==false)
                    && preview.SpeedBonusFrom(selectedCell,i)>0;
                plot.color = i==selectedCell ? Honey : affected ? Green : Hex(0xB96C3D);
                if (bed.Content!=fighter) SetFighter(bed,plot,fighter);
                if (bed.Status)
                {
                    bool show = (affected || i==selectedCell) && target?.Speed>100;
                    bed.Status.transform.parent.gameObject.SetActive(show);
                    if (show) bed.Status.text=$"+{target.Speed-100}%";
                }
            }
        }

        void SetFighter(Bed bed, GardenGraphic plot, Fighter fighter)
        {
            bed.Content=fighter;
            plot.SetPlotPlant(fighter?.Variety);
            Remove(bed.Plant);
            Remove(bed.Progress);
            if (bed.Growth) Remove(bed.Growth.rectTransform);
            if (bed.Status) Remove((RectTransform)bed.Status.transform.parent);
            bed.Status=bed.Growth=null;
            if (fighter==null) return;
            int growth=fighter.Remaining;
            bed.Plant=Produce(bed.Root,fighter.Crop,0,growth>0 ? 6 : 1,growth>0 ? 39 : 59,fighter.Variety.IsGolden);
            bed.Pose = bed.Plant.GetComponent<RawImage>();
            if (growth>0)
            {
                bed.Progress=Box(bed.Root,"Age",0,-18,57,20,Pine,9,Shape.Flat);
                bed.Growth=Label(bed.Root,$"{growth} р.",0,-18,56,20,15,Cream);
            }
            else
            {
                bed.Progress=Box(bed.Root,"Cooldown",-26,-25,0,5,Honey,2,Shape.Flat);
                bed.Progress.pivot=new Vector2(0,.5f);
                var tag=Box(bed.Root,"Status",0,21,64,19,Pine,8,Shape.Flat);
                bed.Status=Label(tag,"",0,0,61,19,14,Color.white);
            }
        }

        void ClickCell(int index)
        {
            if (Run.Phase!=BattlePhase.Planning || modal) return;
            if (selectedCell>=0)
            {
                Run.Move(selectedCell,index);
                selectedCell=-1;
            }
            else if (Run.Player[index]!=null)
            {
                selectedCell=index;
                chosen=null;
            }
            else if (chosen!=null && Run.Plant(chosen,index))
            {
                if (chosen.Count==0) chosen=Run.Bag.FirstOrDefault();
            }
            else return;
            Plan();
        }

        void ShowLives(RectTransform parent, float y)
        {
            var row = Box(parent,"Lives",0,y,212,44,Pine,22,Shape.Flat);
            Label(row,"Жизни",-54,0,90,34,20,Cream);
            for (int i=0;i<StartingLives;i++)
            {
                int x=4+i*36;
                Box(row,"Slot"+i,x,0,30,30,Hex(0x163427),15,Shape.Flat);
                hearts[i]=Icon(row,Shape.Heart,x,0,31);
            }
            RefreshLives();
        }

        void RefreshLives()
        {
            for (int i=0;i<hearts.Length;i++) hearts[i].gameObject.SetActive(i<Run.Lives);
        }

        void Plan()
        {
            Remove(controls);
            controls=Node(stage,"Planning",0,0,1030,780);
            var preview=selectedCell>=0 ? new CombatSide(Run.Player,default) : null;
            RefreshBeds(preview);
            var left=Box(controls,"Round",-346,224,288,231,Cream,26);
            Icon(left,Shape.Medal,0,94,83);
            Label(left,$"Раунд {Run.Round} из {Run.RoundLimit}",0,27,250,42,28,Ink);
            for(int i=1;i<=Run.RoundLimit;i++)
            {
                float x=(i-(Run.RoundLimit+1)*.5f)*24;
                Box(left,"Stage"+i,x,-14,20,14,i==Run.Round ? Honey : i<Run.Round ? Pine : Toast,6,Shape.Flat);
            }
            ShowLives(left,-66);
            var detail=Box(controls,"Details",-346,-56,288,282,Cream,26);
            var active=selectedCell>=0 ? Run.Player[selectedCell] : null;
            var variety=active?.Variety ?? chosen?.Variety;
            var crop=variety?.Crop;
            if (crop!=null)
            {
                Produce(detail,variety,0,104,57);
                Label(detail,crop.Name,0,56,257,35,25,Ink);
                Label(detail,Stats(variety,true,preview?[selectedCell]?.WaitMs),0,10,266,60,18,Pine);
            }
            else
            {
                Icon(detail,Shape.Sack,0,88,74);
                Label(detail,Run.Packed==0 ? "Мешочек пуст" : "Выберите семена",0,26,260,52,24,Ink);
            }
            string hint=active!=null ? "Выберите другую грядку, чтобы переместить растение" :
                chosen!=null ? "Нажмите на свободную грядку на нижнем поле" :
                "Нажмите на растение, чтобы изменить расстановку";
            if (active==null && chosen!=null && crop.Battle.Growth > Run.RoundLimit-Run.Round)
                hint="До конца турнира это растение не успеет вырасти";
            bool selling=Run.CanSell(selectedCell);
            if (selling && active.Remaining>0) hint+=$"\nДо созревания: {active.Remaining} р.";
            Label(detail,hint,0,-49,253,56,17,Ink);
            if (selling)
                ActionButton(detail,"Sell",$"Продать за {Run.SellPrice(selectedCell)}",0,-102,225,45,Honey,()=>{
                    if (Run.Sell(selectedCell)) { selectedCell=-1; Plan(); }
                });
            else
                Label(detail,active?.Remaining>0 ? $"До созревания: {active.Remaining} р." : $"Засуха через {DroughtStart} с",0,-102,252,31,17,Pine);
            ActionButton(controls,"Fight","Начать бой",-346,-251,288,65,Green,StartFight,Run.Player.Any(p=>p!=null));
            if (!Run.Training) ActionButton(controls,"Exit","На ферму",-346,-327,213,50,Cream,ConfirmLeave);
            BagPanel();
            if (Run.Shopping) ShopPanel();
            else
            {
                var info=Box(controls,"Advice",346,-169,288,247,Cream,26);
                Icon(info,Shape.Sun,0,80,54);
                Label(info,"Засуха",0,28,246,38,25,Ink);
                Label(info,"После 30 секунд обе стороны теряют здоровье. Урон растёт каждую секунду.",0,-48,242,104,19,Pine);
            }
        }

        void BagPanel()
        {
            var bag=Box(controls,"Bag",346,221,288,300,Cream,25);
            Icon(bag,Shape.Sack,-106,118,45);
            Label(bag,$"Мешочек · {Run.Packed}",17,118,212,41,23,Ink);
            if (Run.Bag.Count==0)
            {
                Label(bag,"Все семена высажены",0,4,236,64,22,Pine);
                return;
            }
            var (items,top)=SeedList(bag,Run.Bag.Count,3,258,74,52);
            for(int i=0;i<Run.Bag.Count;i++)
            {
                var seed=Run.Bag[i];
                var row=Box(items,"Slot"+i,0,top-i*74,258,65,seed==chosen ? Honey : Toast,14,Shape.Panel,true);
                Listen(row,()=>{chosen=seed;selectedCell=-1;Plan();});
                Produce(row,seed.Variety,-97,1,50);
                Label(row,seed.Variety.Crop.Name+" × "+seed.Count,25,13,181,30,19,Ink,TextAnchor.MiddleLeft);
                int n=Run.FromFarm(seed);
                string source=n==0 ? "Из магазина" : n==seed.Count ? "Боевой запас" : $"Запас {n} · Магазин {seed.Count-n}";
                Label(row,MutationLabel(seed.Variety,source),25,-12,181,30,15,Pine,TextAnchor.MiddleLeft);
            }
        }

        bool ownShop;

        void ShopPanel()
        {
            var shop=Box(controls,"Shop",346,-158,288,428,Cream,25);
            Label(shop,"Магазин",-68,185,118,36,23,Ink);
            Label(shop,$"Удобрения: {Run.Funds}",57,184,139,32,18,Pine);
            void Tab(bool own, string title, float x, bool frozen)
            {
                var button=ActionButton(shop,own ? "Personal" : "Random",title,x,144,126,40,
                    ownShop==own ? Green : Toast,()=>{ownShop=own;Plan();});
                if (frozen) Box(button,"Frozen",0,-17,90,5,Hex(0x2989B5),2,Shape.Flat);
            }
            Tab(false,"Случайные",-65,Run.Frozen);
            Tab(true,"Мои семена",65,Run.PersonalFrozen);
            bool empty=ownShop ? !Run.HasStock : !Run.HasRandomStock;
            if (empty)
                Label(shop,ownShop ? "Нет свободных семян в боевом запасе." : "Все доступные семена раскуплены.",0,-7,238,108,21,Pine);
            int count=Run.Shop.Count;
            int visible=ownShop ? Run.PersonalShop.Count(s=>s!=null) : Run.Shop.Count(c=>c!=null);
            if (!empty && visible==0)
                Label(shop,ownShop ? "Обновите магазин, чтобы увидеть семена из запаса." :
                    "Обновите магазин, чтобы увидеть новые семена.",0,-7,238,108,20,Pine);
            int step=Math.Min(56,262/Math.Max(1,visible));
            int row=0;
            for (int i=0;!empty && i<count;i++)
            {
                int index=i;
                var plant=ownShop ? Run.PersonalShop[i]?.Variety :
                    Run.Shop[i]==null ? null : new Variety(Run.Shop[i]);
                if (plant==null) continue;
                float y=visible<4 ? 87-row*step : -10+((visible-1)*.5f-row)*step;
                row++;
                var crop=plant.Crop;
                Produce(shop,plant,-105,y,Math.Min(48,step-2));
                bool mutant=plant.Mutations.Count>0;
                Label(shop,crop.Name,-12,y+(mutant ? 9 : 0),130,24,18,Ink,TextAnchor.MiddleLeft);
                if (mutant) Label(shop,MutationLabel(plant,""),-12,y-11,130,19,14,Pine,TextAnchor.MiddleLeft);
                int price=crop.BattleBuyPrice;
                void Buy()
                {
                    if (!Run.Buy(index,ownShop)) return;
                    Dismiss();
                    chosen=Run.Bag.First(s=>s.Variety.Matches(plant));
                    selectedCell=-1;
                    Plan();
                }
                var info=Box(shop,"Info"+i,-39,y,182,step-1,Color.clear,0,Shape.Flat,true);
                Listen(info,()=>{
                    string names=plant.Mutations.Count==0 ? "Обычные семена" : plant.MutationNames;
                    var panel=Dialog(crop.Name,names+"\n"+Stats(plant,true));
                    Produce(panel,plant,0,153,76);
                    ActionButton(panel,"Back","Назад",-133,-94,210,56,Toast,Dismiss);
                    ActionButton(panel,"Buy",$"Купить за {price}",112,-94,250,56,Honey,Buy,Run.Funds>=price);
                });
                ActionButton(shop,"Buy"+i,$"+  {price}",90,y,72,38,Honey,Buy,Run.Funds>=price);
            }
            if (ownShop && !empty && visible>0 && visible<4)
                Label(shop,"При покупке семя списывается из боевого запаса.",0,-98,232,72,17,Pine);
            ActionButton(shop,"Reroll",$"Обновить · {Run.RerollPrice}",-65,-173,126,48,Toast,
                ()=>{Run.Reroll(ownShop);Plan();},!empty && Run.Funds>=Run.RerollPrice);
            bool frozen=ownShop ? Run.PersonalFrozen : Run.Frozen;
            ActionButton(shop,"Freeze",frozen ? "Разморозить" : "Заморозить",65,-173,126,48,
                frozen ? Hex(0x93DBFA) : Toast,()=>{Run.ToggleFreeze(ownShop);Plan();},
                Run.CanToggleFreeze(ownShop));
        }

        void StartFight()
        {
            if (!Run.StartFight()) return;
            ShowFight();
        }

        double FightTime(double now) => elapsedAtSpeedChange + (now-speedChangedAt)*1000*fightSpeed;

        void ChangeFightSpeed(int speed, RectTransform panel)
        {
            if (Run?.Phase != BattlePhase.Fighting || speed == fightSpeed) return;
            double now=Time.timeAsDouble;
            elapsedAtSpeedChange=Math.Max(Run.Fight.ElapsedMs,FightTime(now));
            speedChangedAt=now;
            panel.Find($"Speed{fightSpeed}").GetComponent<GardenGraphic>().color=Toast;
            fightSpeed=speed;
            panel.Find($"Speed{fightSpeed}").GetComponent<GardenGraphic>().color=Green;
        }

        void ShowFight()
        {
            elapsedAtSpeedChange=Run.Fight.ElapsedMs;
            speedChangedAt=Time.timeAsDouble;
            selectedCell=-1;
            RefreshBeds();
            Remove(controls);
            controls=Node(stage,"Fighting",0,0,1030,780);
            var glow=Box(cover,"Sunlight",0,0,0,0,Color.clear,0,Shape.Flat);
            glow.anchorMin=Vector2.zero;
            glow.anchorMax=Vector2.one;
            glow.SetAsFirstSibling();
            sunlight=glow.GetComponent<GardenGraphic>();
            foreach (var bed in beds)
            {
                if (bed.Content==null || bed.Content.Remaining>0) continue;
                if (bed.Content.Crop.Battle.Ability.Passive) continue;
                if (bed.Pose)
                {
                    bed.Shot = Produce(boards, bed.Content.Crop, 0, 0, 26);
                    bed.Shot.GetComponent<RawImage>().uvRect = CropArt.Frame(CropArt.Projectile);
                    continue;
                }
                bed.Shot=Box(boards,"Shot",0,0,19,19,bed.Content.Crop.Icon==ProduceIcon.Carrot ?
                    Hex(0xFF8626) : Hex(0x9FE64B),9,Shape.Flat);
                Box(bed.Shot,"Core",0,0,11,11,Hex(0xFFFBA5),5,Shape.Flat);
            }
            var left=Box(controls,"Clock",-346,0,279,302,Cream,29);
            Icon(left,Shape.Medal,0,137,88);
            Label(left,$"Раунд {Run.Round} из {Run.RoundLimit}",0,59,252,56,30,Ink);
            timer=Label(left,"",0,-8,256,80,51,Pine);
            ShowLives(left,-89);
            var speedPanel=Box(controls,"Speed",-346,-218,279,103,Cream,24);
            speedPanel.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups=true;
            Label(speedPanel,"Скорость боя",0,28,246,30,20,Ink);
            int position=0;
            foreach (int speed in new[] { 1, 2, 3, 5 })
                ActionButton(speedPanel,$"Speed{speed}",$"×{speed}",-90+60*position++,-18,53,42,
                    speed==fightSpeed ? Green : Toast,()=>ChangeFightSpeed(speed,speedPanel));
            var right=Box(controls,"Drought",346,0,279,302,Cream,29);
            Icon(right,Shape.Sun,0,115,91);
            Label(right,"Засуха",0,42,247,51,29,Ink);
            drought=Label(right,"",0,-54,232,112,22,Pine);
            for (int side=0;side<2;side++)
            {
                var panel=Box(controls,"Effects"+side,346,side==0 ? -257 : 257,279,128,Cream,24);
                Label(panel,side==0 ? "Вы" : "Соперник",0,37,240,32,21,Ink);
                armor[side]=Label(panel,"",-85,-12,84,66,18,Hex(0x285779));
                burn[side]=Label(panel,"",0,-12,84,66,18,Hex(0xB33B21));
                poison[side]=Label(panel,"",85,-12,84,66,18,Hex(0x367426));
            }
            UpdateCombat(true);
        }

        void UpdateCombat(bool initial=false)
        {
            var fight=Run.Fight;
            int ms=fight.ElapsedMs, seconds=ms/1000;
            sunlight.color=new Color32(250,135,20,(byte)Mathf.Clamp((seconds-DroughtStart)*8,0,150));
            timer.text=$"00:{seconds:00}";
            banner.text=seconds<DroughtStart ? "Бой" : "Засуха";
            drought.text=seconds<DroughtStart ? $"Начнётся через {DroughtStart-seconds} с" :
                $"Обе стороны потеряют\n{fight.Drought+1} HP через секунду";
            for(int side=0;side<2;side++)
            {
                var hero=side==0 ? fight.Player : fight.Enemy;
                armor[side].text=$"Броня\n{hero.Armor}";
                burn[side].text=$"Поджог\n{hero.Burn.Points}";
                poison[side].text=$"Яд\n{hero.Poison.Points}";
                int hp=hero.Hp;
                if (lastHp[side]!=hp)
                {
                    hits[side].text=$"{hp-lastHp[side]:+0;-0}";
                    hitAt[side]=initial ? -2000 : ms;
                    lastHp[side]=hp;
                    bars[side].sizeDelta = new Vector2(170f*hp/MaxHealth,24);
                    health[side].text=$"{hp} / {MaxHealth}";
                }
                float t=(ms-hitAt[side])/820f;
                hits[side].gameObject.SetActive(t<1);
                hits[side].rectTransform.anchoredPosition=new Vector2(0,(side==0?-1:1)*(277+t*48));
            }
            for(int i=0;i<beds.Length;i++)
            {
                var bed=beds[i];
                if (bed.Content==null || bed.Content.Remaining>0) continue;
                var plant=(i<Cells ? fight.Player : fight.Enemy)[i%Cells];
                bool blocked=plant.BlockMs>0;
                bool counter=ms-plant.LastCounterMs<450;
                var tag=bed.Status.transform.parent;
                tag.gameObject.SetActive(blocked || counter || plant.Speed>100);
                tag.GetComponent<GardenGraphic>().color=blocked ? Hex(0xA43228) : Pine;
                bed.Status.text=blocked ? $"Блок {plant.BlockMs/1000f:0.0}" :
                    counter ? "Ответ" : $"+{plant.Speed-100}%";
                if (plant.Ability.Passive)
                {
                    bed.Plant.localScale=Vector3.one*(counter && !blocked ? 1.15f : 1);
                    continue;
                }
                float interval=plant.Stats.IntervalMs*100f/plant.Speed;
                bed.Progress.sizeDelta=new Vector2(52f*plant.Progress,5);
                float travel=blocked ? 0 : 1-plant.WaitMs/Mathf.Min(490f,interval);
                var art = bed.Content.Crop.Art;
                float direction = i < Cells ? 1 : -1;
                if (plant.Ability.Friendly) direction=-direction;
                if (bed.Pose)
                {
                    // Wind up before launch, then recover while the projectile is in flight.
                    float attack = blocked ? 0 : 1 - plant.WaitMs / Mathf.Min(840f, interval);
                    float windup = Mathf.Sin(Mathf.PI * Mathf.Clamp01(attack * 2.4f));
                    float release = Mathf.Sin(Mathf.PI * Mathf.Clamp01(travel * 2.5f));
                    // The atlas has one gold pose. Keep its UVs throughout the attack.
                    if (bed.Content.Variety.IsGolden)
                    {
                        float stretch = .12f * (release - windup);
                        bed.Plant.localScale = new Vector3(1f / (1f + stretch), 1f + stretch, 1);
                    }
                    else
                        bed.Pose.uvRect = CropArt.Frame(Mathf.RoundToInt(Mathf.Clamp01(attack) * CropArt.LastAttack));
                    bed.Plant.anchoredPosition = new Vector2(0, 1 + direction * (8 * release - 4 * windup));
                }
                bed.Shot.gameObject.SetActive(travel>0);
                if (travel>0)
                {
                    Vector2 from=boards.InverseTransformPoint(bed.Root.position);
                    Vector2 to=new Vector2(from.x*.47f+56,direction*353);
                    float arc = (art?.arc ?? 42) * Mathf.Sin(Mathf.PI * travel * (art?.waves ?? 1));
                    bed.Shot.anchoredPosition = Vector2.Lerp(from,to,travel) + Vector2.right * direction * arc;
                    if (art != null)
                        bed.Shot.localRotation = Quaternion.Euler(0, 0, (direction>0 ? 0 : 180) + 360 * art.turns * travel);
                }
                if (bed.Pose) continue;
                float punch=Mathf.Sin(Mathf.PI*Mathf.Clamp01(travel*2));
                bed.Plant.localScale=Vector3.one*(1+punch*.18f);
                bed.Plant.anchoredPosition=new Vector2(0,1+direction*10*punch);
            }
        }
    }
}
