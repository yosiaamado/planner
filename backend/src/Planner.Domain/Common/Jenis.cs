namespace Planner.Domain.Common;

public enum Jenis
{
    Pemasukan,
    PemasukanTambahan,
    PengeluaranRutin,
    CicilanUtang,
}

public static class JenisExtensions
{
    public static bool IsIncome(this Jenis jenis) => jenis is Jenis.Pemasukan or Jenis.PemasukanTambahan;

    public static bool IsBill(this Jenis jenis) => jenis is Jenis.PengeluaranRutin or Jenis.CicilanUtang;
}
