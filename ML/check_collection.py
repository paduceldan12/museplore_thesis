"""
Έλεγχος συλλογής δεδομένων (Βήμα 9, «Έλεγχος συλλογής δεδομένων»).

Ελέγχει τα αρχεία μιας συνεδρίας που γράφει η καταγραφή (Βήματα 2 και 3):
  samples.csv   (θέση, βλέμμα, περιοχή κάθε 0,2 s)
  events.csv    (γεγονότα: περιοχές, αλληλεπιδράσεις, tracking)
  features.csv  (χαρακτηριστικά στο χρονικό παράθυρο, κάθε 1 s)
και, αν υπάρχει, το decisions.csv (τι έγινε όταν τα δεδομένα δεν επαρκούσαν).

Το κύριο μέρος είναι ανεξάρτητος επανυπολογισμός: τα χαρακτηριστικά ξαναϋπολογίζονται
εδώ, σε Python, μόνο από τα samples.csv / events.csv, και συγκρίνονται με όσα έγραψε
η C# (FeatureExtractor) στο features.csv. Ο ίδιος υπολογισμός γίνεται και με άλλο μήκος
παραθύρου, για να φανεί ότι η C# χρησιμοποιεί το προβλεπόμενο παράθυρο.

Χρήση:
  ML\\.venv\\Scripts\\python ML\\check_collection.py                  → η πιο πρόσφατη συνεδρία
  ML\\.venv\\Scripts\\python ML\\check_collection.py <session> [...]  → κωδικοί ή φάκελοι συνεδριών
  ML\\.venv\\Scripts\\python ML\\check_collection.py --all            → όλες οι συνεδρίες με τη σημερινή μορφή αρχείων

Οι παράμετροι (παράθυρο, όρια) διαβάζονται από το session_config.json της συνεδρίας (Βήμα 8).
Σε παλαιότερες συνεδρίες ισχύουν οι τιμές της σκηνής (DEFAULTS).

Τελειώνει με κωδικό 1 αν αποτύχει κάποιος έλεγχος.
"""

import bisect
import csv
import json
import math
import os
import random
import statistics
import sys
from pathlib import Path

DATA_ROOT = Path(os.environ["USERPROFILE"]) / "AppData" / "LocalLow" / "HO" / "VR MusePlore" / "ThesisData"

# Οι τιμές της σκηνής (Inspector), για συνεδρίες χωρίς session_config.json.
DEFAULTS = {"windowSeconds": 30.0, "computeInterval": 1.0, "minCoverage": 0.5, "stillSpeed": 0.15,
            "segmentLength": 1.0, "directionChangeAngle": 45.0, "nearDistance": 4.0, "maxGap": 1.0,
            "sampleInterval": 0.2, "gazeMaxDistance": 10.0}

HEADERS = {
    "samples.csv": "session_id,t,pos_x,pos_y,pos_z,yaw,pitch,nearest_exhibit,exhibit_dist,facing_angle,"
                   "gaze_exhibit,gaze_dist,area_id,teleport",
    "events.csv": "session_id,t,event,exhibit_id,area_id,value,pos_x,pos_y,pos_z",
    "features.csv": "session_id,t,window,coverage,valid,avg_speed,still_time,dir_changes,near_exhibit_time,"
                    "viewing_time,interactions,returns,time_since_intervention,area_id,nearest_exhibit,label,"
                    "label_age",
}

TOL_T = 0.0015      # οι χρόνοι γράφονται με 3 δεκαδικά
TOL_EDGE = 0.0015   # δείγμα ακριβώς στην άκρη του παραθύρου: η C# συγκρίνει σε float, εμείς σε στρογγυλεμένους χρόνους
TOL_TIME = 0.011    # χρόνοι χαρακτηριστικών με 2 δεκαδικά + άθροιση σε float
TOL_SPEED = 0.0015  # ταχύτητα με 3 δεκαδικά
BAND_DIST = 0.005   # η απόσταση γράφεται με 2 δεκαδικά: 4,00 στο αρχείο μπορεί να ήταν 3,996 ή 4,004
BAND_SPEED = 0.01   # η θέση γράφεται σε mm: η ταχύτητα ενός βήματος 0,2 s έχει αβεβαιότητα ~0,01 m/s
BAND_ANGLE = 0.1    # μοίρες: 1 mm σε τμήμα 1 m αλλάζει τη γωνία ~0,06°
BAND_SEG = 0.002    # m: μήκος τμήματος (1 mm σε κάθε άκρο)
JITTER = 0.0005     # m: μισό χιλιοστό, όσο κόβει η στρογγυλοποίηση της θέσης
JITTER_RUNS = 200
MIN_RUN = 0.5       # s: η ταχύτητα για τα «άλματα» μετριέται σε τουλάχιστον τόσο χρόνο (ένα δείγμα μπορεί να
                    # πάρει τη θέση ενός frame πριν, άρα σε διάστημα 0,03 s η ταχύτητα «φουσκώνει»)
