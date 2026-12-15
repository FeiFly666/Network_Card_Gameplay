using Assets.Scripts.Manager;
using Assets.Scripts.RedDot;
using Common;
using Common.Model;
using Common.Network;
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

        private bool hasSubscribe = false;

        public void Init()
        {
            ClearChatData();

            if (hasSubscribe) return;
            MessageDispatcher.Instance.Subscribe<BattleEnter>(OnEnterBattle);

            NetClient.Instance.OnDisconnected += RoomManager.Instance.EndRoomChat;

            hasSubscribe = true;
        }

        private void OnEnterBattle(ISession session, BattleEnter message)
        {
            if (message == null || !message.Success) return;
            RoomManager.Instance.EndRoomChat();
        }

        public void ClearChatData()
        {
            foreach (long conversationID in m_conversations.Keys)
            {
                RedDotSystem.Instance.RemoveActiveNode(RedDotKeys.PrivateConversation(conversationID));
            }
            m_conversations.Clear();
            m_conversationMessages.Clear();
            m_globalMessages.Clear();
            m_receivedMessageIDs.Clear();

            RoomManager.Instance.EndRoomChat();
        }

        private void SyncConversationRedDot(PrivateConversationData data)
        {
            string key = RedDotKeys.PrivateConversation(data.conversationID);

            RedDotSystem.Instance.AddChildNode(RedDotKeys.PrivateChat,key);
            RedDotSystem.Instance.SetState(key,data.unreadMessageNum > 0);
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
                    if (m_conversations.TryGetValue(newMessage.conversationID, out var conversation))
                    {
                        if (newMessage.serverTime >= conversation.lastMessageTime)
                        {
                            conversation.lastMessageContent = newMessage.Content;
                            conversation.lastMessageTime = newMessage.serverTime;
                        }
                        if (newMessage.fromID != PlayerInfoManager.Instance.userID)
                        {
                            conversation.unreadMessageNum++;
                        }
                        SyncConversationRedDot(conversation);
                    }
                    else
                    {
                        ChatService.Instance.SendGetConversation();
                    }

                    OnNewPrivateMessageReceived?.Invoke(newMessage.conversationID, newMessage);
                    break;
                case ChatChannel.ChatChannelRoom:
                    if (!RoomManager.Instance.AddRoomMessage(newMessage)) return;

                    OnNewRoomMessageReceived?.Invoke(newMessage);
                    break;
            }


        }

        public void HandlePrivateHistory(UserGetConversationHistoryResponse response)
        {
            if (response == null) return;
            if (response.Success && response.conversationID > 0)
            {
                if (!m_conversationMessages.TryGetValue(response.conversationID, out var conversationMessages))
                {
                    conversationMessages = new List<ChatMessageData>();
                    m_conversationMessages.Add(response.conversationID, conversationMessages);
                }

                foreach (var message in response.Histories)
                {
                    if (message == null || string.IsNullOrWhiteSpace(message.messageID) ||
                        message.Channel != ChatChannel.ChatChannelPrivate || message.conversationID != response.conversationID ||
                        message.sequenceID <= 0)
                    {
                        continue;
                    }

                    if (!m_receivedMessageIDs.Add((message.Channel, message.messageID)))
                    {
                        continue;
                    }

                    int insertIndex = conversationMessages.FindIndex(existingMessage => existingMessage.sequenceID > message.sequenceID);
                    if (insertIndex < 0)
                    {
                        conversationMessages.Add(message);
                    }
                    else
                    {
                        conversationMessages.Insert(insertIndex, message);
                    }
                }
                
            }
            OnPrivateHistoryReceived?.Invoke(response.clientMessageID, response.targetID, response.conversationID, response.hasMore, response.Success);
        }
        public void HandleNewConversation(PrivateConversationData data)
        {
            if (data == null || data.conversationID <= 0)
                return;

            m_conversations[data.conversationID] = data;

            SyncConversationRedDot(data);
            OnNewConversationReceived?.Invoke(data);
        }
        public void ClearConversationUnread(long conversationID)
        {
            if (!m_conversations.TryGetValue(conversationID, out var conversation))
            {
                return;
            }

            if (conversation.unreadMessageNum == 0) return;
            conversation.unreadMessageNum = 0;

            SyncConversationRedDot(conversation);

            OnNewConversationReceived?.Invoke(conversation);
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
        public IReadOnlyList<ChatMessageData> GetGlobalMessages()
        {
            return m_globalMessages;
        }
    }


}
