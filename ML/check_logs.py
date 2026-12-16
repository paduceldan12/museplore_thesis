"""
Έλεγχος καταγραφής (Βήμα 7, και «Έλεγχος καταγραφής» του Βήματος 9).

Ελέγχει ότι τα αρχεία μιας συνεδρίας είναι πλήρη και συμφωνούν μεταξύ τους:
  decisions.csv     (κάθε αξιολόγηση του μηχανισμού)
  interventions.csv (κάθε παρέμβαση που εμφανίστηκε)
  events.csv        (γεγονότα)
  features.csv      (χαρακτηριστικά ανά 1 s)

Χρήση:
  ML\\.venv\\Scripts\\python ML\\check_logs.py                   → η πιο πρόσφατη συνεδρία
  ML\\.venv\\Scripts\\python ML\\check_logs.py <session> [...]   → κωδικοί ή φάκελοι συνεδριών
  επιλογή --window 60: το παράθυρο της επόμενης αλληλεπίδρασης (χωρίς αυτή: από το session_config.json, αλλιώς 60)

Τα όρια (πλήθος, διάστημα, επανάληψη) διαβάζονται από το session_config.json της συνεδρίας (Βήμα 8).
Σε παλαιότερες συνεδρίες, από το timing_config.json του project, μόνο αν η πολιτική ταιριάζει.

Τελειώνει με κωδικό 1 αν αποτύχει κάποιος έλεγχος.
"""

import csv
import json
import os
import sys
from pathlib import Path

ML_DIR = Path(__file__).resolve().parent
PROJECT = ML_DIR.parent
CONFIG_FILE = PROJECT / "Assets" / "Thesis" / "Data" / "timing_config.json"
DATA_ROOT = Path(os.environ["USERPROFILE"]) / "AppData" / "LocalLow" / "HO" / "VR MusePlore" / "ThesisData"

TOL = 0.0015       # τα αρχεία γράφουν 3 δεκαδικά
TOL_FRAME = 0.05   # ίδιο frame, ίσως από άλλο ρολόι (χρόνος χαρακτηριστικών / χρόνος γεγονότος)

HEADERS = {
    "decisions.csv": "session_id,t,kind,policy,area_id,exhibit_id,valid,avg_speed,still_time,dir_changes,"
                     "viewing_time,interactions,returns,category,category_age,interacting,decision,reason,"
                     "intervention_id",
    "interventions.csv": "session_id,intervention_id,type,trigger,policy,area_id,exhibit_id,category,"
                         "target_exhibits,shown_t,response,response_t,response_time,content_closed_t,read_time,"
                         "followup_exhibit,followup_event,followup_t,followup_delay",
    "events.csv": "session_id,t,event,exhibit_id,area_id,value,pos_x,pos_y,pos_z",
    "features.csv": "session_id,t,window,coverage,valid,avg_speed,still_time,dir_changes,near_exhibit_time,"
                    "viewing_time,interactions,returns,time_since_intervention,area_id,nearest_exhibit,label,"
                    "label_age",
}

REASONS_NONE = {"policy_on_demand", "features_invalid", "intervention_active", "interacting", "max_reached",
                "min_interval", "area_not_allowed", "no_category", "category_unstable", "category_no_types",
                "no_candidate", "no_fixed_point", "dwell_short", "already_shown", "no_help_content"}
REASONS_SHOW = {"rules_passed", "help_request"}
RESPONSES = {"accepted", "dismissed", "closed", "no_response", "superseded", "open_at_end"}
RESPONSE_EVENTS = {"intervention_" + x for x in RESPONSES - {"open_at_end"}}
FEATURES = ["avg_speed", "still_time", "dir_changes", "viewing_time", "interactions", "returns"]


def num(s):
    return float(s) if s != "" else None


def close(a, b, tol=TOL):
    return a is not None and b is not None and abs(a - b) <= tol


def read(folder, name):
    path = folder / name
    if not path.exists():
        return None, None
    with open(path, encoding="utf-8", newline="") as f:
        lines = list(csv.reader(f))
    return lines[0], lines[1:]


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


