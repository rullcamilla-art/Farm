using System.Collections.Generic;
using UnityEngine;

namespace Farm
{
    internal static class TelevisionView
    {
        public static MeshFilter Create(Transform bed)
        {
            var obj = new GameObject("Television", typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.SetParent(bed.parent, false);
            obj.transform.localPosition = new Vector3(-6.74f, 0, .91f);
            obj.transform.localRotation = Quaternion.Euler(0, 28, 0);
            obj.transform.localScale = Vector3.one * .92f;
            obj.GetComponent<MeshRenderer>().sharedMaterial = bed.GetComponent<MeshRenderer>().sharedMaterial;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var colors = new List<Color>();
            var tilt = Quaternion.identity;

            void Face(int rgb, params Vector3[] points)
            {
                int start = vertices.Count;
                var color = ((Color)new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255)).linear;
                foreach (var point in points)
                {
                    vertices.Add(tilt * point);
                    colors.Add(color);
                }
                for (int i = 2; i < points.Length; i++)
                    triangles.AddRange(new[] { start, start + i - 1, start + i });
            }

            // Extrude a bevelled outline from the front towards the back of the set.
            void Part(float x, float y, float z, float w, float h, float depth, float bevel, int rgb, float angle = 0)
            {
                var turn = Quaternion.Euler(0, 0, angle);
                Vector3 Point(float dx, float dy) => new Vector3(x, y, z) + turn * new Vector3(dx, dy, 0);
                float a = w / 2, b = h / 2, u = a - bevel, v = b - bevel;
                var rim = new[] { Point(-u,b), Point(u,b), Point(a,v), Point(a,-v),
                    Point(u,-b), Point(-u,-b), Point(-a,-v), Point(-a,v) };
                Face(rgb, rim);
                var back = Vector3.forward * depth;
                for (int i = 0; i < rim.Length; i++)
                {
                    var p = rim[i];
                    var q = rim[(i + 1) % rim.Length];
                    Face(rgb, q, p, p + back, q + back);
                }
                System.Array.Reverse(rim);
                for (int i = 0; i < rim.Length; i++) rim[i] += back;
                Face(rgb, rim);
            }

            for (int side = -1; side <= 1; side += 2)
                Part(side * .56f, .20f, -.34f, .17f, .45f, .63f, .03f, 0x713D26, side * 13);
            tilt = Quaternion.Euler(12, 0, 0);
            Part(0,.88f,-.57f, 1.76f,1.22f,.86f,.14f,0xBB4822);
            Part(0,.88f,-.62f, 1.8f,1.25f,.19f,.15f,0xFF8432);
            Part(0,.88f,-.65f, 1.66f,1.11f,.05f,.12f,0xFFDC88);
            Part(-.17f,.88f,-.70f, 1.22f,.99f,.08f,.16f,0x422C28);
            Part(-.17f,.88f,-.73f, 1.10f,.87f,.06f,.15f,0x136173);
            Part(-.17f,.88f,-.75f, 1.02f,.76f,.04f,.14f,0x36C8C5);
            Part(-.52f,1.12f,-.76f, .19f,.05f,.02f,.02f,0xAAFFEE,35);
            Face(0xFFFFDC, new(-.31f,1.12f,-.77f), new(.09f,.88f,-.77f), new(-.31f,.64f,-.77f));
            for (int i = 0; i < 2; i++)
            {
                float y = 1.18f - .29f * i;
                Part(.625f,y,-.69f,.25f,.25f,.05f,.073f,0x592E25);
                Part(.625f,y,-.75f,.19f,.19f,.08f,.056f,0xF7962E);
                Part(.625f,y,-.76f,.04f,.16f,.03f,.01f,0xFFF9BD,35 - i * 70);
            }
            for (int i = 0; i < 3; i++)
                Part(.625f,.51f + i*.08f,-.67f,.23f,.04f,.03f,.012f,0x773D29);
            Part(0,1.51f,-.24f,.45f,.17f,.32f,.08f,0x582F28);
            for (int side = -1; side <= 1; side += 2)
            {
                Part(side*.25f,1.78f,-.12f,.05f,.69f,.05f,.01f,0x454451,-side*39);
                Part(side*.46f,2.04f,-.16f,.13f,.13f,.13f,.04f,0xFFAF33);
            }

            var mesh = new Mesh { name = "Television" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            var filter = obj.GetComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            return filter;
        }
    }
}
