using UnityEngine;
using UnityEngine.UI;

namespace Farm
{
    // Vector artwork for the board and controls, in the same canvas as the farm badges.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class GardenGraphic : MaskableGraphic
    {
        public enum Shape { Panel, Flat, Plot, Carrot, Cabbage, Medal, Sun, Leaf, Heart, Sack, Flower, Meadow, League }
        public Shape shape;
        public float radius = 14;
        public int variant;
        public bool golden;
        Variety plotPlant;
        VertexHelper mesh;
        Vector2 origin;
        float unit;

        public void SetPlotPlant(Variety plant)
        {
            plotPlant = plant;
            SetVerticesDirty();
        }

        Color32 Ink(int rgb)
        {
            var tint = new Color32((byte)(rgb>>16), (byte)(rgb>>8), (byte)rgb, 255);
            if (!golden) return tint;
            // Carrot and cabbage are vector icons. Preserve the outlines, midtones and highlights.
            float light = (.3f*tint.r + .6f*tint.g + .1f*tint.b) / 255f;
            var amber = new Color32(255, 191, 18, 255);
            return light < .55f
                ? Color32.Lerp(new Color32(76, 35, 7, 255), amber, Mathf.InverseLerp(.21f, .55f, light))
                : Color32.Lerp(amber, new Color32(255, 255, 181, 255), Mathf.InverseLerp(.55f, .90f, light));
        }

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            mesh = helper;
            mesh.Clear();
            var rect = rectTransform.rect;
            origin = rect.center;
            unit = 1;
            float w = rect.width * .5f, h = rect.height * .5f;
            if (shape == Shape.Meadow) { Meadow(w,h); return; }
            if (shape == Shape.Panel || shape == Shape.Plot)
            {
                Round(0,-5,w,h,radius,new Color32(44,30,12,74));
                Round(0,-2,w,h,radius,Ink(0x65391F));
                Round(0,0,w-2,h-2,radius-2,Color.Lerp(color,Ink(0x813913),.38f));
                Round(0,2,w-2,h-4,radius-2,Color.Lerp(color,Color.white,.45f));
                Round(0,1,w-2,h-5,radius-2,color);
                if (shape == Shape.Plot)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float y = (i-1)*15;
                        float x = ((i+variant)%3-1)*4;
                        Oval(x,y,22,3,-6,0xA05730);
                        Oval(x,y-2,21,2.4f,-6,0xCE8047);
                    }
                    for (int i=0;i<6;i++)
                    {
                        float x = (variant*17+i*23)%49-24;
                        float y = (variant*7+i*13)%49-24;
                        Oval(x,y,2.5f,2,18,0x914726);
                        Oval(x,y+1,2.1f,1.4f,18,0xE39954);
                    }
                    if (plotPlant?.Mutations.Count > 0) DrawMutationFrame(w-2,h-2);
                }
                return;
            }
            if (shape == Shape.Flat) { Round(0,0,w,h,radius,color); return; }
            unit = Mathf.Min(w,h)/32;
            switch (shape)
            {
                case Shape.Carrot:
                    Oval(0,-18,23,9,0,new Color32(63,28,8,90));
                    for (int i = -1; i<=1; i++)
                    {
                        float x = 10 + i*11;
                        float y = 18 - i*i*4;
                        Oval(x,y,6,14,-37-i*40,0x315A29);
                        Oval(x,y+1,5,12,-37-i*40,i == 0 ? 0x8BD12C : 0x60AD29);
                        Oval(x-1,y+2,1.2f,9,-37-i*40,0xCCEB5C);
                    }
                    Triangle(-28,-28,-10,14,15,-9,0x893916);
                    Oval(3,2,15,16,-32,0x893916);
                    Triangle(-24,-24,-9,12,13,-8,0xF16512);
                    Oval(3,3,13.4f,14,-32,0xFF8515);
                    Oval(-6,-4,6,18,-41,0xFF9021);
                    Oval(-4,6,9,4,43,0xFFBC42);
                    Oval(-6,7,5,2,43,0xFFE992);
                    Oval(6,-6,5,1.6f,-34,0xC44A0C);
                    Oval(-12,-5,4,1.4f,-33,0xCE530C);
                    Oval(-8,-15,3.8f,1.3f,-33,0xC6460E);
                    break;
                case Shape.Cabbage:
                    Oval(0,-16,26,12,0,new Color32(63,28,8,90));
                    for (int i=0; i<7; i++)
                    {
                        float a = i * Mathf.PI * 2/7;
                        float x = Mathf.Cos(a)*15, y = Mathf.Sin(a)*15;
                        Oval(x,y,16,12,a*Mathf.Rad2Deg,0x29552C);
                        Oval(x,y+1,14,10,a*Mathf.Rad2Deg,0x5FA838);
                        Oval(x,y+1,13,1.2f,a*Mathf.Rad2Deg,0xA6D448);
                    }
                    Oval(0,1,21,21,0,0x406920);
                    Oval(0,3,19,19,0,0x90C837);
                    Oval(-2,6,16,15,0,0xBCE953);
                    Oval(-5,12,10,5,25,0xE7FF98);
                    for (int i=-1; i<=1; i+=2)
                    {
                        Oval(i*10,-7,10,18,-i*43,0x478329);
                        Oval(i*10,-5,9,16,-i*43,0x92CB36);
                        Oval(i*10,-5,1.5f,15,-i*43,0xD6F46A);
                    }
                    break;
                case Shape.League:
                    DrawLeague((LeagueIcon)variant);
                    break;
                case Shape.Medal:
                    Triangle(-12,3,-24,-30,0,-20,0xA73916);
                    Triangle(12,3,24,-30,0,-20,0xD14722);
                    Oval(0,5,25,25,0,0x7C3E13);
                    Oval(0,6,23,23,0,0xFFCF32);
                    Oval(0,6,18,18,0,0xED8A12);
                    for(int i=0;i<5;i++)
                    {
                        float a = i*2*Mathf.PI/5;
                        Triangle(16*Mathf.Sin(a),6+16*Mathf.Cos(a),8*Mathf.Sin(a+2),6+8*Mathf.Cos(a+2),
                            8*Mathf.Sin(a-2),6+8*Mathf.Cos(a-2),0xFFF9A2);
                    }
                    break;
                case Shape.Sun:
                    for (int i=0;i<6;i++) Oval(0,0,31,3,i*30,0xFFB91D);
                    Oval(0,0,22,22,0,0xD96714);
                    Oval(0,2,18,18,0,0xFFDF4D);
                    Oval(-6,8,7,4,30,0xFFF6AB);
                    break;
                case Shape.Heart:
                    Triangle(-27,4,27,4,0,-27,0xFFDBA6);
                    Oval(-12,9,16,16,0,0xFFDBA6);
                    Oval(12,9,16,16,0,0xFFDBA6);
                    Triangle(-23,5,23,5,0,-22,0xF34D43);
                    Oval(-11,9,13,13,0,0xF34D43);
                    Oval(11,9,13,13,0,0xF34D43);
                    Oval(-13,15,6,3,32,0xFFB695);
                    break;
                case Shape.Sack:
                    Triangle(-16,30,16,30,0,1,0xA65A27);
                    Oval(0,-7,25,23,0,0x803C1E);
                    Oval(0,-5,22,21,0,0xDA9044);
                    Oval(-4,-5,17,18,0,0xFFCB69);
                    Oval(0,14,13,4,0,0x81391A);
                    Oval(5,-3,6,11,-46,0x52832F);
                    Oval(-6,-4,5,9,42,0x7AAD2C);
                    break;
                case Shape.Leaf:
                    Oval(0,0,16,30,variant,color);
                    Oval(0,0,2,25,variant,Color.Lerp(color,Color.white,.2f));
                    break;
                case Shape.Flower:
                    for(int i=0;i<3;i++) Oval(0,0,30,10,i*60,0xFFF9D0);
                    Oval(0,0,12,12,0,0xFFAC18);
                    break;
            }
        }

        void DrawLeague(LeagueIcon icon)
        {
            Oval(0,-23,23,5,0,new Color32(98,49,10,52));
            if (icon == LeagueIcon.Seed)
            {
                Triangle(-11,11,21,24,14,-10,0x713C20);
                Oval(-2,-2,18,24,-39,0x713C20);
                Triangle(-9,9,17,20,11,-8,0xE69642);
                Oval(-2,-2,15,21,-39,0xBF6429);
                Oval(-4,1,13,19,-39,0xE69642);
                Oval(-9,6,4,10,-39,0xFFE294);
                Oval(6,-6,2,11,-39,0x91481B);
                return;
            }
            if (icon == LeagueIcon.Harvest)
            {
                // Three gilded ears bound with a red ribbon.
                for (int ear = -1; ear <= 1; ear++)
                {
                    float angle = -ear * 26;
                    var rotation = Quaternion.Euler(0,0,angle);
                    void Grain(float x, float y, float tilt)
                    {
                        Vector2 p = rotation * new Vector2(x,y);
                        p.y -= 16;
                        Oval(p.x,p.y,5,8,angle+tilt,0x8B430D);
                        Oval(p.x,p.y+.5f,3.8f,6.6f,angle+tilt,0xFFB91C);
                        Oval(p.x-1,p.y+2,1.9f,4,angle+tilt,0xFFF596);
                    }
                    Oval(ear*6,-12,2.7f,17,angle,0xB06110);
                    for (int i = 0; i < 3; i++)
                    {
                        Grain(-4,14+i*8,35);
                        Grain(4,14+i*8,-35);
                    }
                    Grain(0,39,0);
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    Oval(side*8,-15,10,6,side*16,0x982D19);
                    Oval(side*8,-14,8,4,side*16,0xFF6D32);
                }
                Oval(0,-15,5,6,0,0xB93621);
                Oval(-1,-13,3,3,0,0xFFB84C);
                return;
            }

            bool sprout = icon == LeagueIcon.Sprout;
            Oval(0,-6,4,20,0,0x28552C);
            Oval(-1,-6,1.7f,18,0,0x9ED536);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side*13, y = sprout ? 10+side*4 : -12;
                float angle = side*36;
                Oval(x,y,17,9,angle,0x255633);
                Oval(x,y+1,15,7,angle,side < 0 ? 0x7FC936 : 0xA3DA3D);
                Oval(x,y+1,12,1.4f,angle,0xE5F692);
            }
            if (sprout)
            {
                Oval(0,-22,19,6,0,0x734423);
                Oval(-2,-20,13,4,0,0xB87238);
                return;
            }
            if (icon == LeagueIcon.Bud)
            {
                Oval(0,11,15,19,0,0x9D3343);
                Oval(0,12,12,16,0,0xFF687B);
                Oval(-4,16,5,9,-18,0xFFBCAB);
                for (int side = -1; side <= 1; side += 2)
                {
                    Oval(side*8,1,7,14,-side*42,0x2F642B);
                    Oval(side*8,2,5,12,-side*42,0x84C834);
                }
                return;
            }
            for (int i = 0; i < 6; i++)
            {
                float angle = i*60;
                float x = Mathf.Cos(angle*Mathf.Deg2Rad)*14;
                float y = 8+Mathf.Sin(angle*Mathf.Deg2Rad)*14;
                Oval(x,y,11,9,angle,0xAC344D);
                Oval(x,y+.5f,9,7,angle,0xFF8390);
                Oval(x*1.17f,y+2,4,2.5f,angle,0xFFE1CF);
            }
            Oval(0,8,11,11,0,0xAB501C);
            Oval(0,9,9,9,0,0xFFC52D);
            Oval(-3,12,4,3,20,0xFFF395);
        }

        void DrawMutationFrame(float w, float h)
        {
            Vector2 Project(Vector3 p) => origin + new Vector2(p.x*w, p.z*h) / MutationFrame.Extent;
            foreach (var (outer, inner, tint, start) in MutationFrame.Sections(plotPlant))
            {
                int i = mesh.currentVertCount;
                mesh.AddVert(Project(outer), tint, Vector2.zero);
                mesh.AddVert(Project(inner), tint, Vector2.zero);
                if (start) continue;
                mesh.AddTriangle(i-2, i-1, i);
                mesh.AddTriangle(i, i-1, i+1);
            }
        }

        void Meadow(float w,float h)
        {
            Round(0,0,w,h,0,Ink(0x84B64E));
            var random = new System.Random(812);
            float Pick(float min,float max) => Mathf.Lerp(min,max,(float)random.NextDouble());
            for(int i=0;i<165;i++)
            {
                float x=Pick(-w,w), y=Pick(-h,h);
                Oval(x,y,Pick(6,23),Pick(3,10),22,new Color32(209,235,114,52));
                if (i%2==0) continue;
                Oval(x,y-2,10,3,0,0x71A347);
                for(int j=-1;j<=1;j++)
                    Oval(x+j*4,y+3,2,6,-j*38,j==0 ? 0xC0DB5B : 0x65973C);
            }
            // Layer the hedges along the four edges, keeping the centre clear.
            for(int edge=0;edge<4;edge++)
            {
                bool horizontal=edge<2;
                int sign=edge%2==0 ? 1 : -1;
                float length=horizontal ? w : h;
                for(float step=-length;step<length+60;step+=58)
                {
                    float x=horizontal ? step : sign*(w+Pick(0,39));
                    float y=horizontal ? sign*(h+Pick(16,54)) : step;
                    Oval(x,y-6,70,62,0,0x5C943F);
                    Oval(x,y,66,61,0,0x387144);
                    Oval(x-5,y+5,57,51,0,0x478A41);
                    for(int i=0;i<8;i++)
                    {
                        float a=Pick(0,6.28f);
                        Oval(x+Mathf.Cos(a)*39,y+Mathf.Sin(a)*39,18,10,a*57,
                            i%2==0 ? 0x589D40 : 0x67AC44);
                    }
                    if (random.Next(3)!=0) continue;
                    x = horizontal ? x : sign*(w-47);
                    y = horizontal ? sign*(h-42) : y;
                    for(int i=0;i<3;i++) Oval(x,y,12,4,i*60,0xFFF6D6);
                    Oval(x,y,5,5,0,0xF9B32A);
                }
            }
        }

        void Triangle(float ax,float ay,float bx,float by,float cx,float cy,int rgb)
        {
            int start = mesh.currentVertCount;
            var tint = Ink(rgb);
            mesh.AddVert(origin+new Vector2(ax,ay)*unit,tint,Vector2.zero);
            mesh.AddVert(origin+new Vector2(bx,by)*unit,tint,Vector2.zero);
            mesh.AddVert(origin+new Vector2(cx,cy)*unit,tint,Vector2.zero);
            mesh.AddTriangle(start,start+1,start+2);
        }

        void Oval(float x,float y,float w,float h,float angle,int rgb) => Oval(x,y,w,h,angle,Ink(rgb));

        void Oval(float x,float y,float w,float h,float angle,Color32 tint)
        {
            int start=mesh.currentVertCount;
            Vector2 p=origin+new Vector2(x,y)*unit;
            var rotation=Quaternion.Euler(0,0,angle);
            mesh.AddVert(p,tint,Vector2.zero);
            for (int i=0;i<20;i++)
            {
                float a=i*Mathf.PI/10;
                mesh.AddVert((Vector3)p+rotation*new Vector2(w*Mathf.Cos(a),h*Mathf.Sin(a))*unit,tint,Vector2.zero);
                mesh.AddTriangle(start,start+1+(i+1)%20,start+1+i);
            }
        }

        void Round(float x,float y,float w,float h,float r,Color32 tint)
        {
            if (w<=0 || h<=0) return;
            r=Mathf.Clamp(r,0,Mathf.Min(w,h));
            int start=mesh.currentVertCount;
            Vector2 p=origin+new Vector2(x,y);
            mesh.AddVert(p,tint,Vector2.zero);
            for(int i=0;i<28;i++)
            {
                float a=(i/7 + i%7/6f)*Mathf.PI/2;
                float dx=(i<7 || i>=21 ? 1 : -1)*(w-r);
                float dy=(i<14 ? 1 : -1)*(h-r);
                mesh.AddVert(p+new Vector2(dx+r*Mathf.Cos(a),dy+r*Mathf.Sin(a)),tint,Vector2.zero);
                mesh.AddTriangle(start,start+1+(i+1)%28,start+1+i);
            }
        }
    }
}
