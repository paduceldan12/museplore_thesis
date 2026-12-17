"""
Έλεγχος απόδοσης (Βήμα 9, «Έλεγχος καταγραφής και απόδοσης»: «δεν παρατηρείται σημαντική μείωση της απόδοσης»).

Διαβάζει τις μετρήσεις του PerfMonitor (persistentDataPath/ThesisPerf/<run>.json + .csv) και συγκρίνει τις
μετρήσεις ΜΕ τον μηχανισμό της πτυχιακής με τις μετρήσεις ΧΩΡΙΣ αυτόν (ίδια θέση, ίδια διάρκεια).

Χρήση:
  ML\\.venv\\Scripts\\python ML\\check_perf.py                 → όλες οι μετρήσεις του φακέλου ThesisPerf
  ML\\.venv\\Scripts\\python ML\\check_perf.py <run> [...]     → μόνο αυτές (όνομα ή αρχείο .json)
  ML\\.venv\\Scripts\\python ML\\check_perf.py --dir <φάκελος> → άλλος φάκελος (π.χ. αντίγραφο στο project)

Τελειώνει με κωδικό 1 αν αποτύχει κάποιος έλεγχος.
"""

import csv
import json
import os
import statistics
import sys
from pathlib import Path

PERF_ROOT = Path(os.environ["USERPROFILE"]) / "AppData" / "LocalLow" / "HO" / "VR MusePlore" / "ThesisPerf"

# Όρια «σημαντικής μείωσης» (αναμενόμενα αποτελέσματα). Μέτρο σύγκρισης: το καρέ του Quest στα 72 Hz = 13,9 ms.
QUEST_FRAME_MS = 1000 / 72
MIN_RUNS = 2              # μετρήσεις ανά κατάσταση
MAX_SCRIPT_MS = 0.5       # επιπλέον χρόνος scripts ανά καρέ (μέσος): ≤ 3,6% του καρέ του Quest
MAX_MEDIAN_MS = 1.0       # διαφορά στον διάμεσο χρόνο καρέ: ≤ 7% του καρέ του Quest
MAX_P99_MS = 2.0          # διαφορά στο 99% των καρέ (σπάνια «κολλήματα»)
MIN_FPS_RATIO = 0.95      # FPS με τον μηχανισμό ≥ 95% των FPS χωρίς αυτόν
MIN_MEASURED = 0.75       # μέτρηση που σταμάτησε νωρίς μετρά αν κάλυψε ≥ 75% της διάρκειας (π.χ. 45 από 60 s)
OUTSIDE_LOOP_MS = 50      # καρέ με > 50 ms έξω από το PlayerLoop = δουλειά του Editor / των Windows
# Στον Editor ο χρόνος καρέ αλλάζει πολύ από επανάληψη σε επανάληψη (ισχύς, θερμοκρασία, Windows). Γι' αυτό μια
# διαφορά ΜΕ - ΧΩΡΙΣ γίνεται δεκτή αν είναι κάτω από το σταθερό όριο Ή κάτω από τον «θόρυβο», δηλαδή τη μεγαλύτερη
# διαφορά ανάμεσα σε δύο επαναλήψεις της ίδιας κατάστασης. Ο χρόνος των scripts έχει μόνο το σταθερό όριο.
SAME_CONDITIONS = ["device", "cpu", "gpu", "unityVersion", "isEditor", "targetFrameRate", "vSyncCount", "quality",
                   "measureSeconds"]


class Report:
    def __init__(self):
        self.passed = 0
        self.failed = 0

    def check(self, name, ok, info=""):
        if ok:
            self.passed += 1
        else:
            self.failed += 1
        print(f"  {'OK  ' if ok else 'ΛΑΘΟΣ'} {name}" + (f"  [{info}]" if info != "" else ""))


def load_run(json_path):
    meta = json.loads(json_path.read_text(encoding="utf-8"))
    frames = []
    with open(json_path.with_suffix(".csv"), encoding="utf-8", newline="") as f:
        for r in csv.DictReader(f):
            frames.append({k: float(v) for k, v in r.items()})
    # Το κλικ στο Stop παίρνει την εστίαση από το Game: τα τελευταία καρέ χωρίς εστίαση αφαιρούνται.
    end = len(frames)
    while end > 0 and frames[end - 1]["focused"] == 0:
        end -= 1
    return meta, frames, frames[:end]


