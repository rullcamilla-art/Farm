using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Farm
{
    public sealed class CatalogList : MonoBehaviour
    {
        [SerializeField] ScrollRect scroll;
        [SerializeField] StorageRow firstRow;
        readonly List<StorageRow> rows = new();
        Action<int> select;

        public StorageRow this[int index] => rows[index];

        internal RectTransform VisibleRow(int index)
        {
            if (index < 0 || index >= rows.Count || !rows[index].gameObject.activeInHierarchy) return null;
            var row = (RectTransform)rows[index].transform.Find("Item");
            if (!RectTransformUtility.RectangleContainsScreenPoint(scroll.viewport, row.TransformPoint(row.rect.center)))
                ResetScroll();
            return row;
        }

        public void Bind(Action<int> onSelect)
        {
            select = onSelect;
            Add(firstRow);
        }

        void Add(StorageRow row)
        {
            int index = rows.Count;
            row.name = $"Row{index + 1}";
            row.Bind(() => select(index));
            rows.Add(row);
        }

        public void SetCount(int count)
        {
            gameObject.SetActive(count > 0);
            while (rows.Count < count) Add(Instantiate(firstRow, scroll.content));
            for (int i = 0; i < rows.Count; i++)
                rows[i].gameObject.SetActive(i < count);
        }

        public void Highlight(int index)
        {
            for (int i = 0; i < rows.Count; i++)
                rows[i].SetSelected(index == i);
        }

        public void ResetScroll(bool bottom = false)
        {
            scroll.StopMovement();
            if (!gameObject.activeInHierarchy) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            scroll.verticalNormalizedPosition = bottom ? 0 : 1;
        }

        void OnRectTransformDimensionsChange()
        {
            if (transform.parent is not RectTransform panel || panel.parent is not RectTransform window) return;
            float scale = Mathf.Min(1, (window.rect.width - 24) / panel.rect.width,
                (window.rect.height - 24) / panel.rect.height);
            panel.localScale = Vector3.one * Mathf.Max(.01f, scale);
        }
    }
}
