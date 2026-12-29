using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Planner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BiayaTetap : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(name: "ck_platforms_jenis", table: "platforms");
            migrationBuilder.AddCheckConstraint(
                name: "ck_platforms_jenis",
                table: "platforms",
                sql: "jenis in ('pemasukan','pemasukan_tambahan','biaya_tetap','pengeluaran_rutin','cicilan_utang')");
            migrationBuilder.Sql(KosToBiayaTetapSql);
        }

        // Rent is the starter platform every account got as routine spending. The one the daily budget spends from stays put.
        public const string KosToBiayaTetapSql = """
            update platforms p set jenis = 'biaya_tetap'
            where p.jenis = 'pengeluaran_rutin' and p.name_normalized = 'kos'
              and not exists (select 1 from settings s where s.daily_expense_platform_id = p.id);
            """;

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("update platforms set jenis = 'pengeluaran_rutin' where jenis = 'biaya_tetap';");
            migrationBuilder.DropCheckConstraint(name: "ck_platforms_jenis", table: "platforms");
            migrationBuilder.AddCheckConstraint(
                name: "ck_platforms_jenis",
                table: "platforms",
                sql: "jenis in ('pemasukan','pemasukan_tambahan','pengeluaran_rutin','cicilan_utang')");
        }
    }
}
