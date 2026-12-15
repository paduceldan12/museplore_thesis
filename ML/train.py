# train.py — Εκπαίδευση δέντρου αποφάσεων (Πτυχιακή, Βήμα 4δ)

import json
import sys
from datetime import datetime
from pathlib import Path

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt

import pandas as pd
import sklearn
from sklearn.metrics import classification_report, confusion_matrix
from sklearn.model_selection import LeaveOneGroupOut, cross_val_predict
from sklearn.tree import DecisionTreeClassifier, export_text, plot_tree

sys.stdout.reconfigure(encoding="utf-8")

# Πού βρίσκονται τα αρχεία
ML_DIR = Path(__file__).resolve().parent
DATA_DIR = Path.home() / "AppData" / "LocalLow" / "HO" / "VR MusePlore" / "ThesisData"

# ---------------------------------------------------------------
# 4δ.2  Φόρτωση δεδομένων
# ---------------------------------------------------------------
sessions = pd.read_csv(ML_DIR / "sessions.csv", dtype=str)
print("Κατάλογος:", len(sessions), "συνεδρίες")
print(sessions["group"].value_counts().to_string())

used = sessions[sessions["group"] != "excluded"]

parts = []
for _, row in used.iterrows():
    df = pd.read_csv(DATA_DIR / row["session_id"] / "features.csv")
    df["group"] = row["group"]
    df["expected_label"] = row["expected_label"]
    parts.append(df)

data = pd.concat(parts, ignore_index=True)

print()
print("Γραμμές:", len(data))
print(data.groupby("group")["session_id"].nunique().to_string())

# ---------------------------------------------------------------
# 4δ.3  Καθαρισμός
# ---------------------------------------------------------------

# α) Διορθώσεις ετικετών (τα αρχικά CSV δεν αλλάζουν ποτέ)
fixes = pd.read_csv(ML_DIR / "label_corrections.csv", dtype=str)
for _, fix in fixes.iterrows():
    mask = (data["session_id"] == fix["session_id"]) & (data["label"] == fix["recorded_label"])
    if not mask.any():
        raise ValueError("Η διόρθωση δεν βρήκε γραμμές: " + fix["session_id"])
    data.loc[mask, "label"] = fix["correct_label"]
    print()
    print("Διόρθωση:", fix["session_id"], fix["recorded_label"], "->", fix["correct_label"], "|", mask.sum(), "γραμμές")

# β) Μόνο οι κατάλληλες γραμμές
before = len(data)
data = data[(data["valid"] == 1) & data["label"].notna() & (data["label_age"] >= 30)]
print()
print("Κατάλληλες γραμμές:", len(data), "από", before)

# γ) Έλεγχος ασφαλείας: ετικέτα = αναμενόμενη συμπεριφορά
wrong = data[data["label"] != data["expected_label"]]
if len(wrong) > 0:
    print()
    print("ΠΡΟΣΟΧΗ: ετικέτα διαφορετική από την αναμενόμενη")
    print(wrong.groupby(["group", "session_id", "label", "expected_label"]).size().to_string())
    if (wrong["group"] != "stress").any():
        raise ValueError("Λάθος ετικέτα σε συνεδρία εκπαίδευσης ή ελέγχου. Διόρθωσέ τη στο label_corrections.csv")
    data = data.drop(wrong.index)
    print("Οι γραμμές αυτές αφαιρούνται μέχρι να μπει διόρθωση.")

print()
print(pd.crosstab(data["group"], data["label"]).to_string())

# ---------------------------------------------------------------
# 4δ.4  Χαρακτηριστικά (η είσοδος του μοντέλου)
# ---------------------------------------------------------------
FEATURES = [
    "avg_speed",
    "still_time",
    "dir_changes",
    "viewing_time",
    "interactions",
    "returns",
]
LABELS = ["continuous_movement", "prolonged_observation", "repeated_movement", "limited_activity"]

train = data[data["group"] == "train"]
test = data[data["group"] == "test"]
stress = data[data["group"] == "stress"]

print()
print("Εκπαίδευση:", len(train), "| Έλεγχος:", len(test), "| Αντοχή:", len(stress))
print()
print("Μέσοι όροι ανά κατηγορία (εκπαίδευση):")
print(train.groupby("label")[FEATURES].mean().reindex(LABELS).round(2).to_string())

# ---------------------------------------------------------------
# 4δ.5  Εξερεύνηση: διάγραμμα ανά κατηγορία
# ---------------------------------------------------------------
OUT_DIR = ML_DIR / "results"
OUT_DIR.mkdir(exist_ok=True)

SHORT = ["F1", "F2", "F3", "F4"]
fig, axes = plt.subplots(2, 4, figsize=(16, 7))
for ax, feature in zip(axes.flat, FEATURES):
    values = [train.loc[train["label"] == label, feature] for label in LABELS]
    ax.boxplot(values, tick_labels=SHORT)
    ax.set_title(feature)
for ax in axes.flat[len(FEATURES):]:
    ax.axis("off")
fig.suptitle("Χαρακτηριστικά ανά κατηγορία (εκπαίδευση)")
fig.tight_layout()
fig.savefig(OUT_DIR / "features_by_class.png", dpi=120)
plt.close(fig)

print()
print("Διάγραμμα:", OUT_DIR / "features_by_class.png")

# ---------------------------------------------------------------
# 4δ.6  Επιλογή βάθους (μόνο στα δεδομένα εκπαίδευσης)
# ---------------------------------------------------------------
X_train = train[FEATURES]
y_train = train["label"]
groups = train["session_id"]
logo = LeaveOneGroupOut()

