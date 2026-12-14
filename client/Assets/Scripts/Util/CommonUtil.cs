using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Assets.Scripts.Util
{
    public static class CommonUtil
    {
        public static string FormatChatTime(long serverTime)
        {
            DateTime messageTime = DateTimeOffset.FromUnixTimeMilliseconds(serverTime).LocalDateTime;
            DateTime today = DateTime.Today;

            int days = (today - messageTime.Date).Days;

            if (days <= 0) return messageTime.ToString("HH:mm");
            if (days == 1) return $"昨天 {messageTime:HH:mm}";
            if (days < 7) return messageTime.ToString("dddd HH:mm", System.Globalization.CultureInfo.GetCultureInfo("zh-CN"));
            if (messageTime.Date > today.AddMonths(-1)) return messageTime.ToString("M月d日 HH:mm");
            return messageTime.ToString("yyyy年M月d日 HH:mm");
        }
    }
}
