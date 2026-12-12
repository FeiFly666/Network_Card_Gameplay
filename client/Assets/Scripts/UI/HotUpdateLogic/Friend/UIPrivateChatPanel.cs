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
        [SerializeField] private float messageExtraHeight = 60f;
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

        private void Awake()
        {
            sendButton.onClick.AddListener(SendMessage);
        }
        private void OnEnable()
        {
            
        }

        private void SendMessage()
        {
            if (string.IsNullOrWhiteSpace(currentTargetID)) return;

            string content = messageInput.text;
            if(string.IsNullOrWhiteSpace(content)) return;

            ChatService.Instance.SendChat(ChatChannel.ChatChannelPrivate, content, currentTargetID);
            messageInput.text = string.Empty;
        }

        // Update is called once per frame
        void Update()
        {

        }
    }
}