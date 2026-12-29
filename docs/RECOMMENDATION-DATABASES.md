# Community recommendation databases

The recommendation engine is planned as a set of independent provider adapters. It must not rely on one community list as an unquestionable source of truth.

## Candidate sources for evaluation

- Universal Android Debloater Next Generation (UAD-ng) package list.
- Android Debloat List package catalogue.
- Manufacturer documentation for preloaded applications and supported removal/disable behaviour.
- Android platform documentation for package manager and user-level uninstall behaviour.

These are candidate inputs, not bundled data. Before importing or distributing any source, verify its current repository, licence, attribution requirements, schema, update cadence and provenance. Do not assume that source code and database content have identical licences.

## Provider contract

Each provider should return records containing, where available:

- Provider name and canonical source URL.
- Upstream revision or commit identifier.
- Retrieval timestamp.
- Package identifier and manufacturer/category tags.
- Original source classification, preserved verbatim.
- Original description and rationale.
- Android version/device scope, if supplied upstream.
- Licence and attribution metadata.

## Recommendation presentation

DroidManager should display each provider's opinion separately. If sources disagree, show the disagreement. A DroidManager safety overlay may add context, but must never silently rewrite the provider's original label.

No provider label may trigger an ADB operation. Recommendations are advisory; every device change requires user review and explicit confirmation.

## Offline behaviour

- Database refresh is user-initiated.
- Downloaded snapshots remain available offline.
- Show when each source was last refreshed.
- Do not require an account, telemetry or a remote service to inspect a phone or use a previously downloaded database.