def check_session(folder, window, config):
    sid = folder.name
    print(f"\nΣυνεδρία {sid}")
    rep = Report()

    # ---- Α. Αρχεία και στήλες ----
    data = {}
    for name, header in HEADERS.items():
        head, rows = read(folder, name)
        if head is None:
            rep.check(f"Α {name} υπάρχει", False, "λείπει")
            continue
        data[name] = [dict(zip(head, r)) for r in rows]
        n_cols = len(header.split(","))
        rep.check(f"Α {name}: επικεφαλίδα και {n_cols} στήλες σε όλες τις {len(rows)} γραμμές",
                  ",".join(head) == header and all(len(r) == n_cols for r in rows))
        rep.check(f"Α {name}: ίδιος κωδικός συνεδρίας", all(r[0] == sid for r in rows))
    if len(data) < 4:
        print("  Λείπουν αρχεία, οι υπόλοιποι έλεγχοι παραλείπονται.")
        return rep

    dec, itv, ev, feat = data["decisions.csv"], data["interventions.csv"], data["events.csv"], data["features.csv"]

    # ---- Ρυθμίσεις: της ίδιας της συνεδρίας (Βήμα 8), αλλιώς του project ----
    sc_path = folder / "session_config.json"
    if sc_path.exists():
        sc = json.loads(sc_path.read_text(encoding="utf-8-sig"))
        config = sc.get("timing") or {}
        print(f"  Ρυθμίσεις της συνεδρίας: πολιτική {config.get('policy')}, από {sc.get('timingSource')}"
              + (f" ({sc.get('timingError')})" if sc.get("timingError") else ""))
        policies = {d["policy"] for d in dec}
        rep.check("Α session_config.json: ίδιος κωδικός συνεδρίας και ίδια πολιτική με το decisions.csv",
                  sc.get("sessionId") == sid and policies <= {config.get("policy")},
                  f"{config.get('policy')}, από {sc.get('timingSource')}")
        session_window = (sc.get("sampling") or {}).get("followupWindow", -1)
        if window is None and session_window and session_window > 0:
            window = session_window
    else:
        print("  Χωρίς session_config.json (συνεδρία πριν από το Βήμα 8): τα όρια ελέγχονται με το "
              f"{CONFIG_FILE.name} του project, μόνο αν η πολιτική ταιριάζει.")
    if window is None:
        window = 60.0

    auto = [d for d in dec if d["kind"] == "auto"]
    help_ = [d for d in dec if d["kind"] == "help"]
    shows = [d for d in dec if d["decision"] == "show"]
    ev_shown = [e for e in ev if e["event"] == "intervention_shown"]
    end_t = max(num(e["t"]) for e in ev)

    # ---- Β. decisions.csv: κάθε αξιολόγηση ----
    rep.check("Β Μία αυτόματη αξιολόγηση για κάθε γραμμή του features.csv",
              len(auto) == len(feat) and all(close(num(a["t"]), num(f["t"])) for a, f in zip(auto, feat)),
              f"{len(auto)} / {len(feat)}")
    same = sum(all(a[c] == f[c] for c in FEATURES) and (a["valid"] == f["valid"]) for a, f in zip(auto, feat))
    rep.check("Β Ίδια χαρακτηριστικά με το features.csv (6 χαρακτηριστικά και valid)", same == len(feat),
              f"{same} / {len(feat)}")
    times = [num(d["t"]) for d in dec]
    rep.check("Β Ο χρόνος δεν πάει ποτέ πίσω", all(b >= a - TOL for a, b in zip(times, times[1:])))
    gaps = [num(b["t"]) - num(a["t"]) for a, b in zip(auto, auto[1:])]
    rep.check("Β Χωρίς κενά στις αυτόματες αξιολογήσεις (≤ 1,5 s)", all(g <= 1.5 for g in gaps),
              f"μέγιστο {max(gaps):.3f} s" if gaps else "")
    rep.check("Β Μία πολιτική σε όλη τη συνεδρία", len({d["policy"] for d in dec}) == 1,
              ", ".join(sorted({d["policy"] for d in dec})))
    rep.check("Β Γνωστοί λόγοι, «show» ⇔ κωδικός παρέμβασης",
              all((d["decision"] == "show" and d["reason"] in REASONS_SHOW and d["intervention_id"] != "") or
                  (d["decision"] == "none" and d["reason"] in REASONS_NONE and d["intervention_id"] == "")
                  for d in dec))

    # ---- Γ. Εμφανίσεις: ίδιες στα τρία αρχεία ----
    rep.check("Γ Εμφανίσεις: decisions = events = interventions",
              len(shows) == len(ev_shown) == len(itv), f"{len(shows)} / {len(ev_shown)} / {len(itv)}")
    itv_sorted = sorted(itv, key=lambda r: num(r["shown_t"]))
    rep.check("Γ interventions.csv σε σειρά εμφάνισης", itv == itv_sorted)
    rep.check("Γ Ίδιοι χρόνοι και κωδικοί εμφάνισης",
              len(shows) == len(itv) and all(
                  close(num(s["t"]), num(r["shown_t"]), TOL_FRAME) and s["intervention_id"] == r["intervention_id"] and
                  s["kind"] == r["trigger"] for s, r in zip(shows, itv_sorted)) and
              all(close(num(e["t"]), num(r["shown_t"])) for e, r in zip(ev_shown, itv_sorted)))
    rep.check("Γ Κάθε αίτηση βοήθειας στο decisions.csv",
              sum(1 for r in itv if r["trigger"] == "help") <= len(help_), f"{len(help_)} αιτήσεις")

    # ---- Δ. Αποκρίσεις και χρόνοι ----
    def event_at(name, t):
        return [e for e in ev if e["event"] == name and close(num(e["t"]), t)]

    bad = []
    for r in itv:
        shown, resp, rt = num(r["shown_t"]), r["response"], num(r["response_t"])
        ok = resp in RESPONSES
        if resp == "open_at_end":
            # καμία απόκριση από την εμφάνιση μέχρι την επόμενη εμφάνιση (ή το τέλος)
            nxt = next_shown(itv, shown) or end_t + 1
            ok = ok and rt is None and not any(e["event"] in RESPONSE_EVENTS and shown < num(e["t"]) < nxt
                                               for e in ev)
        else:
            match = event_at("intervention_" + resp, rt)
            ok = ok and len(match) == 1 and close(num(match[0]["value"]), num(r["response_time"])) \
                and close(rt - shown, num(r["response_time"]), 2 * TOL)
        cc = num(r["content_closed_t"])
        if cc is not None:
            match = event_at("intervention_content_closed", cc)
            ok = ok and resp == "accepted" and len(match) == 1 and close(num(match[0]["value"]), num(r["read_time"]))
        if not ok:
            bad.append(r["shown_t"])
    rep.check("Δ Κάθε απόκριση και χρόνος ίδια με το events.csv", not bad, "λάθος στις " + ", ".join(bad) if bad else "")
    n_resp = sum(1 for e in ev if e["event"].startswith("intervention_") and e["event"] not in
                 {"intervention_shown", "intervention_content_closed"})
    rep.check("Δ Καμία απόκριση στο events.csv χωρίς γραμμή",
              n_resp == sum(1 for r in itv if r["response"] != "open_at_end"),
              f"{n_resp} αποκρίσεις")
    if "promptTimeoutSeconds" in config:
        nr = [num(r["response_time"]) for r in itv if r["response"] == "no_response"]
        rep.check(f"Δ «Καμία απόκριση» μετά από {config['promptTimeoutSeconds']} s",
                  all(abs(x - config["promptTimeoutSeconds"]) < 0.2 for x in nr), f"{len(nr)} περιπτώσεις")

    # ---- Ε. Επόμενη αλληλεπίδραση ----
    bad = []
    for r in itv:
        shown = num(r["shown_t"])
        targets = [x for x in r["target_exhibits"].split("|") if x]
        cand = [e for e in ev if e["event"] in ("exhibit_select", "info_open") and e["exhibit_id"] != ""
                and shown - TOL <= num(e["t"]) <= shown + window and (not targets or e["exhibit_id"] in targets)]
        if cand:
            first = cand[0]
            ok = r["followup_exhibit"] == first["exhibit_id"] and r["followup_event"] == first["event"] and \
                close(num(r["followup_t"]), num(first["t"])) and \
                close(num(r["followup_delay"]), num(first["t"]) - shown, 2 * TOL)
        else:
            ok = r["followup_exhibit"] == "" and r["followup_t"] == ""
        if not ok:
            bad.append(r["shown_t"])
    n_fu = sum(1 for r in itv if r["followup_exhibit"])
    rep.check(f"Ε Επόμενη αλληλεπίδραση = η πρώτη με το σχετικό έκθεμα μέσα σε {window:g} s",
              not bad, (f"{n_fu} με αλληλεπίδραση" if not bad else "λάθος στις " + ", ".join(bad)))

    # ---- ΣΤ. Κανόνες, όπως φαίνονται στα αρχεία ----
    ends = []
    for r in itv_sorted:
        e = num(r["content_closed_t"]) or num(r["response_t"])
        if r["response"] == "accepted" and num(r["content_closed_t"]) is None:
            e = end_t   # το περιεχόμενο έμεινε ανοιχτό ως το τέλος
        ends.append(e if e is not None else end_t)
    overlap = [b["shown_t"] for a, b, ea in zip(itv_sorted, itv_sorted[1:], ends)
               if num(b["shown_t"]) < ea - TOL and b["trigger"] == "auto"]
    rep.check("ΣΤ Ποτέ δύο παρεμβάσεις μαζί (η βοήθεια κλείνει την προηγούμενη)", not overlap,
              ", ".join(overlap))
    auto_itv = [r for r in itv_sorted if r["trigger"] == "auto"]
    rep.check("ΣΤ Καμία αυτόματη όσο υπάρχει αλληλεπίδραση",
              all(d["interacting"] == "0" for d in shows if d["kind"] == "auto"))
    policy = dec[0]["policy"] if dec else ""
    if policy == "on_demand":
        rep.check("ΣΤ Λειτουργία Γ: καμία αυτόματη παρέμβαση", not auto_itv, f"{len(auto_itv)} αυτόματες")
    if config.get("policy") == policy:
        mx, gap = config.get("maxAutoPerVisit"), config.get("minSecondsBetweenAuto")
        rep.check(f"ΣΤ Το πολύ {mx} αυτόματες", len(auto_itv) <= mx, f"{len(auto_itv)}")
        st = [num(r["shown_t"]) for r in auto_itv]
        rep.check(f"ΣΤ Τουλάχιστον {gap} s από την αρχή και μεταξύ αυτόματων",
                  all(b - a >= gap - TOL_FRAME for a, b in zip([0.0] + st, st)))
    dismissed = set()
    rep_ok = True
    for r in itv_sorted:
        if r["trigger"] == "auto" and (r["intervention_id"] in dismissed or
                                       (config.get("noRepeat") and any(x["intervention_id"] == r["intervention_id"]
                                                                       and num(x["shown_t"]) < num(r["shown_t"])
                                                                       for x in auto_itv))):
            rep_ok = False
        if r["response"] == "dismissed":
            dismissed.add(r["intervention_id"])
    rep.check("ΣΤ Καμία επανάληψη αυτόματης (ούτε όσων απορρίφθηκαν)", rep_ok)

    # ---- Σύνοψη ----
    reasons = {}
    for d in dec:
        reasons[d["reason"]] = reasons.get(d["reason"], 0) + 1
    print(f"  Αξιολογήσεις {len(dec)} ({len(auto)} αυτόματες, {len(help_)} βοήθεια) · "
          f"παρεμβάσεις {len(itv)} ({len(auto_itv)} αυτόματες) · πολιτική {policy}")
    print("  Λόγοι: " + ", ".join(f"{k} {v}" for k, v in sorted(reasons.items(), key=lambda kv: -kv[1])))
    for r in itv_sorted:
        print(f"    {r['shown_t']:>8} {r['trigger']:4} {r['intervention_id']:18} {r['response']:12} "
              f"{r['response_time']:>7} s" + (f" · ανάγνωση {r['read_time']} s" if r["read_time"] else "") +
              (f" · {r['followup_event']} {r['followup_exhibit']} σε {r['followup_delay']} s"
               if r["followup_exhibit"] else ""))
    print(f"  Αποτέλεσμα: {rep.passed} / {rep.passed + rep.failed}")
    return rep


def next_shown(itv, shown):
    later = [num(r["shown_t"]) for r in itv if num(r["shown_t"]) > shown + TOL]
    return min(later) if later else None


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    args = sys.argv[1:]
    window = None   # από το session_config.json, αλλιώς 60
    if "--window" in args:
        k = args.index("--window")
        window = float(args[k + 1])
        del args[k:k + 2]

    if not args:
        latest = max((p for p in DATA_ROOT.iterdir() if p.is_dir()), key=lambda p: p.name)
        args = [latest.name]
    folders = [Path(a) if Path(a).is_dir() else DATA_ROOT / a for a in args]

    config = json.loads(CONFIG_FILE.read_text(encoding="utf-8")) if CONFIG_FILE.exists() else {}

    total = Report()
    for folder in folders:
        r = check_session(folder, window, config)
        total.passed += r.passed
        total.failed += r.failed

    print(f"\nΣΥΝΟΛΟ: {total.passed} / {total.passed + total.failed} έλεγχοι σε {len(folders)} συνεδρίες")
    sys.exit(1 if total.failed else 0)


if __name__ == "__main__":
    main()
