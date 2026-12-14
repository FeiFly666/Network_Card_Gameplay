using Assets.Scripts.Manager;
using Assets.Scripts.Service;
using Assets.Scripts.UI.Plugins;
using NetMessage;
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.UI.Friend
{
    public class UIPrivateChatPanel : MonoBehaviour
    {
        [Header("会话列表")]
        [SerializeField] private VirtualGridLayoutGroup conversationsLayout;

        [Header("消息窗口")]
        [SerializeField] private GameObject messagePanel;
        [SerializeField] private GameObject emptyTip;
        [SerializeField] private TMP_Text targetNickname;
        [SerializeField] private TMP_InputField messageInput;
        [SerializeField] private Button sendButton;

        [SerializeField] private ScrollRect messageScrollView;
        [SerializeField] private VirtualGridLayoutGroup messagesLayout;

        [Header("消息尺寸计算")]
        [SerializeField] private TMP_Text measureText;
        [SerializeField] private float messageTextWidth = 500f;
        [SerializeField] private float minBubbleWidth = 70f;
        [SerializeField] private float minBubbleHeight = 60f;
        [SerializeField] private float timeHeight = 40f;

        [SerializeField] private float minMessageHeight = 100f;

        private List<PrivateConversationData> conversations = new List<PrivateConversationData>();
        private IReadOnlyList<ChatMessageData> messages = Array.Empty<ChatMessageData>();

        private string currentTargetID;
        private long currentConversationID;

        private bool isLoadingHistory;
        private bool hasMore;

        private string currentRequestID;
        private bool isFirstPage;
        private bool isRefreshing;

        private long lastReportedReadSequenceID;

        private void Awake()
        {
            sendButton.onClick.AddListener(SendMessage);
        }
        private void OnEnable()
        {
            ChatManager.Instance.OnNewConversationReceived += OnConversationReceived;
            ChatManager.Instance.OnNewPrivateMessageReceived += OnPrivateMessageReceived;
            ChatManager.Instance.OnPrivateHistoryReceived += OnHistoryRecevied;

            conversationsLayout.VisibleItemsChanged += RefreshConversationItems;
            messagesLayout.VisibleItemsChanged += RefreshMessageItems;

            messageScrollView.onValueChanged.AddListener(OnScrollChanged);

            messagePanel.SetActive(false);
            emptyTip.SetActive(true);

            RefreshConversationList();
            //ChatService.Instance.SendGetConversation();
        }

        private void OnDisable()
        {
            ChatManager.Instance.OnNewConversationReceived -= OnConversationReceived;
            ChatManager.Instance.OnNewPrivateMessageReceived -= OnPrivateMessageReceived;
            ChatManager.Instance.OnPrivateHistoryReceived -= OnHistoryRecevied;

            conversationsLayout.VisibleItemsChanged -= RefreshConversationItems;
            messagesLayout.VisibleItemsChanged -= RefreshMessageItems;

            messageScrollView.onValueChanged.RemoveListener(OnScrollChanged);

            currentTargetID = null;
            currentConversationID = 0;
            currentRequestID = null;

            isLoadingHistory = false;
            hasMore = false;
        }

        private void SendMessage()
        {
            if (string.IsNullOrWhiteSpace(currentTargetID)) return;

            string content = messageInput.text;
            if(string.IsNullOrWhiteSpace(content)) return;

            ChatService.Instance.SendChat(ChatChannel.ChatChannelPrivate, content, currentTargetID);
            messageInput.text = string.Empty;
        }

        private void OnConversationReceived(PrivateConversationData data)
        {
            RefreshConversationList();
        }
        private void RefreshConversationList()
        {
            conversations = ChatManager.Instance.GetConversations();
            conversationsLayout.Refresh(conversations.Count);
        }
        private void RefreshConversationItems()
        {
            foreach(var pair in conversationsLayout.VisibleItems)
            {
                int index = pair.Key;
                if(index < 0 || index >= conversations.Count) continue;

                UIConversationItem item = pair.Value.GetComponent<UIConversationItem>();
                if(item == null) continue;

                PrivateConversationData data = conversations[index];
                item.SetInfo(data, data.targetID == currentTargetID, SelectConversation);
            }
        }

        private void SelectConversation(PrivateConversationData data)
        {
            OpenConversation(data.targetID, data.targetNickName);
        }
        public void OpenConversation(string targetID, string nickname)
        {
            if (string.IsNullOrWhiteSpace(targetID)) return;
            if (currentTargetID == targetID && (isLoadingHistory || currentConversationID > 0)) return;

            currentTargetID = targetID;
            currentConversationID = 0;
            lastReportedReadSequenceID = 0;

            targetNickname.text = nickname;
            messagePanel.SetActive(true);
            emptyTip.SetActive(false);

            messageInput.text = string.Empty;
            messages = Array.Empty<ChatMessageData>();

            messageScrollView.StopMovement();
            messagesLayout.Refresh(0);

            isLoadingHistory = false;
            hasMore = true;

            sendButton.interactable = false;
            conversationsLayout.Refresh();

            RequestHistory(true);
        }

        private void RequestHistory(bool first)
        {
            if (isLoadingHistory) return;
            if (string.IsNullOrEmpty(currentTargetID)) return;

            if (!first && (!hasMore || messages.Count == 0)) return;

            long beforeSequenceID = 0;
            if(!first)
            {
                beforeSequenceID = messages[0].sequenceID;
            }

            isLoadingHistory = true;
            isFirstPage = first;

            currentRequestID = Guid.NewGuid().ToString();
            ChatService.Instance.SendGetPrivateMessages(currentTargetID, beforeSequenceID, currentRequestID);
        }

        private void OnHistoryRecevied(string requestID, string targetID, long conversationID, bool hasMore, bool success)
        {
            if (!(requestID == currentRequestID)) return;
            if (targetID != currentTargetID) return;

            isLoadingHistory = false;
            currentRequestID = null;

            if (!success || conversationID <= 0) return;

            currentConversationID = conversationID;

            sendButton.interactable = true;

            this.hasMore = hasMore;

            RectTransform content = messageScrollView.content;

            float oldHeight = content.rect.height;
            Vector2 oldPos = content.anchoredPosition;

            messages = ChatManager.Instance.GetConversationMessages(conversationID);
            isRefreshing = true;

            try
            {
                messageScrollView.StopMovement();
                messagesLayout.Refresh(messages.Count, GetMessageSize);

                Canvas.ForceUpdateCanvases();
                if(isFirstPage)
                {
                    messageScrollView.verticalNormalizedPosition = 0f;
                }
                else
                {
                    float addHeight = content.rect.height - oldHeight;
                    content.anchoredPosition = new Vector2(oldPos.x, oldPos.y + addHeight);
                }
            }
            finally
            {
                isRefreshing = false;
            }
            if (isFirstPage)
            {
                MarkCurrentConversationRead();
            }

            if (this.hasMore && messages.Count > 0 && content.rect.height <= messageScrollView.viewport.rect.height)
            {
                RequestHistory(false);
            }
        }

        private void OnScrollChanged(Vector2 position)
        {
            if (isRefreshing) return;
            if (currentConversationID <= 0) return;
            if (messages.Count == 0) return;
            if (IsAtBottom())
            {
                MarkCurrentConversationRead();
            }

            if (isLoadingHistory) return;
            if (!hasMore) return;

            if(position.y >= 0.99f)
            {
                RequestHistory(false);
            }
        }

        private void RefreshMessageItems()
        {
            foreach(var pair in messagesLayout.VisibleItems)
            {
                int index = pair.Key;
                if (index < 0 || index >= messages.Count) continue;

                UIPrivateMessageItem item = pair.Value.GetComponent<UIPrivateMessageItem>();
                if (item == null) continue;

                var size = CalculateMessageSize(index);
                item.SetInfo(messages[index], size.itemSize, size.bubbleSize, ShouldShowTime(index), timeHeight);
            }
        }

        private void OnPrivateMessageReceived(long conversationID, ChatMessageData data)
        {
            RefreshConversationList();
            if (conversationID != currentConversationID) return;

            bool isAtBottom = messageScrollView.verticalNormalizedPosition <= 0.05f;
            bool isSelf = data.fromID == PlayerInfoManager.Instance.userID;

            messages = ChatManager.Instance.GetConversationMessages(conversationID);
            isRefreshing = true;

            try
            {
                messagesLayout.Refresh(messages.Count, GetMessageSize);
                if(isAtBottom || isSelf)
                {
                    Canvas.ForceUpdateCanvases();
                    messageScrollView.StopMovement();
                    messageScrollView.verticalNormalizedPosition = 0;
                }
            }
            finally
            {
                isRefreshing = false;
            }

            if (isAtBottom || isSelf)
            {
                MarkCurrentConversationRead();
            }
        }

        private void MarkCurrentConversationRead()
        {
            if(!isActiveAndEnabled) return;
            if(!messagePanel.activeInHierarchy) return;

            if (currentConversationID < 0 || string.IsNullOrWhiteSpace(currentTargetID)) return;

            if (messages.Count == 0) return;
            if (!IsAtBottom()) return;

            ChatMessageData lastMessage = messages[messages.Count - 1];
            long readSequenceID = lastMessage.sequenceID;

            if (readSequenceID <= 0) return;
            if (readSequenceID > lastReportedReadSequenceID)
            {
                ChatService.Instance.SendMarkPrivateMessageRead(currentTargetID, readSequenceID);
                lastReportedReadSequenceID = readSequenceID;
            }
            ChatManager.Instance.ClearConversationUnread(currentConversationID);
        }
        private Vector2 GetMessageSize(int index)
        {
            return CalculateMessageSize(index).itemSize;
        }
        //AI写的
        private (Vector2 itemSize, Vector2 bubbleSize)CalculateMessageSize(int index)
        {
            ChatMessageData message = messages[index];

            string text = message.Content ?? string.Empty;

            float itemWidth = Mathf.Max(1f,messageScrollView.content.rect.width - messagesLayout.padding.horizontal);

            float horizontalPadding = 30f;
            float verticalPadding = 20f;

            float maxTextWidth = Mathf.Max(1f, Mathf.Min(messageTextWidth, itemWidth - 20f - 80f - 15f - 20f - horizontalPadding));

            Vector2 originalSize = measureText.GetPreferredValues(text, Mathf.Infinity, Mathf.Infinity);

            float textWidth = Mathf.Min(Mathf.Ceil(originalSize.x) + 1f, maxTextWidth);
            float bubbleWidth = Mathf.Min(Mathf.Max(minBubbleWidth, textWidth + horizontalPadding), maxTextWidth + horizontalPadding);

            Vector2 preferredSize = measureText.GetPreferredValues(text, bubbleWidth - horizontalPadding, Mathf.Infinity);

            float bubbleHeight = Mathf.Max(minBubbleHeight, Mathf.Ceil(preferredSize.y) + verticalPadding);
            float itemHeight = Mathf.Max(minMessageHeight, Mathf.Max(80f, bubbleHeight) + 20f);

            if (ShouldShowTime(index))
            {
                itemHeight += timeHeight;
            }

            return (
                new Vector2(itemWidth, itemHeight),
                new Vector2(bubbleWidth, bubbleHeight)
            );
        }

        private bool IsAtBottom()
        {
            RectTransform content = messageScrollView.content;
            RectTransform viewport = messageScrollView.viewport;

            float scrollableHeight = content.rect.height - viewport.rect.height;

            if (scrollableHeight <= 0f)
                return true;

            float distanceToBottom = messageScrollView.verticalNormalizedPosition * scrollableHeight;

            return distanceToBottom <= 5f;
        }
        private bool ShouldShowTime(int index)
        {
            if (index == 0) return true;

            long currentTime = messages[index].serverTime;
            long previousTime = messages[index - 1].serverTime;

            if (currentTime - previousTime > 3 * 60 * 1000) return true;

            DateTime currentDate = DateTimeOffset.FromUnixTimeMilliseconds(currentTime).LocalDateTime.Date;
            DateTime previousDate = DateTimeOffset.FromUnixTimeMilliseconds(previousTime).LocalDateTime.Date;

            return currentDate != previousDate;
        }
    }
}