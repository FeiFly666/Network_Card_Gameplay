using Assets.Scripts.Util;
using Common;
using Common.Network;
using NetMessage;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Assets.Scripts.Service
{
    public class ChatService : Singleton<ChatService>
    {
        public void Init()
        {
            //弃用
            MessageDispatcher.Instance.Subscribe<UserTalkResponse>(OnServerSendResponse);
            MessageDispatcher.Instance.Subscribe<UserTalkBroadcast>(OnServerSendChat);

            MessageDispatcher.Instance.Subscribe<ChatMessageNotify>(OnChatNotify);
            MessageDispatcher.Instance.Subscribe<UserChatSendResponse>(OnChatSendResponse);
            MessageDispatcher.Instance.Subscribe<UserGetConversationListResponse>(OnReceiveConversationList);
            MessageDispatcher.Instance.Subscribe<UserGetConversationHistoryResponse>(OnReceiveConversationHistory);
        }
        //弃用
        public void SendChat(string msg)
        {
            Message message = new Message();
            message.Request = new RequestMessage();
            message.Request.userTalk = new UserTalkRequest();
            message.Request.userTalk.Msg = msg;
            message.Request.userTalk.userID = "05";


            NetClient.Instance.Send(message);
        }
        public void SendGetConversation()
        {
            Message message = new Message();
            message.Request = new RequestMessage();

            message.Request.Conversations = new UserGetConversationListRequest();
            NetClient.Instance.Send(message);
        }
        public void SendGetPrivateMessages(string targetID, long beforeSequenceID, string clientMessageID)
        {
            Message message = new Message();
            message.Request = new RequestMessage();

            UserGetConversationHistoryRequest request = new UserGetConversationHistoryRequest();

            request.targetID = targetID;
            request.clientMessageID = clientMessageID;
            request.beforeSequenceID = beforeSequenceID;

            message.Request.conversationHistory = request;
            NetClient.Instance.Send(message);
        }
        public string SendChat(ChatChannel channel, string content, string targetID = null, string clientMessageID = null)
        {
            Message message = new Message();
            message.Request = new RequestMessage();

            UserChatSendRequest request = new UserChatSendRequest();
            switch(channel)
            {
                case ChatChannel.ChatChannelRoom:
                    request.roomChatID = targetID;
                    break;
                case ChatChannel.ChatChannelPrivate:
                    request.targetID = targetID;
                    break;
            }

            request.Channel = channel;
            request.Content = content;
            request.clientMessageID = string.IsNullOrEmpty(clientMessageID) ? Guid.NewGuid().ToString() : clientMessageID;
            message.Request.chatSend = request;

            NetClient.Instance.Send(message);
            return request.clientMessageID;
        }
        public void SendMarkPrivateMessageRead(string targetID, long readSequenceID)
        {
            if (string.IsNullOrWhiteSpace(targetID) || readSequenceID <= 0)
            {
                return;
            }

            Message message = new Message();
            message.Request = new RequestMessage();

            UserMarkPrivateMessageReadRequest request = new UserMarkPrivateMessageReadRequest();

            request.targetID = targetID;
            request.readSequenceID = readSequenceID;

            message.Request.markRead = request;
            NetClient.Instance.Send(message);
        }
        //弃用
        private void OnServerSendResponse(ISession sender, UserTalkResponse response)
        {
            if (response == null) { return; }
        }

        private void OnServerSendChat(ISession sender, UserTalkBroadcast response)
        {
            if (response == null) { return; }
            Debug.Log($"收到广播信息 {response.Msg}");

            ChatManager.Instance.NewChatRecieve(response.fromID, response.Msg);
        }

        private void OnChatSendResponse(ISession session, UserChatSendResponse response)
        {
            if (response == null) { return; };
            if (response.Result != ChatResult.ChatResultOk)
            {
                MessageBox.Show(UI.Common.MessageType.Error, $"消息发送失败：\n {response.Msg}");
                return;
            }
            ChatManager.Instance.HandleNewChat(response.Message);
        }
        private void OnReceiveConversationList(ISession session, UserGetConversationListResponse response)
        {
            if (response == null) return;
            foreach(var conversation in response.Conversations)
            {
                ChatManager.Instance.HandleNewConversation(conversation);
            }
        }

        private void OnChatNotify(ISession session, ChatMessageNotify notify)
        {
            if(notify == null) { return;}
            ChatManager.Instance.HandleNewChat(notify.Message);
        }

        private void OnReceiveConversationHistory(ISession session, UserGetConversationHistoryResponse response)
        {
            if(response == null) { return; }

            ChatManager.Instance.HandlePrivateHistory(response);
            if (!response.Success)
            {
                MessageBox.Show(UI.Common.MessageType.Error, response.Msg);
                return;
            }
        }
    }
}
