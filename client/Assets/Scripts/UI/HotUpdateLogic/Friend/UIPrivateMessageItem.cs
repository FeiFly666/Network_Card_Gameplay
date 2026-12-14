using Assets.Scripts.Manager;
using Assets.Scripts.Util;
using NetMessage;
using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.UI.Friend
{
    public class UIPrivateMessageItem : MonoBehaviour
    {
        [SerializeField] private Image profilePicture;
        //[SerializeField] private TMP_Text nickname;
        [SerializeField] private TMP_Text content;

        [SerializeField] private TMP_Text timeText;

        [SerializeField] private RectTransform root;
        [SerializeField] private RectTransform messageRoot;
        [SerializeField] private RectTransform itemRoot;
        
        public void SetInfo(ChatMessageData message, Vector2 itemSize, Vector2 bubbleSize, bool showTime, float timeHeight)
        {
            bool isSelf = message.fromID == PlayerInfoManager.Instance.userID;

            content.text = message.Content;

            DataManager.Instance.profilePictures.TryGetValue(message.fromMainCharacterID ?? string.Empty, out var picture);
            profilePicture.overrideSprite = picture;

            itemRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, itemSize.x);

            itemRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, itemSize.y);

            Vector2 anchor = isSelf ? new Vector2(1f, 1f) : new Vector2(0f, 1f);
            float direction = isSelf ? -1f : 1f;

            RectTransform pictureRect = profilePicture.rectTransform;
            pictureRect.anchorMin = anchor;
            pictureRect.anchorMax = anchor;
            pictureRect.pivot = anchor;
            pictureRect.anchoredPosition = new Vector2(direction * 20f, -10f);

            messageRoot.anchorMin = anchor;
            messageRoot.anchorMax = anchor;
            messageRoot.pivot = new Vector2(0f, 1f);
            //messageRoot.anchoredPosition = Vector2.zero;
            float pictureWidth = pictureRect.rect.width;
            messageRoot.anchoredPosition = new Vector2(direction * (20f + pictureWidth + 15f), -10f);
            messageRoot.sizeDelta = bubbleSize;
            messageRoot.localScale = isSelf ? new Vector3(-1f, 1f, 1f) : Vector3.one;


            RectTransform textRect = content.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.pivot = new Vector2(0.5f, 0.5f);

            textRect.offsetMin = new Vector2(20f, 10f);
            textRect.offsetMax = new Vector2(-10f, -10f);
            textRect.localScale = isSelf ? new Vector3(-1f, 1f, 1f) : Vector3.one;

            itemRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, itemSize.x);
            itemRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, itemSize.y);

            timeText.gameObject.SetActive(showTime);

            if (showTime)
            {
                timeText.text = CommonUtil.FormatChatTime(message.serverTime);
            }

            root.offsetMax = new Vector2(0f, showTime ? -timeHeight : 0f);

        }
    }
}