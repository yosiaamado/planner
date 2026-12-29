import { ChevronDown } from "lucide-react";
import { Card, CardHeader } from "@/components/ui/card";
import { formatRupiah } from "@/lib/format";

const STEPS = [
  { title: "Isi skenario", body: "Pilih jenis pinjaman yang mau dicoba. Biarkan “Tanpa pinjaman baru” untuk melihat kondisi sekarang." },
  { title: "Bandingkan (opsional)", body: "Punya tawaran lain? Tambah sebagai skenario. Yang paling murah langsung muncul begitu dua tawaran terisi." },
  { title: "Baca hasilnya", body: "Tekan Hitung, lalu buka tab tiap skenario. Lihat saldo terendah dulu. Kalau minus, uang Anda tidak cukup di bulan itu." },
];

function terms(buffer: number | undefined) {
  return [
    ["Pokok", "Jumlah utang yang tercatat di perjanjian."],
    ["Uang cair", "Uang yang benar-benar Anda terima, setelah potongan admin."],
    ["Tenor", "Berapa bulan Anda mencicil."],
    ["Saldo terendah", "Titik paling tipis dari semua bulan yang dihitung. Ini penentu aman atau tidaknya sebuah skenario."],
    ["Buffer", `Saldo minimum yang ingin selalu Anda sisakan${buffer === undefined ? "" : `, sekarang ${formatRupiah(buffer)}`}. Diatur di Pengaturan.`],
    ["Biaya utang", "Total yang dibayar dikurangi uang cair. Makin kecil, makin murah pinjamannya."],
  ];
}

export function SimulationGuide({ buffer }: { buffer?: number }) {
  return (
    <Card aria-labelledby="panduan-title">
      <CardHeader
        title="Untuk apa halaman ini?"
        titleId="panduan-title"
        description="Mencoba “kalau saya ambil pinjaman ini, uang saya cukup tidak?” sebelum benar-benar mengambilnya. Hitungannya memakai Rencana Anda, dan data asli tidak berubah kecuali Anda menekan Terapkan."
      />
      <ol className="grid gap-4 md:grid-cols-3">
        {STEPS.map((s, i) => (
          <li key={s.title} className="flex gap-3">
            <span aria-hidden className="flex size-7 shrink-0 items-center justify-center rounded-full bg-accent-soft text-sm font-semibold tabular-nums text-accent-text">
              {i + 1}
            </span>
            <div className="min-w-0">
              <p className="text-sm font-semibold leading-7">{s.title}</p>
              <p className="text-sm text-muted">{s.body}</p>
            </div>
          </li>
        ))}
      </ol>
      <details className="group mt-4 border-t border-border pt-2">
        <summary className="flex min-h-11 cursor-pointer list-none items-center justify-between gap-3 text-sm font-semibold [&::-webkit-details-marker]:hidden">
          Arti istilah
          <ChevronDown className="size-4 text-muted transition-transform duration-150 group-open:rotate-180 motion-reduce:transition-none" aria-hidden />
        </summary>
        <dl className="grid gap-x-6 gap-y-3 pt-2 text-sm md:grid-cols-2">
          {terms(buffer).map(([term, meaning]) => (
            <div key={term}>
              <dt className="font-medium">{term}</dt>
              <dd className="text-muted">{meaning}</dd>
            </div>
          ))}
        </dl>
      </details>
    </Card>
  );
}