print()
print("Βάθος | μέση ακρίβεια | χειρότερη συνεδρία")
results = {}
for depth in range(1, 7):
    model = DecisionTreeClassifier(max_depth=depth, class_weight="balanced", random_state=0)
    pred = cross_val_predict(model, X_train, y_train, groups=groups, cv=logo)
    per_session = (pred == y_train).groupby(groups).mean()
    results[depth] = per_session
    print(f"  {depth}   |     {per_session.mean():.3f}     |   {per_session.min():.3f}")

print()
print("Ακρίβεια ανά συνεδρία όταν «μένει έξω» (στήλες = βάθος):")
table = pd.DataFrame(results)
table.insert(0, "label", train.groupby("session_id")["label"].first())
print(table.round(2).to_string())

# ---------------------------------------------------------------
# 4δ.7  Τελικό μοντέλο (όλες οι συνεδρίες εκπαίδευσης)
# ---------------------------------------------------------------
BEST_DEPTH = 3

model = DecisionTreeClassifier(max_depth=BEST_DEPTH, class_weight="balanced", random_state=0)
model.fit(X_train, y_train)

train_acc = (model.predict(X_train) == y_train).mean()
print()
print("Τελικό δέντρο: βάθος", model.get_depth(), "| φύλλα", model.get_n_leaves())
print(f"Ακρίβεια στα ίδια τα δεδομένα εκπαίδευσης: {train_acc:.3f}")

print()
print("Σημασία χαρακτηριστικών:")
importance = pd.Series(model.feature_importances_, index=FEATURES).sort_values(ascending=False)
print(importance.round(3).to_string())

# ---------------------------------------------------------------
# 4δ.8  Αξιολόγηση σε συνεδρίες που το μοντέλο δεν έχει δει
# ---------------------------------------------------------------
def evaluate(title, part):
    pred = model.predict(part[FEATURES])
    correct = pred == part["label"]
    print()
    print("=== " + title + " ===")
    print(f"Ακρίβεια: {correct.mean():.3f}  ({correct.sum()} από {len(part)} γραμμές)")
    print()
    print("Πίνακας σύγχυσης (γραμμές = σωστή κατηγορία, στήλες = πρόβλεψη):")
    cm = confusion_matrix(part["label"], pred, labels=LABELS)
    print(pd.DataFrame(cm, index=SHORT, columns=SHORT).to_string())
    print()
    print("Προβλέψεις ανά συνεδρία:")
    short_pred = pd.Series(pred, index=part.index, name="πρόβλεψη").map(dict(zip(LABELS, SHORT)))
    print(pd.crosstab([part["session_id"], part["label"]], short_pred).to_string())
    return pred

pred_test = evaluate("ΕΛΕΓΧΟΣ", test)
print()
print(classification_report(test["label"], pred_test, labels=LABELS, target_names=SHORT, digits=3, zero_division=0))

evaluate("ΔΟΚΙΜΕΣ ΑΝΤΟΧΗΣ", stress)

# ---------------------------------------------------------------
# 4δ.9  Το δέντρο: κανόνες σε κείμενο και εικόνα
# ---------------------------------------------------------------
rules = export_text(model, feature_names=FEATURES, decimals=2)
print()
print("Οι κανόνες του δέντρου:")
print(rules)
(OUT_DIR / "tree_rules.txt").write_text(rules, encoding="utf-8")

class_names = [dict(zip(LABELS, SHORT))[c] for c in model.classes_]
fig, ax = plt.subplots(figsize=(18, 8))
plot_tree(model, feature_names=FEATURES, class_names=class_names,
          filled=True, rounded=True, impurity=False, proportion=True, precision=2, ax=ax)
fig.tight_layout()
fig.savefig(OUT_DIR / "tree.png", dpi=120)
plt.close(fig)
print("Εικόνα δέντρου:", OUT_DIR / "tree.png")


# ---------------------------------------------------------------
# 4ε.1  Εξαγωγή του δέντρου σε JSON (για το Unity)
# ---------------------------------------------------------------
tree = model.tree_
nodes = []
for i in range(tree.node_count):
    is_leaf = tree.children_left[i] == -1
    nodes.append({
        "feature": -1 if is_leaf else int(tree.feature[i]),
        "threshold": 0.0 if is_leaf else float(tree.threshold[i]),
        "left": int(tree.children_left[i]),
        "right": int(tree.children_right[i]),
        "label": str(model.classes_[tree.value[i][0].argmax()]) if is_leaf else "",
    })

export = {
    "created": datetime.now().strftime("%Y-%m-%d %H:%M:%S"),
    "sklearn_version": sklearn.__version__,
    "max_depth": BEST_DEPTH,
    "train_sessions": int(train["session_id"].nunique()),
    "test_accuracy": round(float((pred_test == test["label"]).mean()), 4),
    "features": FEATURES,
    "nodes": nodes,
}

MODEL_PATH = ML_DIR.parent / "Assets" / "Thesis" / "Data" / "behavior_tree.json"
MODEL_PATH.write_text(json.dumps(export, indent=2, ensure_ascii=False), encoding="utf-8")
print()
print("Μοντέλο:", MODEL_PATH, "|", len(nodes), "κόμβοι")


# ---------------------------------------------------------------
# 4ε.3  Αρχείο για τον έλεγχο συμφωνίας C# και Python
# ---------------------------------------------------------------
check = pd.concat([train, test, stress])
parity = check[["session_id", "t"] + FEATURES].copy()
parity["python_pred"] = model.predict(check[FEATURES])

PARITY_PATH = OUT_DIR / "parity_python.csv"
parity.to_csv(PARITY_PATH, index=False)
print()
print("Έλεγχος συμφωνίας:", PARITY_PATH, "|", len(parity), "γραμμές")