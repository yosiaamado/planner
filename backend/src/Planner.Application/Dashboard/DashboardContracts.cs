using Planner.Application.Bills;
using Planner.Domain.Common;

namespace Planner.Application.Dashboard;

public enum PeringatanLevel
{
    Minus,
    Buffer,
}

public sealed record DashboardTotals(long Masuk, long Keluar, long Sisa);

public sealed record DashboardBulanIni(DashboardTotals Rencana, DashboardTotals Realisasi);

public sealed record DashboardTagihan(int Total, int Lunas);

public sealed record DashboardPeringatan(PeringatanLevel Level, YearMonth Bulan, long Saldo);

public sealed record DashboardProyeksiPoint(YearMonth Bulan, long Saldo);

public sealed record DashboardBebasUtang(YearMonth? BulanTerakhir, long SisaCicilanBulanIni, long SisaCicilanSetelahBulanIni);

public sealed record DashboardTabunganAman(long BulanIni, long AkhirProyeksi);

public sealed record DashboardResponse(
    DateOnly Today,
    YearMonth CurrentMonth,
    long SaldoSekarang,
    DashboardBulanIni BulanIni,
    DashboardTagihan Tagihan,
    IReadOnlyList<DashboardPeringatan> Peringatan,
    IReadOnlyList<BillItemDto> TagihanBelumLunas,
    IReadOnlyList<DashboardProyeksiPoint> Proyeksi,
    long BufferMinimum,
    DashboardBebasUtang BebasUtang,
    DashboardTabunganAman TabunganAman,
    int TanggalBatasGaji,
    DateOnly? PenyesuaianTerakhir);
