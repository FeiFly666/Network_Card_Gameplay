using Assets.Scripts.Manager;
using Assets.Scripts.Service;
using Assets.Scripts.UI.Plugins;
using DG.Tweening;
using NetMessage;
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.UI.Chat
{
    public class UIGlobalChatPanel : MonoBehaviour
    {
        [Header("消息预览")]
        [SerializeField] private Button previewButton;
        [SerializeField] private Image previewPicture;
        [SerializeField] private TMP_Text previewNickname;
        [SerializeField] private TMP_Text previewContent;
        [SerializeField] private GameObject emptyTip;

        [Header("侧滑面板")]
        [SerializeField] private RectTransform drawerPanel;
        [SerializeField] private Button closeButton;

        [SerializeField] private float openDuration = 0.3f;
        [SerializeField] private float closeDuration = 0.25f;

        [Header("消息列表")]
        [SerializeField] private ScrollRect scrollView;
        [SerializeField] private VirtualGridLayoutGroup messagesLayout;
        [SerializeField] private TMP_Text measureText;
        [SerializeField] private Button newMessageButton;

        [SerializeField] private float maxTextWidth = 500f;
        [SerializeField] private float timeHeight = 80f;

        [Header("消息发送")]
        [SerializeField] private TMP_InputField messageInput;
        [SerializeField] private Button sendButton;

        private readonly List<UIGlobalMessageItem.Row> rows = new List<UIGlobalMessageItem.Row>();

        private IReadOnlyList<ChatMessageData> messages;

        private Tween drawerTween;

        private bool isExpanded;
        private bool needsRefresh;

        //自己的消息
        private bool followLatest;

        private float lastWidth;

        private void Awake()
        {
            previewButton.onClick.AddListener(OpenChat);
            closeButton.onClick.AddListener(CloseChat);
            sendButton.onClick.AddListener(SendGlobalMessage);
            newMessageButton?.onClick.AddListener(ScrollToBottom);
            messageInput.characterLimit = 1024;
        }
        private void OnEnable()
        {
            messages = ChatManager.Instance.GetGlobalMessages();
            ChatManager.Instance.OnNewGloablMessageReceived += OnNewMessage;

            messagesLayout.VisibleItemsChanged += RefreshMessageItems;
            scrollView.onValueChanged.AddListener(OnScrollChanged);

            isExpanded = false;
            drawerPanel.gameObject.SetActive(false);
            previewButton.gameObject.SetActive(true);
            RefreshPreview();
        }
        private void OnDisable()
        {
            ChatManager.Instance.OnNewGloablMessageReceived -= OnNewMessage;

            messagesLayout.VisibleItemsChanged -= RefreshMessageItems;
            scrollView.onValueChanged.RemoveListener(OnScrollChanged);

            drawerTween?.Kill();
            drawerTween = null;

            messagesLayout.Refresh(0);
            rows.Clear();
            messageInput.SetTextWithoutNotify(string.Empty);
        }
        //重置预览消息
        private void RefreshPreview()
        {
            bool hasMessage = messages.Count > 0;

            //emptyTip?.SetActive(!hasMessage);

            previewPicture.gameObject.SetActive(hasMessage);
            previewNickname.gameObject.SetActive(hasMessage);
            previewContent.gameObject.SetActive(hasMessage);

            if (!hasMessage) return;

            ChatMessageData latest = messages[messages.Count - 1];
            DataManager.Instance.profilePictures.TryGetValue(latest.fromMainCharacterID ?? string.Empty, out var sprite);

            previewPicture.overrideSprite = sprite;
            previewNickname.text = string.IsNullOrEmpty(latest.fromNickName) ? latest.fromID : latest.fromNickName;
            previewContent.text = (latest.Content ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ');

            if(previewContent.text.Length > 15)
            {
                previewContent.text = previewContent.text.Substring(0, 14) + "...";
            }
        }

        private float HiddenX()
        {
            return -drawerPanel.rect.width - ((RectTransform)closeButton.transform).rect.width;
        }
        /// <summary>
        /// 打开Chat界面
        /// </summary>
        private void OpenChat()
        {
            if (isExpanded) return;

            isExpanded = true;
            drawerTween?.Kill();

            previewButton.gameObject.SetActive(false);
            drawerPanel.gameObject.SetActive(true);
            drawerPanel.anchoredPosition = new Vector2(HiddenX(), 0f);

            needsRefresh = false;
            followLatest = false;
            RefreshMessages(true);

            drawerTween = drawerPanel.DOAnchorPosX(0f, openDuration)
                            .SetEase(Ease.OutCubic)
                            .SetUpdate(true)
                            .SetLink(gameObject);
        }
        /// <summary>
        /// 关闭Chat界面
        /// </summary>
        private void CloseChat()
        {
            if (!isExpanded) return;
            isExpanded = false;

            drawerTween?.Kill();
            messageInput.DeactivateInputField();
            scrollView.StopMovement();

            drawerTween = drawerPanel
                .DOAnchorPosX(HiddenX(), closeDuration)
                .SetEase(Ease.InCubic)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnComplete(() =>
                {
                    drawerPanel.gameObject.SetActive(false);
                    previewButton.gameObject.SetActive(true);

                    RefreshPreview();
                });
        }
        /// <summary>
        /// 发送消息
        /// </summary>
        private void SendGlobalMessage()
        {
            if (!isExpanded) return;

            string text = messageInput.text.Trim();
            if (text.Length == 0) return;

            ChatService.Instance.SendChat(ChatChannel.ChatChannelGlobal, text);

            messageInput.SetTextWithoutNotify(string.Empty);
            messageInput.ActivateInputField();
        }
        /// <summary>
        /// 获得新消息
        /// </summary>
        private void OnNewMessage(ChatMessageData message)
        {
            if (!isExpanded)
            {
                RefreshPreview();
                return;
            }

            needsRefresh = true;

            if (message.fromID == PlayerInfoManager.Instance.userID)
            {
                followLatest = true;
            }
        }
        /// <summary>
        /// 获得隐藏位置
        /// </summary>
        /// <returns></returns>
        private float ItemWidth()
        {
            return Mathf.Max(1f, scrollView.content.rect.width - messagesLayout.padding.horizontal);
        }
        private void LateUpdate()
        {
            if (!isExpanded) return;

            if (!needsRefresh && Mathf.Approximately(lastWidth, ItemWidth()))
            {
                return;
            }

            bool goToBottom = followLatest || IsAtBottom();

            if (needsRefresh && !goToBottom)
            {
                newMessageButton?.gameObject.SetActive(true);
            }

            RefreshMessages(goToBottom);

            needsRefresh = false;
            followLatest = false;
        }
        private bool ShouldShowTime(int index)
        {
            if (index == 0) return true;

            long current = messages[index].serverTime;
            long previous = messages[index - 1].serverTime;

            if (current - previous > 180000L)
            {
                return true;
            }

            return DateTimeOffset.FromUnixTimeMilliseconds(current).LocalDateTime.Date != DateTimeOffset.FromUnixTimeMilliseconds(previous).LocalDateTime.Date;
        }
        /// <summary>
        /// 重置消息的UI布局
        /// </summary>
        /// <param name="goToBottom"></param>
        private void RefreshMessages(bool goToBottom)
        {
            RectTransform content = scrollView.content;

            float width = ItemWidth();
            float oldY = content.anchoredPosition.y;
            float removedHeight = 0f;

            int first = messages.Count == 0 ? -1 : rows.FindIndex(row => row.message == messages[0]);

            //窗口宽度发生改变，重置全部缓存
            if (first < 0 || !Mathf.Approximately(lastWidth, width))
            {
                rows.Clear();
            }
            else if (first > 0)
            {
                // 计算被移除消息的总高度和间距。
                for (int i = 0; i < first; i++)
                {
                    removedHeight += rows[i].itemSize.y + messagesLayout.Spacing.y;
                }
                rows.RemoveRange(0, first);

                //删除已经不在缓存中的布局记录。
                removedHeight -= timeHeight - rows[0].timeHeight;
                rows[0] = MeasureRow(0);
            }

            lastWidth = width;

            for (int i = rows.Count; i < messages.Count; i++)
            {
                rows.Add(MeasureRow(i));
            }

            messagesLayout.Refresh(rows.Count, GetMessageSize);

            LayoutRebuilder.ForceRebuildLayoutImmediate(content);

            if (goToBottom)
            {
                ScrollToBottom();
                return;
            }

            float maxY = Mathf.Max(0f, content.rect.height - scrollView.viewport.rect.height);
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(oldY - removedHeight, 0f, maxY));
        }

        private UIGlobalMessageItem.Row MeasureRow(int index)
        {
            return UIGlobalMessageItem.Measure(messages[index], measureText, lastWidth, maxTextWidth, ShouldShowTime(index) ? timeHeight : 0f);
        }

        private Vector2 GetMessageSize(int index)
        {
            return rows[index].itemSize;
        }
        private void RefreshMessageItems()
        {
            foreach (var pair in messagesLayout.VisibleItems)
            {
                if (pair.Key < 0 || pair.Key >= rows.Count)
                    continue;

                pair.Value.GetComponent<UIGlobalMessageItem>()?.SetInfo(rows[pair.Key]);
            }
        }

        private bool IsAtBottom()
        {
            float maxY = scrollView.content.rect.height - scrollView.viewport.rect.height;
            return maxY - scrollView.content.anchoredPosition.y <= 5f;
        }

        private void ScrollToBottom()
        {
            scrollView.StopMovement();

            RectTransform content = scrollView.content;
            float maxY = Mathf.Max(0f, content.rect.height - scrollView.viewport.rect.height);

            content.anchoredPosition = new Vector2(content.anchoredPosition.x, maxY);
            newMessageButton?.gameObject.SetActive(false);
        }

        private void OnScrollChanged(Vector2 position)
        {
            if (isExpanded && IsAtBottom())
            {
                newMessageButton?.gameObject.SetActive(false);
            }
        }
    }
}