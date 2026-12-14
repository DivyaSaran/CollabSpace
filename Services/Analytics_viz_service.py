import base64
import io
import os
from typing import List, Optional
from fastapi import FastAPI
from fastapi.middleware.cors import CORSMiddleware
from pydantic import BaseModel
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from groq import Groq

app = FastAPI(title="CollabSpace Analytics Viz Service")
app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_methods=["*"],
    allow_headers=["*"],
)

class ChartRequest(BaseModel):
    chart_type: str          # "pie", "donut", "bar"
    title: str
    labels: List[str]
    values: List[float]
    use_groq_summary: bool = True

def render_chart_base64(req: ChartRequest) -> str:
    fig, ax = plt.subplots(figsize=(5.2, 4.0), dpi=140)
    fig.patch.set_alpha(0.0)
    ax.patch.set_alpha(0.0)

    palette = ["#c084fc", "#38bdf8", "#facc15", "#4ade80", "#f472b6", "#fb923c"]
    colors = [palette[i % len(palette)] for i in range(len(req.labels))]

    if req.chart_type in ("pie", "donut"):
        wedgeprops = {"width": 0.45, "edgecolor": "#1e1042", "linewidth": 2} if req.chart_type == "donut" else {"edgecolor": "#1e1042", "linewidth": 2}
        wedges, texts, autotexts = ax.pie(
            req.values,
            labels=req.labels,
            autopct="%1.0f%%",
            startangle=140,
            colors=colors,
            wedgeprops=wedgeprops,
            textprops={"color": "white", "fontsize": 9.5, "fontweight": "bold"},
        )
        for at in autotexts:
            at.set_color("#140a2e")
    else:
        bars = ax.bar(req.labels, req.values, color=colors[:len(req.labels)], width=0.5)
        ax.tick_params(colors="white", labelsize=10)
        for spine in ax.spines.values():
            spine.set_color("#a78bfa")
        for bar in bars:
            h = bar.get_height()
            ax.text(bar.get_x() + bar.get_width() / 2, h + 0.15, f"{int(h)}", ha="center", color="white", fontweight="bold")

    ax.set_title(req.title, color="white", fontsize=12, fontweight="bold", pad=12)
    plt.tight_layout()

    buf = io.BytesIO()
    plt.savefig(buf, format="png", transparent=True)
    plt.close(fig)
    return base64.b64encode(buf.getvalue()).decode("utf-8")

@app.post("/api/viz/render")
def generate_viz(req: ChartRequest):
    img_b64 = render_chart_base64(req)
    insight: Optional[str] = None

    api_key = os.getenv("GROQ_API_KEY")
    if req.use_groq_summary and api_key:
        try:
            client = Groq(api_key=api_key)
            pairs = ", ".join(f"{l}: {v}" for l, v in zip(req.labels, req.values))
            completion = client.chat.completions.create(
                model="llama-3.3-70b-versatile",
                messages=[{
                    "role": "user",
                    "content": f"Give a 1-sentence executive takeaway for this chart '{req.title}' ({pairs})."
                }],
                max_tokens=80,
            )
            insight = completion.choices[0].message.content.strip()
        except Exception:
            insight = None

    return {"imageBase64": img_b64, "groqInsight": insight}
import base64
import io
import os
from typing import List, Optional
from fastapi import FastAPI
from fastapi.middleware.cors import CORSMiddleware
from pydantic import BaseModel
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from groq import Groq

app = FastAPI(title="CollabSpace Analytics Viz Service")
app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_methods=["*"],
    allow_headers=["*"],
)

class ChartRequest(BaseModel):
    chart_type: str          # "pie", "donut", "bar"
    title: str
    labels: List[str]
    values: List[float]
    use_groq_summary: bool = True

def render_chart_base64(req: ChartRequest) -> str:
    fig, ax = plt.subplots(figsize=(5.2, 4.0), dpi=140)
    fig.patch.set_alpha(0.0)
    ax.patch.set_alpha(0.0)

    palette = ["#c084fc", "#38bdf8", "#facc15", "#4ade80", "#f472b6", "#fb923c"]
    colors = [palette[i % len(palette)] for i in range(len(req.labels))]

    if req.chart_type in ("pie", "donut"):
        wedgeprops = {"width": 0.45, "edgecolor": "#1e1042", "linewidth": 2} if req.chart_type == "donut" else {"edgecolor": "#1e1042", "linewidth": 2}
        wedges, texts, autotexts = ax.pie(
            req.values,
            labels=req.labels,
            autopct="%1.0f%%",
            startangle=140,
            colors=colors,
            wedgeprops=wedgeprops,
            textprops={"color": "white", "fontsize": 9.5, "fontweight": "bold"},
        )
        for at in autotexts:
            at.set_color("#140a2e")
    else:
        bars = ax.bar(req.labels, req.values, color=colors[:len(req.labels)], width=0.5)
        ax.tick_params(colors="white", labelsize=10)
        for spine in ax.spines.values():
            spine.set_color("#a78bfa")
        for bar in bars:
            h = bar.get_height()
            ax.text(bar.get_x() + bar.get_width() / 2, h + 0.15, f"{int(h)}", ha="center", color="white", fontweight="bold")

    ax.set_title(req.title, color="white", fontsize=12, fontweight="bold", pad=12)
    plt.tight_layout()

    buf = io.BytesIO()
    plt.savefig(buf, format="png", transparent=True)
    plt.close(fig)
    return base64.b64encode(buf.getvalue()).decode("utf-8")

@app.post("/api/viz/render")
def generate_viz(req: ChartRequest):
    img_b64 = render_chart_base64(req)
    insight: Optional[str] = None

    api_key = os.getenv("GROQ_API_KEY")
    if req.use_groq_summary and api_key:
        try:
            client = Groq(api_key=api_key)
            pairs = ", ".join(f"{l}: {v}" for l, v in zip(req.labels, req.values))
            completion = client.chat.completions.create(
                model="llama-3.3-70b-versatile",
                messages=[{
                    "role": "user",
                    "content": f"Give a 1-sentence executive takeaway for this chart '{req.title}' ({pairs})."
                }],
                max_tokens=80,
            )
            insight = completion.choices[0].message.content.strip()
        except Exception:
            insight = None

    return {"imageBase64": img_b64, "groqInsight": insight}