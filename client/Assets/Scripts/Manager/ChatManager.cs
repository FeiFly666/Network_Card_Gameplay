using Common;
using Common.Model;
using NetMessage;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Assets.Scripts.Service
{
    public class ChatManager : Singleton<ChatManager>
    {
        //弃用
        public System.Action<string,string> OnNewChatRecieve;

        //保存私信会话
        private Dictionary<long, PrivateConversationData> m_conversations = new Dictionary<long, PrivateConversationData>();
        //保存每个私信会话的聊天信息
        private Dictionary<long, List<ChatMessageData>> m_conversationMessages = new Dictionary<long, List<ChatMessageData>>();
        //保存全局会话
        private List<ChatMessageData> m_globalMessages = new List<ChatMessageData>();
        //去重消息集合
        private HashSet<(ChatChannel Channel, string MessageID)> m_receivedMessageIDs = new HashSet<(ChatChannel Channel, string MessageID)>();

        public event System.Action<PrivateConversationData> OnNewConversationReceived;

        public event System.Action<long, ChatMessageData> OnNewPrivateMessageReceived;
        public event System.Action<ChatMessageData> OnNewGloablMessageReceived;
        public event System.Action<ChatMessageData> OnNewRoomMessageReceived;

        public event System.Action<string, string, long, bool, bool> OnPrivateHistoryReceived;

        public void Init()
        {
            m_conversations.Clear();
            m_conversationMessages.Clear();
            m_globalMessages.Clear();
            m_receivedMessageIDs.Clear();
        }
        //弃用
        public void NewChatRecieve(string id, string message)
        {
            OnNewChatRecieve?.Invoke(id,message);
        }
        public void HandleNewChat(ChatMessageData newMessage)
        {
            if (newMessage == null || string.IsNullOrWhiteSpace(newMessage.messageID))
            {
                return;
            }

            switch (newMessage.Channel)
            {
                case ChatChannel.ChatChannelGlobal:

                    if (!m_receivedMessageIDs.Add((newMessage.Channel, newMessage.messageID))) return;

                    if (m_globalMessages.Count >= 100)
                    {
                        ChatMessageData oldMessage = m_globalMessages[0];
                        m_globalMessages.RemoveAt(0);
                        m_receivedMessageIDs.Remove((oldMessage.Channel, oldMessage.messageID));
                    }

                    m_globalMessages.Add(newMessage);
                    OnNewGloablMessageReceived?.Invoke(newMessage);
                    break;
                case ChatChannel.ChatChannelPrivate:
                    if (newMessage.conversationID <= 0 || newMessage.sequenceID <= 0)
                    {
                        return;
                    }

                    if (!m_receivedMessageIDs.Add((newMessage.Channel, newMessage.messageID))) return;

                    if (!m_conversationMessages.TryGetValue(newMessage.conversationID, out var conversationMessages))
                    {
                        conversationMessages = new List<ChatMessageData>();
                        m_conversationMessages.Add(newMessage.conversationID, conversationMessages);
                    }

                    int insertIndex = conversationMessages.FindIndex(m => m.sequenceID > newMessage.sequenceID);
                    if (insertIndex < 0)
                    {
                        conversationMessages.Add(newMessage);
                    }
                    else
                    {
                        conversationMessages.Insert(insertIndex, newMessage);
                    }
                    OnNewPrivateMessageReceived?.Invoke(newMessage.conversationID, newMessage);
                    break;
                case ChatChannel.ChatChannelRoom:
                    if (string.IsNullOrWhiteSpace(newMessage.roomChatID))
                    {
                        return;
                    }

                    if (!m_receivedMessageIDs.Add((newMessage.Channel, newMessage.messageID))) return;

                    OnNewRoomMessageReceived?.Invoke(newMessage);
                    break;
            }


        }

        public void HandlePrivateHistoryGet()
        {
            //TODO:处理收到的历史信息
        }
        public void HandleNewConversation(PrivateConversationData data)
        {
            if (data == null || data.conversationID <= 0)
                return;

            m_conversations[data.conversationID] = data;
            OnNewConversationReceived?.Invoke(data);
        }
        public List<PrivateConversationData> GetConversations()
        {
            List<PrivateConversationData> conversations = new List<PrivateConversationData>(m_conversations.Values);
            conversations.Sort((first, second) => second.lastMessageTime.CompareTo(first.lastMessageTime));
            return conversations;
        }
        public IReadOnlyList<ChatMessageData> GetConversationMessages(long conversationID)
        {
            if (m_conversationMessages.TryGetValue( conversationID, out var messages))
            {
                return messages;
            }

            return System.Array.Empty<ChatMessageData>();
        }
    }


}
