using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Planner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class JoinPlan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "join_plans",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nama = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    target = table.Column<long>(type: "bigint", nullable: false),
                    target_tanggal = table.Column<DateOnly>(type: "date", nullable: true),
                    emoji = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    warna = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_join_plans", x => x.id);
                    table.CheckConstraint("ck_join_plans_target_positive", "target > 0");
                    table.ForeignKey(
                        name: "fk_join_plans_users_owner_user_id",
                        column: x => x.owner_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "join_plan_invites",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    join_plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kode = table.Column<string>(type: "character(6)", fixedLength: true, maxLength: 6, nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_join_plan_invites", x => x.id);
                    table.ForeignKey(
                        name: "fk_join_plan_invites_join_plans_join_plan_id",
                        column: x => x.join_plan_id,
                        principalTable: "join_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "join_plan_members",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    join_plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    peran = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    joined_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    left_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_join_plan_members", x => x.id);
                    table.CheckConstraint("ck_join_plan_members_left_at", "(status = 'aktif') = (left_at is null)");
                    table.ForeignKey(
                        name: "fk_join_plan_members_join_plans_join_plan_id",
                        column: x => x.join_plan_id,
                        principalTable: "join_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_join_plan_members_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "join_plan_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    join_plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tanggal = table.Column<DateOnly>(type: "date", nullable: false),
                    bulan_anggaran = table.Column<DateOnly>(type: "date", nullable: false),
                    tipe = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    nominal = table.Column<long>(type: "bigint", nullable: false),
                    keterangan = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    sistem = table.Column<bool>(type: "boolean", nullable: false),
                    idempotency_key = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_join_plan_entries", x => x.id);
                    table.CheckConstraint("ck_join_plan_entries_bulan_first_day", "extract(day from bulan_anggaran) = 1");
                    table.CheckConstraint("ck_join_plan_entries_idempotency", "sistem or idempotency_key is not null");
                    table.CheckConstraint("ck_join_plan_entries_nominal_positive", "nominal > 0");
                    table.ForeignKey(
                        name: "fk_join_plan_entries_join_plan_members_member_id",
                        column: x => x.member_id,
                        principalTable: "join_plan_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_join_plan_entries_join_plans_join_plan_id",
                        column: x => x.join_plan_id,
                        principalTable: "join_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_join_plan_entries_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_join_plan_entries_join_plan_id_created_at",
                table: "join_plan_entries",
                columns: new[] { "join_plan_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_join_plan_entries_member_id",
                table: "join_plan_entries",
                column: "member_id");

            migrationBuilder.CreateIndex(
                name: "ix_join_plan_entries_user_id_idempotency_key",
                table: "join_plan_entries",
                columns: new[] { "user_id", "idempotency_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_join_plan_entries_user_id_tanggal",
                table: "join_plan_entries",
                columns: new[] { "user_id", "tanggal" });

            migrationBuilder.CreateIndex(
                name: "ix_join_plan_invites_join_plan_id",
                table: "join_plan_invites",
                column: "join_plan_id");

            migrationBuilder.CreateIndex(
                name: "ix_join_plan_invites_kode",
                table: "join_plan_invites",
                column: "kode",
                unique: true,
                filter: "revoked_at is null");

            migrationBuilder.CreateIndex(
                name: "ix_join_plan_members_join_plan_id_user_id",
                table: "join_plan_members",
                columns: new[] { "join_plan_id", "user_id" },
                unique: true,
                filter: "status = 'aktif'");

            migrationBuilder.CreateIndex(
                name: "ix_join_plan_members_user_id_status",
                table: "join_plan_members",
                columns: new[] { "user_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_join_plans_owner_user_id",
                table: "join_plans",
                column: "owner_user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "join_plan_entries");

            migrationBuilder.DropTable(
                name: "join_plan_invites");

            migrationBuilder.DropTable(
                name: "join_plan_members");

            migrationBuilder.DropTable(
                name: "join_plans");
        }
    }
}
