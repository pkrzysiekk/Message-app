using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Message_Backend.Migrations
{
    /// <inheritdoc />
    public partial class PlanFixes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Hand-ordered so existing data survives: new columns are added and filled
            // before the old ones are dropped.

            // --- Message content moves from the separate MessageContent table into Message.Content.
            // (The old FK pointed the wrong way, so deleting a message left its content behind.)
            migrationBuilder.AddColumn<byte[]>(
                name: "Content",
                table: "Message",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0]);
            migrationBuilder.Sql("""
                UPDATE "Message" m SET "Content" = c."Data"
                FROM "MessageContent" c WHERE c."Id" = m."MessageContentId";
                """);
            migrationBuilder.DropForeignKey(name: "FK_Message_MessageContent_MessageContentId", table: "Message");
            migrationBuilder.DropIndex(name: "IX_Message_MessageContentId", table: "Message");
            migrationBuilder.DropColumn(name: "MessageContentId", table: "Message");
            migrationBuilder.DropTable(name: "MessageContent");

            // --- Messages survive account deletion: SenderId becomes nullable with SET NULL.
            migrationBuilder.DropForeignKey(name: "FK_Message_User_SenderId", table: "Message");
            migrationBuilder.AlterColumn<int>(
                name: "SenderId",
                table: "Message",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");
            migrationBuilder.AddForeignKey(
                name: "FK_Message_User_SenderId",
                table: "Message",
                column: "SenderId",
                principalTable: "User",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.Sql("""UPDATE "Message" SET "Type" = left("Type", 50) WHERE length("Type") > 50;""");
            migrationBuilder.AlterColumn<string>(
                name: "Type",
                table: "Message",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            // Keyset paging reads (ChatId, Id).
            migrationBuilder.DropIndex(name: "IX_Message_ChatId", table: "Message");
            migrationBuilder.CreateIndex(
                name: "IX_Message_ChatId_Id",
                table: "Message",
                columns: new[] { "ChatId", "Id" });

            // --- UserChats: drop the never-filled shadow column MessageId and make LastMessageId
            // a real bigint FK to Message.
            migrationBuilder.DropForeignKey(name: "FK_UserChats_Message_MessageId", table: "UserChats");
            migrationBuilder.DropIndex(name: "IX_UserChats_MessageId", table: "UserChats");
            migrationBuilder.DropColumn(name: "MessageId", table: "UserChats");
            migrationBuilder.AlterColumn<long>(
                name: "LastMessageId",
                table: "UserChats",
                type: "bigint",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);
            migrationBuilder.Sql("""
                UPDATE "UserChats" uc SET "LastMessageId" = NULL
                WHERE uc."LastMessageId" IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM "Message" m WHERE m."Id" = uc."LastMessageId" AND m."ChatId" = uc."ChatId");
                """);
            migrationBuilder.CreateIndex(
                name: "IX_UserChats_LastMessageId",
                table: "UserChats",
                column: "LastMessageId");
            migrationBuilder.AddForeignKey(
                name: "FK_UserChats_Message_LastMessageId",
                table: "UserChats",
                column: "LastMessageId",
                principalTable: "Message",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // --- User.AvatarId (unused) becomes AvatarVersion (cache busting for avatar URLs).
            migrationBuilder.AddColumn<int>(
                name: "AvatarVersion",
                table: "User",
                type: "integer",
                nullable: true);
            migrationBuilder.Sql("""
                UPDATE "User" u SET "AvatarVersion" = 1
                WHERE EXISTS (SELECT 1 FROM "UserAvatar" a WHERE a."UserId" = u."Id");
                """);
            migrationBuilder.DropColumn(name: "AvatarId", table: "User");

            // --- Name length limits.
            migrationBuilder.Sql("""UPDATE "Group" SET "Name" = left("Name", 50) WHERE length("Name") > 50;""");
            migrationBuilder.Sql("""UPDATE "Chat" SET "Name" = left("Name", 50) WHERE length("Name") > 50;""");
            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Group",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");
            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Chat",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            // --- Groups created before the fix got CreatedAt from the client (= -infinity / year 1).
            migrationBuilder.Sql("""
                UPDATE "Group" SET "CreatedAt" = now()
                WHERE "CreatedAt" = '-infinity' OR "CreatedAt" < '2000-01-01';
                """);

            // --- One relation per pair of users (in either direction): remove duplicates, then enforce it.
            migrationBuilder.Sql("""
                DELETE FROM "Friends" f USING "Friends" g
                WHERE LEAST(f."UserId", f."FriendId") = LEAST(g."UserId", g."FriendId")
                  AND GREATEST(f."UserId", f."FriendId") = GREATEST(g."UserId", g."FriendId")
                  AND f."Id" > g."Id";
                CREATE UNIQUE INDEX "IX_Friends_Pair" ON "Friends" (LEAST("UserId", "FriendId"), GREATEST("UserId", "FriendId"));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Note: rolling back loses message contents (the old MessageContent table is recreated empty).
            migrationBuilder.Sql("""DROP INDEX IF EXISTS "IX_Friends_Pair";""");
            migrationBuilder.DropForeignKey(
                name: "FK_Message_User_SenderId",
                table: "Message");

            migrationBuilder.DropForeignKey(
                name: "FK_UserChats_Message_LastMessageId",
                table: "UserChats");

            migrationBuilder.DropIndex(
                name: "IX_UserChats_LastMessageId",
                table: "UserChats");

            migrationBuilder.DropIndex(
                name: "IX_Message_ChatId_Id",
                table: "Message");

            migrationBuilder.DropColumn(
                name: "AvatarVersion",
                table: "User");

            migrationBuilder.DropColumn(
                name: "Content",
                table: "Message");

            migrationBuilder.AlterColumn<int>(
                name: "LastMessageId",
                table: "UserChats",
                type: "integer",
                nullable: true,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true);

            migrationBuilder.AddColumn<long>(
                name: "MessageId",
                table: "UserChats",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AvatarId",
                table: "User",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AlterColumn<string>(
                name: "Type",
                table: "Message",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<int>(
                name: "SenderId",
                table: "Message",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AddColumn<long>(
                name: "MessageContentId",
                table: "Message",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Group",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Chat",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50);

            migrationBuilder.CreateTable(
                name: "MessageContent",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Data = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MessageContent", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserChats_MessageId",
                table: "UserChats",
                column: "MessageId");

            migrationBuilder.CreateIndex(
                name: "IX_Message_ChatId",
                table: "Message",
                column: "ChatId");

            migrationBuilder.CreateIndex(
                name: "IX_Message_MessageContentId",
                table: "Message",
                column: "MessageContentId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Message_MessageContent_MessageContentId",
                table: "Message",
                column: "MessageContentId",
                principalTable: "MessageContent",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Message_User_SenderId",
                table: "Message",
                column: "SenderId",
                principalTable: "User",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_UserChats_Message_MessageId",
                table: "UserChats",
                column: "MessageId",
                principalTable: "Message",
                principalColumn: "Id");
        }
    }
}
