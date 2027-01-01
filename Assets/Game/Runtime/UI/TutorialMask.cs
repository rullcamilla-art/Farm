using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Farm
{
    // One pointer surface consumes scroll, drag and stray taps. A press must start
    // and finish on the same live control, even if the shop redraws mid-gesture.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class TutorialMask : MaskableGraphic, IPointerDownHandler, IPointerClickHandler
    {
        readonly Vector2[] edge = new Vector2[MutationFrame.PointCount];
        readonly Vector3[] corners = new Vector3[4];
        readonly Color32 tint = new(25, 34, 20, 96);
        readonly Color32 gold = new(255, 213, 65, 255);
        RectTransform target, pressed;
        int count, pointerId;
        bool dim;

        public void OnPointerDown(PointerEventData e)
        {
            pressed = Inside(e) ? target : null;
            pointerId = e.pointerId;
        }

        bool Inside(PointerEventData e) => target && target.gameObject.activeInHierarchy &&
            e.button == PointerEventData.InputButton.Left &&
            RectTransformUtility.RectangleContainsScreenPoint(target, e.position);

        public void OnPointerClick(PointerEventData e)
        {
            if (e.pointerId != pointerId || !pressed || pressed != target || !Inside(e)) return;
            pressed = null;
            var button = target.GetComponent<Button>();
            if (button && button.isActiveAndEnabled && button.IsInteractable()) button.onClick.Invoke();
        }

        internal Rect Focus(RectTransform control, Transform bed, Camera camera, bool darken)
        {
            target = control;
            dim = darken;
            count = 0;
            if (bed)
            {
                count = edge.Length;
                for (int i = 0; i < count; i++)
                {
                    Vector3 world = bed.position + MutationFrame.BedEdge(i);
                    edge[i] = rectTransform.InverseTransformPoint(camera.WorldToScreenPoint(world));
                }
            }
            else if (target)
            {
                target.GetWorldCorners(corners);
                count = 4;
                for (int i = 0; i < count; i++)
                    edge[i] = (Vector2)rectTransform.InverseTransformPoint(corners[i]) +
                        new Vector2(i < 2 ? -4 : 4, i == 0 || i == 3 ? -4 : 4);
            }
            SetVerticesDirty();
            if (count == 0) return default;
            var min = edge[0];
            var max = min;
            for (int i = 1; i < count; i++)
            {
                min = Vector2.Min(min, edge[i]);
                max = Vector2.Max(max, edge[i]);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var screen = rectTransform.rect;
            if (count == 0)
            {
                Quad(mesh, screen.min, new Vector2(screen.xMin, screen.yMax), screen.max,
                    new Vector2(screen.xMax, screen.yMin), dim ? tint : Color.clear);
                return;
            }

            // Join each side of the projected bed to the matching screen corner.
            // The four extreme points also close the strips to the screen edges.
            var min = edge[0];
            var max = min;
            for (int i = 1; i < count; i++)
            {
                min = Vector2.Min(min, edge[i]);
                max = Vector2.Max(max, edge[i]);
            }
            var center = (min + max) / 2;
            Vector2 Corner(Vector2 p) => new(p.x < center.x ? screen.xMin : screen.xMax,
                p.y < center.y ? screen.yMin : screen.yMax);
            Vector2 Outer(Vector2 p)
            {
                var delta = p - center;
                return p + new Vector2(delta.x * 7 / (max.x - min.x), delta.y * 7 / (max.y - min.y));
            }
            for (int i = 0; i < count; i++)
            {
                Vector2 a = edge[i], b = edge[(i + 1) % count];
                if (count == 4)
                {
                    Quad(mesh, a, Corner(a), Corner(b), b, tint);
                    Quad(mesh, a, Outer(a), Outer(b), b, gold);
                    continue;
                }
                Vector2 prev = edge[(i + count - 1) % count];
                var corner = Corner((a + b) / 2);
                var previous = Corner((prev + a) / 2);
                if (previous != corner) Quad(mesh, a, previous, corner, a, tint);
                Quad(mesh, a, corner, corner, b, tint);
                Quad(mesh, a, Outer(a), Outer(b), b, gold);
            }
        }

        static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 color)
        {
            int index = mesh.currentVertCount;
            mesh.AddVert(a, color, Vector2.zero);
            mesh.AddVert(b, color, Vector2.zero);
            mesh.AddVert(c, color, Vector2.zero);
            mesh.AddVert(d, color, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }
    }
}
