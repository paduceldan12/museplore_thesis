"""
Έλεγχος μηχανισμού αποφάσεων (Βήμα 9, «Έλεγχος μηχανισμού αποφάσεων»).

Ξαναπαίζει τους κανόνες του Βήματος 5 (DecisionRules.cs), γραμμένους ξανά εδώ σε Python, πάνω σε ΚΑΘΕ
αξιολόγηση του decisions.csv: με την ίδια είσοδο (κατηγορία, περιοχή, έκθεμα, αλληλεπίδραση) και την ίδια
κατάσταση (ενεργή παρέμβαση, πλήθος, τελευταία αυτόματη, όσες εμφανίστηκαν ή απορρίφθηκαν), βγάζει τον
αναμενόμενο λόγο και την αναμενόμενη παρέμβαση και τα συγκρίνει με ό,τι αποφάσισε η C#.

Η κατάσταση (πότε άνοιξε και πότε έκλεισε κάθε παρέμβαση, τι απάντησε ο επισκέπτης) διαβάζεται από το
interventions.csv. Οι ρυθμίσεις από το session_config.json της συνεδρίας (Βήμα 8). Σε παλαιότερες
συνεδρίες, από το timing_config.json του project με την πολιτική του decisions.csv.

Χρήση:
  ML\\.venv\\Scripts\\python ML\\check_decisions.py                 → όλες οι συνεδρίες με decisions.csv
  ML\\.venv\\Scripts\\python ML\\check_decisions.py <session> [...] → κωδικοί ή φάκελοι συνεδριών

Τελειώνει με κωδικό 1 αν αποτύχει κάποιος έλεγχος.
"""

import csv
import json
import math
import os
import sys
from pathlib import Path

ML_DIR = Path(__file__).resolve().parent
DATA = ML_DIR.parent / "Assets" / "Thesis" / "Data"
PLAY_ROOT = Path(os.environ["USERPROFILE"]) / "AppData" / "LocalLow" / "HO" / "VR MusePlore" / "ThesisData"

TOL = 0.0015   # οι χρόνοι γράφονται με 3 δεκαδικά: ίδιο frame = ίδια τιμή ±0,0015
HELP_TYPES = ["help_offer"]


def read_csv(path):
    with open(path, encoding="utf-8", newline="") as f:
        return list(csv.DictReader(f))


def num(s):
    return float(s) if s not in ("", None) else None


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


# ---------------------------------------------------------------------------------------------
# Οι κανόνες, όπως τους περιγράφει το Βήμα 5 (ίδια σειρά: ο πρώτος που αποτυγχάνει δίνει τον λόγο).
# ---------------------------------------------------------------------------------------------
def level(x):
    if x["exhibitId"]:
        return 0
    if x["areaId"]:
        return 1
    return 2


def for_context(catalog, exhibit, area, types, with_general):
    """Οι παρεμβάσεις του πλαισίου: πρώτα του εκθέματος, μετά της περιοχής, μετά οι γενικές."""
    result = []
    for lv in range(3 if with_general else 2):
        for x in catalog:
            if types is not None and x["type"] not in types:
                continue
            if level(x) != lv:
                continue
            if lv == 0 and x["exhibitId"] != exhibit:
                continue
            if lv == 1 and x["areaId"] != area:
                continue
            result.append(x)
    return result


def types_for(cfg, category):
    for rule in cfg["categoryRules"]:
        if rule["category"] == category:
            return rule["types"]
    return []


def evaluate(cfg, catalog, st, row, active, ages, dwell_edge):
    """Αναμενόμενος (λόγος, παρέμβαση) μιας αυτόματης αξιολόγησης."""
    t = row["t"]
    if cfg["policy"] == "on_demand":
        return "policy_on_demand", ""
    if not row["valid"]:
        return "features_invalid", ""
    if active:
        return "intervention_active", ""
    if cfg["suspendWhileInteracting"] and row["interacting"]:
        return "interacting", ""
    if st["auto_count"] >= cfg["maxAutoPerVisit"]:
        return "max_reached", ""
    if t - st["last_auto"] < cfg["minSecondsBetweenAuto"]:
        return "min_interval", ""
    if row["area"] not in cfg["allowedAreas"]:
        return "area_not_allowed", ""

    if cfg["policy"] == "adaptive":
        if row["category"] in ("", "unknown"):
            return "no_category", ""
        if ages["category"] < cfg["categoryMinSeconds"]:
            return "category_unstable", ""
        types = types_for(cfg, row["category"])
        if not types:
            return "category_no_types", ""
        found = for_context(catalog, row["exhibit"], row["area"], types, True)
        if not found:
            return "no_candidate", ""
    else:
        points = for_context(catalog, row["exhibit"], row["area"], None, False)
        if not points:
            return "no_fixed_point", ""
        # dwell_edge: ο χρόνος παραμονής πέφτει ακριβώς στο όριο (στρογγυλοποίηση), δοκιμάζονται και οι δύο πλευρές
        found = [x for x in points
                 if (ages["exhibit"] if x["exhibitId"] else ages["area"]) + dwell_edge >= cfg["fixedPointDwellSeconds"]]
        if not found:
            return "dwell_short", ""

    for x in found:
        if x["id"] in st["dismissed"]:
            continue
        if cfg["noRepeat"] and x["id"] in st["shown"]:
            continue
        return "rules_passed", x["id"]
    return "already_shown", ""


