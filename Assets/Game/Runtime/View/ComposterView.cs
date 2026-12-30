using System.Collections.Generic;
using UnityEngine;

namespace Farm
{
    // One vertex-coloured mesh, lit by the same material as the beds.
    internal static class ComposterView
    {
        public static MeshFilter Create(Transform bed)
        {
            var obj = new GameObject("Composter", typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.SetParent(bed.parent, false);
            obj.transform.localPosition = new Vector3(1.05f, 0, -6.05f);
            obj.GetComponent<MeshRenderer>().sharedMaterial = bed.GetComponent<MeshRenderer>().sharedMaterial;
            var filter = obj.GetComponent<MeshFilter>();
            var mesh = new Mesh { name = "Composter" };
            filter.sharedMesh = mesh;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var colors = new List<Color>();

            void Plank(Vector3 p, Vector3 size, int rgb, float tilt = 0, float turn = 0)
            {
                var rotation = Quaternion.Euler(0, turn, tilt);
                var color = ((Color)new Color32((byte)(rgb>>16), (byte)(rgb>>8), (byte)rgb, 255)).linear;
                Vector3 x = rotation * Vector3.right * (size.x / 2);
                Vector3 y = rotation * Vector3.up * (size.y / 2);
                Vector3 z = rotation * Vector3.forward * (size.z / 2);
                void Side(Vector3 offset, Vector3 a, Vector3 b)
                {
                    int i = vertices.Count;
                    Vector3 center = p + offset;
                    vertices.Add(center-a-b);
                    vertices.Add(center+a-b);
                    vertices.Add(center+a+b);
                    vertices.Add(center-a+b);
                    for (int j = 0; j < 4; j++) colors.Add(color);
                    triangles.AddRange(new[] { i, i+1, i+2, i, i+2, i+3 });
                }
                Side(x, y, z); Side(-x, z, y);
                Side(y, z, x); Side(-y, x, z);
                Side(z, x, y); Side(-z, y, x);
            }

            Plank(new(0,.52f,0), new(1.27f,1.04f,1.27f), 0x653822);
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 4; i++)
                {
                    float y = .2f + i*.25f;
                    int tint = i%2 == 0 ? 0xC67734 : 0xE49746;
                    Plank(new(0,y,s*.66f), new(1.46f,.215f,.10f), tint);
                    Plank(new(s*.66f,y,0), new(.10f,.215f,1.46f), tint);
                }
                Plank(new(0,1.1f,s*.67f), new(1.53f,.1f,.14f), 0xFFC966);
                Plank(new(s*.67f,1.1f,0), new(.14f,.1f,1.2f), 0xFFC966);
                for (int t = -1; t <= 1; t += 2)
                {
                    Plank(new(s*.65f,.59f,t*.65f), new(.2f,1.18f,.2f), 0x914921);
                    Plank(new(s*.65f,1.18f,t*.65f), new(.23f,.08f,.23f), 0xF5AE4E);
                    Plank(new(s*.65f,.93f,t*.755f), new(.07f,.07f,.025f), 0xFFE28A);
                    Plank(new(s*.755f,.93f,t*.65f), new(.025f,.07f,.07f), 0xFFE28A);
                }
            }
            // Soil clods, a sprout and the little green leaf sign on the front.
            for (int i = 0; i < 9; i++)
                Plank(new((i%3-1)*.34f,1.045f + (i==4 ? .09f : 0),(i/3-1)*.34f),
                    new(.4f,.12f,.4f), i%2==0 ? 0x84502D : 0x754028, i*7%25-12, i*13);
            Plank(new(0,1.31f,0), new(.07f,.43f,.07f), 0x65942F);
            Plank(new(-.2f,1.49f,.12f), new(.55f,.11f,.24f), 0x99D72F, -27, 35);
            Plank(new(.21f,1.53f,-.15f), new(.61f,.13f,.29f), 0x60B62C, 38, 35);
            Plank(new(0,.6f,-.75f), new(.66f,.55f,.09f), 0x397A36);
            Plank(new(0,.6f,-.805f), new(.34f,.20f,.04f), 0xE6FF87, 35);
            Plank(new(-.12f,.49f,-.83f), new(.23f,.04f,.04f), 0xFFFFBD, 40);
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return filter;
        }
    }
}
