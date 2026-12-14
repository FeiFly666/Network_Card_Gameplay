using Assets.Scripts.Manager;
using Assets.Scripts.RedDot;
using NetMessage;
using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.UI.Friend
{
    public class UIConversationItem : MonoBehaviour
    {
        [SerializeField] private Image profilePicture;
        [SerializeField] private TMP_Text userID;
        [SerializeField] private TMP_Text nickname;
        [SerializeField] private TMP_Text lastMessage;
        [SerializeField] private TMP_Text unreadNumber;
        [SerializeField] private GameObject selectedBackground;
        [SerializeField] private int lastMessageShowLength = 10;

        [SerializeField] private RedDotRegister redDotRegister;

        [SerializeField] private Button selectButton;
        private PrivateConversationData conversation;
        private Action<PrivateConversationData> onSelected;
        private void Awake()
        {
            selectButton.onClick.AddListener(SelectConversation);
            redDotRegister = GetComponent<RedDotRegister>();
        }
        public void SetInfo(PrivateConversationData data, bool isSelected, System.Action<PrivateConversationData> selectedAction)
        {
            conversation = data;
            onSelected = selectedAction;
            if(userID != null)
                userID.text = data.targetID;

            redDotRegister.SetNodeKey(data.conversationID > 0? RedDotKeys.PrivateConversation(data.conversationID) : null);

            nickname.text = data.targetNickName;

            string showMessage = (data.lastMessageContent ?? string.Empty).Replace("\r", " ").Replace("\n", " ");
            if(showMessage.Length > lastMessageShowLength)
            {
                showMessage = showMessage.Substring(0, lastMessageShowLength - 1);
                showMessage += "...";
            }

            lastMessage.text = showMessage;

            DataManager.Instance.profilePictures.TryGetValue(data.targetMainCharacterID ?? string.Empty, out var picture);
            profilePicture.overrideSprite = picture;

            unreadNumber.gameObject.SetActive(data.unreadMessageNum > 0);
            unreadNumber.text = data.unreadMessageNum > 9 ? "9+" : data.unreadMessageNum.ToString();
            selectedBackground.gameObject.SetActive(isSelected);
        }

        private void SelectConversation()
        {
            if (conversation == null) return;
            onSelected?.Invoke(conversation);
        }
    }
}