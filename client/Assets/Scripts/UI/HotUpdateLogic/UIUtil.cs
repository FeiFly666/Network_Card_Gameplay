using NetMessage;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Assets.Scripts.UI
{
    public static class UIUtil
    {
        /// <summary>
        /// 计算气泡大小
        /// </summary>
        public static Vector2 CalculateBubbleSize(TMP_Text measureText, string content, float maxTextWidth, float minBubbleWidth = 70f, float minBubbleHeight = 60f,
            float horizontalPadding = 30f, float verticalPadding = 20f)
        {
            string text = content ?? string.Empty;

            maxTextWidth = Mathf.Max(1f, maxTextWidth);
            Vector2 originalSize = measureText.GetPreferredValues(text, Mathf.Infinity, Mathf.Infinity);

            float textWidth = Mathf.Min(Mathf.Ceil(originalSize.x) + 1f, maxTextWidth);
            float bubbleWidth = Mathf.Min(Mathf.Max(minBubbleWidth, textWidth + horizontalPadding), maxTextWidth + horizontalPadding);

            Vector2 preferredSize = measureText.GetPreferredValues(text, bubbleWidth - horizontalPadding, Mathf.Infinity);

            float bubbleHeight = Mathf.Max(minBubbleHeight, Mathf.Ceil(preferredSize.y) + verticalPadding);

            return new Vector2(bubbleWidth, bubbleHeight);
        }

        /// <summary>
        /// 消息时间显示判定
        /// </summary>
        public static bool ShouldChatShowTime(IReadOnlyList<ChatMessageData> messages, int index)
        {
            if (index == 0) return true;

            long currentTime = messages[index].serverTime;
            long previousTime = messages[index - 1].serverTime;

            if (currentTime - previousTime > 3 * 60 * 1000L)
            {
                return true;
            }

            DateTime currentDate = DateTimeOffset.FromUnixTimeMilliseconds(currentTime).LocalDateTime.Date;
            DateTime previousDate = DateTimeOffset.FromUnixTimeMilliseconds(previousTime).LocalDateTime.Date;

            return currentDate != previousDate;
        }

    }
}
