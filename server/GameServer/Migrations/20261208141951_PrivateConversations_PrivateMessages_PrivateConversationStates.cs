using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameServer.Migrations
{
    public partial class PrivateConversations_PrivateMessages_PrivateConversationStates : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PrivateConversations",
                columns: table => new
                {
                    ConversationID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserAID = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    UserBID = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrivateConversations", x => x.ConversationID);
                    table.ForeignKey(
                        name: "FK_PrivateConversations_Users_UserAID",
                        column: x => x.UserAID,
                        principalTable: "Users",
                        principalColumn: "UserID");
                    table.ForeignKey(
                        name: "FK_PrivateConversations_Users_UserBID",
                        column: x => x.UserBID,
                        principalTable: "Users",
                        principalColumn: "UserID");
                });

            migrationBuilder.CreateTable(
                name: "PrivateConversationStates",
                columns: table => new
                {
                    ConversationID = table.Column<long>(type: "bigint", nullable: false),
                    UserID = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    LastReadSequenceID = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrivateConversationStates", x => new { x.ConversationID, x.UserID });
                    table.ForeignKey(
                        name: "FK_PrivateConversationStates_PrivateConversations_ConversationID",
                        column: x => x.ConversationID,
                        principalTable: "PrivateConversations",
                        principalColumn: "ConversationID");
                    table.ForeignKey(
                        name: "FK_PrivateConversationStates_Users_UserID",
                        column: x => x.UserID,
                        principalTable: "Users",
                        principalColumn: "UserID");
                });

            migrationBuilder.CreateTable(
                name: "PrivateMessages",
                columns: table => new
                {
                    MessageID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConversationID = table.Column<long>(type: "bigint", nullable: false),
                    SequenceID = table.Column<long>(type: "bigint", nullable: false),
                    SenderUserID = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ClientMessageID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Content = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: false),
                    SentAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrivateMessages", x => x.MessageID);
                    table.UniqueConstraint("AK_PrivateMessages_ConversationID_SequenceID", x => new { x.ConversationID, x.SequenceID });
                    table.CheckConstraint("CK_PrivateMessages_Content", "LEN([Content]) > 0");
                    table.CheckConstraint("CK_PrivateMessages_SequenceID", "[SequenceID] > 0");
                    table.ForeignKey(
                        name: "FK_PrivateMessages_PrivateConversationStates_ConversationID_SenderUserID",
                        columns: x => new { x.ConversationID, x.SenderUserID },
                        principalTable: "PrivateConversationStates",
                        principalColumns: new[] { "ConversationID", "UserID" });
                });

            migrationBuilder.CreateIndex(
                name: "IX_PrivateConversations_UserAID_UserBID",
                table: "PrivateConversations",
                columns: new[] { "UserAID", "UserBID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PrivateConversations_UserBID",
                table: "PrivateConversations",
                column: "UserBID");

            migrationBuilder.CreateIndex(
                name: "IX_PrivateConversationStates_ConversationID_LastReadSequenceID",
                table: "PrivateConversationStates",
                columns: new[] { "ConversationID", "LastReadSequenceID" });

            migrationBuilder.CreateIndex(
                name: "IX_PrivateConversationStates_UserID_ConversationID",
                table: "PrivateConversationStates",
                columns: new[] { "UserID", "ConversationID" });

            migrationBuilder.CreateIndex(
                name: "IX_PrivateMessages_ConversationID_SenderUserID",
                table: "PrivateMessages",
                columns: new[] { "ConversationID", "SenderUserID" });

            migrationBuilder.CreateIndex(
                name: "IX_PrivateMessages_SenderUserID_ClientMessageID",
                table: "PrivateMessages",
                columns: new[] { "SenderUserID", "ClientMessageID" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_PrivateConversationStates_PrivateMessages_ConversationID_LastReadSequenceID",
                table: "PrivateConversationStates",
                columns: new[] { "ConversationID", "LastReadSequenceID" },
                principalTable: "PrivateMessages",
                principalColumns: new[] { "ConversationID", "SequenceID" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PrivateConversationStates_PrivateConversations_ConversationID",
                table: "PrivateConversationStates");

            migrationBuilder.DropForeignKey(
                name: "FK_PrivateConversationStates_PrivateMessages_ConversationID_LastReadSequenceID",
                table: "PrivateConversationStates");

            migrationBuilder.DropTable(
                name: "PrivateConversations");

            migrationBuilder.DropTable(
                name: "PrivateMessages");

            migrationBuilder.DropTable(
                name: "PrivateConversationStates");
        }
    }
}
