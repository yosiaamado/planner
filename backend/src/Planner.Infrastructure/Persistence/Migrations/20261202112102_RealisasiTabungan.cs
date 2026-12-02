using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Planner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RealisasiTabungan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "saldo_awal_tabungan",
                table: "settings",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "savings_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tanggal = table.Column<DateOnly>(type: "date", nullable: false),
                    bulan_anggaran = table.Column<DateOnly>(type: "date", nullable: false),
                    tipe = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    nominal = table.Column<long>(type: "bigint", nullable: false),
                    keterangan = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_savings_entries", x => x.id);
                    table.CheckConstraint("ck_savings_entries_bulan_first_day", "extract(day from bulan_anggaran) = 1");
                    table.CheckConstraint("ck_savings_entries_nominal_positive", "nominal > 0");
                    table.ForeignKey(
                        name: "fk_savings_entries_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "savings_plans",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bulan = table.Column<DateOnly>(type: "date", nullable: false),
                    nominal = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_savings_plans", x => x.id);
                    table.CheckConstraint("ck_savings_plans_bulan_first_day", "extract(day from bulan) = 1");
                    table.CheckConstraint("ck_savings_plans_nominal_positive", "nominal > 0");
                    table.ForeignKey(
                        name: "fk_savings_plans_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "plan_checks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    platform_id = table.Column<Guid>(type: "uuid", nullable: true),
                    bulan = table.Column<DateOnly>(type: "date", nullable: false),
                    transaction_id = table.Column<Guid>(type: "uuid", nullable: true),
                    savings_entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plan_checks", x => x.id);
                    table.CheckConstraint("ck_plan_checks_bulan_first_day", "extract(day from bulan) = 1");
                    table.CheckConstraint("ck_plan_checks_target", "(platform_id is not null and savings_entry_id is null) or (platform_id is null and transaction_id is null)");
                    table.ForeignKey(
                        name: "fk_plan_checks_platforms_platform_id",
                        column: x => x.platform_id,
                        principalTable: "platforms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_plan_checks_savings_entries_savings_entry_id",
                        column: x => x.savings_entry_id,
                        principalTable: "savings_entries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_plan_checks_transactions_transaction_id",
                        column: x => x.transaction_id,
                        principalTable: "transactions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_plan_checks_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_saldo_awal_tabungan",
                table: "settings",
                sql: "saldo_awal_tabungan >= 0");

            migrationBuilder.CreateIndex(
                name: "ix_plan_checks_platform_id",
                table: "plan_checks",
                column: "platform_id");

            migrationBuilder.CreateIndex(
                name: "ix_plan_checks_savings_entry_id",
                table: "plan_checks",
                column: "savings_entry_id");

            migrationBuilder.CreateIndex(
                name: "ix_plan_checks_transaction_id",
                table: "plan_checks",
                column: "transaction_id");

            migrationBuilder.CreateIndex(
                name: "ix_plan_checks_user_id_platform_id_bulan",
                table: "plan_checks",
                columns: new[] { "user_id", "platform_id", "bulan" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_savings_entries_user_id_tanggal",
                table: "savings_entries",
                columns: new[] { "user_id", "tanggal" });

            migrationBuilder.CreateIndex(
                name: "ix_savings_plans_user_id_bulan",
                table: "savings_plans",
                columns: new[] { "user_id", "bulan" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "plan_checks");

            migrationBuilder.DropTable(
                name: "savings_plans");

            migrationBuilder.DropTable(
                name: "savings_entries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_saldo_awal_tabungan",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "saldo_awal_tabungan",
                table: "settings");
        }
    }
}
