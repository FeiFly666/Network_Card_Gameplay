using Common;
using Common.Model;
using Common.Network;
using GameServer.DataBase.Entity;
using GameServer.DataBase.Service;
using GameServer.Network;
using NetMessage;
using System;
using System.Collections.Generic;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace GameServer.Manager
{
    public class ChatManager : Singleton<ChatManager>
    {
        private PrivateConversationService privateConversationService;
        private Dictionary<string, Room> m_RoomChanels = new Dictionary<string, Room>();
        private Dictionary<string, DateTime> m_clientChatTime = new Dictionary<string, DateTime>();
        private int m_nextRoomChatID = 1;
        public void Init()
        {
            privateConversationService = new PrivateConversationService();
            m_nextRoomChatID = 1;

            MessageDispatcher.Instance.Subscribe<UserGetConversationListRequest>(OnUserGetPrivateConversationList);
            MessageDispatcher.Instance.Subscribe<UserChatSendRequest>(OnUserSendChat);
            MessageDispatcher.Instance.Subscribe<UserGetConversationHistoryRequest>(OnUserGetPrivateConverstaionHistory);
            MessageDispatcher.Instance.Subscribe<UserMarkPrivateMessageReadRequest>(OnUserMarkPrivateMessageRead);
        }

        public string GetNewRoomChatID(Room room)
        {
            string newRoomID = (m_nextRoomChatID++).ToString();
            m_RoomChanels.Add(newRoomID, room);
            return newRoomID;
        }
        public void RemoveRoomChannel(Room room)
        {
            if(m_RoomChanels.ContainsKey(room.RoomChatID))
            {
                m_RoomChanels.Remove(room.RoomChatID);
            }
        }
        private async void OnUserGetPrivateConverstaionHistory(ISession session, UserGetConversationHistoryRequest request)
        {
            if (session == null) return;

            ClientSession client = (ClientSession)session;
            if (client.player == null) return;

            Message message = new Message();
            message.Response = new ResponseMessage();
            UserGetConversationHistoryResponse response = new UserGetConversationHistoryResponse();

            string userID = client.player.id;
            string targetID = request.targetID;
            long beforeSequenceID = request.beforeSequenceID;

            response.targetID = targetID;
            response.clientMessageID = request.clientMessageID;
            try
            {

                var result = await privateConversationService.GetMessageAsync(userID, targetID, beforeSequenceID > 0 ? beforeSequenceID : null);

                if (!result.success || result.messages == null)
                {
                    response.Success = false;
                    response.Msg = result.msg;
                }
                else
                {
                    response.Success = true;
                    response.conversationID = result.conversationID;
                    response.hasMore = result.hasMore;

                    foreach (var info in result.messages)
                    {
                        var msg = info.Message;
                        var data = new ChatMessageData
                        {
                            conversationID = msg.ConversationID,
                            messageID = msg.MessageID.ToString(),
                            Channel = ChatChannel.ChatChannelPrivate,
                            fromID = msg.SenderUserID,
                            fromNickName = info.SenderNickname,
                            fromMainCharacterID = info.SenderMainCharacterID,

                            toID = msg.SenderUserID == userID ? targetID : userID,

                            Content = msg.Content,
                            sequenceID = msg.SequenceID,
                            serverTime = new DateTimeOffset(DateTime.SpecifyKind(msg.SentAtUtc, DateTimeKind.Utc)).ToUnixTimeMilliseconds()
                        };
                        response.Histories.Add(data);
                    }
                }
                if (client.IsClosed || !client.isOnline || client.player?.id != userID)
                {
                    return;
                }

                if (!OnlinePlayerManager.Instance.TryGetClientSession(userID, out var currentSession) || currentSession != client)
                {
                    return;
                }

                message.Response.conversationHistory = response;
                session.Send(message);
            }
            catch(Exception ex)
            {
                Console.WriteLine($"获取私聊历史消息异常：{ex}");

                if (client.IsClosed || !client.isOnline ||
                    client.player?.id != userID ||
                    !OnlinePlayerManager.Instance.TryGetClientSession(
                        userID, out var currentSession) ||
                    currentSession != client)
                {
                    return;
                }

                try
                {
                    client.Send(new Message
                    {
                        Response = new ResponseMessage
                        {
                            conversationHistory =
                                new UserGetConversationHistoryResponse
                                {
                                    Success = false,
                                    Msg = "获取历史消息失败，请稍后重试",
                                    targetID = targetID,
                                    clientMessageID = request.clientMessageID
                                }
                        }
                    });
                }
                catch (Exception sendException)
                {
                    Console.WriteLine($"历史消息失败回包异常：{sendException}");
                }
            }
        }
        private async void OnUserMarkPrivateMessageRead(ISession session, UserMarkPrivateMessageReadRequest request)
        {
            if (session == null) return;

            ClientSession client = (ClientSession)session;
            if (client.player == null) return;
            if (client.IsClosed || !client.isOnline) return;

            string userID = client.player.id;
            string targetID = request.targetID;
            long readSequenceID = request.readSequenceID;
            if (string.IsNullOrWhiteSpace(targetID) || userID == targetID || readSequenceID <= 0)
            {
                return;
            }

            if (!OnlinePlayerManager.Instance.TryGetClientSession( userID, out var currentSession) || currentSession != client)
            {
                return;
            }

            try
            {
                var result = await privateConversationService.MarkReadAsync(userID, targetID, readSequenceID);
                if (!result.success)
                {
                    Console.WriteLine($"私信已读更新失败：{result.message}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"私信已读更新异常：{ex}");
            }

        }
        private async void OnUserGetPrivateConversationList(ISession session, UserGetConversationListRequest request)
        {
            if (session == null) return;

            ClientSession client = (ClientSession)session;
            if (client.player == null) return;

            Message message = new Message();
            message.Response = new ResponseMessage();

            UserGetConversationListResponse response = new UserGetConversationListResponse();
            var result = await privateConversationService.GetConversationsAsync(client.player.id);

            if(!result.success || result.conversations == null)
            {
                response.Success = false;
                response.Msg = result.message;
            }
            else
            {
                response.Success = true;
                foreach(var conversation in result.conversations)
                {
                    PrivateConversationData data = new PrivateConversationData();
                    data.conversationID = conversation.ConversationID;
                    data.targetID = conversation.UserAID == client.player.id ? conversation.UserBID : conversation.UserAID;
                    data.targetNickName = conversation.NickName;
                    data.targetMainCharacterID = conversation.MainCharacterID;
                    data.lastMessageContent = conversation.lastMessageContent;

                    long unixTimeMilliseconds = new DateTimeOffset(DateTime.SpecifyKind(conversation.lastMessageTime,DateTimeKind.Utc)).ToUnixTimeMilliseconds();
                    data.lastMessageTime = unixTimeMilliseconds;
                    data.unreadMessageNum = conversation.unReadMessageNum;

                    response.Conversations.Add(data);
                }
            }
            message.Response.Conversations = response;
            session.Send(message);
        }
        private void SendChatResponse(ClientSession client, string clientMessageID, ChatResult result, string msg, ChatMessageData? data = null)
        {
            var message = new Message
            {
                Response = new ResponseMessage
                {
                    chatSend = new UserChatSendResponse
                    {
                        clientMessageID = clientMessageID,
                        Result = result,
                        Msg = msg,
                        Message = data
                    }
                }
            };
            client.Send(message);
        }
        private async void OnUserSendChat(ISession session, UserChatSendRequest request)
        {
            if (session == null) return;
            ClientSession client = (ClientSession)session;
            if (client.player == null) return;

            if(m_clientChatTime.TryGetValue(client.player.id, out var lastTime))
            {
                if(DateTime.UtcNow < lastTime.AddSeconds(2))
                {
                    SendChatResponse(client, request.clientMessageID, ChatResult.ChatResultTooFast, "发送过快，请稍后再试");
                    return;
                }
            }

            ChatChannel targetChannel = request.Channel;
            m_clientChatTime[client.player.id] = DateTime.UtcNow;
            try
            {
                switch (targetChannel)
                {
                    case ChatChannel.ChatChannelGlobal:
                        SendGlobalChat(client, request);
                        break;
                    case ChatChannel.ChatChannelRoom:
                        SendRoomChat(client, request);
                        break;
                    case ChatChannel.ChatChannelPrivate:
                        await SendPrivateChatAsync(client, request);
                        break;
                    default:
                        SendChatResponse(client, request.clientMessageID, ChatResult.ChatResultInvaild, "所传聊天频道无效");
                        break;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"聊天处理异常：{ex}");
            }

        }
        private bool ChatBaseCheck(ClientSession sender, UserChatSendRequest request)
        {
            if (sender.IsClosed || !sender.isOnline || sender.player == null)
            {
                return false;
            }

            if (!OnlinePlayerManager.Instance.TryGetClientSession(sender.player.id, out var currentSession) || currentSession != sender)
            {
                SendChatResponse(sender, request.clientMessageID, ChatResult.ChatResultForbidden, "登录状态已失效");
                return false;
            }

            if (!Guid.TryParse(request.clientMessageID, out var clientMessageID) || clientMessageID == Guid.Empty)
            {
                SendChatResponse(sender, request.clientMessageID, ChatResult.ChatResultInvaild, "发送标识无效");
                return false;
            }

            string content = request.Content?.Trim() ?? string.Empty;
            if (content.Length == 0 || content.Length > 1024)
            {
                SendChatResponse(sender, request.clientMessageID, ChatResult.ChatResultInvaild, "消息长度不合法");
                return false;
            }
            return true;
        }
        private void SendGlobalChat(ClientSession sender, UserChatSendRequest request)
        {
            if(!ChatBaseCheck(sender, request)) { return; }
            string content = request.Content?.Trim() ?? string.Empty;

            var data = new ChatMessageData
            {
                messageID = Guid.NewGuid().ToString(),
                Channel = ChatChannel.ChatChannelGlobal,
                fromID = sender.player.id,
                fromNickName = sender.player.nickname,
                fromMainCharacterID = sender.player.mainCharcterID,
                Content = content,
                serverTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };
            SendChatResponse(sender, request.clientMessageID, ChatResult.ChatResultOk, "", data);

            var notify = new Message
            {
                Response = new ResponseMessage
                {
                    chatNotify = new ChatMessageNotify
                    {
                        Message = data
                    }
                }
            };
            foreach(var target in OnlinePlayerManager.Instance.GetOnlineClientSessions())
            {
                if (target == sender || target.IsClosed || !target.isOnline || target.player == null) continue;

                if (!OnlinePlayerManager.Instance.TryGetClientSession(target.player.id, out var currentTarget) || target != currentTarget) continue;

                target.Send(notify);
            }
        }
        private void SendRoomChat(ClientSession sender, UserChatSendRequest request)
        {
            if (!ChatBaseCheck(sender, request)) { return; }
            string content = request.Content?.Trim() ?? string.Empty;

            if(string.IsNullOrWhiteSpace(request.roomChatID) || !m_RoomChanels.TryGetValue(request.roomChatID, out var room))
            {
                SendChatResponse(sender, request.clientMessageID, ChatResult.ChatResultNotInRoom, "指定房间不存在");
                return;
            }
            var playerIDs = room.GetPlayerID();
            if(!playerIDs.Contains(sender.player.id))
            {
                SendChatResponse(sender, request.clientMessageID, ChatResult.ChatResultNotInRoom, "您不在该房间中");
                return;
            }

            var data = new ChatMessageData
            {
                messageID = Guid.NewGuid().ToString(),
                Channel = ChatChannel.ChatChannelRoom,
                fromID = sender.player.id,
                fromNickName = sender.player.nickname,
                roomChatID = request.roomChatID,
                fromMainCharacterID = sender.player.mainCharcterID,
                Content = content,
                serverTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };

            room.AddRoomMessage(data);
            SendChatResponse(sender, request.clientMessageID, ChatResult.ChatResultOk, "", data);

            var notify = new Message
            {
                Response = new ResponseMessage
                {
                    chatNotify = new ChatMessageNotify
                    {
                        Message = data
                    }
                }
            };
            foreach(var playerID in playerIDs)
            {
                if(playerID == sender.player.id) { continue; }
                if(!OnlinePlayerManager.Instance.TryGetClientSession(playerID, out var target)) { continue; }
                
                if(target.IsClosed || !target.isOnline || target.player == null || target.player.id != playerID) { continue; }
                target.Send(notify);
            }
        }
        private async Task SendPrivateChatAsync(ClientSession sender, UserChatSendRequest request)
        {
            if(!ChatBaseCheck(sender, request)) return;

            string senderID = sender.player.id;
            string senderNickname = sender.player.nickname ?? string.Empty;
            string senderMainCharacterID = sender.player.mainCharcterID;
            string targetID = request.targetID?.Trim() ?? string.Empty;
            string requestID = request.clientMessageID;
            string content = request.Content?.Trim() ?? string.Empty;
            Guid clientMessageID = Guid.Parse(requestID);

            if(string.IsNullOrWhiteSpace(targetID) || targetID == senderID)
            {
                SendChatResponse(sender, request.clientMessageID, ChatResult.ChatResultInvaild, "目标无效");
                return;
            }
            (bool success, string? msg, PrivateMessageEntity? message, bool firstEnter) result;
            ChatResult failureResult = ChatResult.ChatResultInvaild;

            try
            {
                result = await privateConversationService.SaveMessageAsync(senderID, targetID, clientMessageID, content);
            }
            catch(Exception ex)
            {
                Console.WriteLine($"私聊保存异常：{ex}");

                result = (false, "私信发送失败，请稍后重试", null, false);
                failureResult = ChatResult.ChatChannelError;
            }

            bool canReply = !sender.IsClosed && sender.isOnline && sender.player?.id == senderID;
            canReply = canReply && OnlinePlayerManager.Instance.TryGetClientSession(senderID, out var session) && sender == session;

            if(!result.success || result.message == null)
            {
                if (canReply)
                    SendChatResponse(sender, request.clientMessageID, failureResult, result.msg ?? "私信发送失败");
                return;
            }

            var savedMessage = result.message;
            var data = new ChatMessageData
            {
                conversationID = savedMessage.ConversationID,
                messageID = savedMessage.MessageID.ToString(),
                Channel = ChatChannel.ChatChannelPrivate,
                fromID = savedMessage.SenderUserID,
                fromNickName = senderNickname,
                fromMainCharacterID = senderMainCharacterID,
                toID = targetID,
                Content = savedMessage.Content,
                sequenceID = savedMessage.SequenceID,
                serverTime = new DateTimeOffset(DateTime.SpecifyKind(savedMessage.SentAtUtc, DateTimeKind.Utc)).ToUnixTimeMilliseconds()
            };
            if (canReply)
                SendChatResponse(sender, request.clientMessageID, ChatResult.ChatResultOk, "", data);
            if (!result.firstEnter) return;

            if (!OnlinePlayerManager.Instance.TryGetClientSession( targetID, out var target))
            {
                return;
            }
            if (target.IsClosed || !target.isOnline || target.player == null || target.player.id != targetID) return;

            var notify = new Message
            {
                Response = new ResponseMessage
                {
                    chatNotify = new ChatMessageNotify
                    {
                        Message = data
                    }
                }
            };
            target.Send(notify);
        }

    }
}
