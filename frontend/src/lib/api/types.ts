export type Month = string;
export type DateStr = string;
export type Jenis = "pemasukan" | "pemasukan_tambahan" | "biaya_tetap" | "pengeluaran_rutin" | "cicilan_utang";
export type MonthStatus = "aman" | "di_bawah_buffer" | "minus";
export type BillStatus = "belum_bayar" | "sebagian" | "lunas" | "lebih_bayar" | "tanpa_rencana";
export type RencanaStatus = "belum" | "sebagian" | "lunas" | "lebih" | "tanpa_rencana";
export type LoanTipe = "institusi" | "pribadi";
export type LoanStatus = "rencana" | "aktif" | "lunas" | "batal";
export type Mode = "rencana" | "realisasi" | "proyeksi";
export type Page<T> = { items: T[]; page: number; pageSize: number; total: number };
export type ByJenis = Record<Jenis, number>;

export const JENIS_ORDER: Jenis[] = ["pemasukan", "pemasukan_tambahan", "biaya_tetap", "pengeluaran_rutin", "cicilan_utang"];
export const JENIS_LABEL: Record<Jenis, string> = {
  pemasukan: "Pemasukan",
  pemasukan_tambahan: "Pemasukan tambahan",
  biaya_tetap: "Biaya tetap",
  pengeluaran_rutin: "Pengeluaran rutin",
  cicilan_utang: "Cicilan utang",
};
