using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Model
{
    public class PrivateConversationInfo
    {
        public long ConversationID {  get; set; }
        public string UserAID { get; set; } = string.Empty;
        public string UserBID { get; set; } = string.Empty;
        //对方的昵称
        public string NickName { get; set; } = string.Empty;
        public string MainCharacterID {  get; set; } = string.Empty;
        public DateTime lastMessageTime { get; set; }
        public string lastMessageContent { get; set; }
        public int unReadMessageNum { get; set; }

    }
}
