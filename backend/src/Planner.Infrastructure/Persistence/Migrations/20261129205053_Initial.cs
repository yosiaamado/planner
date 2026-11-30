using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Planner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "login_failures",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    email_normalized = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    ip = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_login_failures", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    email_normalized = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    password_hash = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    password_changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "legacy_months",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bulan = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    pendapatan_bersih = table.Column<long>(type: "bigint", nullable: true),
                    pendapatan_rumus = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    needs = table.Column<long>(type: "bigint", nullable: true),
                    total_cicilan = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_legacy_months", x => x.id);
                    table.CheckConstraint("ck_legacy_months_bulan_first_day", "extract(day from bulan) = 1");
                    table.ForeignKey(
                        name: "fk_legacy_months_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "platforms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    name_normalized = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    jenis = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    aliases = table.Column<List<string>>(type: "text[]", nullable: false, defaultValueSql: "'{}'"),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    warna = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                    catatan = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    tanggal_jatuh_tempo = table.Column<short>(type: "smallint", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_platforms", x => x.id);
                    table.CheckConstraint("ck_platforms_jenis", "jenis in ('pemasukan','pemasukan_tambahan','pengeluaran_rutin','cicilan_utang')");
                    table.ForeignKey(
                        name: "fk_platforms_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "scenarios",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nama = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    input = table.Column<string>(type: "jsonb", nullable: false),
                    hasil_ringkas = table.Column<string>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scenarios", x => x.id);
                    table.ForeignKey(
                        name: "fk_scenarios_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    user_agent = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    ip_terakhir = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    cookie_issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sessions", x => x.id);
                    table.ForeignKey(
                        name: "fk_sessions_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "settings",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    saldo_awal = table.Column<long>(type: "bigint", nullable: false),
                    tanggal_saldo_awal = table.Column<DateOnly>(type: "date", nullable: false),
                    bulan_mulai_rencana = table.Column<DateOnly>(type: "date", nullable: false),
                    gaji_default = table.Column<long>(type: "bigint", nullable: false),
                    tanggal_batas_gaji = table.Column<short>(type: "smallint", nullable: false),
                    target_tabungan_per_bulan = table.Column<long>(type: "bigint", nullable: false),
                    buffer_minimum = table.Column<long>(type: "bigint", nullable: false),
                    timezone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    mata_uang = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_settings", x => x.user_id);
                    table.CheckConstraint("ck_settings_bulan_mulai_first_day", "extract(day from bulan_mulai_rencana) = 1");
                    table.CheckConstraint("ck_settings_tanggal_batas_gaji", "tanggal_batas_gaji between 1 and 28");
                    table.ForeignKey(
                        name: "fk_settings_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "bill_adjustments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    platform_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bulan = table.Column<DateOnly>(type: "date", nullable: false),
                    tipe = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    catatan = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bill_adjustments", x => x.id);
                    table.CheckConstraint("ck_bill_adjustments_bulan_first_day", "extract(day from bulan) = 1");
                    table.CheckConstraint("ck_bill_adjustments_tipe", "tipe in ('tandai_lunas')");
                    table.ForeignKey(
                        name: "fk_bill_adjustments_platforms_platform_id",
                        column: x => x.platform_id,
                        principalTable: "platforms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_bill_adjustments_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "legacy_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    legacy_month_id = table.Column<Guid>(type: "uuid", nullable: false),
                    platform_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nominal = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_legacy_items", x => x.id);
                    table.ForeignKey(
                        name: "fk_legacy_items_legacy_months_legacy_month_id",
                        column: x => x.legacy_month_id,
                        principalTable: "legacy_months",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_legacy_items_platforms_platform_id",
                        column: x => x.platform_id,
                        principalTable: "platforms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_legacy_items_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "loans",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    seed_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    nama = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    tipe = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    pokok = table.Column<long>(type: "bigint", nullable: true),
                    cair = table.Column<long>(type: "bigint", nullable: false),
                    bulan_cair = table.Column<DateOnly>(type: "date", nullable: false),
                    cicilan = table.Column<long>(type: "bigint", nullable: true),
                    tenor_bulan = table.Column<int>(type: "integer", nullable: true),
                    bulan_cicilan_pertama = table.Column<DateOnly>(type: "date", nullable: true),
                    total_kembali = table.Column<long>(type: "bigint", nullable: true),
                    jadwal_kembali = table.Column<string>(type: "jsonb", nullable: true),
                    platform_cair_id = table.Column<Guid>(type: "uuid", nullable: false),
                    platform_cicilan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    catatan = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_loans", x => x.id);
                    table.CheckConstraint("ck_loans_bulan_cair_first_day", "extract(day from bulan_cair) = 1");
                    table.CheckConstraint("ck_loans_bulan_cicilan_first_day", "extract(day from bulan_cicilan_pertama) = 1");
                    table.CheckConstraint("ck_loans_status", "status in ('rencana','aktif','lunas','batal')");
                    table.CheckConstraint("ck_loans_tipe", "tipe in ('institusi','pribadi')");
                    table.ForeignKey(
                        name: "fk_loans_platforms_platform_cair_id",
                        column: x => x.platform_cair_id,
                        principalTable: "platforms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_loans_platforms_platform_cicilan_id",
                        column: x => x.platform_cicilan_id,
                        principalTable: "platforms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_loans_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "transactions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tanggal = table.Column<DateOnly>(type: "date", nullable: false),
                    bulan_anggaran = table.Column<DateOnly>(type: "date", nullable: false),
                    platform_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nominal = table.Column<long>(type: "bigint", nullable: false),
                    keterangan = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_transactions", x => x.id);
                    table.CheckConstraint("ck_transactions_bulan_first_day", "extract(day from bulan_anggaran) = 1");
                    table.CheckConstraint("ck_transactions_nominal_positive", "nominal > 0");
                    table.ForeignKey(
                        name: "fk_transactions_platforms_platform_id",
                        column: x => x.platform_id,
                        principalTable: "platforms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_transactions_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "plan_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    platform_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bulan = table.Column<DateOnly>(type: "date", nullable: false),
                    nominal = table.Column<long>(type: "bigint", nullable: false),
                    catatan = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    loan_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plan_items", x => x.id);
                    table.CheckConstraint("ck_plan_items_bulan_first_day", "extract(day from bulan) = 1");
                    table.CheckConstraint("ck_plan_items_nominal_positive", "nominal > 0");
                    table.ForeignKey(
                        name: "fk_plan_items_loans_loan_id",
                        column: x => x.loan_id,
                        principalTable: "loans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_plan_items_platforms_platform_id",
                        column: x => x.platform_id,
                        principalTable: "platforms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_plan_items_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_bill_adjustments_platform_id",
                table: "bill_adjustments",
                column: "platform_id");

            migrationBuilder.CreateIndex(
                name: "ix_bill_adjustments_user_id_platform_id_bulan_tipe",
                table: "bill_adjustments",
                columns: new[] { "user_id", "platform_id", "bulan", "tipe" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_legacy_items_legacy_month_id_platform_id",
                table: "legacy_items",
                columns: new[] { "legacy_month_id", "platform_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_legacy_items_platform_id",
                table: "legacy_items",
                column: "platform_id");

            migrationBuilder.CreateIndex(
                name: "ix_legacy_items_user_id",
                table: "legacy_items",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_legacy_months_user_id_bulan",
                table: "legacy_months",
                columns: new[] { "user_id", "bulan" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_loans_platform_cair_id",
                table: "loans",
                column: "platform_cair_id");

            migrationBuilder.CreateIndex(
                name: "ix_loans_platform_cicilan_id",
                table: "loans",
                column: "platform_cicilan_id");

            migrationBuilder.CreateIndex(
                name: "ix_loans_user_id_seed_key",
                table: "loans",
                columns: new[] { "user_id", "seed_key" },
                unique: true,
                filter: "seed_key is not null");

            migrationBuilder.CreateIndex(
                name: "ix_login_failures_email_normalized_created_at",
                table: "login_failures",
                columns: new[] { "email_normalized", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_login_failures_ip_created_at",
                table: "login_failures",
                columns: new[] { "ip", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_plan_items_loan_id",
                table: "plan_items",
                column: "loan_id");

            migrationBuilder.CreateIndex(
                name: "ix_plan_items_platform_id_bulan",
                table: "plan_items",
                columns: new[] { "platform_id", "bulan" },
                unique: true,
                filter: "loan_id is null");

            migrationBuilder.CreateIndex(
                name: "ix_plan_items_platform_id_bulan_loan_id",
                table: "plan_items",
                columns: new[] { "platform_id", "bulan", "loan_id" },
                unique: true,
                filter: "loan_id is not null");

            migrationBuilder.CreateIndex(
                name: "ix_plan_items_user_id_bulan",
                table: "plan_items",
                columns: new[] { "user_id", "bulan" });

            migrationBuilder.CreateIndex(
                name: "ix_platforms_user_id_name_normalized",
                table: "platforms",
                columns: new[] { "user_id", "name_normalized" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_scenarios_user_id",
                table: "scenarios",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_sessions_token_hash",
                table: "sessions",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sessions_user_id",
                table: "sessions",
                column: "user_id",
                filter: "revoked_at is null");

            migrationBuilder.CreateIndex(
                name: "ix_transactions_platform_id",
                table: "transactions",
                column: "platform_id");

            migrationBuilder.CreateIndex(
                name: "ix_transactions_user_id_bulan_anggaran",
                table: "transactions",
                columns: new[] { "user_id", "bulan_anggaran" });

            migrationBuilder.CreateIndex(
                name: "ix_transactions_user_id_tanggal",
                table: "transactions",
                columns: new[] { "user_id", "tanggal" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_users_email_normalized",
                table: "users",
                column: "email_normalized",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "bill_adjustments");

            migrationBuilder.DropTable(
                name: "legacy_items");

            migrationBuilder.DropTable(
                name: "login_failures");

            migrationBuilder.DropTable(
                name: "plan_items");

            migrationBuilder.DropTable(
                name: "scenarios");

            migrationBuilder.DropTable(
                name: "sessions");

            migrationBuilder.DropTable(
                name: "settings");

            migrationBuilder.DropTable(
                name: "transactions");

            migrationBuilder.DropTable(
                name: "legacy_months");

            migrationBuilder.DropTable(
                name: "loans");

            migrationBuilder.DropTable(
                name: "platforms");

            migrationBuilder.DropTable(
                name: "users");
        }
    }
}
