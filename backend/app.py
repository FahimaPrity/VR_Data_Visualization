from flask import Flask, jsonify, request
import pandas as pd

app = Flask(__name__)

# CSV file load
df = pd.read_csv("data/recent-grads.csv")

# ---------------------------------------------------------
# EXISTING ENDPOINTS
# ---------------------------------------------------------

@app.route("/")
def home():
    return jsonify({
        "message": "VR Data Visualization API is running!",
        "rows": len(df),
        "columns": len(df.columns)
    })

@app.route("/data")
def get_data():
    return jsonify(df.to_dict(orient="records"))

@app.route("/summary")
def summary():
    summary_df = df.groupby("Major_category").agg({
        "Employed": "sum",
        "Full_time": "sum",
        "Median": "mean"
    }).reset_index()

    return jsonify(summary_df.to_dict(orient="records"))

@app.route("/summary/employed")
def employed_summary():
    employed_df = df.groupby("Major_category")["Employed"].sum().reset_index()
    return jsonify(employed_df.to_dict(orient="records"))

@app.route("/summary/median")
def median_summary():
    median_df = df.groupby("Major_category")["Median"].mean().reset_index()
    return jsonify(median_df.to_dict(orient="records"))

@app.route("/summary/fulltime")
def fulltime_summary():
    fulltime_df = df.groupby("Major_category")["Full_time"].sum().reset_index()
    return jsonify(fulltime_df.to_dict(orient="records"))


# ---------------------------------------------------------
# ADVANCED QUERY & FILTER ENDPOINT
# ---------------------------------------------------------

@app.route("/api/query", methods=["GET"])
def query_data():
    """
    Params:
      metric          : Employed | Full_time | Median (any numeric column)
      query_type      : all | top | bottom | range
      n               : Top/Bottom er count (default 5)
      min, max        : absolute range (category total/mean value er upor)
      min_pct,max_pct : range as % of the biggest category value (PC stepper + VR)
      category        : single ba multiple (&category=A&category=B)
      sort            : desc | asc | alpha

    Examples:
      /api/query?metric=Employed
      /api/query?metric=Employed&query_type=top&n=5
      /api/query?metric=Median&query_type=bottom&n=3
      /api/query?metric=Employed&query_type=range&min=200000&max=400000
      /api/query?metric=Employed&query_type=range&max_pct=75
      /api/query?metric=Employed&query_type=range&min_pct=20&max_pct=80
      /api/query?metric=Employed&category=Engineering&category=Health&sort=desc
    """
    metric = request.args.get("metric", "Median")
    query_type = request.args.get("query_type")
    min_val = request.args.get("min", type=float)
    max_val = request.args.get("max", type=float)
    min_pct = request.args.get("min_pct", type=float)
    max_pct = request.args.get("max_pct", type=float)
    n = request.args.get("n", type=int)
    old_top = request.args.get("top", type=int)  # backward compatibility
    sort = request.args.get("sort")
    categories = request.args.getlist("category")

    # query_type deya na thakle agey moto infer koro
    if not query_type:
        if old_top is not None:
            query_type = "top"
            n = old_top
        elif any(v is not None for v in (min_val, max_val, min_pct, max_pct)):
            query_type = "range"
        else:
            query_type = "all"

    if n is None or n <= 0:
        n = 5

    # Safe metric check
    if metric not in df.columns:
        return jsonify({"error": f"Metric '{metric}' not found in dataset"}), 400

    if not pd.api.types.is_numeric_dtype(df[metric]):
        return jsonify({"error": f"Metric '{metric}' is not numeric"}), 400

    if query_type not in ("all", "top", "bottom", "range"):
        return jsonify({"error": f"Invalid query_type '{query_type}'"}), 400

    # Aggregate: Median hole mean, baki sob sum
    agg = "mean" if metric == "Median" else "sum"

    # Percent range er jonno: sob category-r moddhe sobcheye boro value
    # (category filter-er age hishab kori, tai ekta category select korleo % ek-i thake)
    full_max = df.groupby("Major_category")[metric].agg(agg).max()

    filtered_df = df.copy()

    # 1. Category filter (single ba multiple)
    if categories:
        filtered_df = filtered_df[filtered_df["Major_category"].isin(categories)]

    # 2. Group
    grouped = filtered_df.groupby("Major_category")[metric].agg(agg).reset_index()

    # 3. Query type apply
    if query_type == "range":
        if min_pct is not None:
            min_val = full_max * min_pct / 100.0
        if max_pct is not None:
            max_val = full_max * max_pct / 100.0
        if min_val is not None:
            grouped = grouped[grouped[metric] >= min_val]
        if max_val is not None:
            grouped = grouped[grouped[metric] <= max_val]
    elif query_type == "top":
        grouped = grouped.sort_values(by=metric, ascending=False).head(n)
    elif query_type == "bottom":
        grouped = grouped.sort_values(by=metric, ascending=True).head(n)

    # 4. Optional sorting
    if sort == "asc":
        grouped = grouped.sort_values(by=metric, ascending=True)
    elif sort == "desc":
        grouped = grouped.sort_values(by=metric, ascending=False)
    elif sort == "alpha":
        grouped = grouped.sort_values(by="Major_category")

    return jsonify(grouped.to_dict(orient="records"))


# Category list (Dropdown UI er jonno)
@app.route("/api/categories", methods=["GET"])
def get_categories():
    categories = sorted(df["Major_category"].dropna().unique().tolist())
    return jsonify(categories)

if __name__ == "__main__":
    # PC-te Unity + Flask: localhost-i jothesto, debug off
    app.run(host="127.0.0.1", port=5000, debug=False)