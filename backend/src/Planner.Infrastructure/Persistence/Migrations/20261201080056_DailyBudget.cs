using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Planner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DailyBudget : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "daily_category_id",
                table: "transactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "daily_expense_platform_id",
                table: "settings",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "daily_income_platform_id",
                table: "settings",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "daily_categories",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name_normalized = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    icon = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    warna = table.Column<string>(type: "char(7)", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_archived = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_daily_categories", x => x.id);
                    table.CheckConstraint("ck_daily_categories_kind", "kind in ('expense','income')");
                    table.ForeignKey(
                        name: "fk_daily_categories_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "daily_category_budgets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bulan = table.Column<DateOnly>(type: "date", nullable: false),
                    nominal = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_daily_category_budgets", x => x.id);
                    table.CheckConstraint("ck_daily_category_budgets_bulan_first_day", "extract(day from bulan) = 1");
                    table.CheckConstraint("ck_daily_category_budgets_nominal_positive", "nominal > 0");
                    table.ForeignKey(
                        name: "fk_daily_category_budgets_daily_categories_category_id",
                        column: x => x.category_id,
                        principalTable: "daily_categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_daily_category_budgets_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_transactions_daily_category_id",
                table: "transactions",
                column: "daily_category_id");

            migrationBuilder.CreateIndex(
                name: "ix_transactions_user_id_daily_category_id_bulan_anggaran",
                table: "transactions",
                columns: new[] { "user_id", "daily_category_id", "bulan_anggaran" },
                filter: "daily_category_id is not null");

            migrationBuilder.CreateIndex(
                name: "ix_settings_daily_expense_platform_id",
                table: "settings",
                column: "daily_expense_platform_id");

            migrationBuilder.CreateIndex(
                name: "ix_settings_daily_income_platform_id",
                table: "settings",
                column: "daily_income_platform_id");

            migrationBuilder.CreateIndex(
                name: "ix_daily_categories_user_id_kind_name_normalized",
                table: "daily_categories",
                columns: new[] { "user_id", "kind", "name_normalized" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_daily_categories_user_id_kind_sort_order",
                table: "daily_categories",
                columns: new[] { "user_id", "kind", "sort_order" });

            migrationBuilder.CreateIndex(
                name: "ix_daily_category_budgets_category_id_bulan",
                table: "daily_category_budgets",
                columns: new[] { "category_id", "bulan" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_daily_category_budgets_user_id_bulan",
                table: "daily_category_budgets",
                columns: new[] { "user_id", "bulan" });

            migrationBuilder.AddForeignKey(
                name: "fk_settings_platforms_daily_expense_platform_id",
                table: "settings",
                column: "daily_expense_platform_id",
                principalTable: "platforms",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_settings_platforms_daily_income_platform_id",
                table: "settings",
                column: "daily_income_platform_id",
                principalTable: "platforms",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_transactions_daily_categories_daily_category_id",
                table: "transactions",
                column: "daily_category_id",
                principalTable: "daily_categories",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_settings_platforms_daily_expense_platform_id",
                table: "settings");

            migrationBuilder.DropForeignKey(
                name: "fk_settings_platforms_daily_income_platform_id",
                table: "settings");

            migrationBuilder.DropForeignKey(
                name: "fk_transactions_daily_categories_daily_category_id",
                table: "transactions");

            migrationBuilder.DropTable(
                name: "daily_category_budgets");

            migrationBuilder.DropTable(
                name: "daily_categories");

            migrationBuilder.DropIndex(
                name: "ix_transactions_daily_category_id",
                table: "transactions");

            migrationBuilder.DropIndex(
                name: "ix_transactions_user_id_daily_category_id_bulan_anggaran",
                table: "transactions");

            migrationBuilder.DropIndex(
                name: "ix_settings_daily_expense_platform_id",
                table: "settings");

            migrationBuilder.DropIndex(
                name: "ix_settings_daily_income_platform_id",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "daily_category_id",
                table: "transactions");

            migrationBuilder.DropColumn(
                name: "daily_expense_platform_id",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "daily_income_platform_id",
                table: "settings");
        }
    }
}
