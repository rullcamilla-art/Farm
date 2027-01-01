using System;
using System.Linq;
using UnityEngine;
using Shape = Farm.GardenGraphic.Shape;

namespace Farm
{
    public sealed partial class TournamentWindow
    {
        RectTransform stockEntry, shade, stockPanel, farmList, battleList;
        public bool StorageOpen => shade;
        internal RectTransform TransferTarget { get; private set; }
        internal RectTransform EnterTarget => (RectTransform)stockPanel.Find("Enter");

        void OpenBattleStorage()
        {
            if (IsOpen || StorageOpen) return;
            hud.CancelTool();
            shade = Box(transform,"Transfer",0,0,0,0,new Color32(19,38,25,170),0,Shape.Flat,true);
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            DrawStorage();
        }

        public void CloseBattleStorage()
        {
            if (!StorageOpen) return;
            Remove(shade);
            shade = stockPanel = farmList = battleList = null;
            hud.Refresh();
        }

        void DrawStorage()
        {
            Remove(stockPanel);
            TransferTarget = null;
            stockPanel = Box(shade,"Panel",0,0,1020,668,Cream,32);
            FitStorage();
            Label(stockPanel,"Боевое хранилище",0,286,670,52,34,Ink);
            Label(stockPanel,"Перенесите семена в боевой запас для мешочка и покупок в турнире.",0,242,950,36,21,Pine);
            DrawColumn(true,ref farmList);
            DrawColumn(false,ref battleList);
            ActionButton(stockPanel,"Close","На ферму",-133,-279,222,58,Toast,CloseBattleStorage);
            ActionButton(stockPanel,"Enter","К турниру",133,-279,262,58,Green,()=>{
                CloseBattleStorage();
                Open();
            },field.BattleStorage.Total>0 || field.CurrentTournament!=null);
        }

        void FitStorage()
        {
            var size = ((RectTransform)transform).rect.size;
            stockPanel.localScale = Vector3.one * Mathf.Min(1,size.x/1040f,size.y/688f);
        }

        void DrawColumn(bool toBattle,ref RectTransform scroll)
        {
            var storage = toBattle ? field.SeedStorage : field.BattleStorage;
            var column = Box(stockPanel,toBattle ? "Farm" : "Battle",toBattle ? -244 : 244,-5,474,446,
                toBattle ? Toast : Hex(0xD6E99A),21,Shape.Flat);
            string title = toBattle ? "Хранилище семян" : "Боевой запас";
            Label(column,$"{title} · {storage.Total}",0,189,436,43,24,Ink);
            var slots = storage.Slots.OrderBy(s=>s.Variety.Crop.UnlockLevel)
                .ThenBy(s=>s.Variety.Crop.Icon).ThenByDescending(s=>s.Variety.Mutations.Count)
                .ThenBy(s=>s.Variety.MutationNames,StringComparer.Ordinal).ToArray();
            var (items,top) = ScrollList(column,slots.Length,5,436,74,121,ref scroll);
            if (slots.Length==0)
                Label(column,toBattle ? "Соберите урожай или купите семена на ферме." :
                    "Перенесите сюда семена из левого списка.",0,0,346,104,22,Pine);
            for (int i=0;i<slots.Length;i++)
            {
                var seed = slots[i];
                var plant = seed.Variety;
                int free = field.Available(seed);
                var row = Box(items,"Seed"+i,0,top-i*74,436,68,Hex(0xFFFCED),13,Shape.Flat);
                Produce(row,plant,-183,0,54);
                Label(row,$"{plant.Crop.Name} × {seed.Count}",-49,13,203,29,20,Ink,TextAnchor.MiddleLeft);
                string info = free<seed.Count ? $"В мешочке · {seed.Count-free}" :
                    plant.Mutations.Count==0 ? "Обычные семена" : plant.MutationNames;
                Label(row,info,-49,-14,203,29,16,Pine,TextAnchor.MiddleLeft);
                void Move(int amount)
                {
                    if (!field.TransferSeeds(seed,amount,toBattle)) return;
                    hud.Refresh();
                    DrawStorage();
                }
                var one = ActionButton(row,"One",toBattle ? "В бой" : "Назад",100,0,84,46,toBattle ? Green : Toast,()=>Move(1),free>0);
                var all = ActionButton(row,"All","Все",178,0,60,46,Honey,()=>Move(free),free>0);
                if (field.Guided && toBattle && !TransferTarget)
                {
                    int needed = field.TrainingNeed(plant.Crop.Icon);
                    if (needed > 0) TransferTarget = free <= needed ? all : one;
                }
            }
        }
    }
}
