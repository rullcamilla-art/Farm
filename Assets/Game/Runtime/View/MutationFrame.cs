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
        const float Radius = .15f;
        const float Corner = .72f;
        public const float Extent = Corner + Radius + HalfWidth;
        static readonly (Vector3 point, Vector3 outward, float distance)[] path = MakePath();
        internal static int PointCount => path.Length - 1;
        internal static Vector3 BedEdge(int index) => path[index].point + path[index].outward * HalfWidth;

        static (Vector3, Vector3, float)[] MakePath()
        {
            const int count = 4 * (Steps + 1);
            var points = new (Vector3 point, Vector3 outward, float distance)[count + 1];
            for (int i = 0; i <= count; i++)
            {
                int index = (i + Steps / 2) % count;
                int corner = index / (Steps + 1);
                float angle = (corner + index % (Steps + 1) / (float)Steps) * Mathf.PI / 2;
                Vector3 center = new(corner == 0 || corner == 3 ? Corner : -Corner, .052f, corner < 2 ? Corner : -Corner);
                Vector3 outward = new(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 point = center + outward * Radius;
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

        public static Color32 Tint(Variety plant, int index)
        {
            string id = plant.Mutations[index];
            return plant.Crop.MutationPool?.Find(id)?.BedColor ?? Mutation.DefaultColor(id);
        }

        public static IEnumerable<(Vector3 outer, Vector3 inner, Color tint, bool start)> Sections(Variety plant)
        {
            int edge = 1;
            float start = 0;
            for (int i = 0; i < plant.Mutations.Count; i++)
            {
                Color tint = Tint(plant, i);
                float end = path[^1].distance * ((i + 1f) / plant.Mutations.Count);
                // Duplicate the seam vertices so neighboring mutations never blend.
                yield return Section(start, tint, true);
                while (path[edge].distance < end)
                {
                    yield return Section(path[edge].distance, tint, false);
                    edge++;
                }
                yield return Section(end, tint, false);
                start = end;
                if (path[edge].distance == end) edge++;
            }

            (Vector3, Vector3, Color, bool) Section(float distance, Color tint, bool first)
            {
                var a = path[edge - 1];
                var b = path[edge];
                float t = Mathf.InverseLerp(a.distance, b.distance, distance);
                Vector3 p = Vector3.Lerp(a.point, b.point, t);
                Vector3 offset = Vector3.Lerp(a.outward, b.outward, t) * HalfWidth;
                return (p + offset, p - offset, tint, first);
            }
        }

        public static void Rebuild(Mesh mesh, Variety plant)
        {
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            foreach (var (outer, inner, tint, start) in Sections(plant))
            {
                var color = tint.linear;
                vertices.Add(outer - Vector3.up * .055f);
                vertices.Add(outer);
                vertices.Add(inner);
                vertices.Add(inner - Vector3.up * .055f);
                colors.Add(color * .35f);
                colors.Add(color);
                colors.Add(color);
                colors.Add(color * .35f);
                if (start) continue;
                int first = vertices.Count - 8;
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
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
        }
    }
}
