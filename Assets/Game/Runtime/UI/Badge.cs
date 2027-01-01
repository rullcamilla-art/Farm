using UnityEngine;
using UnityEngine.UI;

namespace Farm
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class Badge : MaskableGraphic
    {
        public enum Kind { Seed, Crop, Hint, Wallet, Coin, Shop, Harvest, Brush, ActiveBrush, Parent, SelectedParent, Level, Clock, ActiveClock, Ring, Composter, PlotLock }
        [SerializeField] Kind kind;
        ProduceIcon produce;
        [SerializeField] RawImage portrait;
        bool golden;
        Variety plant;
        float progress;

        public void SetProgress(float value)
        {
            if (progress == value) return;
            progress = value;
            SetVerticesDirty();
        }

        public static Badge CreateHarvestMarker(Transform parent, int plot)
        {
            var marker = new GameObject($"Harvest{plot}", typeof(RectTransform), typeof(Badge)).GetComponent<Badge>();
            marker.kind = Kind.Harvest;
            marker.raycastTarget = false;
            marker.transform.SetParent(parent, false);
            marker.transform.SetAsFirstSibling();
            marker.rectTransform.sizeDelta = new Vector2(44, 50);
            return marker;
        }

        public void SetKind(Kind value)
        {
            if (kind == value) return;
            kind = value;
            plant = null;
            if (portrait) portrait.enabled = false;
            SetVerticesDirty();
        }

        public void SetProduce(CropType crop, bool gold = false) => SetProduce(crop.Icon, gold, crop.Art);

        public void SetProduce(Variety variety)
        {
            SetProduce(variety.Crop, variety.IsGolden);
            plant = variety;
        }

        public void SetSeed(Variety variety)
        {
            plant = variety;
            SetVerticesDirty();
        }

        public void SetProduce(ProduceIcon value, bool gold = false, CropArt art = null)
        {
            plant = null;
            if (art != null)
            {
                if (!portrait)
                {
                    portrait = new GameObject("Produce", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                    portrait.rectTransform.SetParent(transform, false);
                    portrait.rectTransform.sizeDelta = new Vector2(42, 42);
                    portrait.raycastTarget = false;
                }
                portrait.texture = art.poses;
                portrait.uvRect = CropArt.Frame(gold ? CropArt.Gold : 0);
            }
            if (portrait) portrait.enabled = art != null;
            produce = value;
            golden = gold;
            SetVerticesDirty();
        }

        public static void AddRing(RectTransform icon, Variety variety)
        {
            if (variety.Mutations.Count == 0) return;
            var ring = new GameObject("Mutations", typeof(RectTransform), typeof(Badge)).GetComponent<Badge>();
            ring.kind = Kind.Ring;
            ring.plant = variety;
            ring.raycastTarget = false;
            ring.rectTransform.SetParent(icon, false);
            ring.rectTransform.sizeDelta = icon.sizeDelta;
        }

        void MutationRing(VertexHelper mesh, Vector2 center, float radius)
        {
            int count = plant.Mutations.Count;
            int steps = Mathf.CeilToInt(48f / count);
            for (int i = 0; i < count; i++)
            {
                var tint = MutationFrame.Tint(plant, i);
                for (int j = 0; j <= steps; j++)
                {
                    float angle = Mathf.PI * (.25f + 2f * (i + (float)j / steps) / count);
                    Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
                    int k = mesh.currentVertCount;
                    mesh.AddVert(center + direction * radius, tint, Vector2.zero);
                    mesh.AddVert(center + direction * (radius - 3.5f), tint, Vector2.zero);
                    if (j == 0) continue;
                    mesh.AddTriangle(k-2, k-1, k);
                    mesh.AddTriangle(k, k-1, k+1);
                }
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            Vector2 size = rect.size * .5f;
            Vector2 center = rect.center;
            if (kind == Kind.PlotLock)
            {
                var ink = new Color32(73, 45, 28, 255);
                var brass = new Color32(247, 204, 124, 255);
                var shackle = center + Vector2.up * 6;
                Oval(shackle, new(11, 12), 0, ink);
                Oval(shackle, new(9, 10), 0, brass);
                Oval(shackle, new(5, 6), 0, ink);
                var body = center + Vector2.down * 5;
                Rounded(body, new(15, 11), ink);
                Rounded(body, new(13, 9), brass);
                Oval(body + Vector2.up * 2, new(3, 3), 0, ink);
                Oval(body + Vector2.down * 2, new(1.6f, 3), 0, ink);
                return;
            }
            if (kind == Kind.Ring)
            {
                MutationRing(mesh, center, size.y - 1);
                return;
            }
            if (kind == Kind.Harvest || kind == Kind.Parent || kind == Kind.SelectedParent)
            {
                Vector2 bubble = center + Vector2.up * 3;
                Pin(bubble + Vector2.down * 2, 22, new Color32(68,36,13,105));
                Pin(bubble, 22, new Color32(126,65,21,255));
                Pin(bubble, 20.5f, new Color32(255,255,225,255));
                if (kind == Kind.SelectedParent)
                {
                    Pin(bubble, 18, new Color32(52,137,69,255));
                    Oval(bubble + new Vector2(-6,-3), new(3.5f,8), 44, Color.white);
                    Oval(bubble + new Vector2(4,1), new(3.5f,13), -38, Color.white);
                    return;
                }
                if (kind == Kind.Parent)
                {
                    Pin(bubble, 18, new Color32(187,231,247,255));
                    Brush(bubble, .82f);
                    return;
                }
                Pin(bubble, 18, new Color32(255,197,27,255));
                Oval(bubble + Vector2.up, new(17,16), 0, new Color32(255,222,56,255));

                var orange = new Color32(234,84,6,255);
                void Hand(float x, float y, float w, float h, float angle = 0)
                {
                    Vector2 offset = Quaternion.Euler(0,0,38) * new Vector2(x,y);
                    Oval(bubble + offset, new(w,h), 38 + angle, orange);
                }
                Hand(1,-2,8.5f,8);
                Hand(-5,5,2.4f,8);
                Hand(0,6,2.3f,8);
                Hand(5,5,2.2f,7);
                Hand(9,3,1.9f,5,-10);
                Hand(-8,-2,3,6,40);
                Hand(1,-10,5.5f,2.8f);
                return;
            }
            if (kind == Kind.Coin)
            {
                Coin(center, size.y);
                return;
            }
            bool dark = kind == Kind.Hint;
            Rounded(center + Vector2.down*4, size, new Color32(45,34,21,80));
            Rounded(center, size, dark ? new Color32(40,59,39,245) : new Color32(111,65,35,255));
            if (dark) return;
            Rounded(center+Vector2.up, size-Vector2.one*2, kind == Kind.Shop || kind == Kind.ActiveBrush || kind == Kind.ActiveClock
                ? new Color32(255,202,79,255) : new Color32(255,244,208,255));
            Vector2 icon = center + Vector2.left * (size.x - size.y);
            if (kind == Kind.Level)
            {
                var track = center + Vector2.down * 11;
                float width = size.x - 24;
                Rounded(track, new(width, 6), new Color32(129, 94, 49, 255));
                Rounded(track, new(width - 1, 5), new Color32(226, 205, 154, 255));
                if (progress > 0)
                {
                    float fill = Mathf.Lerp(5, width - 1, progress);
                    Rounded(track + Vector2.left * (width - 1 - fill), new(fill, 5), new Color32(87, 160, 49, 255));
                }
                return;
            }
            if (kind == Kind.Brush || kind == Kind.ActiveBrush)
            {
                Oval(icon, new(21,21), 0, new Color32(187,231,247,255));
                Brush(icon, 1);
                return;
            }
            if (kind == Kind.Clock || kind == Kind.ActiveClock)
            {
                var ink = new Color32(38,73,77,255);
                Oval(icon, new(21,21), 0, ink);
                Oval(icon, new(19,19), 0, new Color32(64,185,170,255));
                Oval(icon, new(16,16), 0, new Color32(255,253,227,255));
                for (int i = 0; i < 12; i++)
                {
                    float angle = i * 30;
                    Vector2 tick = Quaternion.Euler(0,0,angle) * Vector2.up;
                    Oval(icon + tick * 13.5f, new(1, i % 3 == 0 ? 2 : 1), angle, ink);
                }
                Oval(icon + Vector2.up * 5, new(1.6f,6), 0, ink);
                Oval(icon + new Vector2(3,-2), new(5,1.8f), -34, ink);
                Oval(icon, new(2.6f,2.6f), 0, new Color32(231,90,35,255));
                return;
            }
            if (kind == Kind.Composter)
            {
                var wood = new Color32(114,59,28,255);
                var plank = new Color32(223,143,58,255);
                Rounded(icon + Vector2.down*5, new(15,10), wood);
                for (int i = 0; i < 3; i++)
                    Rounded(icon + Vector2.up*(1-i*6), new(16,2.4f), plank);
                Oval(icon + new Vector2(-11,-5), new(2,11), 0, wood);
                Oval(icon + new Vector2(11,-5), new(2,11), 0, wood);
                Oval(icon + new Vector2(1,7), new(2,7), -15, new Color32(60,106,38,255));
                Oval(icon + new Vector2(6,12), new(9,4), 35, new Color32(68,138,39,255));
                Oval(icon + new Vector2(-5,10), new(7,4), -32, new Color32(132,186,32,255));
                return;
            }
            if (kind == Kind.Wallet)
            {
                Coin(icon, 19);
                return;
            }
            if (kind == Kind.Shop)
            {
                var wood = new Color32(113,56,28,255);
                Rounded(icon+Vector2.down*4, new(14,10), wood);
                Rounded(icon+Vector2.down*4, new(10,6), new Color32(255,231,157,255));
                Rounded(icon+new Vector2(4,-6), new(4,4), wood);
                Rounded(icon+Vector2.down*11, new(16,3), wood);
                Rounded(icon+Vector2.up*9, new(16,5), new Color32(206,66,34,255));
                for (int i = -2; i <= 2; i++)
                    Oval(icon + new Vector2(i*7,7), new(4.5f,8), i*9,
                        i%2 == 0 ? new Color32(206,66,34,255) : new Color32(255,250,217,255));
                return;
            }
            Oval(icon, new(21,21), 0, golden ? new Color32(255,214,78,255) : new Color32(240,219,168,255));
            if (plant?.Mutations.Count > 0) MutationRing(mesh, icon, size.y - 1);
            if (kind == Kind.Seed)
            {
                Oval(icon + new Vector2(-4,-3),new(7,12),-38,new Color32(137,74,34,255));
                Oval(icon + new Vector2(-5,-1),new(6,10),-38,new Color32(197,119,51,255));
                Oval(icon + new Vector2(6,9),new(10,4),28,new Color32(82,142,38,255));
                Oval(icon + new Vector2(-5,9),new(7,3),-32,new Color32(119,168,34,255));
            }
            else if (portrait && portrait.enabled) return;
            else if (produce == ProduceIcon.Cabbage)
            {
                var outer = golden ? new Color32(180,100,8,255) : new Color32(52,119,51,255);
                var inner = golden ? new Color32(249,173,9,255) : new Color32(126,185,52,255);
                var light = golden ? new Color32(255,244,149,255) : new Color32(201,226,94,255);
                Oval(icon, new(14,15), 0, outer);
                Oval(icon + new Vector2(0,3), new(13,12), 0, inner);
                Oval(icon + new Vector2(-1,5), new(10,9), 18, light);
                Oval(icon + new Vector2(-8,-4), new(7,13), 44, outer);
                Oval(icon + new Vector2(9,-3), new(7,13), -36, outer);
                Oval(icon + new Vector2(-7,-3), new(5,12), 44, inner);
                Oval(icon + new Vector2(7,-4), new(5,12), -42, inner);
                Oval(icon + new Vector2(6,-5), new(1,9), -42, light);
                Oval(icon + new Vector2(-5,-4), new(1,7), 46, light);
            }
            else
            {
                Oval(icon + new Vector2(6,10),new(4,9),-8,new Color32(84,150,39,255));
                Oval(icon + new Vector2(11,7),new(4,8),-61,new Color32(104,168,33,255));
                int start = mesh.currentVertCount;
                var orange = golden ? new Color32(221,140,0,255) : new Color32(244,111,20,255);
                mesh.AddVert(icon+new Vector2(-13,-14),orange,Vector2.zero);
                mesh.AddVert(icon+new Vector2(-5,8),orange,Vector2.zero);
                mesh.AddVert(icon+new Vector2(9,-3),orange,Vector2.zero);
                mesh.AddTriangle(start,start+1,start+2);
                Oval(icon+new Vector2(2,2),new(9,8),-40,orange);
                Oval(icon+new Vector2(-1,6),new(4,1.5f),24,new Color32(255,185,46,255));
            }

            void Brush(Vector2 p, float scale)
            {
                void Stroke(float x, float y, float w, float h, float angle, Color32 tint) =>
                    Oval(p + new Vector2(x,y)*scale, new Vector2(w,h)*scale, angle, tint);

                Stroke(5,5,4,15,-42,new Color32(111,51,24,255));
                Stroke(6,7,2.4f,11,-42,new Color32(247,153,42,255));
                Stroke(-8,-8,6,9,-42,new Color32(102,44,27,255));
                Stroke(-10,-9,4,7,-46,new Color32(209,95,31,255));
                Stroke(-13,-12,2.5f,6,-65,new Color32(255,185,39,255));
                Stroke(-3,-3,6,5,-42,new Color32(61,74,89,255));
                Stroke(-3,-3,5,3,-42,new Color32(239,247,245,255));
            }

            void Pin(Vector2 p, float radius, Color32 tint)
            {
                int start = mesh.currentVertCount;
                mesh.AddVert(p + new Vector2(-.88f,-.38f)*radius, tint, Vector2.zero);
                mesh.AddVert(p + new Vector2(-.05f,-.90f)*radius, tint, Vector2.zero);
                mesh.AddVert(p + new Vector2(-.78f,-1.25f)*radius, tint, Vector2.zero);
                mesh.AddTriangle(start,start+1,start+2);
                Oval(p, Vector2.one*radius, 0, tint);
            }

            void Coin(Vector2 p, float radius)
            {
                Vector2 r = Vector2.one * radius;
                Oval(p, r, 0, new Color32(164,86,10,255));
                Oval(p+Vector2.up, r*.90f, 0, new Color32(255,219,60,255));
                Oval(p, r*.70f, 0, new Color32(227,139,3,255));
                Oval(p+Vector2.down, r*.60f, 0, new Color32(255,184,9,255));
                Oval(p, r*new Vector2(.18f,.42f), -26, new Color32(255,235,106,255));
                Oval(p + new Vector2(-.33f,.49f)*radius, r*new Vector2(.35f,.12f), 35, new Color32(255,255,190,255));
            }

            void Rounded(Vector2 p, Vector2 r, Color32 tint) =>
                Oval(p, Vector2.one*r.y, 0, tint, r.x-r.y);

            void Oval(Vector2 p, Vector2 radii, float angle, Color32 tint, float extension=0)
            {
                int index = mesh.currentVertCount;
                var rotation = Quaternion.Euler(0,0,angle);
                mesh.AddVert(p,tint,Vector2.zero);
                for (int i=0;i<36;i++)
                {
                    float a = (i+.5f)*Mathf.PI/18;
                    float x = Mathf.Cos(a);
                    Vector3 delta = new(radii.x*x + extension*Mathf.Sign(x), radii.y*Mathf.Sin(a),0);
                    mesh.AddVert((Vector3)p+rotation*delta,tint,Vector2.zero);
                    mesh.AddTriangle(index,index+1+(i+1)%36,index+1+i);
                }
            }
        }
    }
}
