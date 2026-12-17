"""
Έλεγχος μηχανικής μάθησης (Βήμα 9, «Έλεγχος μηχανικής μάθησης»).

Α. Το behavior_tree.json του Unity είναι ακριβώς το αρχικό μοντέλο: το δέντρο ξαναεκπαιδεύεται εδώ με
   scikit-learn, με τα ίδια δεδομένα και τις ίδιες ρυθμίσεις με το train.py, και συγκρίνεται κόμβο προς κόμβο.
Β. Βασικοί δείκτες ταξινόμησης στις συνεδρίες ελέγχου (που το μοντέλο δεν είδε) και στις δοκιμές αντοχής.
Γ. Χρόνος πρόβλεψης στην Python (για σύγκριση με τη C#).
Δ. Συνεδρίες του Play (decisions.csv): η κατηγορία που έβγαλε η C# τη στιγμή της περιήγησης είναι ίδια με
   την πρόβλεψη του scikit-learn για τα ίδια χαρακτηριστικά. Χωρίς μοντέλο (ή χωρίς αρκετά δεδομένα), η
   κατηγορία είναι unknown και η Λειτουργία Α δεν δείχνει αυτόματες παρεμβάσεις.

Χρήση:
  ML\\.venv\\Scripts\\python ML\\check_model.py                 → όλες οι συνεδρίες με decisions.csv
  ML\\.venv\\Scripts\\python ML\\check_model.py <session> [...] → μόνο αυτές στο Δ

Δεν αλλάζει κανένα αρχείο (το train.py γράφει το behavior_tree.json, αυτό εδώ μόνο διαβάζει).
Τελειώνει με κωδικό 1 αν αποτύχει κάποιος έλεγχος.
"""

import json
import os
import sys
import time
from pathlib import Path

import numpy as np
import pandas as pd
import sklearn
from sklearn.metrics import accuracy_score, classification_report, confusion_matrix, f1_score
from sklearn.tree import DecisionTreeClassifier

ML_DIR = Path(__file__).resolve().parent
DATA_DIR = ML_DIR / "data"
MODEL_PATH = ML_DIR.parent / "Assets" / "Thesis" / "Data" / "behavior_tree.json"
PLAY_ROOT = Path(os.environ["USERPROFILE"]) / "AppData" / "LocalLow" / "HO" / "VR MusePlore" / "ThesisData"

# Ίδια με το train.py (4δ.4, 4δ.7).
FEATURES = ["avg_speed", "still_time", "dir_changes", "viewing_time", "interactions", "returns"]
LABELS = ["continuous_movement", "prolonged_observation", "repeated_movement", "limited_activity"]
SHORT = ["F1", "F2", "F3", "F4"]
DEPTH = 3
UNKNOWN = "unknown"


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


def load_training_data():
    """Τα βήματα 4δ.2–4δ.3 του train.py: κατάλογος, διορθώσεις ετικετών, κατάλληλες γραμμές."""
    sessions = pd.read_csv(ML_DIR / "sessions.csv", dtype=str)
    parts = []
    for _, row in sessions[sessions["group"] != "excluded"].iterrows():
        df = pd.read_csv(DATA_DIR / row["session_id"] / "features.csv")
        df["group"] = row["group"]
        df["expected_label"] = row["expected_label"]
        parts.append(df)
    data = pd.concat(parts, ignore_index=True)

    fixes = pd.read_csv(ML_DIR / "label_corrections.csv", dtype=str)
    for _, fix in fixes.iterrows():
        mask = (data["session_id"] == fix["session_id"]) & (data["label"] == fix["recorded_label"])
        data.loc[mask, "label"] = fix["correct_label"]

    data = data[(data["valid"] == 1) & data["label"].notna() & (data["label_age"] >= 30)]
    wrong = data[data["label"] != data["expected_label"]]
    return data.drop(wrong[wrong["group"] == "stress"].index)


