using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lumivox.Server.Migrations
{
    public partial class InitialCreate : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            bool isPg = string.Equals(
                migrationBuilder.ActiveProvider,
                "Npgsql.EntityFrameworkCore.PostgreSQL",
                StringComparison.Ordinal);

            string tGuid = isPg ? "uuid" : "TEXT";
            string tText = isPg ? "text" : "TEXT";
            string tBool = isPg ? "boolean" : "INTEGER";
            string tInt  = isPg ? "integer" : "INTEGER";
            string tLong = isPg ? "bigint" : "INTEGER";
            string tDto  = isPg ? "timestamp with time zone" : "TEXT";

            migrationBuilder.CreateTable(
                name: "Servers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: tGuid, nullable: false),
                    Name = table.Column<string>(type: tText, nullable: false),
                    ShortGlyph = table.Column<string>(type: tText, nullable: false),
                    GradientStartHex = table.Column<string>(type: tText, nullable: false),
                    GradientEndHex = table.Column<string>(type: tText, nullable: false),
                    Description = table.Column<string>(type: tText, nullable: false),
                    IsDiscoverable = table.Column<bool>(type: tBool, nullable: false),
                    AiEnabled = table.Column<bool>(type: tBool, nullable: false),
                    OwnerId = table.Column<Guid>(type: tGuid, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: tDto, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Servers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: tGuid, nullable: false),
                    Username = table.Column<string>(type: tText, nullable: false),
                    Email = table.Column<string>(type: tText, nullable: false),
                    PasswordHash = table.Column<string>(type: tText, nullable: false),
                    DisplayName = table.Column<string>(type: tText, nullable: false),
                    AccentHex = table.Column<string>(type: tText, nullable: false),
                    StatusText = table.Column<string>(type: tText, nullable: false),
                    Presence = table.Column<int>(type: tInt, nullable: false),
                    AiOptIn = table.Column<bool>(type: tBool, nullable: false),
                    IsBot = table.Column<bool>(type: tBool, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: tDto, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AppIntegrations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: tGuid, nullable: false),
                    ServerId = table.Column<Guid>(type: tGuid, nullable: false),
                    Key = table.Column<string>(type: tText, nullable: false),
                    Name = table.Column<string>(type: tText, nullable: false),
                    Description = table.Column<string>(type: tText, nullable: false),
                    Glyph = table.Column<string>(type: tText, nullable: false),
                    GradientStartHex = table.Column<string>(type: tText, nullable: false),
                    GradientEndHex = table.Column<string>(type: tText, nullable: false),
                    IsEnabled = table.Column<bool>(type: tBool, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppIntegrations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppIntegrations_Servers_ServerId",
                        column: x => x.ServerId,
                        principalTable: "Servers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: tGuid, nullable: false),
                    ServerId = table.Column<Guid>(type: tGuid, nullable: false),
                    ActorUserId = table.Column<Guid>(type: tGuid, nullable: false),
                    ActorName = table.Column<string>(type: tText, nullable: false),
                    Action = table.Column<string>(type: tText, nullable: false),
                    Target = table.Column<string>(type: tText, nullable: false),
                    Details = table.Column<string>(type: tText, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: tDto, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AuditLogs_Servers_ServerId",
                        column: x => x.ServerId,
                        principalTable: "Servers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Channels",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: tGuid, nullable: false),
                    ServerId = table.Column<Guid>(type: tGuid, nullable: false),
                    Name = table.Column<string>(type: tText, nullable: false),
                    Description = table.Column<string>(type: tText, nullable: false),
                    Kind = table.Column<int>(type: tInt, nullable: false),
                    SortOrder = table.Column<int>(type: tInt, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Channels", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Channels_Servers_ServerId",
                        column: x => x.ServerId,
                        principalTable: "Servers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EventItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: tGuid, nullable: false),
                    ServerId = table.Column<Guid>(type: tGuid, nullable: false),
                    Title = table.Column<string>(type: tText, nullable: false),
                    Description = table.Column<string>(type: tText, nullable: false),
                    StartsAt = table.Column<DateTimeOffset>(type: tDto, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EventItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EventItems_Servers_ServerId",
                        column: x => x.ServerId,
                        principalTable: "Servers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Invites",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: tGuid, nullable: false),
                    ServerId = table.Column<Guid>(type: tGuid, nullable: false),
                    Code = table.Column<string>(type: tText, nullable: false),
                    CreatedById = table.Column<Guid>(type: tGuid, nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: tDto, nullable: false),
                    Uses = table.Column<int>(type: tInt, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Invites", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Invites_Servers_ServerId",
                        column: x => x.ServerId,
                        principalTable: "Servers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FriendRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: tGuid, nullable: false),
                    FromUserId = table.Column<Guid>(type: tGuid, nullable: false),
                    ToUserId = table.Column<Guid>(type: tGuid, nullable: false),
                    Note = table.Column<string>(type: tText, nullable: false),
                    Status = table.Column<int>(type: tInt, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: tDto, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FriendRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FriendRequests_Users_FromUserId",
                        column: x => x.FromUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FriendRequests_Users_ToUserId",
                        column: x => x.ToUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Friendships",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: tGuid, nullable: false),
                    UserAId = table.Column<Guid>(type: tGuid, nullable: false),
                    UserBId = table.Column<Guid>(type: tGuid, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: tDto, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Friendships", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Friendships_Users_UserAId",
                        column: x => x.UserAId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Friendships_Users_UserBId",
                        column: x => x.UserBId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RefreshTokens",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: tGuid, nullable: false),
                    UserId = table.Column<Guid>(type: tGuid, nullable: false),
                    TokenHash = table.Column<string>(type: tText, nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: tDto, nullable: false),
                    RevokedAt = table.Column<DateTimeOffset>(type: tDto, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: tDto, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RefreshTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RefreshTokens_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ServerMembers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: tGuid, nullable: false),
                    ServerId = table.Column<Guid>(type: tGuid, nullable: false),
                    UserId = table.Column<Guid>(type: tGuid, nullable: false),
                    Role = table.Column<int>(type: tInt, nullable: false),
                    JoinedAt = table.Column<DateTimeOffset>(type: tDto, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServerMembers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ServerMembers_Servers_ServerId",
                        column: x => x.ServerId,
                        principalTable: "Servers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ServerMembers_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserSettings",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: tGuid, nullable: false),
                    ThemeAccentHex = table.Column<string>(type: tText, nullable: false),
                    Density = table.Column<int>(type: tInt, nullable: false),
                    AllowDmsFromServerMembers = table.Column<bool>(type: tBool, nullable: false),
                    AiOptIn = table.Column<bool>(type: tBool, nullable: false),
                    DesktopNotifications = table.Column<bool>(type: tBool, nullable: false),
                    SoundEffects = table.Column<bool>(type: tBool, nullable: false),
                    ReduceMotion = table.Column<bool>(type: tBool, nullable: false),
                    PreferredInputDevice = table.Column<string>(type: tText, nullable: true),
                    PreferredOutputDevice = table.Column<string>(type: tText, nullable: true),
                    PushToTalkKeybind = table.Column<string>(type: tText, nullable: false),
                    LanguageCode = table.Column<string>(type: tText, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSettings", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_UserSettings_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Messages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: tGuid, nullable: false),
                    ChannelId = table.Column<Guid>(type: tGuid, nullable: false),
                    AuthorId = table.Column<Guid>(type: tGuid, nullable: false),
                    Content = table.Column<string>(type: tText, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: tDto, nullable: false),
                    EditedAt = table.Column<DateTimeOffset>(type: tDto, nullable: true),
                    IsPinned = table.Column<bool>(type: tBool, nullable: false),
                    IsAiGenerated = table.Column<bool>(type: tBool, nullable: false),
                    IsFlagged = table.Column<bool>(type: tBool, nullable: false),
                    FlagReason = table.Column<string>(type: tText, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Messages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Messages_Channels_ChannelId",
                        column: x => x.ChannelId,
                        principalTable: "Channels",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Messages_Users_AuthorId",
                        column: x => x.AuthorId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EventInterests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: tGuid, nullable: false),
                    EventItemId = table.Column<Guid>(type: tGuid, nullable: false),
                    UserId = table.Column<Guid>(type: tGuid, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EventInterests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EventInterests_EventItems_EventItemId",
                        column: x => x.EventItemId,
                        principalTable: "EventItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Attachments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: tGuid, nullable: false),
                    MessageId = table.Column<Guid>(type: tGuid, nullable: true),
                    UploaderId = table.Column<Guid>(type: tGuid, nullable: false),
                    FileName = table.Column<string>(type: tText, nullable: false),
                    ContentType = table.Column<string>(type: tText, nullable: false),
                    SizeBytes = table.Column<long>(type: tLong, nullable: false),
                    StoragePath = table.Column<string>(type: tText, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: tDto, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Attachments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Attachments_Messages_MessageId",
                        column: x => x.MessageId,
                        principalTable: "Messages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "MessageReactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: tGuid, nullable: false),
                    MessageId = table.Column<Guid>(type: tGuid, nullable: false),
                    UserId = table.Column<Guid>(type: tGuid, nullable: false),
                    Emoji = table.Column<string>(type: tText, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MessageReactions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MessageReactions_Messages_MessageId",
                        column: x => x.MessageId,
                        principalTable: "Messages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MessageReactions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(name: "IX_AppIntegrations_ServerId_Key", table: "AppIntegrations", columns: new[] { "ServerId", "Key" }, unique: true);
            migrationBuilder.CreateIndex(name: "IX_Attachments_MessageId", table: "Attachments", column: "MessageId");
            migrationBuilder.CreateIndex(name: "IX_AuditLogs_ServerId", table: "AuditLogs", column: "ServerId");
            migrationBuilder.CreateIndex(name: "IX_Channels_ServerId", table: "Channels", column: "ServerId");
            migrationBuilder.CreateIndex(name: "IX_EventInterests_EventItemId_UserId", table: "EventInterests", columns: new[] { "EventItemId", "UserId" }, unique: true);
            migrationBuilder.CreateIndex(name: "IX_EventItems_ServerId", table: "EventItems", column: "ServerId");
            migrationBuilder.CreateIndex(name: "IX_FriendRequests_FromUserId", table: "FriendRequests", column: "FromUserId");
            migrationBuilder.CreateIndex(name: "IX_FriendRequests_ToUserId", table: "FriendRequests", column: "ToUserId");
            migrationBuilder.CreateIndex(name: "IX_Friendships_UserAId_UserBId", table: "Friendships", columns: new[] { "UserAId", "UserBId" }, unique: true);
            migrationBuilder.CreateIndex(name: "IX_Friendships_UserBId", table: "Friendships", column: "UserBId");
            migrationBuilder.CreateIndex(name: "IX_Invites_Code", table: "Invites", column: "Code", unique: true);
            migrationBuilder.CreateIndex(name: "IX_Invites_ServerId", table: "Invites", column: "ServerId");
            migrationBuilder.CreateIndex(name: "IX_MessageReactions_MessageId_UserId_Emoji", table: "MessageReactions", columns: new[] { "MessageId", "UserId", "Emoji" }, unique: true);
            migrationBuilder.CreateIndex(name: "IX_MessageReactions_UserId", table: "MessageReactions", column: "UserId");
            migrationBuilder.CreateIndex(name: "IX_Messages_AuthorId", table: "Messages", column: "AuthorId");
            migrationBuilder.CreateIndex(name: "IX_Messages_ChannelId_CreatedAt", table: "Messages", columns: new[] { "ChannelId", "CreatedAt" });
            migrationBuilder.CreateIndex(name: "IX_RefreshTokens_TokenHash", table: "RefreshTokens", column: "TokenHash", unique: true);
            migrationBuilder.CreateIndex(name: "IX_RefreshTokens_UserId", table: "RefreshTokens", column: "UserId");
            migrationBuilder.CreateIndex(name: "IX_ServerMembers_ServerId_UserId", table: "ServerMembers", columns: new[] { "ServerId", "UserId" }, unique: true);
            migrationBuilder.CreateIndex(name: "IX_ServerMembers_UserId", table: "ServerMembers", column: "UserId");
            migrationBuilder.CreateIndex(name: "IX_Users_Email", table: "Users", column: "Email", unique: true);
            migrationBuilder.CreateIndex(name: "IX_Users_Username", table: "Users", column: "Username", unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AppIntegrations");
            migrationBuilder.DropTable(name: "Attachments");
            migrationBuilder.DropTable(name: "AuditLogs");
            migrationBuilder.DropTable(name: "EventInterests");
            migrationBuilder.DropTable(name: "FriendRequests");
            migrationBuilder.DropTable(name: "Friendships");
            migrationBuilder.DropTable(name: "Invites");
            migrationBuilder.DropTable(name: "MessageReactions");
            migrationBuilder.DropTable(name: "RefreshTokens");
            migrationBuilder.DropTable(name: "ServerMembers");
            migrationBuilder.DropTable(name: "UserSettings");
            migrationBuilder.DropTable(name: "EventItems");
            migrationBuilder.DropTable(name: "Messages");
            migrationBuilder.DropTable(name: "Channels");
            migrationBuilder.DropTable(name: "Users");
            migrationBuilder.DropTable(name: "Servers");
        }
    }
}
