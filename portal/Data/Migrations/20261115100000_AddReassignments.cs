using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AspnetCoreMvcFull.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReassignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "project_assignments",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.CreateTable(
                name: "reassignments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    FromProjectId = table.Column<int>(type: "int", nullable: true),
                    ToProjectId = table.Column<int>(type: "int", nullable: true),
                    RoleOnNewProjectId = table.Column<int>(type: "int", nullable: true),
                    EffectiveDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    PerformedById = table.Column<int>(type: "int", nullable: false),
                    TasksHandling = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    OpenTasksAffectedCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    AdminOverrideReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reassignments", x => x.Id);
                    table.CheckConstraint("CK_reassignments_from_or_to", "[FromProjectId] IS NOT NULL OR [ToProjectId] IS NOT NULL");
                    table.CheckConstraint("CK_reassignments_from_ne_to", "[FromProjectId] IS NULL OR [ToProjectId] IS NULL OR [FromProjectId] <> [ToProjectId]");
                    table.ForeignKey(
                        name: "FK_reassignments_project_roles_RoleOnNewProjectId",
                        column: x => x.RoleOnNewProjectId,
                        principalTable: "project_roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_reassignments_projects_FromProjectId",
                        column: x => x.FromProjectId,
                        principalTable: "projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_reassignments_projects_ToProjectId",
                        column: x => x.ToProjectId,
                        principalTable: "projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_reassignments_users_PerformedById",
                        column: x => x.PerformedById,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_reassignments_users_UserId",
                        column: x => x.UserId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_reassignments_FromProjectId",
                table: "reassignments",
                column: "FromProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_reassignments_PerformedById",
                table: "reassignments",
                column: "PerformedById");

            migrationBuilder.CreateIndex(
                name: "IX_reassignments_RoleOnNewProjectId",
                table: "reassignments",
                column: "RoleOnNewProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_reassignments_ToProjectId",
                table: "reassignments",
                column: "ToProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_reassignments_UserId_EffectiveDate",
                table: "reassignments",
                columns: new[] { "UserId", "EffectiveDate" });

            // Enforce append-only immutability on reassignments at the database level
            migrationBuilder.Sql(@"
                CREATE TRIGGER TR_Reassignments_PreventModification
                ON reassignments
                INSTEAD OF UPDATE, DELETE
                AS
                BEGIN
                    SET NOCOUNT ON;
                    THROW 50002, 'Reassignment records are append-only and cannot be modified or deleted. Create a compensating reassignment instead.', 1;
                END;
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS TR_Reassignments_PreventModification;");

            migrationBuilder.DropTable(
                name: "reassignments");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "project_assignments");
        }
    }
}

