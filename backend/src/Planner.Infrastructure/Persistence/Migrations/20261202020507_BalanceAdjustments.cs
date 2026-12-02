using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Planner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BalanceAdjustments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "balance_adjustments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tanggal = table.Column<DateOnly>(type: "date", nullable: false),
                    saldo_nyata = table.Column<long>(type: "bigint", nullable: false),
                    saldo_tercatat = table.Column<long>(type: "bigint", nullable: false),
                    selisih = table.Column<long>(type: "bigint", nullable: false),
                    bulan_anggaran = table.Column<DateOnly>(type: "date", nullable: false),
                    catatan = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_balance_adjustments", x => x.id);
                    table.CheckConstraint("ck_balance_adjustments_bulan_first_day", "extract(day from bulan_anggaran) = 1");
                    table.CheckConstraint("ck_balance_adjustments_selisih", "selisih = saldo_nyata - saldo_tercatat");
                    table.ForeignKey(
                        name: "fk_balance_adjustments_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_balance_adjustments_user_id_tanggal",
                table: "balance_adjustments",
                columns: new[] { "user_id", "tanggal" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "balance_adjustments");
        }
    }
}
