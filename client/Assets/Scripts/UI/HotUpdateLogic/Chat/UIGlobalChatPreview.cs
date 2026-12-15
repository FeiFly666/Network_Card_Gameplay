using Assets.Scripts.Manager;
using Assets.Scripts.Service;
using NetMessage;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.UI.Chat
{
    public class UIGlobalChatPreview : MonoBehaviour
    {
        [Header("消息预览")]
        [SerializeField] private Button previewButton;
        [SerializeField] private Image previewPicture;
        [SerializeField] private TMP_Text previewNickname;
        [SerializeField] private TMP_Text previewContent;


        private void Awake()
        {
            previewButton.onClick.AddListener(OpenChat);
        }
        private void OnEnable()
        {

            ChatManager.Instance.OnNewGloablMessageReceived += RefreshPreview;

            var messages = ChatManager.Instance.GetGlobalMessages();

            RefreshPreview( messages.Count > 0 ? messages[messages.Count - 1] : null);
        }

        private void OnDisable()
        {
            ChatManager.Instance.OnNewGloablMessageReceived -= RefreshPreview;
        }
        /// <summary>
        /// 刷新预览消息
        /// </summary>
        private void RefreshPreview(ChatMessageData message)
        {
            bool hasMessage = message != null;

            previewPicture.gameObject.SetActive(hasMessage);
            previewNickname.gameObject.SetActive(hasMessage);
            previewContent.gameObject.SetActive(hasMessage);

            if (!hasMessage) return;

            DataManager.Instance.profilePictures.TryGetValue(message.fromMainCharacterID ?? string.Empty, out var sprite);

            previewPicture.overrideSprite = sprite;
            previewNickname.text =string.IsNullOrEmpty(message.fromNickName) ? message.fromID : message.fromNickName;
            string text = (message.Content ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ');

            previewContent.text = text.Length > 15 ? text.Substring(0, 14) + "..." : text;
        }

        /// <summary>
        /// 打开全局聊天窗口
        /// </summary>
        private void OpenChat()
        {
            UIManager.Instance.ShowUI("UIGlobalChatPanel");
        }

    }
}