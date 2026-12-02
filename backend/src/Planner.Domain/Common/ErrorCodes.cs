namespace Planner.Domain.Common;

public static class ErrorCodes
{
    public const string ValidationFailed = "VALIDATION_FAILED";
    public const string Unauthenticated = "UNAUTHENTICATED";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string CurrentPasswordWrong = "CURRENT_PASSWORD_WRONG";
    public const string CsrfRejected = "CSRF_REJECTED";
    public const string NotFound = "NOT_FOUND";
    public const string PlatformNameTaken = "PLATFORM_NAME_TAKEN";
    public const string AliasTaken = "ALIAS_TAKEN";
    public const string PlatformInUse = "PLATFORM_IN_USE";
    public const string PlatformJenisLocked = "PLATFORM_JENIS_LOCKED";
    public const string PlanLockedByLoan = "PLAN_LOCKED_BY_LOAN";
    public const string AdjustmentExists = "ADJUSTMENT_EXISTS";
    public const string LoanStatusTransition = "LOAN_STATUS_TRANSITION";
    public const string PlatformArchived = "PLATFORM_ARCHIVED";
    public const string PlatformJenisMismatch = "PLATFORM_JENIS_MISMATCH";
    public const string NoBill = "NO_BILL";
    public const string AdjustmentFutureMonth = "ADJUSTMENT_FUTURE_MONTH";
    public const string ApplyPlatformRequired = "APPLY_PLATFORM_REQUIRED";
    public const string DailyPlatformNotSet = "DAILY_PLATFORM_NOT_SET";
    public const string DailyCategoryNameTaken = "DAILY_CATEGORY_NAME_TAKEN";
    public const string DailyCategoryArchived = "DAILY_CATEGORY_ARCHIVED";
    public const string DailyCategoryLimit = "DAILY_CATEGORY_LIMIT";
    public const string DailyEntryManaged = "DAILY_ENTRY_MANAGED";
    public const string DailyPlatformNotBill = "DAILY_PLATFORM_NOT_BILL";
    public const string PlatformDailyLinked = "PLATFORM_DAILY_LINKED";
    public const string PlatformNotDailyLinked = "PLATFORM_NOT_DAILY_LINKED";
    public const string LoginLocked = "LOGIN_LOCKED";
    public const string EmailTaken = "EMAIL_TAKEN";
    public const string RegisterRateLimited = "REGISTER_RATE_LIMITED";
    public const string BalanceAdjustmentOutOfOrder = "BALANCE_ADJUSTMENT_OUT_OF_ORDER";
    public const string BalanceAdjustmentBeforeStart = "BALANCE_ADJUSTMENT_BEFORE_START";
    public const string BalanceAdjustmentLimit = "BALANCE_ADJUSTMENT_LIMIT";
    public const string InternalError = "INTERNAL_ERROR";
}

public static class ErrorCatalog
{
    private static readonly Dictionary<string, (int Status, string Title)> Entries = new()
    {
        [ErrorCodes.ValidationFailed] = (400, "Data tidak valid"),
        [ErrorCodes.CurrentPasswordWrong] = (400, "Password saat ini salah"),
        [ErrorCodes.Unauthenticated] = (401, "Belum masuk"),
        [ErrorCodes.InvalidCredentials] = (401, "Email atau password salah"),
        [ErrorCodes.CsrfRejected] = (403, "Permintaan ditolak"),
        [ErrorCodes.NotFound] = (404, "Data tidak ditemukan"),
        [ErrorCodes.EmailTaken] = (409, "Email sudah terdaftar"),
        [ErrorCodes.PlatformNameTaken] = (409, "Nama platform sudah dipakai"),
        [ErrorCodes.AliasTaken] = (409, "Alias platform sudah dipakai"),
        [ErrorCodes.PlatformInUse] = (409, "Platform masih dipakai"),
        [ErrorCodes.PlatformJenisLocked] = (409, "Jenis platform terkunci"),
        [ErrorCodes.PlanLockedByLoan] = (409, "Rencana dikelola pinjaman"),
        [ErrorCodes.AdjustmentExists] = (409, "Tagihan sudah ditandai lunas"),
        [ErrorCodes.LoanStatusTransition] = (409, "Perubahan status pinjaman tidak diizinkan"),
        [ErrorCodes.BalanceAdjustmentOutOfOrder] = (409, "Sudah ada penyesuaian yang lebih baru"),
        [ErrorCodes.DailyCategoryNameTaken] = (409, "Nama kategori sudah dipakai"),
        [ErrorCodes.DailyEntryManaged] = (409, "Catatan harian dikelola di Daily Budget"),
        [ErrorCodes.PlatformDailyLinked] = (409, "Platform tertaut ke Daily Budget"),
        [ErrorCodes.DailyPlatformNotSet] = (422, "Platform Daily Budget belum diatur"),
        [ErrorCodes.DailyCategoryArchived] = (422, "Kategori diarsipkan"),
        [ErrorCodes.DailyCategoryLimit] = (422, "Jumlah kategori melebihi batas"),
        [ErrorCodes.DailyPlatformNotBill] = (422, "Platform Daily Budget bukan tagihan"),
        [ErrorCodes.PlatformNotDailyLinked] = (422, "Platform tidak tertaut ke Daily Budget"),
        [ErrorCodes.BalanceAdjustmentBeforeStart] = (422, "Tanggal sebelum tanggal saldo awal"),
        [ErrorCodes.BalanceAdjustmentLimit] = (422, "Batas penyesuaian saldo tercapai"),
        [ErrorCodes.PlatformArchived] = (422, "Platform diarsipkan"),
        [ErrorCodes.PlatformJenisMismatch] = (422, "Jenis platform tidak sesuai"),
        [ErrorCodes.NoBill] = (422, "Tidak ada tagihan"),
        [ErrorCodes.AdjustmentFutureMonth] = (422, "Bulan belum berjalan"),
        [ErrorCodes.ApplyPlatformRequired] = (422, "Platform wajib dipilih"),
        [ErrorCodes.LoginLocked] = (429, "Terlalu banyak percobaan login"),
        [ErrorCodes.RegisterRateLimited] = (429, "Terlalu banyak pendaftaran"),
        [ErrorCodes.InternalError] = (500, "Terjadi kesalahan pada server"),
    };

    public static (int Status, string Title) Get(string code) =>
        Entries.TryGetValue(code, out var entry) ? entry : (500, "Terjadi kesalahan pada server");
}