def pct(values, p):
    s = sorted(values)
    if not s:
        return 0.0
    k = max(0, min(len(s) - 1, int(-(-p * len(s) // 1)) - 1))
    return s[k]


def summarize(meta, frames):
    dt = [f["dt_ms"] for f in frames]
    scripts = None
    cols = [c for c in ("behaviourupdate_ms", "latebehaviourupdate_ms", "fixedbehaviourupdate_ms")
            if frames and frames[0][c] >= 0]
    if cols:
        scripts = [sum(f[c] for c in cols) for f in frames]
    loop = [f["playerloop_ms"] for f in frames] if frames and frames[0]["playerloop_ms"] >= 0 else None
    gc = [f["gc_bytes"] for f in frames] if frames and frames[0]["gc_bytes"] >= 0 else None
    total_s = sum(dt) / 1000
    med = pct(dt, 0.5)
    return {
        "run": meta["run"], "mode": meta["mode"], "frames": len(frames),
        "fps": len(frames) / total_s if total_s else 0,
        "dt_median": pct(dt, 0.5), "dt_p99": pct(dt, 0.99), "dt_max": max(dt) if dt else 0,
        "seconds": total_s,
        "hitches": sum(1 for x in dt if x > 2 * med),
        "outside": sum(1 for f in frames if f["playerloop_ms"] >= 0 and f["dt_ms"] - f["playerloop_ms"] > OUTSIDE_LOOP_MS),
        "loop_median": pct(loop, 0.5) if loop else None,
        "scripts_mean": statistics.fmean(scripts) if scripts else None,
        "scripts_median": pct(scripts, 0.5) if scripts else None,
        "scripts_cols": cols,
        "gc_kb_s": sum(gc) / 1024 / total_s if gc and total_s else None,
    }


def fmt(x, d=2):
    return "—" if x is None else f"{x:.{d}f}"


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    args = sys.argv[1:]
    root = PERF_ROOT
    if args[:1] == ["--dir"]:
        root, args = Path(args[1]), args[2:]
    if args:
        paths = [Path(a) if a.endswith(".json") else root / (a + ".json") for a in args]
    else:
        paths = sorted(root.glob("*.json"))
    rep = Report()
    print(f"Φάκελος: {root}\n")

    runs, skipped = [], []
    for p in paths:
        meta, all_frames, frames = load_run(p)
        why = []
        measured = sum(f["dt_ms"] for f in frames) / 1000
        if measured < MIN_MEASURED * meta["measureSeconds"]:
            why.append(f"μετρήθηκαν μόνο {measured:.0f} από {meta['measureSeconds']:g} s (Stop πριν το τέλος)")
        lost = sum(1 for f in frames if f["focused"] == 0)
        if lost > 0:
            why.append(f"{lost} καρέ χωρίς εστίαση μέσα στη μέτρηση")
        if meta.get("thesisRanEarly"):
            why.append("ο μηχανισμός ξεκίνησε πριν απενεργοποιηθεί")
        if len(all_frames) != meta["frames"]:
            why.append(f"το CSV έχει {len(all_frames)} καρέ, η σύνοψη {meta['frames']}")
        if why:
            skipped.append((meta["run"], ", ".join(why)))
            continue
        runs.append((meta, summarize(meta, frames)))

    print(f"{'Μέτρηση':<24} {'s':>4} {'καρέ':>6} {'FPS':>6} {'διάμεσος':>9} {'99%':>7} {'μέγ.':>7} {'κολλ.':>6} "
          f"{'Editor':>6} {'PlayerLoop':>10} {'scripts':>8} {'GC KB/s':>8}")
    for meta, s in runs:
        print(f"{s['run']:<24} {s['seconds']:>4.0f} {s['frames']:>6} {s['fps']:>6.1f} {s['dt_median']:>9.2f} {s['dt_p99']:>7.2f} "
              f"{s['dt_max']:>7.1f} {s['hitches']:>6} {s['outside']:>6} {fmt(s['loop_median']):>10} "
              f"{fmt(s['scripts_mean'], 3):>8} {fmt(s['gc_kb_s'], 1):>8}")
    for run, why in skipped:
        print(f"{run:<24} εκτός σύγκρισης: {why}")
    print("  (χρόνοι σε ms · «κολλ.» = καρέ πάνω από τον διπλάσιο διάμεσο · «Editor» = καρέ με > 50 ms έξω από τον βρόχο\n"
          "   του παιχνιδιού · «scripts» = μέσος χρόνος όλων των Update/LateUpdate/FixedUpdate ανά καρέ)\n")

    with_ = [s for m, s in runs if s["mode"] == "with"]
    without = [s for m, s in runs if s["mode"] == "without"]
    rep.check(f"τουλάχιστον {MIN_RUNS} πλήρεις μετρήσεις σε κάθε κατάσταση", len(with_) >= MIN_RUNS and len(without) >= MIN_RUNS,
              f"με {len(with_)}, χωρίς {len(without)}")
    if not with_ or not without:
        print(f"\nΣΥΝΟΛΟ: {rep.passed} / {rep.passed + rep.failed} έλεγχοι")
        sys.exit(1)

    diff = [k for k in SAME_CONDITIONS if len({str(m.get(k)) for m, s in runs}) > 1]
    rep.check("ίδιες συνθήκες σε όλες τις μετρήσεις (" + ", ".join(SAME_CONDITIONS) + ")", not diff,
              "διαφέρουν: " + ", ".join(diff) if diff else
              f"{runs[0][0]['device']}, targetFrameRate {runs[0][0]['targetFrameRate']}, vSync {runs[0][0]['vSyncCount']}, "
              f"{'Editor' if runs[0][0]['isEditor'] else 'build'}")

    def avg(group, key):
        vals = [s[key] for s in group if s[key] is not None]
        return statistics.fmean(vals) if vals else None

    def noise(key):
        """Η μεγαλύτερη διαφορά ανάμεσα σε δύο επαναλήψεις της ίδιας κατάστασης."""
        return max(max(s[key] for s in g) - min(s[key] for s in g) for g in (with_, without))

    fps_w, fps_wo = avg(with_, "fps"), avg(without, "fps")
    lost_fps, n = fps_wo - fps_w, noise("fps")
    rep.check(f"FPS με τον μηχανισμό ≥ {MIN_FPS_RATIO:.0%} των FPS χωρίς αυτόν ή μείωση μέσα στον θόρυβο",
              fps_w >= MIN_FPS_RATIO * fps_wo or lost_fps <= n,
              f"{fps_w:.1f} έναντι {fps_wo:.1f} ({fps_w / fps_wo:.1%}), θόρυβος {n:.1f} FPS")
    for key, limit, name in (("dt_median", MAX_MEDIAN_MS, "διάμεσος χρόνος καρέ"), ("dt_p99", MAX_P99_MS, "99% των καρέ")):
        d, n = avg(with_, key) - avg(without, key), noise(key)
        rep.check(f"{name}: διαφορά ≤ {limit} ms ή μέσα στον θόρυβο", d <= limit or d <= n,
                  f"{avg(with_, key):.2f} έναντι {avg(without, key):.2f} ms, διαφορά {d:+.2f} ms, θόρυβος {n:.2f} ms")
    sw, swo = avg(with_, "scripts_mean"), avg(without, "scripts_mean")
    if sw is not None and swo is not None:
        d = sw - swo
        rep.check(f"επιπλέον χρόνος scripts ανά καρέ ≤ {MAX_SCRIPT_MS} ms", d <= MAX_SCRIPT_MS,
                  f"{sw:.3f} έναντι {swo:.3f} ms, διαφορά {d:+.3f} ms = {d / QUEST_FRAME_MS:.1%} του καρέ του Quest (13,9 ms)")
    else:
        print("  —    χρόνος scripts: ο μετρητής δεν υπάρχει σε αυτή την πλατφόρμα")

    gw, gwo = avg(with_, "gc_kb_s"), avg(without, "gc_kb_s")
    if gw is not None and gwo is not None:
        print(f"\n  Μνήμη (GC): {gw:.1f} KB/s με τον μηχανισμό, {gwo:.1f} KB/s χωρίς (διαφορά {gw - gwo:+.1f} KB/s)")
    lw, lwo = avg(with_, "loop_median"), avg(without, "loop_median")
    if lw is not None and lwo is not None:
        print(f"  PlayerLoop (διάμεσος): {lw:.2f} ms με, {lwo:.2f} ms χωρίς")

    print(f"\nΣΥΝΟΛΟ: {rep.passed} / {rep.passed + rep.failed} έλεγχοι σε {len(runs)} μετρήσεις"
          + (f" ({len(skipped)} εκτός σύγκρισης)" if skipped else ""))
    sys.exit(1 if rep.failed else 0)


if __name__ == "__main__":
    main()
