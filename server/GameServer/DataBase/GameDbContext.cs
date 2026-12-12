using GameServer.DataBase.Entity;
using GameServer.DataBase.Service;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GameServer.DataBase
{
    public class GameDbContext : DbContext
    {
        public DbSet<UserEntity> Users => Set<UserEntity>();
        public DbSet<FriendShipEntity> FriendShips => Set<FriendShipEntity>();
        public DbSet<UserSpecialEffectEntity> SpecialEffects => Set<UserSpecialEffectEntity>();
        public DbSet<PrivateConversationEntity> PrivateConversations => Set<PrivateConversationEntity>();
        public DbSet<PrivateMessageEntity> PrivateMessages => Set<PrivateMessageEntity>();
        public DbSet<PrivateConversationStateEntity> PrivateConversationStates => Set<PrivateConversationStateEntity>();

        public GameDbContext(DbContextOptions<GameDbContext> options) : base(options) { }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<UserEntity>(entity =>
            {
                entity.ToTable("Users");
                entity.HasKey(u => u.UserID);
                entity.Property(u=>u.UserID).IsRequired().HasMaxLength(64);
                entity.Property(u=>u.Nickname).IsRequired().HasMaxLength(32).IsUnicode(true);
                entity.Property(u => u.HasSetNickname).IsRequired().HasDefaultValue(false);
                entity.Property(u=>u.PasswordHash).IsRequired().HasMaxLength(128);
                entity.Property(u=>u.PasswordSalt).IsRequired().HasMaxLength(64);
                entity.Property(u=>u.MainCharacterDataID).IsRequired().HasMaxLength(64);
            });

            modelBuilder.Entity<FriendShipEntity>(entity =>
            {
                entity.ToTable("FriendShips");
                entity.HasKey(f => f.ID);
                entity.Property(f => f.UserAID).IsRequired().HasMaxLength(64);
                entity.Property(f => f.UserBID).IsRequired().HasMaxLength(64);
                entity.Property(f => f.RequiredByID).IsRequired().HasMaxLength(64);
                entity.Property(f => f.Status).IsRequired();
                entity.HasIndex(f => new { f.UserAID, f.UserBID }).IsUnique();
            });

            modelBuilder.Entity<UserSpecialEffectEntity>(entity =>
            {
                entity.ToTable("UserSpecialEffects");

                //一个玩家的一个被动只能有一条记录
                entity.HasKey(x => new
                {
                    x.UserID,
                    x.SpecialEffectDataID
                });
                entity.Property(x => x.UserID).IsRequired().HasMaxLength(64);
                entity.Property(x => x.SpecialEffectDataID).IsRequired().HasMaxLength(64);
                entity.Property(x => x.EquippedCharacterDataID).HasMaxLength(64).IsRequired(false);

                // 一个角色的一个槽位只能装备一个被动,未装备的记录不参与唯一性检查
                entity.HasIndex(x => new
                {
                    x.UserID,
                    x.EquippedCharacterDataID,
                    x.SlotIndex
                }).IsUnique() .HasFilter( "[EquippedCharacterDataID] IS NOT NULL " + "AND [SlotIndex] IS NOT NULL");

                // 未装备：角色和槽位都为空,已装备：角色和槽位都有值，槽位只能是 0、1
                entity.HasCheckConstraint(
                    "CK_UserSpecialEffects_Equipment",
                    "([EquippedCharacterDataID] IS NULL AND [SlotIndex] IS NULL) OR " +
                    "([EquippedCharacterDataID] IS NOT NULL " +
                    "AND [SlotIndex] IS NOT NULL " +
                    "AND [SlotIndex] IN (0, 1))");

                // 删除账号时一并删除其被动记录
                entity.HasOne<UserEntity>().WithMany().HasForeignKey(x => x.UserID).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<PrivateConversationEntity>(entity =>
            {
                entity.ToTable("PrivateConversations");
                entity.HasKey(x => x.ConversationID);
                entity.Property(x => x.ConversationID).UseIdentityColumn();
                entity.Property(x => x.UserAID).HasMaxLength(64).IsUnicode().IsRequired();
                entity.Property(x => x.UserBID).HasMaxLength(64).IsUnicode().IsRequired();
                entity.Property(x => x.LastSequenceID).HasDefaultValue(0L);
                entity.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

                //同一对玩家只存在一个会话
                entity.HasIndex(x => new
                {
                    x.UserAID,
                    x.UserBID
                }).IsUnique();
                entity.HasOne<UserEntity>().WithMany().HasForeignKey(x => x.UserAID).OnDelete(DeleteBehavior.NoAction);
                entity.HasOne<UserEntity>().WithMany().HasForeignKey(x => x.UserBID).OnDelete(DeleteBehavior.NoAction);

            });

            modelBuilder.Entity<PrivateMessageEntity>(entity =>
            {
                entity.ToTable("PrivateMessages");
                entity.HasKey(x => x.MessageID);
                entity.Property(x => x.MessageID).UseIdentityColumn();

                entity.HasAlternateKey(x => new
                {
                    x.ConversationID,
                    x.SequenceID
                });

                // 同一玩家的发送标识不能重复
                entity.HasIndex(x => new
                {
                    x.SenderUserID,
                    x.ClientMessageID
                }).IsUnique();

                entity.Property(x => x.SenderUserID).HasMaxLength(64).IsUnicode().IsRequired();
                entity.Property(x => x.ClientMessageID).IsRequired();
                entity.Property(x => x.Content).HasMaxLength(1024).IsUnicode().IsRequired();
                entity.Property(x => x.SentAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

                entity.HasCheckConstraint("CK_PrivateMessages_SequenceID", "[SequenceID] > 0");
                entity.HasCheckConstraint("CK_PrivateMessages_Content", "LEN([Content]) > 0");

                // 发送者必须存在对应会话的状态记录
                entity.HasOne<PrivateConversationStateEntity>().WithMany()
                    .HasForeignKey(x => new
                    {
                        x.ConversationID,
                        x.SenderUserID
                    })
                    .OnDelete(DeleteBehavior.NoAction);
            });

            modelBuilder.Entity<PrivateConversationStateEntity>(entity =>
            {
                entity.ToTable("PrivateConversationStates");
                entity.HasKey(x => new
                {
                    x.ConversationID,
                    x.UserID
                }) ;

                entity.Property(x => x.UserID).HasMaxLength(64).IsUnicode().IsRequired();
                entity.HasIndex(x => new
                {
                    x.UserID,
                    x.ConversationID
                });

                entity.HasOne<PrivateConversationEntity>().WithMany().HasForeignKey(x => x.ConversationID).OnDelete(DeleteBehavior.NoAction);
                entity.HasOne<UserEntity>().WithMany().HasForeignKey(x => x.UserID).OnDelete(DeleteBehavior.NoAction);

/*              entity.HasOne<PrivateMessageEntity>().WithMany()
                .HasForeignKey(x => new
                {
                    x.ConversationID,
                    x.LastReadSequenceID
                })
                .HasPrincipalKey(x => new
                {
                    x.ConversationID,
                    x.SequenceID
                })
                .OnDelete(DeleteBehavior.NoAction);
                */
            });
        }
    }
}