MAX_STEP_SPEED = 5.0   # m/s ανάμεσα σε δύο δείγματα (ο simulator κινείται ~1 m/s)
MIN_EXACT = 0.85       # ελάχιστο ποσοστό γραμμών ίδιες χωρίς καμία μετατόπιση ορίου (ένα λάθος στον κώδικα
                       # θα άλλαζε τις περισσότερες γραμμές, όχι λίγες κοντά σε όρια)
MIN_INTERVALS = 25     # λιγότερα διαστήματα (συνεδρία ~5 s): το μέσο διάστημα δεν ελέγχεται

TIME_FEATURES = ["coverage", "still_time", "near_exhibit_time", "viewing_time"]
COUNT_FEATURES = ["interactions", "returns"]
ALL_FEATURES = ["coverage", "avg_speed", "still_time", "dir_changes", "near_exhibit_time", "viewing_time",
                "interactions", "returns"]


def num(s):
    return float(s) if s != "" else None


def read(folder, name):
    path = folder / name
    if not path.exists():
        return None, None, False
    raw = path.read_bytes()
    bom = raw.startswith(b"\xef\xbb\xbf")
    lines = list(csv.reader(raw.decode("utf-8-sig").splitlines()))
    return lines[0], lines[1:], bom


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


def delta_angle(a, b):
    """Όπως το Mathf.DeltaAngle: η μικρότερη διαφορά από το a στο b, σε (-180, 180]."""
    d = (b - a) % 360.0
    return d - 360.0 if d > 180.0 else d


def tracking_gaps(events):
    """Διαστήματα χωρίς tracking (tracking_lost → tracking_on), και πριν από το πρώτο tracking_on."""
    gaps, lost_at = [], 0.0
    for e in events:
        if e["event"] == "tracking_lost":
            lost_at = e["t"]
        elif e["event"] == "tracking_on" and lost_at is not None:
            gaps.append((lost_at, e["t"]))
            lost_at = None
    if lost_at is not None:
        gaps.append((lost_at, math.inf))
    return gaps


def tracking_periods(events, end):
    """Διαστήματα με tracking (tracking_on → tracking_lost ή τέλος)."""
    periods, on_at = [], None
    for e in events:
        if e["event"] == "tracking_on":
            on_at = e["t"]
        elif e["event"] == "tracking_lost" and on_at is not None:
            periods.append((on_at, e["t"]))
            on_at = None
    if on_at is not None:
        periods.append((on_at, end))
    return periods


def in_gaps(t0, t1, gaps):
    """Το διάστημα (t0, t1) περιέχει κάποια απώλεια tracking;"""
    return any(a < t1 + TOL_T and b > t0 - TOL_T for a, b in gaps)


# ---------------------------------------------------------------------------------------------
# Ανεξάρτητος υπολογισμός χαρακτηριστικών: ίδιοι κανόνες με τον FeatureExtractor (C#),
# γραμμένοι ξανά από την αρχή. Για τα όρια όπου η στρογγυλοποίηση του CSV δεν επιτρέπει
# ακριβή απάντηση (απόσταση ακριβώς 4,00 m, ταχύτητα ακριβώς 0,15 m/s) δίνει κάτω και πάνω όριο.
# ---------------------------------------------------------------------------------------------
def compute(samples, events, now, p, window=None, start_shift=0.0, include_end=True):
    window = p["windowSeconds"] if window is None else window
    start = now - window + start_shift
    ss = [s for s in samples if s["t"] >= start and (s["t"] <= now + TOL_EDGE if include_end else s["t"] < now - TOL_EDGE)]
    ee = [e for e in events if start <= e["t"] <= now + TOL_EDGE]

    cov = path_len = path_time = 0.0
    still_lo = still_hi = near_lo = near_hi = view = 0.0
    changes = 0
    has_heading, ref_heading = False, 0.0
    seg = (ss[0]["x"], ss[0]["z"]) if ss else (0.0, 0.0)

    for a, b in zip(ss, ss[1:]):
        dt = b["t"] - a["t"]
        if dt <= 0 or dt > p["maxGap"] or b["teleport"]:
            seg = (b["x"], b["z"])
            if 0 < dt <= p["maxGap"]:
                cov += dt
            continue
        cov += dt

        if b["dist"] >= 0:
            if b["dist"] <= p["nearDistance"] - BAND_DIST:
                near_lo += dt
            if b["dist"] <= p["nearDistance"] + BAND_DIST:
                near_hi += dt
        if b["gaze"]:
            view += dt

        d = math.hypot(b["x"] - a["x"], b["z"] - a["z"])
        path_len += d
        path_time += dt
        speed = d / dt
        if speed < p["stillSpeed"] - BAND_SPEED:
            still_lo += dt
        if speed < p["stillSpeed"] + BAND_SPEED:
            still_hi += dt

        sx, sz = b["x"] - seg[0], b["z"] - seg[1]
        if sx * sx + sz * sz >= p["segmentLength"] ** 2:
            heading = math.degrees(math.atan2(sx, sz))
            if not has_heading:
                ref_heading, has_heading = heading, True
            elif abs(delta_angle(ref_heading, heading)) >= p["directionChangeAngle"]:
                changes += 1
                ref_heading = heading
            seg = (b["x"], b["z"])

    return {
        "coverage": (cov, cov),
        "avg_speed": ((path_len / path_time) if path_time > 0 else 0.0,) * 2,
        "still_time": (still_lo, still_hi),
        "dir_changes": (changes, changes),
        "near_exhibit_time": (near_lo, near_hi),
        "viewing_time": (view, view),
        "interactions": (sum(1 for e in ee if e["event"] == "info_open"),) * 2,
        "returns": (sum(1 for e in ee if e["event"] == "area_enter" and (e["value"] or 0) >= 2),) * 2,
    }