def request_help(catalog, row, active):
    if active:
        return "intervention_active", ""
    found = for_context(catalog, row["exhibit"], row["area"], HELP_TYPES, True)
    return ("help_request", found[0]["id"]) if found else ("no_help_content", "")


def spans_from_events(folder, dec):
    """Συνεδρίες πριν από το interventions.csv (Φάση 7α): τα ίδια διαστήματα από το events.csv."""
    ids = {round(float(d["t"]), 3): d["intervention_id"] for d in dec if d["decision"] == "show"}
    spans, current = [], None
    for e in read_csv(folder / "events.csv"):
        t, ev = float(e["t"]), e["event"]
        if ev == "intervention_shown":
            current = {"id": ids.get(round(t, 3), "?"), "trigger": "", "start": t, "end": math.inf, "dismissed_at": None}
            spans.append(current)
        elif current is not None and ev in ("intervention_dismissed", "intervention_closed", "intervention_no_response",
                                            "intervention_superseded", "intervention_content_closed"):
            current["end"] = t
            if ev == "intervention_dismissed":
                current["dismissed_at"] = t
            current = None
    return spans


# ---------------------------------------------------------------------------------------------
def check_session(folder, project_cfg, catalog, totals):
    sid = folder.name
    rep = Report()
    dec = read_csv(folder / "decisions.csv")
    itv = read_csv(folder / "interventions.csv") if (folder / "interventions.csv").exists() else []
    if not dec:
        print(f"\nΣυνεδρία {sid}: κενό decisions.csv")
        return rep

    sc_path = folder / "session_config.json"
    if sc_path.exists():
        cfg = json.loads(sc_path.read_text(encoding="utf-8-sig"))["timing"]
        source = "session_config.json"
    else:
        cfg = dict(project_cfg, policy=dec[0]["policy"])
        source = "timing_config.json του project, πολιτική από το decisions.csv"
    print(f"\nΣυνεδρία {sid}  ({cfg['policy']}, διάστημα {cfg['minSecondsBetweenAuto']:g} s, "
          f"μέγιστο {cfg['maxAutoPerVisit']}, noRepeat {cfg['noRepeat']}; ρυθμίσεις από {source})")

    # Πότε ήταν ενεργή κάθε παρέμβαση: από την εμφάνιση ως την απάντηση (ή, μετά το «Ναι», ως το κλείσιμο).
    spans = []
    if not (folder / "interventions.csv").exists():
        spans = spans_from_events(folder, dec)
    for r in itv:
        start = num(r["shown_t"])
        if r["response"] == "accepted":
            end = num(r["content_closed_t"])
        elif r["response"] == "open_at_end":
            end = None
        else:
            end = num(r["response_t"])
        spans.append({"id": r["intervention_id"], "trigger": r["trigger"], "start": start,
                      "end": math.inf if end is None else end,
                      "dismissed_at": num(r["response_t"]) if r["response"] == "dismissed" else None})

    st = {"auto_count": 0, "last_auto": 0.0, "shown": set(), "dismissed": set()}
    since = {"category": None, "area": None, "exhibit": None}
    last = {"category": object(), "area": object(), "exhibit": object()}
    wrong, ambiguous, reasons = [], 0, {}
    age_diff = 0.0

    for d in dec:
        row = {"t": float(d["t"]), "valid": d["valid"] == "1", "category": d["category"], "area": d["area_id"],
               "exhibit": d["exhibit_id"], "interacting": d["interacting"] == "1"}
        t = row["t"]
        # Χρόνοι «πόσο μένει ίδιο»: όπως τους μετρά ο DecisionEngine σε κάθε αξιολόγηση (αυτόματη και βοήθεια).
        for key in since:
            if row[key] != last[key]:
                last[key], since[key] = row[key], t
        ages = {k: t - since[k] for k in since}
        if d["category_age"] != "":
            age_diff = max(age_diff, abs(ages["category"] - float(d["category_age"])))

        for s in spans:
            if s["dismissed_at"] is not None and s["dismissed_at"] < t - TOL:
                st["dismissed"].add(s["id"])

        # Ενεργή παρέμβαση. Αν κάτι έκλεισε ή άνοιξε στο ίδιο frame με την αξιολόγηση, η σειρά μέσα στο frame
        # δεν φαίνεται στα αρχεία: δοκιμάζονται και οι δύο περιπτώσεις.
        is_show_row = d["decision"] == "show"
        def active_at(strict_end):
            for s in spans:
                if is_show_row and abs(s["start"] - t) <= TOL:
                    continue   # η ίδια η παρέμβαση που άνοιξε αυτή η αξιολόγηση
                if s["start"] < t + TOL and (s["end"] > t + TOL if strict_end else s["end"] > t - TOL):
                    return True
            return False
        options = {active_at(True), active_at(False)}
        edge = [0.0]
        if cfg["policy"] == "fixed_points":
            edge = [0.0, TOL, -TOL]

        if d["kind"] == "help":
            # Ο DecisionEngine κλείνει την ενεργή παρέμβαση (superseded / content_closed) πριν από τη βοήθεια.
            expected = {request_help(catalog, row, False)}
        else:
            expected = {evaluate(cfg, catalog, st, row, a, ages, e) for a in options for e in edge}

        actual = (d["reason"], d["intervention_id"])
        if len(expected) > 1:
            ambiguous += 1
        if actual not in expected or (d["decision"] == "show") != (actual[0] in ("rules_passed", "help_request")):
            wrong.append(f"{t:.3f} {d['kind']}: C# {actual[0]} {actual[1]}, αναμενόταν "
                         + " ή ".join(f"{r} {i}".strip() for r, i in sorted(expected)))

        reasons[d["reason"]] = reasons.get(d["reason"], 0) + 1
        if d["decision"] == "show":
            st["shown"].add(d["intervention_id"])
            if d["kind"] == "auto":
                st["auto_count"] += 1
                st["last_auto"] = t

    n = len(dec)
    totals["rows"] += n
    totals["wrong"] += len(wrong)
    for k, v in reasons.items():
        totals["reasons"][k] = totals["reasons"].get(k, 0) + v
    rep.check("ίδιος λόγος και ίδια παρέμβαση με τους κανόνες σε κάθε αξιολόγηση", not wrong,
              f"{n - len(wrong)} / {n}" + (f", {ambiguous} με γεγονός στο ίδιο frame" if ambiguous else ""))
    for w in wrong[:5]:
        print("        " + w)
    rep.check("χρόνος σταθερής κατηγορίας ίδιος με του decisions.csv (γράφεται με 1 δεκαδικό: ±0,05 s)",
              age_diff <= 0.05 + TOL,
              f"μέγιστη διαφορά {age_diff:.4f} s")
    print("  Λόγοι: " + ", ".join(f"{k} {v}" for k, v in sorted(reasons.items(), key=lambda kv: -kv[1])))
    return rep


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    project_cfg = json.loads((DATA / "timing_config.json").read_text(encoding="utf-8"))
    catalog = json.loads((DATA / "interventions.json").read_text(encoding="utf-8"))["interventions"]

    args = sys.argv[1:]
    folders = [Path(a) if Path(a).is_dir() else PLAY_ROOT / a for a in args] if args else \
        sorted(p for p in PLAY_ROOT.iterdir() if (p / "decisions.csv").exists())

    total = Report()
    totals = {"rows": 0, "wrong": 0, "reasons": {}}
    for folder in folders:
        r = check_session(folder, project_cfg, catalog, totals)
        total.passed += r.passed
        total.failed += r.failed

    print(f"\nΑξιολογήσεις: {totals['rows'] - totals['wrong']} / {totals['rows']} ίδιες με τους κανόνες")
    print("Λόγοι συνολικά: " + ", ".join(f"{k} {v}" for k, v in
                                          sorted(totals["reasons"].items(), key=lambda kv: -kv[1])))
    print(f"\nΣΥΝΟΛΟ: {total.passed} / {total.passed + total.failed} έλεγχοι σε {len(folders)} συνεδρίες")
    sys.exit(1 if total.failed else 0)


if __name__ == "__main__":
    main()
