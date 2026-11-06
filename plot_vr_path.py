import pandas as pd
import matplotlib.pyplot as plt
import argparse

def plot_vr_path(csv_path):
    df = pd.read_csv(csv_path)

    required = ["head_pos_x", "head_pos_z"]
    for col in required:
        if col not in df.columns:
            raise ValueError(f"Missing column: {col}")

    x = df["head_pos_x"]
    z = df["head_pos_z"]

    plt.figure(figsize=(10, 8))

    # User path
    plt.plot(x, z, linewidth=2, label="User path")

    # Start and end points
    plt.scatter(x.iloc[0], z.iloc[0], s=100, label="Start")
    plt.scatter(x.iloc[-1], z.iloc[-1], s=100, label="End")

    plt.xlabel("X position")
    plt.ylabel("Z position")
    plt.title("VR User Movement Path")
    plt.legend()
    plt.grid(True)
    plt.axis("equal")

    plt.show()

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Plot VR user path from CSV log.")
    parser.add_argument("csv_file", help="Path to the CSV file")
    args = parser.parse_args()

    plot_vr_path(args.csv_file)