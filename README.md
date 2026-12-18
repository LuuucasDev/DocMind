<div align="center">

# 📚 DocMind

**Ask questions to your company's documents. Hybrid search, Claude answers, and every citation verified against the source.**

[![CI](https://github.com/LuuucasDev/DocMind/actions/workflows/ci.yml/badge.svg)](https://github.com/LuuucasDev/DocMind/actions/workflows/ci.yml)
![.NET](https://img.shields.io/badge/.NET-10_LTS-512BD4?logo=dotnet)
![pgvector](https://img.shields.io/badge/PostgreSQL-pgvector-4169E1?logo=postgresql&logoColor=white)
![Claude](https://img.shields.io/badge/AI-Claude_(Anthropic)-D97757)
![RAG](https://img.shields.io/badge/RAG-hybrid_search_+_evals-6E40C9)
![License](https://img.shields.io/badge/license-MIT-blue)

</div>

---

## What it does

Upload handbooks, policies and runbooks; ask questions in natural language; get a short answer **with citations you can trust**:

```http
POST /api/v1/ask
{ "question": "Is SMS accepted as a second authentication factor?" }
```

```jsonc
// illustrative response with Claude enabled
{
  "answer": "No. MFA must use an authenticator app or hardware key; SMS codes are not allowed as a second factor [1].",
  "answerable": true,
  "citations": [
    { "source": 1, "quote": "SMS codes are not allowed as a second factor",
      "document": "Information Security Policy", "section": "Information Security Policy › Passwords and authentication",
      "verified": true }
  ],
  "groundingScore": 1.0,
  "sources": [ { "number": 1, "document": "Information Security Policy", "score": 0.03279, "vectorRank": 1, "keywordRank": 1 } ],
  "generatedBy": "claude", "retrievalMs": 4, "generationMs": 1260
}
```

## What makes it production-grade (not a tutorial RAG)

| Problem in naive RAG | DocMind's answer |
|---|---|
| Fixed-size chunks cut topics in half | **Structure-aware chunking**: splits on Markdown headings, packs paragraphs, sentence-level overlap, keeps the heading path (`Policy › Exceptions`) |
| Embeddings miss exact terms (codes, numbers, names) | **Hybrid retrieval**: pgvector (semantic) + BM25 (lexical), merged with **Reciprocal Rank Fusion** |
| The model invents citations | **Grounding validator**: every quote must exist in the cited chunk; a `groundingScore` is returned to the client |
| The model answers from general knowledge | Prompt + typed output with `answerable=false`; unanswerable questions are part of the eval set |
| Prompt injection inside documents | Sources are wrapped as `<source>` data blocks and the model is told never to follow instructions in them |
| "It feels better" after a change | **Eval harness + CI quality gate**: hit@5, MRR, answer accuracy and grounding on a labeled dataset |

## 🏗️ Architecture

```mermaid
flowchart TB
    subgraph Ingestion
        U[Upload .md / .txt] --> CH[MarkdownChunker<br/>heading-aware + overlap]
        CH --> EM[IEmbeddingGenerator<br/>Voyage AI · local fallback]
        EM --> PG[(PostgreSQL + pgvector<br/>HNSW · cosine)]
    end

    subgraph Query
        Q[Question] --> QE[Embed query]
        QE --> VS[Vector search<br/>top 20]
        Q --> BM[BM25 index<br/>top 20]
        VS --> RRF[Reciprocal Rank Fusion<br/>top 5]
        BM --> RRF
        RRF --> LLM[Claude<br/>typed answer + citations]
        LLM --> GV[Grounding validator]
        GV --> A[Answer · verified citations · scores]
    end

    PG --> VS
    PG -. cached, rebuilt on change .-> BM
```

```
src/
├── DocMind.Core            # Chunking, BM25, RRF, grounding, answer contracts — no infrastructure deps
├── DocMind.Infrastructure  # pgvector store (EF Core), Voyage embeddings, Claude generator
├── DocMind.Api             # Minimal APIs, rate limiting, sample-corpus seeding
└── DocMind.Evals           # Evaluation harness (console) used by CI as a quality gate
samples/corpus/             # Fictional fintech handbook used for demos and evals
evals/dataset.json          # Labeled questions, including unanswerable ones
```

All AI dependencies sit behind **Microsoft.Extensions.AI** abstractions (`IChatClient`, `IEmbeddingGenerator`), so models and providers are configuration, not code.

## 📏 Evaluation

`dotnet run --project src/DocMind.Evals` indexes the sample corpus, asks the 18 labeled questions and prints a report. CI publishes it on every run and **fails the build if quality drops**.

Offline baseline (local hashing embeddings + extractive answers, no API keys):

| Metric | Result | Gate |
|---|---|---|
| Retrieval hit@5 | **100%** | ≥ 90% |
| Retrieval MRR | **1.00** | ≥ 0.75 |
| Answer accuracy | **89%** | ≥ 60% |
| Citation grounding | **1.00** | — |

The two misses show the limits of the keyword-based baseline: it can pick a related sentence that lacks the key fact, and it cannot reliably say "I don't know" when words in the question happen to overlap with the documents. That reasoning is what Claude adds — and the eval measures whether a prompt or model change actually improves it.

## 🚀 Run it

```bash
git clone https://github.com/LuuucasDev/DocMind.git && cd DocMind
ANTHROPIC_API_KEY=sk-ant-... VOYAGE_API_KEY=pa-... docker compose up --build
```

Open **http://localhost:8080** (Scalar API reference). The sample handbook is indexed on startup.

| Mode | Embeddings | Storage | Answers |
|---|---|---|---|
| Docker Compose + keys | Voyage AI (`voyage-3.5`) | PostgreSQL + pgvector (HNSW) | Claude |
| `dotnet run`, no keys | Local feature hashing | In-memory | Extractive (offline demo) |

## 📡 API

| Method | Route | Description |
|---|---|---|
| `POST` | `/api/v1/ask` | Answer with verified citations, sources, ranks and timings |
| `GET` | `/api/v1/search?q=` | Retrieval only — inspect vector rank, keyword rank and fused score |
| `GET` / `POST` / `DELETE` | `/api/v1/documents` | List, upload (.md/.txt) and delete documents |

## 🧪 Tests

`dotnet test` — chunking boundaries and overlap, BM25 ranking, hybrid fusion, index invalidation after ingestion, grounding validation of fake quotes, the Claude prompt contract (with a stubbed `IChatClient`) and end-to-end API flows.

## 🛠️ Tech stack

**.NET 10 (LTS)** · ASP.NET Core Minimal APIs · **Anthropic C# SDK** · **Microsoft.Extensions.AI** · Voyage AI embeddings · **PostgreSQL + pgvector** (EF Core, HNSW) · BM25 · Reciprocal Rank Fusion · xUnit v3 · Docker Compose · GitHub Actions (tests + eval gate)

## 🗺️ Roadmap

- [ ] PDF and DOCX ingestion
- [ ] Re-ranking step (cross-encoder) before generation
- [ ] Streaming answers (SSE)
- [ ] Per-user document permissions enforced at retrieval time

## 📄 License

MIT — see [LICENSE](LICENSE).

---

<div align="center">
Built by <a href="https://github.com/LuuucasDev">Lucas Alves</a> · Back-end engineer (C#/.NET, Python)
</div>
