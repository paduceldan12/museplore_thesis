# Ενδεικτικά δεδομένα δοκιμών (Βήμα 9)

Αντίγραφα συνεδριών από τον Unity Editor (XR Device Simulator), αυτούσια (ίδια byte προς byte με αυτά που
έγραψε το Unity στο `%USERPROFILE%\AppData\LocalLow\HO\VR MusePlore\`). Δεν έχουν διορθωθεί με το χέρι.

## `ThesisData/<session>/`

Κάθε φάκελος έχει `samples.csv`, `events.csv`, `features.csv`, `decisions.csv`, `interventions.csv` και (από το
Βήμα 8) `session_config.json` με όλες τις ρυθμίσεις που ίσχυσαν. Οι δύο τελευταίες έχουν και `perf.json`.

| Συνεδρία | Λειτουργία | Μοντέλο | Τι δείχνει |
|---|---|---|---|
| `20261216_182822_6731` | Β `fixed_points` | ναι | Βήμα 7: OBS_GUERNICA αυτόματα → «Ναι» → Κλείσιμο → επόμενη αλληλεπίδραση με τη Γκερνίκα. Χωρίς `session_config.json` (πριν από το Βήμα 8) |
| `20261216_201558_4239` | Α `adaptive` | ναι | Βήμα 8: ίδια διαδρομή με τις δύο επόμενες, αυτόματη από την κατηγορία `prolonged_observation` |
| `20261216_201059_4818` | Β `fixed_points` | ναι | Βήμα 8: ίδια διαδρομή. Γνωστό λάθος: `debug_on` πριν από το `session_start` (διορθώθηκε αμέσως μετά) |
| `20261216_202013_2852` | Γ `on_demand` | ναι | Βήμα 8: καμία αυτόματη, μόνο βοήθεια |
| `20261217_155018_5627` | Α | **όχι** | 9β: χωρίς μοντέλο, κατηγορία πάντα `unknown`, καμία αυτόματη, η βοήθεια δουλεύει |
| `20261217_160415_9102` | Β | **όχι** | 9β: χωρίς μοντέλο, η Λειτουργία Β συνεχίζει κανονικά |
| `20261217_171605_4441` | Α | ναι | 9β: αυτόματη HELP_GENERAL από `repeated_movement`, 99 / 99 κατηγορίες ίδιες με το scikit-learn |
| `20261217_173427_5724` | Β, αρχείο δοκιμής `ML/test_configs/timing_config_9c.json` | ναι | 9γ: `area_not_allowed`, `no_fixed_point`, `dwell_short`, `already_shown` μετά από «Όχι», σύγκριση, `interacting`, `max_reached` |
| `20261217_174518_6375` | Α | ναι | 9γ: «?» πάνω σε ανοιχτή πρόταση (`superseded`) και Stop με ανοιχτή πρόταση (`open_at_end`) |
| `20261217_200735_6812`, `20261217_201025_7873` | Α | ναι | 9δ: οι δύο μετρήσεις απόδοσης «με τον μηχανισμό» (ακίνητος στην αρχή) |

## `ThesisPerf/`

Οι μετρήσεις του `PerfMonitor` (9δ): `<run>.json` (σύνοψη και συνθήκες) και `<run>.csv` (κάθε καρέ). Οι 4 πρώτες
σταμάτησαν πολύ νωρίς και ο έλεγχος τις αφήνει έξω. Οι 4 επόμενες (`2007…`–`2011…`) είναι η σύγκριση.

## Έλεγχοι πάνω στα αντίγραφα

```
ML\.venv\Scripts\python ML\check_collection.py ML\test_sessions\ThesisData\<session> [...]
ML\.venv\Scripts\python ML\check_model.py      ML\test_sessions\ThesisData\<session> [...]
ML\.venv\Scripts\python ML\check_decisions.py  ML\test_sessions\ThesisData\<session> [...]
ML\.venv\Scripts\python ML\check_logs.py       ML\test_sessions\ThesisData\<session> [...]
ML\.venv\Scripts\python ML\check_perf.py --dir ML\test_sessions\ThesisPerf
```

Αποτελέσματα (17/12/2026): συλλογή 362 / 363 (το 1 είναι το γνωστό λάθος της `201059_4818`), μοντέλο 43 / 43,
αποφάσεις 22 / 22, καταγραφή 306 / 306, απόδοση 6 / 6.
