using Assets.Scripts.Manager;
using Assets.Scripts.Util;
using NetMessage;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.UI.Chat
{
    public class UIGlobalMessageItem : MonoBehaviour
    {
        public struct Row
        {
            public ChatMessageData message;

            public Vector2 itemSize;
            public Vector2 bubbleSize;

            public float timeHeight;
        }


        [SerializeField] private Image profilePicture;
        [SerializeField] private TMP_Text nickname;
        [SerializeField] private TMP_Text content;
        [SerializeField] private TMP_Text timeText;

        [SerializeField] private RectTransform messageRoot;
        private const float AvatarSize = 80f;

        private const float Side = 20f;//头像距离边缘的距离
        private const float Gap = 15f;//头像与气泡的水平距离

        private const float NickHeight = 40f;//昵称高度
        private const float NickGap = 5f;//昵称与气泡的垂直距离

        private const float PaddingY = 10f;//上下内边距

        private const float TextLeft = 20f;//气泡内文字左边距
        private const float TextRight = 10f;//气泡内文字右边距

        private const float TextPadding = TextLeft + TextRight;

        private const float BodyX = Side + AvatarSize + Gap;

       
        public static Row Measure(ChatMessageData message, TMP_Text measureText, float width, float maxTextWidth, float timeHeight)
        {
            string text = message.Content ?? string.Empty;

            float available = Mathf.Max(1f, width - BodyX - Side - TextPadding);
            float limit = Mathf.Min(available, maxTextWidth);

            float naturalWidth = measureText.GetPreferredValues(text, Mathf.Infinity, Mathf.Infinity).x;
            float textWidth = Mathf.Min(limit, Mathf.Max(40f, Mathf.Ceil(naturalWidth) + 1f));
            float textHeight = measureText.GetPreferredValues(text, textWidth, Mathf.Infinity).y;

            float bubbleHeight = Mathf.Max(60f, Mathf.Ceil(textHeight) + 2f * PaddingY);
            float bodyHeight = Mathf.Max(AvatarSize, NickHeight + NickGap + bubbleHeight);

            return new Row
            {
                message = message,
                timeHeight = timeHeight,

                bubbleSize = new Vector2(textWidth + TextPadding, bubbleHeight),
                itemSize = new Vector2(width, timeHeight + bodyHeight + 2f * PaddingY)
            };

        }
        private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }
        public void SetInfo(Row row)
        {
            ChatMessageData message = row.message;

            bool self = message.fromID == PlayerInfoManager.Instance.userID;
            float direction = self ? -1f : 1f;

            Vector2 anchor = self ? Vector2.one : Vector2.up;

            float top = row.timeHeight + PaddingY;
            Vector3 flip = new Vector3(direction, 1f, 1f);

            ((RectTransform)transform).sizeDelta = row.itemSize;

            bool showTime = row.timeHeight > 0f;
            timeText.gameObject.SetActive(showTime);
            if (showTime)
            {
                Place(timeText.rectTransform, Vector2.up, Vector2.up, Vector2.zero, new Vector2(row.itemSize.x, row.timeHeight));
                timeText.text = CommonUtil.FormatChatTime(message.serverTime);
            }
            DataManager.Instance.profilePictures.TryGetValue(message.fromMainCharacterID ?? string.Empty, out var sprite);
            profilePicture.overrideSprite = sprite;

            Place(profilePicture.rectTransform, anchor, anchor, new Vector2(direction * Side, -top), Vector2.one * AvatarSize);

            nickname.text = string.IsNullOrEmpty(message.fromNickName) ? message.fromID : message.fromNickName;
            nickname.alignment = self ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;

            Place(nickname.rectTransform, anchor, anchor, new Vector2(direction * BodyX, -top), new Vector2(
                    Mathf.Max(1f, row.itemSize.x - BodyX - Side), NickHeight));
            Place(messageRoot, anchor, Vector2.up, new Vector2(direction * BodyX, -top - NickHeight - NickGap), row.bubbleSize);

            messageRoot.localScale = flip;

            RectTransform textRect = content.rectTransform;

            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.pivot = new Vector2(0.5f, 0.5f);

            textRect.offsetMin = new Vector2(TextLeft, PaddingY);
            textRect.offsetMax = new Vector2(-TextRight, -PaddingY);

            textRect.localScale = flip;

            content.text = message.Content ?? string.Empty;
        }
    }
}