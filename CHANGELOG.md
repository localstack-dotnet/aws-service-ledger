# Changelog

## Unreleased

- `refresh` records the last package version of a client that left the AWS SDK, so `generate` can record its removal.
- `health-check` names the unexpected and missing keys.
- CI rejects a `ledger.json` that differs from the published tag of the same `ledgerRelease`.

## 1.1.0

- Add offline release staging with checksums, baseline drift reports, and health capture checks for Floci and current LocalStack.
- Add `select-baseline` so verification selects the highest stable release tag lower than the lock's `ledgerRelease`, falling back to `sources/bootstrap-ledger.json`, and parse previous locks without the current closed source set during `drift`.
- Expand the first public release candidate to 189 identities for `v1.1.0`. Append ordinals 133–188 for SDK clients listed by current LocalStack or Floci. Preserve all bootstrap rows, lifecycle states, source pins and schema version.
- Add ledger schema v1, fixture-backed generation, and offline verification.
- Import the 133 Client identities as the internal `1.0.0` baseline, including seven services absent from the pinned AWS SDK, and generate the vendor listing matrix.
- Record the CLI names `es` for Elasticsearch Service and `events` for EventBridge. Pin AWS SDK for .NET `4.1.14.0`, botocore `1.44.15`, the LocalStack coverage index at revision `b80c165`, the frozen LocalStack `4.14.0` snapshot, and Floci `2.5.0`.
