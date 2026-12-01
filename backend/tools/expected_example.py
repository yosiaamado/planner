#!/usr/bin/env python3
"""Independent check of seed/seed.example.json.

Implements the "Calculation rules" of docs/specs/debt-planner.md directly in pure Python
(it never calls the C# engine) and writes the expected values the backend tests assert on.

    python backend/tools/expected_example.py            # rewrite tests/fixtures/expected.example.json
    python backend/tools/expected_example.py --check    # exit 1 if the committed file is stale
"""
import json
import sys
from decimal import ROUND_HALF_UP, Decimal
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SEED = ROOT / "seed" / "seed.example.json"
OUT = ROOT / "backend" / "tests" / "fixtures" / "expected.example.json"

CUR = "2026-12"  # clock month used by every test (TestClock.Start / SeedFixture)
INCOME = ("pemasukan", "pemasukan_tambahan")
EXPENSE = ("pengeluaran_rutin", "cicilan_utang")


def ym_index(m):
    y, mo = m.split("-")
    return int(y) * 12 + int(mo) - 1


def ym_from(i):
    return f"{i // 12:04d}-{i % 12 + 1:02d}"


def add(m, n):
    return ym_from(ym_index(m) + n)


def rnd(x):
    return int(Decimal(x).quantize(Decimal(1), rounding=ROUND_HALF_UP))


def loan_items(loan):
    items = [(loan["platform_cair"], loan["bulan_cair"], loan["cair"])]
    if loan["tipe"] == "institusi":
        for i in range(loan["tenor_bulan"]):
            items.append((loan["platform_cicilan"], add(loan["bulan_cicilan_pertama"], i), loan["cicilan"]))
    else:
        items.append((loan["platform_cicilan"], loan["bulan_kembali"], loan["total_kembali"]))
    return items


def loan_biaya(loan):
    if loan["tipe"] == "pribadi":
        return loan["total_kembali"] - loan["cair"]
    return loan["cicilan"] * loan["tenor_bulan"] - loan["cair"]


def status_of(saldo, buffer):
    return "minus" if saldo < 0 else "di_bawah_buffer" if saldo < buffer else "aman"


def compute(settings, jenis, plan, cur=CUR):
    """Rencana-mode cashflow. plan: {(platform, month): nominal}."""
    m0 = settings["bulan_mulai_rencana"]
    cic_months = [m for (p, m), v in plan.items() if jenis[p] == "cicilan_utang" and v > 0]
    end = add(cur, 12)
    if cic_months and max(cic_months) > end:
        end = max(cic_months)
    n = ym_index(end) - ym_index(m0) + 1
    rows, saldo = [], settings["saldo_awal"]
    for i in range(n):
        m = add(m0, i)
        by = {j: 0 for j in INCOME + EXPENSE}
        for (p, pm), v in plan.items():
            if pm == m:
                by[jenis[p]] += v
        masuk = by["pemasukan"] + by["pemasukan_tambahan"]
        keluar = by["pengeluaran_rutin"] + by["cicilan_utang"]
        saldo += masuk - keluar
        rows.append({"bulan": m, "masuk": masuk, "keluar": keluar, "sisa": masuk - keluar, "saldo": saldo, "byJenis": by})
    suffix, aman = None, [0] * n
    for i in range(n - 1, -1, -1):
        suffix = rows[i]["saldo"] if suffix is None else min(suffix, rows[i]["saldo"])
        aman[i] = max(0, suffix)
    for i, r in enumerate(rows):
        r["tabunganAmanKumulatif"] = aman[i]
        r["expectedTabungan"] = aman[0] if i == 0 else aman[i] - aman[i - 1]
        r["tabunganSesuaiTarget"] = min(r["expectedTabungan"], settings["target_tabungan_per_bulan"])
        r["sisaCicilanKeDepan"] = sum(v for (p, pm), v in plan.items() if jenis[p] == "cicilan_utang" and pm > r["bulan"])
        r["status"] = status_of(r["saldo"], settings["buffer_minimum"])
    return rows