def tolerance(name):
    if name == "avg_speed":
        return TOL_SPEED
    if name in TIME_FEATURES:
        return TOL_TIME
    return 0


def mismatches(row, calc):
    """Ποια χαρακτηριστικά της γραμμής βγαίνουν έξω από [κάτω − ανοχή, πάνω + ανοχή]."""
    bad = []
    for name in ALL_FEATURES:
        lo, hi = calc[name]
        v, tol = row[name], tolerance(name)
        if not (lo - tol <= v <= hi + tol):
            bad.append(name)
    return bad


def recompute_row(samples, events, row, p, window=None, boundary=True):
    """Δοκιμάζει τις δύο ερμηνείες για τα δείγματα ακριβώς στις άκρες του παραθύρου και κρατά την καλύτερη.
    Επιστρέφει (υπολογισμός, χαρακτηριστικά που διαφέρουν, «μόνο στο όριο»)."""
    best = None
    for shift in (0.0, -TOL_EDGE, TOL_EDGE):
        for inc in (True, False):
            calc = compute(samples, events, row["t"], p, window, shift, inc)
            bad = mismatches(row, calc)
            if best is None or len(bad) < len(best[1]):
                best = (calc, bad, False)
            if not bad:
                return best
    if boundary and best[1] == ["dir_changes"]:
        # Οι αλλαγές κατεύθυνσης κρίνονται σε όρια (45°, 1 m). Η θέση γράφεται σε mm, άρα μια γωνία 44,96°
        # ή ένα τμήμα 0,9995 m μπορεί στη C# να ήταν από την άλλη πλευρά. Αν η τιμή της C# βγαίνει με όριο
        # μετατοπισμένο ελάχιστα (±BAND_ANGLE, ±BAND_SEG), η διαφορά οφείλεται στη στρογγυλοποίηση.
        for da in (0.0, -BAND_ANGLE, BAND_ANGLE):
            for dl in (0.0, -BAND_SEG, BAND_SEG):
                q = dict(p, directionChangeAngle=p["directionChangeAngle"] + da, segmentLength=p["segmentLength"] + dl)
                for shift in (0.0, -TOL_EDGE, TOL_EDGE):
                    for inc in (True, False):
                        calc = compute(samples, events, row["t"], q, window, shift, inc)
                        if not mismatches(row, calc):
                            return calc, [], True
        # Όταν δύο ή περισσότερα όρια συμπίπτουν, η μετατόπιση ενός ορίου δεν αρκεί: δοκιμάζουμε θέσεις
        # «κουνημένες» τυχαία κατά ±0,5 mm (όσο κόβει η στρογγυλοποίηση). Αν η τιμή της C# είναι μέσα στο
        # εύρος που δίνουν, η διαφορά οφείλεται στη στρογγυλοποίηση.
        rng = random.Random(int(row["t"] * 1000))
        window_s = [x for x in samples if row["t"] - (window or p["windowSeconds"]) - 1 <= x["t"] <= row["t"] + 1]
        values = set()
        for _ in range(JITTER_RUNS):
            moved = [dict(x, x=x["x"] + rng.uniform(-JITTER, JITTER), z=x["z"] + rng.uniform(-JITTER, JITTER))
                     for x in window_s]
            for inc in (True, False):
                values.add(compute(moved, events, row["t"], p, window, 0.0, inc)["dir_changes"][0])
        if min(values) <= row["dir_changes"] <= max(values):
            calc = dict(best[0], dir_changes=(min(values), max(values)))
            return calc, [], True
    return best


