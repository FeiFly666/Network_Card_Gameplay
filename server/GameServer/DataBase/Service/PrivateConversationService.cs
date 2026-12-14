using GameServer.DataBase.Entity;
using GameServer.Manager;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Storage;
using GameServer.Utils;
using System.Reflection.Metadata;
using System.Data.Common;
using Common.Model;
using NetMessage;

namespace GameServer.DataBase.Service
{
    public class PrivateMessageInfo
    {
        public PrivateMessageEntity Message { get; set; } = null!;
        public string SenderNickname { get; set; } = string.Empty;
        public string SenderMainCharacterID { get; set; } = string.Empty;
    }

    public class PrivateConversationService
    {
        private readonly DbContextOptions<GameDbContext> options;
        private DateTime lastDeleteTIme = DateTime.MinValue;

        public PrivateConversationService()
        {
            options = new DbContextOptionsBuilder<GameDbContext>().UseSqlServer(DataManager.Instance.DbConnectionString).Options;
        }

        private async Task<(bool success, string? msg, PrivateConversationEntity? conversation)> GetOrCreateConvarsationAsync(string UserAID, string UserBID)
        {
            if(UserAID == null || UserBID == null)
            {
                return (false, "发送ID存在空值", null);
            }

            if(UserAID.Equals(UserBID))
            {
                return (false, "不可与自己私信", null);
            }

            await using var db = new GameDbContext(options);

            var ids = CommonUtil.GetVaildID(UserAID, UserBID);

            string userAID = ids.idA;
            string userBID = ids.idB;

            UserEntity? userA = await db.Users.FirstOrDefaultAsync(u => u.UserID == userAID);
            UserEntity? userB = await db.Users.FirstOrDefaultAsync(u => u.UserID == userBID);

            if(userA == null || userB == null)
            {
                return (false, "部分用户不存在", null);
            }

            var conversation = await db.PrivateConversations.FirstOrDefaultAsync(c => c.UserAID == userAID && c.UserBID == userBID);

            if(conversation != null)
            {
                return (true, null, conversation);
            }
            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync();

                var newConversation = new PrivateConversationEntity();
                newConversation.UserAID = userAID;
                newConversation.UserBID = userBID;
                newConversation.CreatedAtUtc = DateTime.UtcNow;

                db.PrivateConversations.Add(newConversation);
                await db.SaveChangesAsync();

                var userAState = new PrivateConversationStateEntity();
                userAState.ConversationID = newConversation.ConversationID;
                userAState.UserID = userAID;

                var userBState = new PrivateConversationStateEntity();
                userBState.ConversationID = newConversation.ConversationID;
                userBState.UserID = userBID;

                db.PrivateConversationStates.Add(userAState);
                db.PrivateConversationStates.Add(userBState);
                await db.SaveChangesAsync();
                await transaction.CommitAsync();

                return (true, null, newConversation);
            }
            catch (DbUpdateException ex) when(ex.InnerException is SqlException sqlEx
            && (sqlEx.Number == 2601 || sqlEx.Number == 2627))
            {
                await using var retryDb = new GameDbContext(options);

                var existingConversation = await retryDb.PrivateConversations .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.UserAID == userAID && x.UserBID == userBID);

                if (existingConversation == null)
                {
                    throw;
                }

