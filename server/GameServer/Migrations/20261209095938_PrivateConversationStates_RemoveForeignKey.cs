using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameServer.Migrations
{
    public partial class PrivateConversationStates_RemoveForeignKey : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PrivateConversationStates_PrivateMessages_ConversationID_LastReadSequenceID",
                table: "PrivateConversationStates");

            migrationBuilder.DropIndex(
                name: "IX_PrivateConversationStates_ConversationID_LastReadSequenceID",
                table: "PrivateConversationStates");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_PrivateConversationStates_ConversationID_LastReadSequenceID",
                table: "PrivateConversationStates",
                columns: new[] { "ConversationID", "LastReadSequenceID" });

            migrationBuilder.AddForeignKey(
                name: "FK_PrivateConversationStates_PrivateMessages_ConversationID_LastReadSequenceID",
                table: "PrivateConversationStates",
                columns: new[] { "ConversationID", "LastReadSequenceID" },
                principalTable: "PrivateMessages",
                principalColumns: new[] { "ConversationID", "SequenceID" });
        }
    }
}
