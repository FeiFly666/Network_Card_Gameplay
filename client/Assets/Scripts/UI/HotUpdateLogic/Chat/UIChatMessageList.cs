using Assets.Scripts.UI.Plugins;
using NetMessage;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Row = Assets.Scripts.UI.Chat.UIGlobalMessageItem.Row;

namespace Assets.Scripts.UI.Chat
{
    public class UIChatMessageList : MonoBehaviour
    {
        [Header("消息列表")]
        [SerializeField] private ScrollRect scrollView;
        [SerializeField] private VirtualGridLayoutGroup messagesLayout;
        [SerializeField] private TMP_Text measureText;
        [SerializeField] private Button newMessageButton;

        [Header("消息尺寸")]
        [SerializeField] private float maxTextWidth = 500f;
        [SerializeField] private float timeHeight = 80f;

        private IReadOnlyList<ChatMessageData> messages = Array.Empty<ChatMessageData>();

        //当前消息的布局信息
        private readonly List<Row> rows = new List<Row>();

        //刷新时临时保存旧布局信息
        private readonly Dictionary<ChatMessageData, Row> cache = new Dictionary<ChatMessageData, Row>();

        private bool needsRefresh;

        private bool followLatest;

        private bool hasNewMessage;

        private float lastWidth = -1f;

        private void OnEnable()
        {
            messagesLayout.VisibleItemsChanged += RefreshMessageItems;

            scrollView.onValueChanged.AddListener(OnScrollChanged);

            if (newMessageButton != null)
            {
                newMessageButton.onClick.AddListener(ScrollToBottom);
            }

            needsRefresh = true;
        }

        private void OnDisable()
        {
            messagesLayout.VisibleItemsChanged -= RefreshMessageItems;

            scrollView.onValueChanged.RemoveListener(OnScrollChanged);

            if (newMessageButton != null)
            {
                newMessageButton.onClick.RemoveListener(ScrollToBottom);
            }
        }

        /// <summary>
        /// 设置消息数据源
        /// </summary>
        public void SetMessages(IReadOnlyList<ChatMessageData> source, bool scrollToBottom = true)
        {
            messages = source ?? Array.Empty<ChatMessageData>();
            needsRefresh = true;
            followLatest |= scrollToBottom;
        }

        /// <summary>
        /// 通知有新消息到达
        /// </summary>
        public void NotifyNewMessage(bool isSelf)
        {
            needsRefresh = true;
            hasNewMessage = true;
            followLatest |= isSelf;
        }