                return (true, null, existingConversation);
            }
        }

        public async Task<(bool success, string? msg, PrivateMessageEntity? message, bool firstEnter)> SaveMessageAsync(string senderID, string targetID, Guid clientMessageID, string content)
        {
            if (senderID == null || targetID == null)
            {
                return (false, "发送ID存在空值", null, false);
            }

            if (senderID.Equals(targetID))
            {
                return (false, "不可与自己私信", null, false);
            }

            if (clientMessageID == Guid.Empty)
            {
                return (false, "发送标识不能为空", null, false);
            }

            if (!CheckContentVaild(content))
            {
                return (false, "内容不合法", null, false);
            }

            await using var db = new GameDbContext(options);

            var ids = CommonUtil.GetVaildID(senderID, targetID);

            bool isFriend = await db.FriendShips.AnyAsync(friend => friend.UserAID == ids.idA && friend.UserBID == ids.idB &&
                          friend.Status == FriendStatus.FriendStatusAccepted);

            if (!isFriend)
            {
                return (false, "你们还不是好友，无法发送私信", null, false);
            }

            var tryGetConversation = await GetOrCreateConvarsationAsync(senderID, targetID);
            if(tryGetConversation.success == false || tryGetConversation.conversation == null)
            {
                return (false, $"未得到会话 [{tryGetConversation.msg}]", null, false);
            }

            var originMessage = await db.PrivateMessages.FirstOrDefaultAsync(m => m.SenderUserID == senderID && m.ClientMessageID == clientMessageID);
            if (originMessage != null)
            {
                if (originMessage.ConversationID != tryGetConversation.conversation.ConversationID || originMessage.Content != content)
                {
                    return (false, "同一发送标识不能用于不同目标或内容", null, false);
                }

                return (true, null, originMessage, false);
            }
            PrivateMessageEntity? newMessage = null;
            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync();
                //会话更新SequenceID
                long conversationID = tryGetConversation.conversation.ConversationID;

                await using var command = db.Database.GetDbConnection().CreateCommand();
                command.Transaction = transaction.GetDbTransaction();

                command.CommandText = @"
                    UPDATE PrivateConversations
                    SET LastSequenceID = LastSequenceID + 1
                    OUTPUT INSERTED.LastSequenceID
                    WHERE ConversationID = @conversationID;";

                var param = command.CreateParameter();
                param.ParameterName = "@conversationID";
                param.DbType = System.Data.DbType.Int64;
                param.Value = conversationID;

                command.Parameters.Add(param);

                object? result = await command.ExecuteScalarAsync();
                if (result == null || result == DBNull.Value)
                {
                    return (false, "会话不存在", null, false);
                }
                long sequenceID = (long)result;

                newMessage = new PrivateMessageEntity
                {
                    ConversationID = conversationID,
                    SenderUserID = senderID,
                    SequenceID = sequenceID,
                    ClientMessageID = clientMessageID,
                    Content = content,
                    SentAtUtc = DateTime.UtcNow
                };

                db.PrivateMessages.Add(newMessage);
                await db.SaveChangesAsync();

                await transaction.CommitAsync();
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException sqlEx
            && (sqlEx.Number == 2601 || sqlEx.Number == 2627))
            {
                await using var retryDb = new GameDbContext(options);

                var existingMessage = await retryDb.PrivateMessages.AsNoTracking()
                    .FirstOrDefaultAsync(m => m.ClientMessageID == clientMessageID && m.SenderUserID == senderID);

                if (existingMessage == null)
                {
                    throw;
                }

                return (true, null, existingMessage, false);
            }
            return (true, null, newMessage, true);
        }
        private bool CheckContentVaild(string content)
        {
            bool isVaild = true;
            if (string.IsNullOrWhiteSpace(content) || content.Length > 1024) isVaild = false;
            return isVaild; 
        }

        public async Task<(bool success, string? msg, long conversationID, List<PrivateMessageInfo>? messages, bool hasMore)> GetMessageAsync(string userID, string targetID, long? beforeSequenceID = null)
        {
            await DeleteExpiredMessages();
            await using var db = new GameDbContext(options);

            var tryGetConversation = await GetOrCreateConvarsationAsync(userID, targetID);
            if(!tryGetConversation.success || tryGetConversation.conversation == null)
            {
                return (false, $"会话获取失败 [{tryGetConversation.msg}]", 0, null, false);
            }

            long conversationID = tryGetConversation.conversation.ConversationID;
            DateTime cutoff = DateTime.UtcNow.AddMonths(-6);

            var query = db.PrivateMessages.AsNoTracking().Where(m =>m.ConversationID == conversationID && m.SentAtUtc >= cutoff);
            if (beforeSequenceID.HasValue)
            {
                query = query.Where(m => m.SequenceID < beforeSequenceID.Value);
            }

            var messages = await query.Join(
                db.Users.AsNoTracking(),
                message => message.SenderUserID,
                user => user.UserID,
                (message, user) => new PrivateMessageInfo
                {
                    Message = message,
                    SenderNickname = user.Nickname,
                    SenderMainCharacterID = user.MainCharacterDataID
                }).OrderByDescending(info => info.Message.SequenceID).Take(11).ToListAsync();
            bool hasMore = messages.Count > 10;

            if (hasMore)
            {
                messages.RemoveAt(10);
            }
            messages.Reverse();
            return (true, null, conversationID ,messages, hasMore);
        }
        private async Task DeleteExpiredMessages()
        {
            if(lastDeleteTIme > DateTime.Now.AddDays(-1))
            {
                return;
            }
            await using var db = new GameDbContext(options);
            DateTime cutoff = DateTime.UtcNow.AddMonths(-6);

            await db.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM PrivateMessages WHERE SentAtUtc < {cutoff}");

            lastDeleteTIme = DateTime.Now;
        }
        public async Task<(bool success, string? message)> MarkReadAsync(string userID, string targetID, long readSequenceID)
        {
            await using var db = new GameDbContext(options);

            var tryGetConversation = await GetOrCreateConvarsationAsync(userID, targetID);
            if (!tryGetConversation.success || tryGetConversation.conversation == null)
            {
                return (false, $"会话获取失败 [{tryGetConversation.msg}]");
            }

            long conversationID = tryGetConversation.conversation.ConversationID;
            long sequenceID = tryGetConversation.conversation.LastSequenceID;

            if(readSequenceID < 0 || readSequenceID > sequenceID)
            {
                return (false, $"所传序号无效");
            }

           PrivateConversationStateEntity? userState = await db.PrivateConversationStates
                .FirstOrDefaultAsync(s => s.ConversationID == conversationID && s.UserID == userID);
            if (userState == null)
            {
                return (false, $"未找到用户在该会话下的状态");
            }
            await db.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE PrivateConversationStates
                SET LastReadSequenceID = {readSequenceID}
                WHERE ConversationID = {conversationID}
                AND UserID = {userID}
                AND (
                    LastReadSequenceID IS NULL
                    OR LastReadSequenceID < {readSequenceID}
                )");

            return (true, null);
        }
        public async Task<(bool success, string? message, List<PrivateConversationInfo>? conversations)> GetConversationsAsync(string userID)
        {
            await using var db = new GameDbContext(options);

            UserEntity? user = await db.Users.FirstOrDefaultAsync(u => u.UserID == userID);
            if(user == null)
            {
                return (false, "无效用户", null);
            }

            var query =  db.PrivateConversations.AsNoTracking().Where(c => c.UserAID == userID || c.UserBID == userID);
            var conversations = await query.ToListAsync();
            var conversationInfos = new List<PrivateConversationInfo>();

            DateTime cutoff = DateTime.UtcNow.AddMonths(-6);

            foreach (var conversation in conversations)
            {
                PrivateConversationInfo newInfo = new PrivateConversationInfo();
                newInfo.ConversationID = conversation.ConversationID;
                newInfo.UserAID = conversation.UserAID;
                newInfo.UserBID = conversation.UserBID;

                string targetID = conversation.UserAID == userID ? conversation.UserBID : conversation.UserAID;

                UserEntity? targetUser = await db.Users.FirstOrDefaultAsync(u => u.UserID == targetID);
                if (targetUser == null) continue;

                PrivateMessageEntity? lastMessage = await db.PrivateMessages.AsNoTracking().Where(m =>
                    m.ConversationID == conversation.ConversationID &&
                    m.SentAtUtc >= cutoff)
                    .OrderByDescending(m => m.SequenceID)
                    .FirstOrDefaultAsync();

                PrivateConversationStateEntity? userEntity = await db.PrivateConversationStates.FirstOrDefaultAsync(s =>
                    s.ConversationID == conversation.ConversationID &&
                    s.UserID == userID);

                if(lastMessage == null) continue;
                if (userEntity == null) continue;

                long readSequenceID = userEntity.LastReadSequenceID ?? 0;

                newInfo.NickName = targetUser.Nickname;
                newInfo.MainCharacterID = targetUser.MainCharacterDataID;
                newInfo.lastMessageContent = lastMessage.Content;
                newInfo.lastMessageTime = lastMessage.SentAtUtc;
                newInfo.unReadMessageNum = await db.PrivateMessages.CountAsync(m =>
                    m.ConversationID == conversation.ConversationID &&
                    m.SenderUserID != userID &&
                    m.SequenceID > readSequenceID &&
                    m.SentAtUtc >= cutoff);

                conversationInfos.Add(newInfo);
            }

            conversationInfos.Sort((a, b) =>
            {
                DateTime aTime = a.lastMessageTime;
                DateTime bTime = b.lastMessageTime;

                return bTime.CompareTo(aTime);

            });

            return (true, null, conversationInfos);
        }
    }
}
