# Domain docs

<!-- PLAN-01 T02：2026-11-16 納入版控。 -->

Layout: **single-context**.

- `GLOSSARY.md` at the repo root is the one glossary. Read it before naming anything in tests, issues, or code, so vocabulary matches the domain.
- `docs/adr/` holds architecture decision records. Read every ADR that touches the area you are working in; do not silently contradict one.
- When a term is resolved or a decision is made, write it down at that moment: glossary term inline, ADR only when the decision is hard to reverse, surprising, and a real trade-off.
- The glossary defines domain nouns only — never implementation details, never specs.
