using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Farm
{
    // A single strip follows the rounded top of the bed, starting at its far corner.
    static class MutationFrame
    {
        const int Steps = 8;
        const float HalfWidth = .055f;
        static readonly (Vector3 point, Vector3 outward, float distance)[] path = MakePath();

        static (Vector3, Vector3, float)[] MakePath()
        {
            const int count = 4 * (Steps + 1);
            var points = new (Vector3 point, Vector3 outward, float distance)[count + 1];
            for (int i = 0; i <= count; i++)
            {
                int index = (i + Steps / 2) % count;
                int corner = index / (Steps + 1);
                float angle = (corner + index % (Steps + 1) / (float)Steps) * Mathf.PI / 2;
                Vector3 center = new(corner == 0 || corner == 3 ? .72f : -.72f, .052f, corner < 2 ? .72f : -.72f);
                Vector3 outward = new(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 point = center + outward * .15f;
                float distance = i == 0 ? 0 : points[i-1].distance + Vector3.Distance(points[i-1].point, point);
                points[i] = (point, outward, distance);
            }
            return points;
        }

        public static Mesh Create(Transform parent, Material material)
        {
            var frame = new GameObject("MutationFrame", typeof(MeshFilter), typeof(MeshRenderer));
            frame.transform.SetParent(parent, false);
            var renderer = frame.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var mesh = new Mesh { name = "MutationFrame" };
            frame.GetComponent<MeshFilter>().sharedMesh = mesh;
            return mesh;
        }

        public static void Rebuild(Mesh mesh, Variety plant)
        {
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            int edge = 1;
            float start = 0;
            for (int i = 0; i < plant.Mutations.Count; i++)
            {
                string id = plant.Mutations[i];
                Color tint = plant.Crop.MutationPool?.Find(id)?.BedColor ?? Mutation.DefaultColor(id);
                tint = tint.linear;
                float end = path[^1].distance * ((i + 1f) / plant.Mutations.Count);
                // Duplicate the seam vertices so neighboring mutations never blend.
                AddSection(start, tint);
                while (path[edge].distance < end)
                {
                    Connect(path[edge].distance, tint);
                    edge++;
                }
                Connect(end, tint);
                start = end;
                if (path[edge].distance == end) edge++;
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();

            void AddSection(float distance, Color color)
            {
                var a = path[edge - 1];
                var b = path[edge];
                float t = Mathf.InverseLerp(a.distance, b.distance, distance);
                Vector3 p = Vector3.Lerp(a.point, b.point, t);
                Vector3 offset = Vector3.Lerp(a.outward, b.outward, t) * HalfWidth;
                vertices.Add(p + offset - Vector3.up * .055f);
                vertices.Add(p + offset);
                vertices.Add(p - offset);
                vertices.Add(p - offset - Vector3.up * .055f);
                colors.Add(color * .35f);
                colors.Add(color);
                colors.Add(color);
                colors.Add(color * .35f);
            }

            void Connect(float distance, Color color)
            {
                int first = vertices.Count - 4;
                AddSection(distance, color);
                for (int j = first; j < first + 3; j++)
                {
                    triangles.Add(j);
                    triangles.Add(j+1);
                    triangles.Add(j+4);
                    triangles.Add(j+4);
                    triangles.Add(j+1);
                    triangles.Add(j+5);
                }
            }
        }
    }
}