        /// <summary>
        /// 清空消息列表及布局缓存
        /// </summary>
        public void Clear()
        {
            messages = Array.Empty<ChatMessageData>();
            messagesLayout.Refresh(0);

            rows.Clear();
            cache.Clear();

            needsRefresh = false;
            followLatest = false;
            hasNewMessage = false;

            lastWidth = -1f;

            SetScrollY(0f);
            ShowNewMessageButton(false);
        }
        private void LateUpdate()
        {
            float width = scrollView.content.rect.width - messagesLayout.padding.horizontal;

            if (width <= 0f || scrollView.viewport.rect.height <= 0f)
            {
                return;
            }

            bool widthChanged = !Mathf.Approximately(width, lastWidth);
            if (!needsRefresh && !widthChanged)
            {
                return;
            }

            bool goToBottom = followLatest || IsAtBottom();
            bool showTip = hasNewMessage && !goToBottom;

            needsRefresh = false;
            followLatest = false;
            hasNewMessage = false;

            RebuildRows(width, widthChanged, goToBottom);

            if (goToBottom || IsAtBottom())
            {
                ShowNewMessageButton(false);
            }
            else if (showTip)
            {
                ShowNewMessageButton(true);
            }
        }
        /// <summary>
        /// 重新生成消息布局
        /// </summary>
        private void RebuildRows(float width, bool widthChanged,bool goToBottom)
        {
            float oldY = scrollView.content.anchoredPosition.y;
            float rowTop = messagesLayout.padding.top;
            float spacing = messagesLayout.Spacing.y;

            ChatMessageData anchor = null;
            float offset = 0f;

            cache.Clear();

            foreach (var row in rows)
            {
                //宽度没有变化时复用已有尺寸
                if (!widthChanged)
                {
                    cache[row.message] = row;
                }
                //获取当前窗口顶部对应的消息
                if (!goToBottom && anchor == null && rowTop + row.itemSize.y > oldY)
                {
                    anchor = row.message;
                    offset = oldY - rowTop - row.timeHeight;
                }
                rowTop += row.itemSize.y + spacing;
            }

            rows.Clear();
            lastWidth = width;
            rowTop = messagesLayout.padding.top;

            float newY = 0f;
            for (int i = 0; i < messages.Count; i++)
            {
                ChatMessageData message = messages[i];
                float header = UIUtil.ShouldChatShowTime(messages, i) ? timeHeight : 0f;

                //没有缓存或时间显示状态发生变化时重新计算
                if (!cache.TryGetValue(message, out var row) || row.timeHeight != header)
                {
                    row = UIGlobalMessageItem.Measure(message, measureText, width, maxTextWidth, header);
                }
                rows.Add(row);

                // 恢复原本正在浏览的消息位置
                if (message == anchor)
                {
                    newY = rowTop + header + offset;
                }
                rowTop += row.itemSize.y + spacing;
            }

            cache.Clear();

            messagesLayout.Refresh(rows.Count, GetMessageSize);

            LayoutRebuilder.ForceRebuildLayoutImmediate(scrollView.content);

            if (goToBottom)
            {
                ScrollToBottom();
            }
            else
            {
                SetScrollY(Mathf.Clamp(newY, 0f, MaxScrollY()));
            }
        }
        /// <summary>
        /// 提供虚拟列表所需要的子物体尺寸
        /// </summary>
        private Vector2 GetMessageSize(int index)
        {
            return rows[index].itemSize;
        }

        /// <summary>
        /// 刷新可见消息子物体
        /// </summary>
        private void RefreshMessageItems()
        {
            foreach (var pair in messagesLayout.VisibleItems)
            {
                if (pair.Key < 0 || pair.Key >= rows.Count)
                {
                    continue;
                }

                UIGlobalMessageItem item = pair.Value.GetComponent<UIGlobalMessageItem>();
                item.SetInfo(rows[pair.Key]);
            }
        }

        /// <summary>
        /// 获取最大滚动距离
        /// </summary>
        private float MaxScrollY()
        {
            return Mathf.Max(0f, scrollView.content.rect.height - scrollView.viewport.rect.height);
        }

        /// <summary>
        /// 判断是否处于底部
        /// </summary>
        private bool IsAtBottom()
        {
            return MaxScrollY() - scrollView.content.anchoredPosition.y <= 5f;
        }

        /// <summary>
        /// 设置垂直滚动位置
        /// </summary>
        private void SetScrollY(float y)
        {
            RectTransform content = scrollView.content;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, y);
        }

        /// <summary>
        /// 停止滚动
        /// </summary>
        public void StopMovement()
        {
            scrollView.StopMovement();
        }

        /// <summary>
        /// 滚动到最新消息
        /// </summary>
        public void ScrollToBottom()
        {
            StopMovement();
            SetScrollY(MaxScrollY());
            ShowNewMessageButton(false);
        }

        /// <summary>
        /// 滚动位置变化
        /// </summary>
        private void OnScrollChanged(Vector2 position)
        {
            if (IsAtBottom())
            {
                ShowNewMessageButton(false);
            }
        }

        /// <summary>
        /// 控制新消息提示按钮
        /// </summary>
        private void ShowNewMessageButton(bool show)
        {
            if (newMessageButton != null)
            {
                newMessageButton.gameObject.SetActive(show);
            }
        }
    }
}
