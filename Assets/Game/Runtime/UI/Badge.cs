using UnityEngine;
using UnityEngine.UI;

namespace Farm
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class Badge : MaskableGraphic
    {
        public enum Kind { Seed, Crop, Hint }
        [SerializeField] Kind kind;
        ProduceIcon produce;

        public void SetProduce(ProduceIcon value)
        {
            if (produce == value) return;
            produce = value;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            Vector2 size = rect.size * .5f;
            Vector2 center = rect.center;
            bool dark = kind == Kind.Hint;
            Rounded(center + Vector2.down*4, size, new Color32(45,34,21,80));
            Rounded(center, size, dark ? new Color32(40,59,39,245) : new Color32(111,65,35,255));
            if (dark) return;
            Rounded(center+Vector2.up, size-Vector2.one*2, new Color32(255,244,208,255));
            Vector2 icon = center + Vector2.left * (size.x - size.y);
            Oval(icon, new(21,21), 0, new Color32(240,219,168,255));
            if (kind == Kind.Seed)
            {
                Oval(icon + new Vector2(-4,-3),new(7,12),-38,new Color32(137,74,34,255));
                Oval(icon + new Vector2(-5,-1),new(6,10),-38,new Color32(197,119,51,255));
                Oval(icon + new Vector2(6,9),new(10,4),28,new Color32(82,142,38,255));
                Oval(icon + new Vector2(-5,9),new(7,3),-32,new Color32(119,168,34,255));
            }
            else if (produce == ProduceIcon.Cabbage)
            {
                var outer = new Color32(52,119,51,255);
                var inner = new Color32(126,185,52,255);
                var light = new Color32(201,226,94,255);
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
                var orange = new Color32(244,111,20,255);
                mesh.AddVert(icon+new Vector2(-13,-14),orange,Vector2.zero);
                mesh.AddVert(icon+new Vector2(-5,8),orange,Vector2.zero);
                mesh.AddVert(icon+new Vector2(9,-3),orange,Vector2.zero);
                mesh.AddTriangle(start,start+1,start+2);
                Oval(icon+new Vector2(2,2),new(9,8),-40,orange);
                Oval(icon+new Vector2(-1,6),new(4,1.5f),24,new Color32(255,185,46,255));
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