# ---------------------------------------------------------------------------------------------
def check_session(folder):
    sid = folder.name
    print(f"\nΣυνεδρία {sid}")
    rep = Report()

    # ---- Α. Αρχεία και στήλες ----
    data = {}
    for name, header in HEADERS.items():
        head, rows, bom = read(folder, name)
        if head is None:
            rep.check(f"Α {name} υπάρχει", False, "λείπει")
            continue
        n_cols = len(header.split(","))
        rep.check(f"Α {name}: επικεφαλίδα, {n_cols} στήλες σε όλες τις {len(rows)} γραμμές, UTF-8 χωρίς BOM",
                  ",".join(head) == header and all(len(r) == n_cols for r in rows) and not bom)
        rep.check(f"Α {name}: ίδιος κωδικός συνεδρίας", all(r[0] == sid for r in rows))
        data[name] = [dict(zip(head, r)) for r in rows]
    if len(data) < 3:
        print("  Λείπουν αρχεία, οι υπόλοιποι έλεγχοι παραλείπονται.")
        return rep

    # ---- Παράμετροι: της ίδιας της συνεδρίας, αλλιώς της σκηνής ----
    p = dict(DEFAULTS)
    sc_path = folder / "session_config.json"
    if sc_path.exists():
        sc = json.loads(sc_path.read_text(encoding="utf-8-sig"))
        p.update(sc.get("features") or {})
        p.update({k: v for k, v in (sc.get("sampling") or {}).items() if k in p})
        source = "session_config.json"
    else:
        source = "προεπιλογές της σκηνής"
    print(f"  Παράμετροι ({source}): παράθυρο {p['windowSeconds']:g} s, υπολογισμός κάθε {p['computeInterval']:g} s, "
          f"δείγμα κάθε {p['sampleInterval']:.2g} s, κοντά ≤ {p['nearDistance']:g} m, ακινησία < {p['stillSpeed']:.2g} m/s")

    try:
        samples = [{"t": float(r["t"]), "x": float(r["pos_x"]), "y": float(r["pos_y"]), "z": float(r["pos_z"]),
                    "yaw": float(r["yaw"]), "near": r["nearest_exhibit"], "dist": float(r["exhibit_dist"]),
                    "gaze": r["gaze_exhibit"], "gaze_dist": float(r["gaze_dist"]), "area": r["area_id"],
                    "teleport": r["teleport"] == "1"} for r in data["samples.csv"]]
        events = [{"t": float(r["t"]), "event": r["event"], "exhibit": r["exhibit_id"], "area": r["area_id"],
                   "value": num(r["value"]), "x": float(r["pos_x"]), "z": float(r["pos_z"])}
                  for r in data["events.csv"]]
        feats = [{**{k: float(r[k]) for k in ["t", "window", "coverage", "avg_speed"] + ALL_FEATURES[2:]},
                  "valid": r["valid"], "area": r["area_id"]} for r in data["features.csv"]]
        parsed = all(math.isfinite(s[k]) for s in samples for k in ("t", "x", "y", "z", "yaw", "dist"))
    except ValueError as e:
        rep.check("Α όλοι οι αριθμοί διαβάζονται (τελεία ως υποδιαστολή)", False, str(e))
        return rep
    rep.check("Α όλοι οι αριθμοί διαβάζονται (τελεία ως υποδιαστολή, πεπερασμένοι)", parsed)

    gaps = tracking_gaps(events)
    end = events[-1]["t"] if events else 0.0

    # ---- Β. Θέσεις και χρόνοι (samples.csv) ----
    if samples:
        steps = [b["t"] - a["t"] for a, b in zip(samples, samples[1:])]
        rep.check("Β χρόνος δειγμάτων αυστηρά αύξων", all(d > 0 for d in steps))

        normal = [d for d, a in zip(steps, samples) if d <= p["maxGap"]]
        mean = statistics.mean(normal) if normal else 0.0
        if len(normal) < MIN_INTERVALS:
            print(f"  —    Β μέσο διάστημα δειγμάτων: δεν εφαρμόζεται ({len(normal)} διαστήματα)")
        else:
            rep.check(f"Β μέσο διάστημα δειγμάτων ≈ {p['sampleInterval']:.2g} s (±5%)",
                      abs(mean - p["sampleInterval"]) <= 0.05 * p["sampleInterval"],
                      f"μέσο {mean:.3f} s, διάμεσο {statistics.median(normal):.3f} s, "
                      f"μέγιστο {max(normal):.3f} s σε {len(steps)} διαστήματα")

        long_gaps = [(a["t"], b["t"]) for a, b in zip(samples, samples[1:]) if b["t"] - a["t"] > p["maxGap"]]
        unexplained = [g for g in long_gaps if not in_gaps(g[0], g[1], gaps)]
        rep.check(f"Β κενά > {p['maxGap']:g} s μόνο όταν χάθηκε το tracking", not unexplained,
                  f"{len(long_gaps)} κενά" + (f", ανεξήγητα: {unexplained[:3]}" if unexplained else ""))

        inside = [s["t"] for s in samples if any(a + TOL_T < s["t"] < b - TOL_T for a, b in gaps)]
        rep.check("Β κανένα δείγμα όσο δεν υπάρχει tracking", not inside,
                  f"{len(gaps)} απώλειες" + (f", δείγματα: {inside[:3]}" if inside else ""))

        # Ταχύτητα σε διαστήματα ≥ MIN_RUN, χωρίς κενό ή τηλεμεταφορά ανάμεσα.
        runs, j = [], 0
        for i, a in enumerate(samples):
            j = max(j, i + 1)
            while j < len(samples) and samples[j]["t"] - a["t"] < MIN_RUN:
                j += 1
            if j >= len(samples):
                break
            part = samples[i:j + 1]
            if any(y["t"] - x["t"] > p["maxGap"] or y["teleport"] for x, y in zip(part, part[1:])):
                continue
            b = samples[j]
            runs.append((a["t"], math.hypot(b["x"] - a["x"], b["z"] - a["z"]) / (b["t"] - a["t"])))
        fast = [(round(t, 3), round(v, 2)) for t, v in runs if v > MAX_STEP_SPEED]
        top = max((v for _, v in runs), default=0.0)
        rep.check(f"Β κανένα «άλμα» θέσης > {MAX_STEP_SPEED:g} m/s (σε διαστήματα ≥ {MIN_RUN:g} s) εκτός από τηλεμεταφορά",
                  not fast, f"μέγιστη ταχύτητα {top:.2f} m/s"
                  + (f", {len(fast)} άλματα από {fast[0][0]} έως {fast[-1][0]} s" if fast else ""))

        ok_dist = all((s["dist"] >= 0) == (s["near"] != "") for s in samples)
        ok_gaze = all((0 <= s["gaze_dist"] <= p["gazeMaxDistance"] + 0.01) if s["gaze"] else s["gaze_dist"] < 0
                      for s in samples)
        rep.check("Β απόσταση από έκθεμα ≥ 0 μόνο όταν υπάρχει έκθεμα", ok_dist)
        rep.check(f"Β βλέμμα: απόσταση 0–{p['gazeMaxDistance']:g} m όταν κοιτάει έκθεμα, −1 αλλιώς", ok_gaze,
                  f"{sum(1 for s in samples if s['gaze'])} / {len(samples)} δείγματα με βλέμμα σε έκθεμα")

        # Περιοχή του δείγματος = η περιοχή του τελευταίου area_enter (ίδιο frame: ή η προηγούμενη).
        enters = [e for e in events if e["event"] == "area_enter"]
        wrong, k, current, previous = [], 0, "", ""
        for s in samples:
            while k < len(enters) and enters[k]["t"] <= s["t"] + TOL_T:
                previous, current = current, enters[k]["area"]
                k += 1
            same_frame = k > 0 and abs(enters[k - 1]["t"] - s["t"]) <= TOL_T
            if s["area"] != current and not (same_frame and s["area"] == previous):
                if not (s["area"] == "" and k == 0):
                    wrong.append(s["t"])
        empty_start = sum(1 for s in samples if s["area"] == "")
        rep.check("Β περιοχή κάθε δείγματος = περιοχή του τελευταίου area_enter", not wrong,
                  f"{len(enters)} είσοδοι, {empty_start} δείγματα χωρίς περιοχή πριν από την πρώτη"
                  + (f", λάθος: {wrong[:3]}" if wrong else ""))
    else:
        tracked = sum(min(b, end) - a for a, b in tracking_periods(events, end))
        rep.check("Β κανένα δείγμα: tracking συνολικά < 1 s (δεν πρόλαβε να ληφθεί δείγμα)", tracked < 1.0,
                  f"κενό samples.csv, tracking {tracked:.2f} s")

    # ---- Γ. Γεγονότα (events.csv) ----
    rep.check("Γ χρόνος γεγονότων αύξων", all(b["t"] >= a["t"] for a, b in zip(events, events[1:])))
    rep.check("Γ πρώτο γεγονός session_start στο 0", bool(events) and events[0]["event"] == "session_start"
              and events[0]["t"] == 0.0)
    ended = bool(events) and events[-1]["event"] == "session_end"
    rep.check("Γ τελευταίο γεγονός session_end", ended, "" if ended else "η συνεδρία δεν έκλεισε κανονικά")

    def pairs(open_name, close_name, key):
        """Τα open/close εναλλάσσονται, και το value του close = διάρκεια."""
        errors, opened, n = [], None, 0
        for e in events:
            if e["event"] == open_name:
                if opened is not None:
                    errors.append(f"{open_name} χωρίς {close_name} στο {opened['t']:.3f}")
                opened = e
            elif e["event"] == close_name:
                n += 1
                if opened is None:
                    errors.append(f"{close_name} χωρίς {open_name} στο {e['t']:.3f}")
                else:
                    if key(e) != key(opened):
                        errors.append(f"άλλο αντικείμενο στο {e['t']:.3f}")
                    if e["value"] is None or abs(e["value"] - (e["t"] - opened["t"])) > 2 * TOL_T:
                        errors.append(f"διάρκεια {e['value']} ≠ {e['t'] - opened['t']:.3f} στο {e['t']:.3f}")
                opened = None
        return n, errors

    n, err = pairs("area_enter", "area_exit", lambda e: e["area"])
    rep.check("Γ area_enter / area_exit εναλλάσσονται, value του area_exit = χρόνος στην περιοχή", not err,
              f"{n} έξοδοι" + (f", {err[:2]}" if err else ""))

    visits, bad_visit = {}, []
    for e in events:
        if e["event"] == "area_enter":
            visits[e["area"]] = visits.get(e["area"], 0) + 1
            if e["value"] != visits[e["area"]]:
                bad_visit.append(e["t"])
    rep.check("Γ value του area_enter = αριθμός επίσκεψης (2+ = επιστροφή)", not bad_visit,
              f"{sum(v - 1 for v in visits.values())} επιστροφές" + (f", λάθος: {bad_visit[:3]}" if bad_visit else ""))

    n, err = pairs("info_open", "info_close", lambda e: e["exhibit"])
    if events and events[-1]["event"] == "session_end":
        # Πάνελ ανοιχτό στο Stop: ένα info_open χωρίς info_close στο τέλος επιτρέπεται.
        err = [x for x in err if "χωρίς info_close" not in x]
    rep.check("Γ info_open / info_close εναλλάσσονται, value του info_close = χρόνος με ανοιχτό πάνελ", not err,
              f"{n} κλεισίματα" + (f", {err[:2]}" if err else ""))

    selects = [e for e in events if e["event"] == "exhibit_select"]
    # Εξαίρεση: το info_close που γράφεται στο Stop (πάνελ ανοιχτό στο τέλος), μαζί με το session_end.
    stop_t = events[-1]["t"] if ended else None
    lonely = [e["t"] for e in events if e["event"] in ("info_open", "info_close")
              and not (e["event"] == "info_close" and stop_t is not None and abs(e["t"] - stop_t) <= TOL_T)
              and not any(s["exhibit"] == e["exhibit"] and abs(s["t"] - e["t"]) <= 0.05 for s in selects)]
    rep.check("Γ κάθε info_open / info_close έχει exhibit_select του ίδιου εκθέματος την ίδια στιγμή", not lonely,
              f"{len(selects)} επιλογές" + (f", χωρίς επιλογή: {lonely[:3]}" if lonely else ""))

    tr = [e["event"] for e in events if e["event"] in ("tracking_on", "tracking_lost")]
    rep.check("Γ tracking_on / tracking_lost εναλλάσσονται", all(a != b for a, b in zip(tr, tr[1:])),
              f"{tr.count('tracking_lost')} απώλειες")

    # Θέση γεγονότος = θέση του κεφαλιού εκείνη τη στιγμή (το κοντινότερο δείγμα, ≤ 0,3 s).
    far = []
    if samples:
        times = [s["t"] for s in samples]
        for e in events:
            if in_gaps(e["t"], e["t"], gaps) or e["event"] in ("session_start", "session_end", "tracking_lost",
                                                               "tracking_on"):
                continue
            i = bisect.bisect_left(times, e["t"])
            near = [samples[j] for j in (i - 1, i) if 0 <= j < len(samples) and abs(samples[j]["t"] - e["t"]) <= 0.3]
            if near and min(math.hypot(s["x"] - e["x"], s["z"] - e["z"]) for s in near) > 0.5:
                far.append(e["t"])
    rep.check("Γ θέση κάθε γεγονότος ≤ 0,5 m από τη θέση των δειγμάτων της ίδιας στιγμής", not far,
              f"{len(far)} μακριά" if far else "")

    # ---- Δ. Χαρακτηριστικά (features.csv) ----
    if feats:
        fsteps = [b["t"] - a["t"] for a, b in zip(feats, feats[1:])]
        rep.check(f"Δ υπολογισμός κάθε {p['computeInterval']:g} s (διάμεσο ±5%, κανένα κενό > 1,5 s)",
                  len(fsteps) < 5 or (abs(statistics.median(fsteps) - p["computeInterval"]) <= 0.05 * p["computeInterval"]
                                 and max(fsteps) <= 1.5 * p["computeInterval"]),
                  f"{len(feats)} γραμμές σε {end:.1f} s, διάμεσο {statistics.median(fsteps) if fsteps else 0:.3f} s, "
                  f"μέγιστο {max(fsteps) if fsteps else 0:.3f} s")
        rep.check(f"Δ στήλη window = {p['windowSeconds']:g} s και κάλυψη ≤ παράθυρο σε κάθε γραμμή",
                  all(f["window"] == p["windowSeconds"] and f["coverage"] <= p["windowSeconds"] + 0.01 for f in feats))
        need = p["minCoverage"] * p["windowSeconds"]
        rep.check(f"Δ valid = 1 ακριβώς όταν κάλυψη ≥ {need:g} s",
                  all((f["valid"] == "1") == (f["coverage"] >= need) or abs(f["coverage"] - need) <= 0.005
                      for f in feats),
                  f"{sum(1 for f in feats if f['valid'] == '1')} / {len(feats)} έγκυρες")

        # Ο κύριος έλεγχος: ανεξάρτητος επανυπολογισμός.
        results = [recompute_row(samples, events, f, p) for f in feats]
        ok_rows = sum(1 for _, bad, _ in results if not bad)
        edge_rows = sum(1 for _, bad, edge in results if not bad and edge)
        per = {name: sum(1 for _, bad, _ in results if name in bad) for name in ALL_FEATURES}
        worst = {}
        for f, (calc, bad, _) in zip(feats, results):
            for name in bad:
                lo, hi = calc[name]
                worst[name] = max(worst.get(name, 0), min(abs(f[name] - lo), abs(f[name] - hi)))
        exact = (ok_rows - edge_rows) / len(feats)
        rep.check(f"Δ επανυπολογισμός σε Python από τα δείγματα: όλες οι γραμμές ίδιες σε όλα τα 8 χαρακτηριστικά "
                  f"(≥ {MIN_EXACT:.0%} χωρίς καμία μετατόπιση ορίου)",
                  ok_rows == len(feats) and exact >= MIN_EXACT,
                  f"{ok_rows} / {len(feats)} ίδιες, ακριβώς {exact:.1%}, {edge_rows} με αλλαγές κατεύθυνσης "
                  f"που εξηγούνται από τη στρογγυλοποίηση της θέσης"
                  + ("" if not worst else "; διαφορές: " + ", ".join(
                      f"{n} {per[n]} γρ. έως {worst[n]:.3g}" for n in ALL_FEATURES if per[n])))

        # Το παράθυρο: με άλλο μήκος η συμφωνία πρέπει να πέφτει αισθητά.
        # Μόνο γραμμές όπου και το μεγαλύτερο παράθυρο χωρά ολόκληρο μέσα στη συνεδρία.
        comparable = [f for f in feats if f["valid"] == "1" and f["t"] >= p["windowSeconds"] + 10]
        if comparable:
            scores = {}
            for w in (p["windowSeconds"] - 10, p["windowSeconds"], p["windowSeconds"] + 10):
                scores[w] = sum(1 for f in comparable
                                if not recompute_row(samples, events, f, p, w, boundary=False)[1]) / len(comparable)
            best = max(scores, key=scores.get)
            moving = sum(1 for f in comparable if f["avg_speed"] > 0.05)
            rep.check(f"Δ τα χαρακτηριστικά ταιριάζουν με παράθυρο {p['windowSeconds']:g} s και όχι με "
                      f"{p['windowSeconds'] - 10:g} ή {p['windowSeconds'] + 10:g} s",
                      best == p["windowSeconds"] and (moving < 10 or all(
                          scores[w] < scores[best] - 0.2 for w in scores if w != best)),
                      ", ".join(f"{w:g} s: {v:.0%}" for w, v in scores.items()))
        else:
            print(f"  —    Δ μήκος παραθύρου: δεν εφαρμόζεται (καμία έγκυρη γραμμή μετά τα {p['windowSeconds'] + 10:g} s)")

        # Ενημέρωση κατά την περιήγηση: η περιοχή των χαρακτηριστικών = η περιοχή του τελευταίου δείγματος
        # μέσα στο παράθυρο (κενή, αν το παράθυρο δεν έχει κανένα δείγμα, π.χ. σε μεγάλη απώλεια tracking).
        lag = []
        for f in feats:
            before = [s for s in samples if f["t"] - p["windowSeconds"] - TOL_EDGE <= s["t"] <= f["t"] + TOL_EDGE]
            expected = {before[-1]["area"]} if before else {""}
            if len(before) > 1:
                expected.add(before[-2]["area"])   # δείγμα στο ίδιο frame με τον υπολογισμό
            if before and abs(before[0]["t"] - (f["t"] - p["windowSeconds"])) <= TOL_EDGE:
                expected.add("")                   # το μόνο δείγμα, ακριβώς στην άκρη του παραθύρου
            if f["area"] not in expected:
                lag.append(f["t"])
        changes = sum(1 for a, b in zip(feats, feats[1:]) if a["avg_speed"] != b["avg_speed"]
                      or a["still_time"] != b["still_time"] or a["viewing_time"] != b["viewing_time"])
        rep.check("Δ ενημέρωση κατά την περιήγηση: περιοχή = περιοχή του τελευταίου δείγματος, τιμές που αλλάζουν",
                  not lag and (len(samples) < 10 or changes > 0),
                  f"{changes} / {max(len(feats) - 1, 0)} διαδοχικές γραμμές με αλλαγή"
                  + (f", καθυστέρηση: {lag[:3]}" if lag else ""))

        # ---- Ε. Ανεπαρκή δεδομένα ----
        early = [f for f in feats if f["t"] < need]
        rep.check(f"Ε πριν από τα {need:g} s δεν υπάρχουν αρκετά δεδομένα: valid = 0", all(f["valid"] == "0" for f in early),
                  f"{len(early)} γραμμές στην αρχή")
        # Όσο δεν υπάρχει tracking δεν έρχονται δείγματα: ο υπολογισμός συνεχίζει κάθε 1 s, η κάλυψη
        # μόνο μειώνεται, και μετά από ένα ολόκληρο παράθυρο χωρίς δείγματα γίνεται 0 (valid = 0).
        bad_loss, in_loss = [], 0
        for a, b in gaps:
            rows = [f for f in feats if a + TOL_EDGE < f["t"] < min(b, end) - TOL_EDGE]
            in_loss += len(rows)
            if any(y["coverage"] > x["coverage"] + TOL_TIME for x, y in zip(rows, rows[1:])):
                bad_loss.append(f"κάλυψη αυξάνεται στο {a:.1f}")
            if any(f["t"] > a + p["windowSeconds"] + p["computeInterval"] and (f["coverage"] > 0 or f["valid"] == "1")
                   for f in rows):
                bad_loss.append(f"παλιά δεδομένα μετά από {p['windowSeconds']:g} s στο {a:.1f}")
        loss_time = sum(min(b, end) - a for a, b in gaps if min(b, end) > a)
        rep.check("Ε χωρίς tracking: ο υπολογισμός συνεχίζει, η κάλυψη μόνο μειώνεται, μετά από ένα παράθυρο valid = 0",
                  not bad_loss, f"{len(gaps)} απώλειες, {loss_time:.1f} s, {in_loss} γραμμές"
                  + (f", {bad_loss[:2]}" if bad_loss else ""))

        head, rows, _ = read(folder, "decisions.csv")
        if head is not None:
            dec = {round(float(r[1]), 3): dict(zip(head, r)) for r in rows if r[2] == "auto"}
            invalid = [f for f in feats if f["valid"] == "0"]
            bad = [f["t"] for f in invalid if round(f["t"], 3) in dec and not (
                dec[round(f["t"], 3)]["category"] == "unknown"
                and dec[round(f["t"], 3)]["reason"] in ("features_invalid", "policy_on_demand"))]
            found = sum(1 for f in invalid if round(f["t"], 3) in dec)
            rep.check("Ε με valid = 0: κατηγορία unknown και καμία αυτόματη παρέμβαση (features_invalid)",
                      not bad and found == len(invalid),
                      f"{found} / {len(invalid)} γραμμές με αξιολόγηση" + (f", λάθος: {bad[:3]}" if bad else ""))
    else:
        rep.check("Δ features.csv χωρίς γραμμές", False)

    return rep


