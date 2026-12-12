using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GameServer.DataBase.Entity
{
    public class PrivateConversationEntity
    {
        public long ConversationID { get; set; }
        public string UserAID { get; set; } = string.Empty;
        public string UserBID { get; set; } = string.Empty;
        public long LastSequenceID { get; set; }
        public DateTime CreatedAtUtc { get; set; }
    }

    public class PrivateMessageEntity
    {
        public long MessageID { get; set; }
        public long ConversationID { get; set; }
        public long SequenceID { get; set; }
        public string SenderUserID { get; set; } = string.Empty;
        public Guid ClientMessageID { get; set; }
        public string Content { get; set; } = string.Empty;
        public DateTime SentAtUtc { get; set; }
    }

    public class PrivateConversationStateEntity
    {
        public long ConversationID { get; set; }
        public string UserID { get; set; } = string.Empty;
        public long? LastReadSequenceID { get; set; }
    }
}