def json_predict(model, x):
    """Πρόβλεψη από το JSON, όπως η C# (για τον χρόνο της Python χωρίς το scikit-learn)."""
    i = 0
    nodes = model["nodes"]
    while nodes[i]["feature"] >= 0:
        n = nodes[i]
        i = n["left"] if x[n["feature"]] <= n["threshold"] else n["right"]
    return nodes[i]["label"]


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    rep = Report()

    # ---- Α. Το μοντέλο του Unity = το αρχικό μοντέλο ----
    print("Α. Μοντέλο")
    args = sys.argv[1:]
    model_path = MODEL_PATH
    if "--model" in args:   # για δοκιμές με αντίγραφο του JSON
        k = args.index("--model")
        model_path = Path(args[k + 1])
        del args[k:k + 2]
    print(f"  αρχείο: {model_path}")
    model_json = json.loads(model_path.read_text(encoding="utf-8"))
    rep.check("Α behavior_tree.json: ίδια χαρακτηριστικά, με την ίδια σειρά, με την εκπαίδευση",
              model_json["features"] == FEATURES, ", ".join(model_json["features"]))
    rep.check("Α ίδια έκδοση scikit-learn με την εκπαίδευση", model_json["sklearn_version"] == sklearn.__version__,
              f"JSON {model_json['sklearn_version']}, τώρα {sklearn.__version__}")

    data = load_training_data()
    train, test, stress = (data[data["group"] == g] for g in ("train", "test", "stress"))
    model = DecisionTreeClassifier(max_depth=DEPTH, class_weight="balanced", random_state=0)
    model.fit(train[FEATURES], train["label"])
    t = model.tree_
    same = t.node_count == len(model_json["nodes"])
    for i, n in enumerate(model_json["nodes"][: t.node_count]):
        leaf = t.children_left[i] == -1
        same &= n["left"] == t.children_left[i] and n["right"] == t.children_right[i]
        if leaf:
            same &= n["feature"] == -1 and n["label"] == model.classes_[t.value[i][0].argmax()]
        else:
            same &= n["feature"] == t.feature[i] and n["threshold"] == float(t.threshold[i])
    rep.check("Α το δέντρο ξαναεκπαιδεύεται ίδιο με το JSON (κόμβοι, χαρακτηριστικά, όρια με όλα τα δεκαδικά, φύλλα)",
              same, f"{t.node_count} κόμβοι, {train['session_id'].nunique()} συνεδρίες, {len(train)} γραμμές εκπαίδευσης")

    everything = pd.concat([train, test, stress])
    from_json = np.array([json_predict(model_json, x) for x in everything[FEATURES].to_numpy(dtype=float)])
    agree = (from_json == model.predict(everything[FEATURES])).sum()
    rep.check("Α ίδιες προβλέψεις JSON και scikit-learn σε όλες τις γραμμές", agree == len(everything),
              f"{agree} / {len(everything)}")

    # ---- Β. Δείκτες ταξινόμησης ----
    print("\nΒ. Δείκτες ταξινόμησης στις συνεδρίες ελέγχου (το μοντέλο δεν τις είδε)")
    pred = model.predict(test[FEATURES])
    acc = accuracy_score(test["label"], pred)
    macro = f1_score(test["label"], pred, labels=LABELS, average="macro")
    rep.check("Β ακρίβεια ελέγχου ίδια με αυτή που γράφει το JSON", round(acc, 4) == model_json["test_accuracy"],
              f"ακρίβεια {acc:.3f} ({(pred == test['label']).sum()} / {len(test)}), macro-F1 {macro:.3f}")
    print()
    print(classification_report(test["label"], pred, labels=LABELS, target_names=SHORT, digits=3, zero_division=0))
    print("Πίνακας σύγχυσης (γραμμή = σωστή, στήλη = πρόβλεψη):")
    print(pd.DataFrame(confusion_matrix(test["label"], pred, labels=LABELS), index=SHORT, columns=SHORT).to_string())
    print("\nΑνά συνεδρία:")
    for part_name, part in (("έλεγχος", test), ("αντοχή", stress)):
        p = model.predict(part[FEATURES])
        for sid, rows in part.assign(pred=p).groupby("session_id"):
            label = SHORT[LABELS.index(rows["label"].iloc[0])]
            print(f"  {part_name:8} {sid} {label}: {(rows['pred'] == rows['label']).mean():6.1%} "
                  f"({(rows['pred'] == rows['label']).sum()} / {len(rows)})")

    # ---- Γ. Χρόνος πρόβλεψης στην Python ----
    print("\nΓ. Χρόνος πρόβλεψης στην Python (για σύγκριση με τη C#)")
    x = everything[FEATURES].to_numpy(dtype=float)
    start = time.perf_counter()
    for _ in range(10):
        model.predict(everything[FEATURES])
    batch = (time.perf_counter() - start) / (10 * len(x)) * 1e6
    one = everything[FEATURES].iloc[[0]]
    start = time.perf_counter()
    for _ in range(200):
        model.predict(one)
    single = (time.perf_counter() - start) / 200 * 1e6
    start = time.perf_counter()
    for _ in range(10):
        for row in x:
            json_predict(model_json, row)
    loop = (time.perf_counter() - start) / (10 * len(x)) * 1e6
    print(f"  scikit-learn, όλες μαζί: {batch:.2f} μs ανά γραμμή · μία-μία: {single:.0f} μs · "
          f"δέντρο του JSON σε απλή Python: {loop:.2f} μs")

    # ---- Δ. Συνεδρίες του Play ----
    print("\nΔ. Προβλέψεις της C# στο Play (decisions.csv)")
    folders = [Path(a) if Path(a).is_dir() else PLAY_ROOT / a for a in args] if args else \
        sorted(p for p in PLAY_ROOT.iterdir() if (p / "decisions.csv").exists())
    total_rows = total_same = 0
    for folder in folders:
        dec = pd.read_csv(folder / "decisions.csv", dtype={"category": str, "intervention_id": str})
        auto = dec[dec["kind"] == "auto"]
        sc_path = folder / "session_config.json"
        sc = json.loads(sc_path.read_text(encoding="utf-8-sig")) if sc_path.exists() else None
        if sc:
            loaded = sc["model"]["loaded"]
        elif (auto["category"] != UNKNOWN).any():
            loaded = True
        else:
            loaded = None   # παλιά συνεδρία χωρίς session_config.json και χωρίς έγκυρη γραμμή: δεν φαίνεται
        policy = auto["policy"].iloc[0] if len(auto) else "?"
        state = {True: "ναι", False: "ΟΧΙ", None: "άγνωστο"}[loaded]
        print(f"\n  {folder.name}  ({policy}, μοντέλο {state}, {len(auto)} αυτόματες αξιολογήσεις)")

        if sc:
            rep.check("Δ session_config.json: φορτωμένο το ίδιο μοντέλο με το project" if loaded else
                      "Δ session_config.json: η συνεδρία έτρεξε χωρίς μοντέλο",
                      not loaded or (sc["model"]["created"] == model_json["created"]
                                     and sc["model"]["features"] == FEATURES),
                      f"εκπαίδευση {sc['model'].get('created')}" if loaded else "loaded = false")

        valid = auto[auto["valid"] == 1]
        invalid = auto[auto["valid"] != 1]
        if loaded and len(valid):
            expected = model.predict(valid[FEATURES])
            n_same = int((expected == valid["category"].to_numpy()).sum())
            total_rows += len(valid)
            total_same += n_same
            counts = valid["category"].map(lambda c: SHORT[LABELS.index(c)] if c in LABELS else c).value_counts()
            rep.check("Δ κατηγορία της C# = πρόβλεψη του scikit-learn για τα ίδια χαρακτηριστικά", n_same == len(valid),
                      f"{n_same} / {len(valid)} · " + " ".join(f"{k} {v}" for k, v in sorted(counts.items())))
        elif loaded is False:
            rep.check("Δ χωρίς μοντέλο: κατηγορία πάντα unknown", (auto["category"] == UNKNOWN).all(),
                      f"{(auto['category'] == UNKNOWN).sum()} / {len(auto)}")
        rep.check("Δ χωρίς αρκετά δεδομένα (valid = 0): κατηγορία unknown", (invalid["category"] == UNKNOWN).all(),
                  f"{len(invalid)} γραμμές")

        unknown_auto = auto[(auto["category"] == UNKNOWN) & (auto["decision"] == "show")]
        if policy == "adaptive":
            rep.check("Δ Λειτουργία Α: καμία αυτόματη παρέμβαση με κατηγορία unknown", len(unknown_auto) == 0,
                      f"λόγοι με unknown: " + ", ".join(f"{k} {v}" for k, v in
                                                       auto[auto['category'] == UNKNOWN]['reason'].value_counts().items()))
        elif loaded is False:
            shown = auto[auto["decision"] == "show"]
            print(f"  —    Λειτουργία {policy}: αυτόματες χωρίς μοντέλο: {len(shown)} "
                  f"({', '.join(shown['intervention_id'])})" if len(shown) else
                  f"  —    Λειτουργία {policy}: καμία αυτόματη παρέμβαση σε αυτή τη συνεδρία")
        helps = dec[dec["kind"] == "help"]
        if len(helps):
            print(f"  —    βοήθεια κατ' απαίτηση: {len(helps)} αιτήματα, {(helps['decision'] == 'show').sum()} εμφανίστηκαν")

    print(f"\nΣυμφωνία C# στο Play και scikit-learn: {total_same} / {total_rows} γραμμές σε {len(folders)} συνεδρίες")
    print(f"\nΣΥΝΟΛΟ: {rep.passed} / {rep.passed + rep.failed} έλεγχοι")
    sys.exit(1 if rep.failed else 0)


if __name__ == "__main__":
    main()
