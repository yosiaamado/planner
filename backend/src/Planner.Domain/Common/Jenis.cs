namespace Planner.Domain.Common;

public enum Jenis
{
    Pemasukan,
    PemasukanTambahan,

    /// <summary>The same amount every month (rent, internet); set once and filled into every later plan month.</summary>
    BiayaTetap,
    PengeluaranRutin,
    CicilanUtang,
}

public static class JenisExtensions
{
    public static bool IsIncome(this Jenis jenis) => jenis is Jenis.Pemasukan or Jenis.PemasukanTambahan;

    public static bool IsBill(this Jenis jenis) => jenis is Jenis.BiayaTetap or Jenis.PengeluaranRutin or Jenis.CicilanUtang;
}
