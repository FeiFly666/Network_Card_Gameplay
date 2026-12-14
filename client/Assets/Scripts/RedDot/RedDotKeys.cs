using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Assets.Scripts.RedDot
{
    public static class RedDotKeys
    {
        public const string Friend = "Friend";
        public const string FriendRequest = "Friend.Request";
        public const string PrivateChat = "Friend.PrivateChat";

        public static string PrivateConversation(long conversationID)
        {
            return $"{PrivateChat}.{conversationID}";
        }
        public static string FriendRequestItem(long requestID)
        {
            return $"{FriendRequest}.{requestID}";
        }
    }
}
