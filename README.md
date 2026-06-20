# IndiaResearchAI 🇮🇳

**12-agent AI stock research platform for NSE / BSE equities — 100% live data**

Generates evidence-based Buy / Hold / Sell verdicts with 1-year potential, risk score, and portfolio allocation — powered by 12 specialist AI agents, live Yahoo Finance data, and Azure AI Foundry.

---

## Quick Start

### Prerequisites
- .NET 9 SDK — https://dotnet.microsoft.com/download/dotnet/9.0
- Node.js 20 LTS — https://nodejs.org
- Azure AI Foundry resource (for AI summaries)

### 1. Setup
```bash
# Clone and setup
./start-dev.sh
```

### 2. Configure your AI model(s)

The agent pipeline can use **Azure AI Foundry** (cloud), **Ollama** (local/self-hosted),
or both at once — switch between them live from the dropdown in the top navigation bar.

Edit `backend/src/IndiaResearchAI.API/appsettings.Development.json`:
```json
{
  "AzureFoundry": {
    "Endpoint":    "https://YOUR-RESOURCE.openai.azure.com",
    "ApiKey":      "YOUR_KEY",
    "ModelName":   "gpt-4o-mini",
    "MaxTokens":   512,
    "Temperature": 0.3,
    "AdditionalDeployments": "gpt-4o,gpt-4o-mini"
  },
  "Ollama": {
    "Endpoint":    "http://localhost:11434",
    "ModelName":   "llama3.1",
    "MaxTokens":   512,
    "Temperature": 0.3
  }
}
```

**Using Ollama (free, runs locally, no API key):**
```bash
# Install Ollama: https://ollama.com/download
ollama serve
ollama pull llama3.1     # or mistral, phi3, qwen2.5, etc.
```
Once running, it appears automatically in the AI model dropdown — no restart needed,
the app polls availability live.

**Using Azure AI Foundry:** leave `Ollama` configured but unused, or remove the
section entirely — the dropdown only shows providers with at least one reachable model.

You don't need both configured. The app works with either, or neither (agents fall
back to a clear "AI summary unavailable" message rather than failing the pipeline).

### 3. Run
```bash
# Terminal 1 — API
cd backend
dotnet run --project src/IndiaResearchAI.API

# Terminal 2 — Angular
cd frontend
npm install --legacy-peer-deps
npm start
```

- **App** → http://localhost:4200
- **Swagger** → http://localhost:5000/swagger
- **Diagnostics** → http://localhost:4200/diagnostics

---

## AI Model Selection

A dropdown in the top navigation bar (☁️ Azure / 🖥️ Ollama icons) lists every model
across every configured provider, with live availability:

| API | Purpose |
|---|---|
| `GET /api/aimodels` | List all models + which is active |
| `POST /api/aimodels/select` | Switch active model `{ "modelId": "ollama-llama3.1" }` |
| `GET /api/aimodels/active` | Currently selected model |
| `POST /api/aimodels/test` | Round-trip test of the active model |

Switching the model takes effect **immediately** for all subsequent analyses —
no restart required. The selection is process-wide (shared across all users of
this API instance); add per-user persistence if you need per-session selection.

---

## 12-Agent Pipeline

| # | Agent | Data Source | Purpose |
|---|-------|-------------|---------|
| 1 | **Data Ingestion** | Yahoo Finance | Fetches live price, financials, technicals, news |
| 2 | **Data Validation** | — | Quality check, blocks pipeline on failure |
| 3 | **Fundamental** | YF quoteSummary | Revenue, margins, ROCE, debt, cash flow |
| 4 | **Valuation** | YF + DCF | P/E, P/B, fair value, discount to intrinsic |
| 5 | **Technical** | YF OHLCV | RSI, MACD, SMA50/200, support/resistance |
| 6 | **News & Sentiment** | YF news feed | Headline sentiment, event risk |
| 7 | **Risk** | YF + derived | Leverage, liquidity, market cap risk |
| 8 | **Macro / Sector** | Static + AI | India policy, capex cycle, sector tailwinds |
| 9 | **Corporate Actions** | YF events | Dividends, splits, upcoming earnings |
| 10 | **Memory** | Report repo | Thesis drift detection across prior reports |
| 11 | **Critic / Debate** | Azure AI | Challenges weak assumptions |
| 12 | **Portfolio** | Azure AI | Final verdict, allocation, bull/bear thesis |

---

## Scoring Weights

```
Weighted Score =
  Fundamental    × 30%
  Risk (inv.)    × 20%
  Valuation      × 20%
  Technicals     × 15%
  News           × 10%
  Macro/Sector   ×  5%

Buy  ≥ 65
Hold 45–64
Sell < 45
```

---

## Diagnostics API

Test all external API connections before analyzing stocks:

```bash
# Full health check
GET /api/diagnostics/health

# Test any ticker end-to-end
GET /api/diagnostics/ticker/RELIANCE

# Test Yahoo Finance URLs
GET /api/diagnostics/yahoo/HAL

# Test Azure AI Foundry only
GET /api/diagnostics/foundry

# Quick ping
GET /api/diagnostics/ping
```

Or use the **Diagnostics page** in the UI at `/diagnostics`.

---

## Live Data Sources

| Data | Source | Cache TTL |
|------|--------|-----------|
| Price | `query1.finance.yahoo.com/v8/finance/chart/{ticker}.NS` | 5 min |
| Financials | Yahoo quoteSummary (crumb auth) + chart meta fallback | 6 hours |
| Technicals | Yahoo OHLCV 6-month (RSI/MACD/SMA computed) | 30 min |
| News | `query1.finance.yahoo.com/v1/finance/search?q={ticker}` | 30 min |
| Corporate actions | Yahoo chart events (div, split, earn) | 1 hour |

**Ticker format:** Any valid NSE ticker works — `RELIANCE`, `TATASTEEL`, `INFY`, `ADANIPORTS`.
Tries NSE (`.NS`) first, falls back to BSE (`.BO`) automatically.

---

## Architecture

```
Angular 18 (SPA)
    ↕ REST + SignalR (live pipeline updates)
.NET 9 Web API
    ↕
OrchestratorAgent
    ├── Agent 1:  DataIngestionAgent   → Yahoo Finance REST
    ├── Agent 2:  DataValidationAgent  → Quality gate
    ├── Parallel (Agents 3-10):
    │   ├── FundamentalAgent
    │   ├── ValuationAgent
    │   ├── TechnicalAgent
    │   ├── NewsSentimentAgent
    │   ├── RiskAgent
    │   ├── MacroSectorAgent
    │   ├── CorporateActionsAgent
    │   └── MemoryAgent
    ├── Agent 11: CriticAgent          → Azure AI Foundry
    └── Agent 12: PortfolioAgent       → Final verdict

Infrastructure:
  Yahoo Finance HTTP client (no API key needed)
  Azure AI Foundry (GPT-4o-mini for summaries)
  In-memory cache (Redis optional)
  SignalR for real-time pipeline progress
```

---

## Deploy to Azure

```bash
az group create --name rg-india-research --location eastus
az deployment group create \
  --resource-group rg-india-research \
  --template-file infra/bicep/main.bicep \
  --parameters env=prod

# Set secrets
az webapp config appsettings set \
  --name india-research-prod-api \
  --resource-group rg-india-research \
  --settings \
    AzureFoundry__Endpoint="https://YOUR.openai.azure.com" \
    AzureFoundry__ApiKey="your_key"
```

---

## Disclaimer

For informational purposes only. Not SEBI-registered investment advice.
Always consult a qualified financial advisor before making investment decisions.
