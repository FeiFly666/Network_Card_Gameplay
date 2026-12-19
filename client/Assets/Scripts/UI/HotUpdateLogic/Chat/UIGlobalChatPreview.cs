using Assets.Scripts.Manager;
using Assets.Scripts.Service;
using DG.Tweening;
using NetMessage;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.UI.Chat
{
    public class UIGlobalChatPreview : MonoBehaviour
    {
        private const int VisibleCount = 3;
        private const int ItemCount = 5;
        [Header("消息预览")]
        [SerializeField] private Button previewButton;
        [SerializeField] private RectTransform viewport;
        [SerializeField] private RectTransform content;

        [SerializeField] private float scrollDuration = 0.2f;
        private readonly TMP_Text[] messageItems = new TMP_Text[ItemCount];
        private Tween scrollTween;

        private float itemHeight;
        private int pendingCount;

        private void Awake()
        {
            previewButton.onClick.AddListener(OpenChat);
        }
        private void OnEnable()
        {
            ChatManager.Instance.OnNewGloablMessageReceived += OnNewMessage;

            for (int i = 0; i < ItemCount; i++)
            {
                TMP_Text item = content.GetChild(i).GetComponent<TMP_Text>();

                item.richText = true;
                item.enableWordWrapping = false;
                item.enableAutoSizing = false;
                item.parseCtrlCharacters = false;
                item.overflowMode = TextOverflowModes.Ellipsis;
                item.alignment = TextAlignmentOptions.MidlineLeft;
                item.raycastTarget = false;

                messageItems[i] = item;
            }

            RefreshPreview();
        }

        private void OnDisable()
        {
            ChatManager.Instance.OnNewGloablMessageReceived -= OnNewMessage;

            scrollTween?.Kill();
            scrollTween = null;

            pendingCount = 0;
            content.anchoredPosition = Vector2.zero;
        }
        private void OnDestroy()
        {
            previewButton.onClick.RemoveListener(OpenChat);
        }
        private void SetMessage(TMP_Text item, ChatMessageData message)
        {
            bool isSelf = message.fromID == PlayerInfoManager.Instance.userID;

            string nickname = string.IsNullOrEmpty(message.fromNickName) ? message.fromID : message.fromNickName;

            nickname = FormatText(nickname);
            string text = FormatText(message.Content);

            item.text = $"{nickname}: {text}";
        }
        /// <summary>
        /// 刷新预览消息
        /// </summary>
        private void RefreshPreview()
        {
            scrollTween?.Kill();
            scrollTween = null;

            pendingCount = 0;
            itemHeight = viewport.rect.height / VisibleCount;

            content.anchoredPosition = Vector2.zero;
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, itemHeight * ItemCount);

            var messages = ChatManager.Instance.GetGlobalMessages();
            int startIndex = messages.Count - VisibleCount;

            for (int i = 0; i < ItemCount; i++)
            {
                TMP_Text item = messageItems[i];
                SetItemPosition(item.rectTransform, i);

                int messageIndex = startIndex + i;

                if (i < VisibleCount && messageIndex >= 0 && messageIndex < messages.Count)
                {
                    SetMessage(item, messages[messageIndex]);
                }
                else
                {
                    item.text = string.Empty;
                }
            }

        }

        private void OnNewMessage(ChatMessageData message)
        {
            if (message == null) return;

            if (pendingCount >= ItemCount - VisibleCount)
            {
                RefreshPreview();
                return;
            }

            int index = VisibleCount + pendingCount;
            SetMessage(messageItems[index], message);
            pendingCount++;

            if (scrollTween == null)
            {
                PlayScrollAnimation();
            }
        }

        private void SetItemPosition(RectTransform item, int index)
        {
            item.anchorMin = new Vector2(0f, 1f);
            item.anchorMax = new Vector2(1f, 1f);
            item.pivot = new Vector2(0.5f, 1f);

            item.sizeDelta = new Vector2(0f, itemHeight);
            item.anchoredPosition = new Vector2(0f, -index * itemHeight);
        }
        private string FormatText(string text)
        {
            return (text ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Replace('<', '＜').Replace('>', '＞');
        }
        /// <summary>
        /// 打开全局聊天窗口
        /// </summary>
        private void OpenChat()
        {
            UIManager.Instance.ShowUI("UIGlobalChatPanel");
        }

        private void PlayScrollAnimation()
        {
            scrollTween = content
                .DOAnchorPosY(itemHeight, scrollDuration)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnComplete(OnScrollComplete);
        }
        private void OnScrollComplete()
        {
            scrollTween = null;
            TMP_Text firstItem = messageItems[0];

            for (int i = 0; i < ItemCount - 1; i++)
            {
                messageItems[i] = messageItems[i + 1];
            }

            messageItems[ItemCount - 1] = firstItem;

            firstItem.text = string.Empty;

            content.anchoredPosition = Vector2.zero;

            for (int i = 0; i < ItemCount; i++)
            {
                SetItemPosition(messageItems[i].rectTransform, i);
            }
            pendingCount--;

            if (pendingCount > 0)
            {
                PlayScrollAnimation();
            }
        }

    }
}