def irr(cair, cicilan, n):
    if cicilan * n <= cair:
        return 0.0

    def f(r):
        return sum(cicilan / (1 + r) ** t for t in range(1, n + 1)) - cair

    lo, hi = 0.0, 1.0
    while f(hi) > 0 and hi < 1e6:
        hi *= 2
    for _ in range(200):
        if hi - lo < 1e-12:
            break
        mid = (lo + hi) / 2
        if f(mid) > 0:
            lo = mid
        else:
            hi = mid
    return lo


def scale(pokok, ref_pokok, ref):
    return rnd(Decimal(pokok) * Decimal(ref) / Decimal(ref_pokok))


def main():
    seed = json.loads(SEED.read_text(encoding="utf-8"))
    st = seed["settings"]
    jenis = {p["name"]: p["jenis"] for p in seed["platforms"]}
    alias = {a: p["name"] for p in seed["platforms"] for a in p["aliases"]}
    loans = {l["id"]: l for l in seed["loans"]}
    l1, l2 = loans["loan-1"], loans["loan-2"]

    manual = {}
    for p, cells in seed["plans"].items():
        for m, v in cells.items():
            manual[(p, m)] = manual.get((p, m), 0) + v

    def with_loans(*loan_ids):
        plan = dict(manual)
        for lid in loan_ids:
            for p, m, v in loan_items(loans[lid]):
                plan[(p, m)] = plan.get((p, m), 0) + v
        return plan

    plan1 = with_loans("loan-1")
    rows = compute(st, jenis, plan1)
    by_month = {r["bulan"]: r for r in rows}
    rows12 = {r["bulan"]: r for r in compute(st, jenis, with_loans("loan-1", "loan-2"))}

    cur_row = by_month[CUR]
    daily_expense = st.get("daily_expense_platform")
    bills = {p: plan1.get((p, CUR), 0) for p in jenis
             if jenis[p] in EXPENSE and p != daily_expense and plan1.get((p, CUR), 0) > 0}
    cicilan_cur = {p: v for p, v in bills.items() if jenis[p] == "cicilan_utang"}
    window = [r for r in rows if CUR <= r["bulan"] <= add(CUR, 12)]
    last_cicilan = max(r["bulan"] for r in rows if r["byJenis"]["cicilan_utang"] > 0)
    dashboard = {
        "saldoSekarang": st["saldo_awal"],
        "peringatan": [{"level": "minus" if r["saldo"] < 0 else "buffer", "bulan": r["bulan"], "saldo": r["saldo"]}
                       for r in window if r["saldo"] < st["buffer_minimum"]],
        "bulanTerakhirCicilan": last_cicilan,
        "sisaCicilanBulanIni": sum(cicilan_cur.values()),
        "sisaCicilanSetelahBulanIni": cur_row["sisaCicilanKeDepan"],
        "tabunganAmanBulanIni": cur_row["expectedTabungan"],
        "tabunganAmanAkhirProyeksi": rows[-1]["tabunganAmanKumulatif"],
        "tagihanTotal": len(bills),
        "tagihanNames": sorted(bills),
        "proyeksiCount": len(window),
    }

    total1 = l1["cicilan"] * l1["tenor_bulan"]
    monthly = irr(l1["cair"], l1["cicilan"], l1["tenor_bulan"])
    loan_metrics = {
        "loan1": {
            "totalDibayar": total1,
            "biayaPinjaman": loan_biaya(l1),
            "potonganAwal": l1["pokok"] - l1["cair"],
            "irrBulanan": monthly,
            "irrTahunan": (1 + monthly) ** 12 - 1,
            "bulanTerakhir": add(l1["bulan_cicilan_pertama"], l1["tenor_bulan"] - 1),
            "sisaUtangSetelahCicilanPertama": total1 - l1["cicilan"],
            "persenGaji": l1["cicilan"] / st["gaji_default"],
        },
        "loan2": {"totalDibayar": l2["total_kembali"], "biayaPinjaman": loan_biaya(l2), "potonganAwal": None},
        "biayaUtangAktifLoan1": loan_biaya(l1),
        "biayaUtangSetelahLoan2Aktif": loan_biaya(l1) + loan_biaya(l2),
    }

    ref = (l1["pokok"], l1["cair"], l1["cicilan"])
    scale_pokok = [ref[0] - 1_000_000, ref[0], ref[0] + 3_000_000, ref[0] + 1_500_000, ref[0] + 2_000_000]
    scale_table = [{"pokok": p, "cair": scale(p, ref[0], ref[1]), "cicilan": scale(p, ref[0], ref[2])} for p in scale_pokok]
    a = (l1["cair"], l1["cicilan"])
    b_equal = (16_350_000, 2_125_000)
    b_higher = (16_350_000, 2_150_000)
    tenor = l1["tenor_bulan"]

    def cost(o):
        return o[1] * tenor - o[0]

    break_even = {
        "a": {"cair": a[0], "cicilan": a[1]},
        "equal": {"cair": b_equal[0], "cicilan": b_equal[1], "tenor": tenor,
                  "breakEvenMonths": round((a[0] - b_equal[0]) / (a[1] - b_equal[1]), 2),
                  "costA": cost(a), "costB": cost(b_equal)},
        "bHigherInstalment": {"cair": b_higher[0], "cicilan": b_higher[1], "costA": cost(a), "costB": cost(b_higher),
                              "cheaper": "a" if cost(a) < cost(b_higher) else "b"},
    }

    base_cur = max(st["bulan_mulai_rencana"], CUR)

    def run(exclude_loans=(), include_loans=(), exclude_platforms=(), loans_new=()):
        plan = dict(manual)
        if "loan-1" not in exclude_loans:
            for p, m, v in loan_items(l1):
                plan[(p, m)] = plan.get((p, m), 0) + v
        biaya = 0
        for lid in include_loans:
            for p, m, v in loan_items(loans[lid]):
                plan[(p, m)] = plan.get((p, m), 0) + v
            biaya += loan_biaya(loans[lid])
        for p in exclude_platforms:
            for k in [k for k in plan if k[0] == p]:
                del plan[k]
        extra_jenis = dict(jenis)
        for i, nl in enumerate(loans_new):
            cair_p, cic_p = f"__cair{i}", f"__cic{i}"
            extra_jenis[cair_p], extra_jenis[cic_p] = "pemasukan_tambahan", "cicilan_utang"
            plan[(cair_p, nl["bulan_cair"])] = nl["cair"]
            for k in range(nl["tenor"]):
                plan[(cic_p, add(nl["first"], k))] = nl["cicilan"]
            biaya += nl["cicilan"] * nl["tenor"] - nl["cair"]
        r = compute(st, extra_jenis, plan)
        win = [x for x in r if x["bulan"] >= base_cur]
        low = win[0]
        for x in win:
            if x["saldo"] < low["saldo"]:
                low = x
        return {
            "rows": {x["bulan"]: x for x in r},
            "saldoTerendah": {"bulan": low["bulan"], "saldo": low["saldo"]},
            "bulanMinus": sum(1 for x in win if x["saldo"] < 0),
            "bulanDiBawahBuffer": sum(1 for x in win if 0 <= x["saldo"] < st["buffer_minimum"]),
            "totalBiayaUtang": biaya,
            "saldoAkhir": {"bulan": win[-1]["bulan"], "saldo": win[-1]["saldo"]},
        }

    def offer(pokok):
        return {"bulan_cair": l1["bulan_cair"], "cair": scale(pokok, ref[0], ref[1]), "cicilan": scale(pokok, ref[0], ref[2]),
                "tenor": tenor, "first": l1["bulan_cicilan_pertama"]}

    scenario_table = []
    for i, row in enumerate(scale_table):
        include = ["loan-2"] if i == 0 else []
        res = run(exclude_loans=["loan-1"], include_loans=include, loans_new=[offer(row["pokok"])])
        scenario_table.append({**row, "includeLoan2": bool(include), "saldoTerendah": res["saldoTerendah"],
                               "totalBiayaUtang": res["totalBiayaUtang"],
                               "belowBuffer": 0 <= res["saldoTerendah"]["saldo"] < st["buffer_minimum"],
                               "bulanMinus": res["bulanMinus"], "saldoAkhir": res["saldoAkhir"]})

    def minimal(step, max_pokok):
        checked, p = 0, 0
        while p <= max_pokok:
            checked += 1
            res = run(exclude_loans=["loan-1"], loans_new=[offer(p)] if p > 0 else [])
            if res["saldoTerendah"]["saldo"] >= st["buffer_minimum"]:
                o = offer(p)
                return {"found": True, "pokok": p, "cair": o["cair"], "cicilan": o["cicilan"],
                        "saldoTerendah": res["saldoTerendah"], "checked": checked}
            p += step
        return {"found": False, "pokok": None, "cair": None, "cicilan": None, "saldoTerendah": None, "checked": checked}

    thr = run(exclude_platforms=["THR"])
    baseline = run()
    exclude_loan1 = run(exclude_loans=["loan-1"])

    legacy = []
    for m, v in sorted(seed["legacy"].items()):
        items = [{"platform": alias.get(k, k), "nominal": n} for k, n in v["cicilan"].items()]
        legacy.append({"bulan": m, "status": v["status"], "pendapatanBersih": v["pendapatan_bersih"],
                       "pendapatanRumus": v["pendapatan_rumus"], "needs": v["needs"], "totalCicilan": v["total_cicilan"],
                       "itemsSum": sum(i["nominal"] for i in items), "items": items})

    loan_plan = loan_items(l1)
    counts = {
        "platforms": len(seed["platforms"]),
        "platformsActive": sum(1 for p in seed["platforms"] if p["is_active"]),
        "platformsInactive": sum(1 for p in seed["platforms"] if not p["is_active"]),
        "manualPlanItems": len(manual),
        "loanPlanItems": len(loan_plan),
        "planItems": len(manual) + len(loan_plan),
        "loans": len(seed["loans"]),
        "legacyMonths": len(legacy),
        "legacyItems": sum(len(m["items"]) for m in legacy),
    }

    out = {
        "_comment": "Generated by backend/tools/expected_example.py from seed/seed.example.json. Do not edit by hand.",
        "clockMonth": CUR,
        "settings": {"saldoAwal": st["saldo_awal"], "buffer": st["buffer_minimum"], "target": st["target_tabungan_per_bulan"],
                     "gajiDefault": st["gaji_default"], "startMonth": st["bulan_mulai_rencana"]},
        "counts": counts,
        "rencana": rows,
        "loan2Active": {"saldo": {m: r["saldo"] for m, r in rows12.items()},
                        "minusMonths": sum(1 for r in rows12.values() if r["saldo"] < 0)},
        "dashboard": dashboard,
        "loans": loan_metrics,
        "scale": scale_table,
        "breakEven": break_even,
        "scenarioTable": scenario_table,
        "minimalPrincipal": {"found": minimal(500_000, 100_000_000), "notFound": minimal(500_000, 10_000_000)},
        "tanpaThr": {"saldo": {m: r["saldo"] for m, r in thr["rows"].items()},
                     "bulanMinus": thr["bulanMinus"], "bulanDiBawahBuffer": thr["bulanDiBawahBuffer"]},
        "baselineScenario": {"saldoTerendah": baseline["saldoTerendah"], "saldoAkhir": baseline["saldoAkhir"]},
        "withoutLoan1": {"saldo": {m: r["saldo"] for m, r in exclude_loan1["rows"].items()}},
        "legacy": legacy,
    }
    text = json.dumps(out, indent=2, ensure_ascii=False) + "\n"
    if "--check" in sys.argv:
        if not OUT.exists() or OUT.read_text(encoding="utf-8") != text:
            print("expected.example.json is stale; rerun backend/tools/expected_example.py")
            sys.exit(1)
        return
    OUT.parent.mkdir(parents=True, exist_ok=True)
    with OUT.open("w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    print(f"wrote {OUT}")


if __name__ == "__main__":
    main()
