using Assets.Scripts.Manager;
using NetMessage;
using System.Collections;
using TMPro;
using Unity.VisualScripting.YamlDotNet.Core.Tokens;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.UI.Friend
{
    public class UIPrivateMessageItem : MonoBehaviour
    {
        [SerializeField] private Image profilePicture;
        //[SerializeField] private TMP_Text nickname;
        [SerializeField] private TMP_Text content;

        [SerializeField] private RectTransform messageRoot;
        [SerializeField] private RectTransform itemRoot;
        
        public void SetInfo(ChatMessageData messgae, Vector2 itemSize)
        {
            bool isSelf = messgae.fromID == PlayerInfoManager.Instance.userID;

            content.text = messgae.Content;

            DataManager.Instance.profilePictures.TryGetValue(messgae.fromMainCharacterID ?? string.Empty, out var picture);
            profilePicture.overrideSprite = picture;

            Vector2 anchor = isSelf ? new Vector2(1f, 1f) : new Vector2(0f, 1f);
            messageRoot.anchorMin = anchor;
            messageRoot.anchorMax = anchor;
            messageRoot.pivot = anchor;
            messageRoot.anchoredPosition = Vector2.zero;


            itemRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, itemSize.x);
            itemRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, itemSize.y);

        }
    }
}