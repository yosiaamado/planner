namespace Planner.Infrastructure.Persistence;

public static class ArchivedPlanCleanupSql
{
    // Raw SQL bypasses the per-user query filter, so every statement is scoped through the archived platform's own id.
    public const string Sql = """
        DELETE FROM plan_checks c
        USING platforms p
        WHERE c.platform_id = p.id
          AND p.is_active = false
          AND c.bulan >= date_trunc('month', now() AT TIME ZONE 'Asia/Jakarta')::date
          AND EXISTS (SELECT 1 FROM plan_items i WHERE i.platform_id = c.platform_id AND i.bulan = c.bulan AND i.loan_id IS NULL)
          AND NOT EXISTS (SELECT 1 FROM transactions t WHERE t.platform_id = c.platform_id AND t.bulan_anggaran = c.bulan);

        DELETE FROM plan_items i
        USING platforms p
        WHERE i.platform_id = p.id
          AND p.is_active = false
          AND i.loan_id IS NULL
          AND i.bulan >= date_trunc('month', now() AT TIME ZONE 'Asia/Jakarta')::date
          AND NOT EXISTS (SELECT 1 FROM transactions t WHERE t.platform_id = i.platform_id AND t.bulan_anggaran = i.bulan);
        """;
}
