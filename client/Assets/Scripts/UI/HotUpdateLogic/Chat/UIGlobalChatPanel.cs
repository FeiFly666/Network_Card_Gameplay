using Assets.Scripts.Manager;
using Assets.Scripts.Service;
using Assets.Scripts.UI.Plugins;
using DG.Tweening;
using NetMessage;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.Remoting.Messaging;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.UI.Chat
{
    public class UIGlobalChatPanel : UIWindow
    {

        [Header("侧滑面板")]
        //[SerializeField] private RectTransform drawerPanel;
        [SerializeField] private Button closeButton;

        [SerializeField] private float openDuration = 0.3f;
        [SerializeField] private float closeDuration = 0.25f;

        [Header("消息列表")]
        [SerializeField] private UIChatMessageList messageList;

        [Header("消息发送")]
        [SerializeField] private TMP_InputField messageInput;
        [SerializeField] private Button sendButton;

        private IReadOnlyList<ChatMessageData> messages;
        private RectTransform hoverRootRectTransform;

        private bool isClosing;

        private void Awake()
        {
            closeButton.onClick.AddListener(CloseUI);
            sendButton.onClick.AddListener(SendGlobalMessage);

            messageInput.characterLimit = 1024;
            hoverRootRectTransform = hoverRoot.GetComponent<RectTransform>();
        }
        private void OnEnable()
        {
            messages = ChatManager.Instance.GetGlobalMessages();
            ChatManager.Instance.OnNewGloablMessageReceived += OnNewMessage;
        }
        private void OnDisable()
        {
            isClosing = false;
            ChatManager.Instance.OnNewGloablMessageReceived -= OnNewMessage;

            hoverTween?.Kill();
            hoverTween = null;

            messageList.Clear();
            messageInput.SetTextWithoutNotify(string.Empty);
        }
        public override void OnOpen()
        {
            SetCloseAnimUsed(true);
            base.OnOpen();
            isClosing = false;
            messageList.SetMessages(messages);

        }
        protected override void OpenAnim()
        {
            hoverRootRectTransform.localScale = Vector3.one;
            if (hoverRoot == null) return;

            hoverTween?.Kill();
            hoverTween = null;

            hoverRootRectTransform.anchoredPosition = new Vector2(HiddenX(), 0f);
            hoverTween = hoverRootRectTransform.DOAnchorPosX(0f, openDuration)
                            .SetEase(Ease.OutCubic)
                            .SetUpdate(true)
                            .SetLink(gameObject)
                            .OnComplete(()=>
                            {
                                hoverTween = null;
                            });

        }
        public override void OnClose()
        {
            messageInput.DeactivateInputField();
            isClosing = true;
            messageList.StopMovement();
            //messageList.Clear();
            base.OnClose();
        }
        protected override void CloseAnim()
        {
            if (hoverRoot == null) return;

            hoverTween?.Kill();
            hoverTween = null;

            messageInput.DeactivateInputField();
            messageList.StopMovement();

            hoverTween?.Kill();
            hoverTween = hoverRootRectTransform
                .DOAnchorPosX(HiddenX(), closeDuration)
                .SetEase(Ease.InCubic)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnComplete(() =>
                {
                    hoverTween = null;
                    //base.CloseUI();
                    gameObject.SetActive(false);
                    OnCloseAnimFinish();
                });
        }
        private float HiddenX()
        {
            return -hoverRootRectTransform.rect.width - ((RectTransform)closeButton.transform).rect.width;
        }
        /// <summary>
        /// 发送消息
        /// </summary>
        private void SendGlobalMessage()
        {
            if (isClosing) return;
            string text = messageInput.text.Trim();
            if (text.Length == 0) return;

            ChatService.Instance.SendChat(ChatChannel.ChatChannelGlobal, text);

            messageInput.SetTextWithoutNotify(string.Empty);
            //messageInput.ActivateInputField();
        }
        /// <summary>
        /// 获得新消息
        /// </summary>
        private void OnNewMessage(ChatMessageData message)
        {
            if (isClosing) return;

            bool isSelf = message.fromID == PlayerInfoManager.Instance.userID;
            messageList.NotifyNewMessage(isSelf);
        }
    }
}