def current_format(folder):
    """Συνεδρίες με τη σημερινή μορφή αρχείων (Φάση 4 και μετά)."""
    head, _, _ = read(folder, "features.csv")
    s_head, _, _ = read(folder, "samples.csv")
    return head is not None and s_head is not None and ",".join(head) == HEADERS["features.csv"] \
        and ",".join(s_head) == HEADERS["samples.csv"]


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    args = sys.argv[1:]

    if "--all" in args:
        folders = [p for p in sorted(DATA_ROOT.iterdir()) if p.is_dir() and current_format(p)]
    elif args:
        folders = [Path(a) if Path(a).is_dir() else DATA_ROOT / a for a in args]
    else:
        folders = [max((p for p in DATA_ROOT.iterdir() if p.is_dir()), key=lambda p: p.name)]

    total = Report()
    failed = []
    for folder in folders:
        r = check_session(folder)
        total.passed += r.passed
        total.failed += r.failed
        if r.failed:
            failed.append(folder.name)

    print(f"\nΣΥΝΟΛΟ: {total.passed} / {total.passed + total.failed} έλεγχοι σε {len(folders)} συνεδρίες")
    if failed:
        print("Με λάθη: " + ", ".join(failed))
    sys.exit(1 if total.failed else 0)


if __name__ == "__main__":
    main()
