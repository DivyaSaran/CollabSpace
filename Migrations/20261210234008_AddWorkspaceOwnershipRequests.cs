using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CollabSpace.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkspaceOwnershipRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkspaceOwnershipRequests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkspaceId = table.Column<int>(type: "int", nullable: false),
                    FromUserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ToUserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    TransferMode = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SenderNotice = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsNoticeDismissed = table.Column<bool>(type: "bit", nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RespondedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkspaceOwnershipRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkspaceOwnershipRequests_AspNetUsers_FromUserId",
                        column: x => x.FromUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkspaceOwnershipRequests_AspNetUsers_ToUserId",
                        column: x => x.ToUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkspaceOwnershipRequests_Workspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalTable: "Workspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkspaceOwnershipRequests_FromUserId",
                table: "WorkspaceOwnershipRequests",
                column: "FromUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkspaceOwnershipRequests_ToUserId",
                table: "WorkspaceOwnershipRequests",
                column: "ToUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkspaceOwnershipRequests_WorkspaceId",
                table: "WorkspaceOwnershipRequests",
                column: "WorkspaceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkspaceOwnershipRequests");
        }
    }
}
