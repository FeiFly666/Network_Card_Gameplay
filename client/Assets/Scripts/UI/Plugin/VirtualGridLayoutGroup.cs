using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.UI.Plugins
{
    [AddComponentMenu("Layout/Virtual Grid Layout Group")]
    public sealed class VirtualGridLayoutGroup : LayoutGroup, ILayoutSelfController
    {
        [Header("Scroll View")]
        [SerializeField] private ScrollRect m_ScrollRect;
        [SerializeField] private RectTransform m_ItemPrefab;

        [Header("Grid")]
        [Tooltip("关闭后不控制条目宽高，需要通过 Refresh 提供每个条目的尺寸。")]
        [SerializeField] private bool m_UseCellSize = true;
        [SerializeField] private Vector2 m_CellSize = new Vector2(100f, 100f);
        [SerializeField] private Vector2 m_Spacing;
        [SerializeField] private GridLayoutGroup.Corner m_StartCorner;
        [SerializeField] private GridLayoutGroup.Axis m_StartAxis;

        [Header("Content Size Fitter")]
        [SerializeField] private ContentSizeFitter.FitMode m_HorizontalFit;
        [SerializeField] private ContentSizeFitter.FitMode m_VerticalFit = ContentSizeFitter.FitMode.PreferredSize;

        [Header("Virtualization")]
        [Tooltip("在可见行或列的前后各保留多少行或列。")]
        [Min(0)] [SerializeField] private int m_BufferLines = 1;

        private struct LayoutLine
        {
            public int FirstIndex;
            public int Count;
            public float Start;
            public float Size;
        }

        private struct OriginalRect
        {
            public Vector2 AnchorMin;
            public Vector2 AnchorMax;
            public Vector2 SizeDelta;
        }

        private readonly Dictionary<int, RectTransform> m_VisibleItems =
            new Dictionary<int, RectTransform>();
        private readonly Dictionary<RectTransform, OriginalRect> m_OriginalRects =
            new Dictionary<RectTransform, OriginalRect>();
        private readonly List<int> m_ReleaseIndices = new List<int>();
        private readonly List<Rect> m_ItemRects = new List<Rect>();
        private readonly List<LayoutLine> m_Lines = new List<LayoutLine>();
        private readonly List<float> m_PrefixEnds = new List<float>();
        private readonly List<float> m_SuffixStarts = new List<float>();
        private readonly Vector3[] m_ViewportCorners = new Vector3[4];

        private Func<int, Vector2> m_ItemSizeProvider;
        private Vector2[] m_ItemSizes = Array.Empty<Vector2>();
        private Vector2 m_MaxItemSize;
        private Vector2 m_BodySize;
        private Vector2 m_LastViewportSize = new Vector2(-1f, -1f);
        private float m_LastWrapSize = -1f;
        private int m_ItemCount;
        private int m_FirstVisibleLine = -1;
        private int m_LastVisibleLine = -1;
        private bool m_SizesDirty = true;
        private bool m_GeometryDirty = true;
        private bool m_PositionsDirty = true;
        private bool m_LayoutRequested = true;
        private bool m_NotifyRequested;
        private bool m_ApplyingFit;
        private bool m_UpdatingVisible;
        private bool m_ConfigurationErrorLogged;
        private PoolManager m_PoolManager;
        private RectTransform m_PooledPrefab;
        private DrivenRectTransformTracker m_ItemTracker;

        public event Action VisibleItemsChanged;

        public int ItemCount => m_ItemCount;
        public IReadOnlyDictionary<int, RectTransform> VisibleItems => m_VisibleItems;

        public ScrollRect ScrollView
        {
            get => m_ScrollRect;
            set => ChangeSetting(ref m_ScrollRect, value);
        }

        public RectTransform ItemPrefab
        {
            get => m_ItemPrefab;
            set => ChangeSetting(ref m_ItemPrefab, value);
        }

        public int BufferLines
        {
            get => m_BufferLines;
            set => ChangeSetting(ref m_BufferLines, Mathf.Max(0, value));
        }

        public bool UseCellSize
        {
            get => m_UseCellSize;
            set => ChangeSetting(ref m_UseCellSize, value);
        }

        public Vector2 CellSize
        {
            get => m_CellSize;
            set => ChangeSetting(ref m_CellSize, value);
        }

        public Vector2 Spacing
        {
            get => m_Spacing;
            set => ChangeSetting(ref m_Spacing, value);
        }

        public GridLayoutGroup.Corner StartCorner
        {
            get => m_StartCorner;
            set => ChangeSetting(ref m_StartCorner, value);
        }

        public GridLayoutGroup.Axis StartAxis
        {
            get => m_StartAxis;
            set => ChangeSetting(ref m_StartAxis, value);
        }

        public ContentSizeFitter.FitMode HorizontalFit
        {
            get => m_HorizontalFit;
            set => ChangeSetting(ref m_HorizontalFit, value);
        }

        public ContentSizeFitter.FitMode VerticalFit
        {
            get => m_VerticalFit;
            set => ChangeSetting(ref m_VerticalFit, value);
        }

        public void Refresh(int itemCount, Func<int, Vector2> itemSizeProvider)
        {
            ValidateCount(itemCount);
            if (!m_UseCellSize && itemCount > 0 && itemSizeProvider == null)
                throw new ArgumentNullException(nameof(itemSizeProvider),
                    "关闭 Use Cell Size 时，需要提供每个条目的尺寸，不需要提供条目数据。 ");

            m_ItemSizeProvider = itemSizeProvider;
            Refresh(itemCount);
        }

        public void Refresh(int itemCount)
        {
            ValidateCount(itemCount);
            if (!m_UseCellSize && itemCount > 0 && m_ItemSizeProvider == null)
                throw new InvalidOperationException(
                    "请先通过 Refresh(itemCount, itemSizeProvider) 提供条目尺寸。 ");

            m_ItemCount = itemCount;
            Refresh();
        }

        public void Refresh()
        {
            m_SizesDirty = true;
            m_GeometryDirty = true;
            m_PositionsDirty = true;
            m_LayoutRequested = true;
            m_NotifyRequested = true;
            SetDirty();
        }

        public bool TryGetVisibleItem(int index, out RectTransform item)
        {
            return m_VisibleItems.TryGetValue(index, out item);
        }

        public override void CalculateLayoutInputHorizontal()
        {
            EnsureGeometry();
            float minimum = m_StartAxis == GridLayoutGroup.Axis.Horizontal
                ? m_MaxItemSize.x : m_BodySize.x;
            float preferred = m_StartAxis == GridLayoutGroup.Axis.Horizontal
                ? PreferredWrapSize(0) : m_BodySize.x;
            SetLayoutInputForAxis(padding.horizontal + minimum,
                padding.horizontal + Mathf.Max(minimum, preferred), -1f, 0);
        }

        public override void CalculateLayoutInputVertical()
        {
            EnsureGeometry();
            float minimum = m_StartAxis == GridLayoutGroup.Axis.Vertical
                ? m_MaxItemSize.y : m_BodySize.y;
            float preferred = m_StartAxis == GridLayoutGroup.Axis.Vertical
                ? PreferredWrapSize(1) : m_BodySize.y;
            SetLayoutInputForAxis(padding.vertical + minimum,
                padding.vertical + Mathf.Max(minimum, preferred), -1f, 1);
        }

        public override void SetLayoutHorizontal()
        {
            m_Tracker.Clear();
            ApplyFit(0, m_HorizontalFit);
        }

        public override void SetLayoutVertical()
        {
            ApplyFit(1, m_VerticalFit);
            m_PositionsDirty = true;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (m_ScrollRect == null)
                m_ScrollRect = GetComponentInParent<ScrollRect>();
            Canvas.willRenderCanvases += OnWillRenderCanvases;
            Refresh();
        }

        protected override void OnDisable()
        {
            Canvas.willRenderCanvases -= OnWillRenderCanvases;
            m_ItemTracker.Clear();

            // 回收会调用 SetParent，必须等 Content 完成停用后再执行。
            if (Application.isPlaying && m_VisibleItems.Count > 0 &&
                m_PoolManager != null && m_PoolManager.isActiveAndEnabled)
            {
                m_PoolManager.StartCoroutine(ReleaseAfterDisable());
            }

            base.OnDisable();
        }

        private IEnumerator ReleaseAfterDisable()
        {
            yield return null;

            if (this == null || isActiveAndEnabled || m_VisibleItems.Count == 0)
                yield break;

            ReleaseAllItems();
        }

        protected override void OnRectTransformDimensionsChange()
        {
            m_PositionsDirty = true;
            if (m_ApplyingFit)
                return;

            m_GeometryDirty = true;
            m_LayoutRequested = true;
            base.OnRectTransformDimensionsChange();
        }

        protected override void OnTransformChildrenChanged()
        {
            // 实际子物体只是可见条目的实例，不能用它们推导完整布局。
        }

        protected override void OnDidApplyAnimationProperties()
        {
            base.OnDidApplyAnimationProperties();
            Refresh();
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            m_BufferLines = Mathf.Max(0, m_BufferLines);
            base.OnValidate();
            Refresh();
        }
#endif

        private void OnWillRenderCanvases()
        {
            if (!Application.isPlaying || !IsActive() || m_UpdatingVisible)
                return;

            m_UpdatingVisible = true;
            try
            {
                RectTransform viewport = GetViewport();
                if (viewport == null || m_ScrollRect.content != rectTransform)
                {
                    LogConfigurationError("请将组件挂到 ScrollRect 的 Content 上，并正确指定 ScrollRect。 ");
                    return;
                }

                if (m_LastViewportSize != viewport.rect.size)
                {
                    m_LastViewportSize = viewport.rect.size;
                    m_SizesDirty = true;
                    m_GeometryDirty = true;
                    m_LayoutRequested = true;
                }

                if (m_LayoutRequested)
                {
                    m_LayoutRequested = false;
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);
                }

                EnsureGeometry();
                UpdateVisibleItems(viewport);
            }
            finally
            {
                m_UpdatingVisible = false;
            }
        }

        private void EnsureSizes()
        {
            if (!m_SizesDirty)
                return;
            if (!IsFinite(m_Spacing.x) || !IsFinite(m_Spacing.y))
                throw new InvalidOperationException("Spacing 必须是有限数值。 ");

            Vector2[] sizes = m_UseCellSize ? Array.Empty<Vector2>() : new Vector2[m_ItemCount];
            Vector2 maximum = Vector2.zero;
            if (m_UseCellSize && m_ItemCount > 0)
            {
                ValidateSize(m_CellSize, -1);
                maximum = m_CellSize;
            }
            else if (m_ItemCount > 0)
            {
                if (m_ItemSizeProvider == null)
                    throw new InvalidOperationException("可变尺寸布局缺少 itemSizeProvider。 ");
                for (int index = 0; index < m_ItemCount; index++)
                {
                    Vector2 size = m_ItemSizeProvider(index);
                    ValidateSize(size, index);
                    sizes[index] = size;
                    maximum = Vector2.Max(maximum, size);
                }
            }

            m_ItemSizes = sizes;
            m_MaxItemSize = maximum;
            m_SizesDirty = false;
            m_GeometryDirty = true;
        }

        private void EnsureGeometry()
        {
            EnsureSizes();
            int mainAxis = (int)m_StartAxis;
            float wrapSize = GetWrapSize(mainAxis);
            if (!m_GeometryDirty && Mathf.Approximately(m_LastWrapSize, wrapSize))
                return;

            m_ItemRects.Clear();
            m_Lines.Clear();
            m_PrefixEnds.Clear();
            m_SuffixStarts.Clear();
            m_BodySize = Vector2.zero;
            int crossAxis = 1 - mainAxis;
            int lineStartIndex = 0;
            float mainPosition = 0f;
            float crossPosition = 0f;
            float lineSize = 0f;
            Vector2 minimum = Vector2.zero;
            Vector2 maximum = Vector2.zero;

            for (int index = 0; index < m_ItemCount; index++)
            {
                Vector2 size = m_UseCellSize ? m_CellSize : m_ItemSizes[index];
                if (index > lineStartIndex && mainPosition + size[mainAxis] > wrapSize + 0.001f)
                {
                    AddLine(lineStartIndex, index - lineStartIndex, crossPosition, lineSize);
                    crossPosition += lineSize + m_Spacing[crossAxis];
                    mainPosition = 0f;
                    lineSize = 0f;
                    lineStartIndex = index;
                }

                Vector2 position = mainAxis == 0
                    ? new Vector2(mainPosition, crossPosition)
                    : new Vector2(crossPosition, mainPosition);
                m_ItemRects.Add(new Rect(position, size));
                minimum = Vector2.Min(minimum, position);
                maximum = Vector2.Max(maximum, position + size);
                mainPosition += size[mainAxis] + m_Spacing[mainAxis];
                lineSize = Mathf.Max(lineSize, size[crossAxis]);
            }

            if (m_ItemCount > 0)
                AddLine(lineStartIndex, m_ItemCount - lineStartIndex, crossPosition, lineSize);

            m_BodySize = maximum - minimum;
            for (int index = 0; index < m_ItemRects.Count; index++)
            {
                Rect itemRect = m_ItemRects[index];
                itemRect.position -= minimum;
                m_ItemRects[index] = itemRect;
            }

            float prefixEnd = float.NegativeInfinity;
            for (int index = 0; index < m_Lines.Count; index++)
            {
                LayoutLine line = m_Lines[index];
                line.Start -= minimum[crossAxis];
                m_Lines[index] = line;
                prefixEnd = Mathf.Max(prefixEnd, line.Start + line.Size);
                m_PrefixEnds.Add(prefixEnd);
                m_SuffixStarts.Add(0f);
            }

            float suffixStart = float.PositiveInfinity;
            for (int index = m_Lines.Count - 1; index >= 0; index--)
            {
                suffixStart = Mathf.Min(suffixStart, m_Lines[index].Start);
                m_SuffixStarts[index] = suffixStart;
            }

            m_LastWrapSize = wrapSize;
            m_GeometryDirty = false;
            m_PositionsDirty = true;
        }

        private void AddLine(int firstIndex, int count, float start, float size)
        {
            m_Lines.Add(new LayoutLine
            {
                FirstIndex = firstIndex,
                Count = count,
                Start = start,
                Size = size
            });
        }

        private float GetWrapSize(int axis)
        {
            ContentSizeFitter.FitMode fit = axis == 0 ? m_HorizontalFit : m_VerticalFit;
            if (fit == ContentSizeFitter.FitMode.MinSize)
                return m_MaxItemSize[axis];
            if (fit == ContentSizeFitter.FitMode.PreferredSize)
                return PreferredWrapSize(axis);

            float available = rectTransform.rect.size[axis] -
                (axis == 0 ? padding.horizontal : padding.vertical);
            return Mathf.Max(0f, available);
        }

        private float PreferredWrapSize(int axis)
        {
            if (m_ItemCount == 0)
                return 0f;
            int count = Mathf.CeilToInt(Mathf.Sqrt(m_ItemCount));
            return Mathf.Max(m_MaxItemSize[axis],
                count * m_MaxItemSize[axis] + (count - 1) * m_Spacing[axis]);
        }

        private void ApplyFit(int axis, ContentSizeFitter.FitMode fit)
        {
            if (fit == ContentSizeFitter.FitMode.Unconstrained)
                return;

            m_Tracker.Add(this, rectTransform, axis == 0
                ? DrivenTransformProperties.SizeDeltaX : DrivenTransformProperties.SizeDeltaY);
            float size = fit == ContentSizeFitter.FitMode.MinSize
                ? LayoutUtility.GetMinSize(rectTransform, axis)
                : LayoutUtility.GetPreferredSize(rectTransform, axis);

            m_ApplyingFit = true;
            try
            {
                rectTransform.SetSizeWithCurrentAnchors((RectTransform.Axis)axis, Mathf.Max(0f, size));
            }
            finally
            {
                m_ApplyingFit = false;
            }
        }

        private void UpdateVisibleItems(RectTransform viewport)
        {
            GetVisibleLineRange(viewport, out int firstLine, out int lastLine);
            bool rangeChanged = firstLine != m_FirstVisibleLine || lastLine != m_LastVisibleLine;
            if (!rangeChanged && !m_PositionsDirty && !m_NotifyRequested &&
                m_PooledPrefab == m_ItemPrefab && m_PoolManager == PoolManager.Instance)
                return;

            if (m_ItemCount > 0 && !EnsurePool())
                return;

            m_ItemTracker.Clear();
            int firstIndex = firstLine <= lastLine ? m_Lines[firstLine].FirstIndex : 0;
            int endIndex = firstLine <= lastLine
                ? m_Lines[lastLine].FirstIndex + m_Lines[lastLine].Count : 0;
            bool changed = false;
            m_ReleaseIndices.Clear();
            foreach (var pair in m_VisibleItems)
            {
                if (pair.Key < firstIndex || pair.Key >= endIndex || pair.Value == null)
                    m_ReleaseIndices.Add(pair.Key);
            }
            foreach (int index in m_ReleaseIndices)
            {
                ReleaseItem(m_VisibleItems[index]);
                m_VisibleItems.Remove(index);
                changed = true;
            }

            for (int index = firstIndex; index < endIndex; index++)
            {
                if (m_VisibleItems.ContainsKey(index))
                    continue;
                RectTransform item = m_PoolManager.GetGameObject<RectTransform>(m_ItemPrefab.gameObject.GetInstanceID());
                if (item == null)
                    throw new InvalidOperationException("未能从 PoolManager 获取 RectTransform 条目。 ");
                item.SetParent(rectTransform, false);
                item.localScale = m_ItemPrefab.localScale;
                item.localRotation = m_ItemPrefab.localRotation;
                m_VisibleItems.Add(index, item);
                changed = true;
            }

            Vector2 offset = new Vector2(GetStartOffset(0, m_BodySize.x), GetStartOffset(1, m_BodySize.y));
            for (int index = firstIndex; index < endIndex; index++)
            {
                RectTransform item = m_VisibleItems[index];
                ApplyItemRect(item, m_ItemRects[index], offset);
                if (changed)
                    item.SetSiblingIndex(index - firstIndex);
            }

            m_FirstVisibleLine = firstLine;
            m_LastVisibleLine = lastLine;
            m_PositionsDirty = false;
            bool notify = changed || m_NotifyRequested;
            m_NotifyRequested = false;
            if (notify)
                VisibleItemsChanged?.Invoke();
        }

        private void GetVisibleLineRange(RectTransform viewport, out int first, out int last)
        {
            if (m_Lines.Count == 0)
            {
                first = 0;
                last = -1;
                return;
            }

            int crossAxis = 1 - (int)m_StartAxis;
            Vector2 offset = new Vector2(GetStartOffset(0, m_BodySize.x), GetStartOffset(1, m_BodySize.y));
            float visibleMin = float.PositiveInfinity;
            float visibleMax = float.NegativeInfinity;
            viewport.GetWorldCorners(m_ViewportCorners);
            foreach (Vector3 corner in m_ViewportCorners)
            {
                Vector3 local = rectTransform.InverseTransformPoint(corner);
                float position = crossAxis == 0
                    ? local.x - rectTransform.rect.xMin - offset.x
                    : rectTransform.rect.yMax - local.y - offset.y;
                visibleMin = Mathf.Min(visibleMin, position);
                visibleMax = Mathf.Max(visibleMax, position);
            }

            bool reverse = crossAxis == 0 ? (int)m_StartCorner % 2 != 0 : (int)m_StartCorner / 2 != 0;
            if (reverse)
            {
                float previousMin = visibleMin;
                visibleMin = m_BodySize[crossAxis] - visibleMax;
                visibleMax = m_BodySize[crossAxis] - previousMin;
            }

            first = LowerBound(m_PrefixEnds, visibleMin) - m_BufferLines;
            last = UpperBound(m_SuffixStarts, visibleMax) - 1 + m_BufferLines;
            first = Mathf.Clamp(first, 0, m_Lines.Count);
            last = Mathf.Clamp(last, -1, m_Lines.Count - 1);
        }

        private void ApplyItemRect(RectTransform item, Rect itemRect, Vector2 offset)
        {
            if (m_UseCellSize)
            {
                if (!m_OriginalRects.ContainsKey(item))
                {
                    m_OriginalRects.Add(item, new OriginalRect
                    {
                        AnchorMin = item.anchorMin,
                        AnchorMax = item.anchorMax,
                        SizeDelta = item.sizeDelta
                    });
                }
                m_ItemTracker.Add(this, item, DrivenTransformProperties.Anchors | DrivenTransformProperties.SizeDelta);
                item.anchorMin = Vector2.up;
                item.anchorMax = Vector2.up;
                item.sizeDelta = m_CellSize;
            }
            else
            {
                RestoreOriginalRect(item);
            }

            itemRect = MirrorItemRect(itemRect);
            m_ItemTracker.Add(this, item, DrivenTransformProperties.AnchoredPosition);
            item.localPosition = new Vector3(
                rectTransform.rect.xMin + offset.x + itemRect.x + itemRect.width * item.pivot.x,
                rectTransform.rect.yMax - offset.y - itemRect.y - itemRect.height * (1f - item.pivot.y),
                0f);
        }

        private Rect MirrorItemRect(Rect itemRect)
        {
            if ((int)m_StartCorner % 2 != 0)
                itemRect.x = m_BodySize.x - itemRect.xMax;
            if ((int)m_StartCorner / 2 != 0)
                itemRect.y = m_BodySize.y - itemRect.yMax;
            return itemRect;
        }

        private bool EnsurePool()
        {
            if (m_ItemPrefab == null || PoolManager.Instance == null)
            {
                LogConfigurationError("请指定 Item Prefab，并确保场景中存在 PoolManager。 ");
                return false;
            }
            if (m_ItemPrefab == rectTransform || m_ItemPrefab.IsChildOf(rectTransform))
            {
                LogConfigurationError("Item Prefab 应使用预制体资源，不能使用 Content 或 Content 下的条目实例。 ");
                return false;
            }

            if (m_PooledPrefab != m_ItemPrefab || m_PoolManager != PoolManager.Instance)
            {
                ReleaseAllItems();
                m_PoolManager = PoolManager.Instance;
                m_PooledPrefab = m_ItemPrefab;
            }

            m_PoolManager.CreateGameObjectPool<RectTransform>(m_ItemPrefab, int.MaxValue, 0);
            m_ConfigurationErrorLogged = false;
            return true;
        }

        private void ReleaseItem(RectTransform item)
        {
            if (item == null)
                return;
            RestoreOriginalRect(item);
            if (m_PoolManager != null)
                m_PoolManager.ReleaseGameObject<RectTransform>(item);
            else
                Destroy(item.gameObject);
        }

        private void ReleaseAllItems()
        {
            m_ItemTracker.Clear();
            foreach (RectTransform item in m_VisibleItems.Values)
                ReleaseItem(item);
            m_VisibleItems.Clear();
            m_OriginalRects.Clear();
            m_FirstVisibleLine = -1;
            m_LastVisibleLine = -1;
            m_PositionsDirty = true;
        }

        private void RestoreOriginalRect(RectTransform item)
        {
            if (!m_OriginalRects.TryGetValue(item, out OriginalRect original))
                return;
            item.anchorMin = original.AnchorMin;
            item.anchorMax = original.AnchorMax;
            item.sizeDelta = original.SizeDelta;
            m_OriginalRects.Remove(item);
        }

        private RectTransform GetViewport()
        {
            if (m_ScrollRect == null)
                return null;
            return m_ScrollRect.viewport != null
                ? m_ScrollRect.viewport : m_ScrollRect.transform as RectTransform;
        }

        private void ChangeSetting<T>(ref T field, T value)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
                return;
            field = value;
            Refresh();
        }

        private void LogConfigurationError(string message)
        {
            if (m_ConfigurationErrorLogged)
                return;
            m_ConfigurationErrorLogged = true;
            Debug.LogError(message, this);
        }

        private static int LowerBound(List<float> values, float target)
        {
            int low = 0;
            int high = values.Count;
            while (low < high)
            {
                int middle = low + (high - low) / 2;
                if (values[middle] < target)
                    low = middle + 1;
                else
                    high = middle;
            }
            return low;
        }

        private static int UpperBound(List<float> values, float target)
        {
            int low = 0;
            int high = values.Count;
            while (low < high)
            {
                int middle = low + (high - low) / 2;
                if (values[middle] <= target)
                    low = middle + 1;
                else
                    high = middle;
            }
            return low;
        }

        private static void ValidateCount(int count)
        {
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count), "条目数量不能小于零。 ");
        }

        private static void ValidateSize(Vector2 size, int index)
        {
            if (!IsFinite(size.x) || !IsFinite(size.y) || size.x <= 0f || size.y <= 0f)
                throw new ArgumentOutOfRangeException(nameof(size),
                    $"条目 {index} 的宽高必须是大于零的有限数值。 ");
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
