# AWS Service Ledger

The AWS Service Ledger is the shared catalog of AWS service identities and emulator listings used by LocalStack.Client and the Aspire integration. It gives both consumers the same AWS SDK service IDs, enum names, and explicit ordinals.

The proposed first public release, `v1.1.0`, preserves the 133 LocalStack.Client identities from the `1.0.0` bootstrap and appends 56 more. Of the 189 identities, 182 have clients in the pinned AWS SDK. The other seven keep their original names and ordinals for compatibility. See the [generated service matrix](generated/service-catalog.md). This candidate is not an approved release. Pin only an authorized published tag after verifying its commit and checksums; a checksum cannot establish who authorized the tag.

## Listings

**Listed is not supported.** A listing records which service keys a vendor named at a particular snapshot. Operation coverage, plan access, and runtime behavior depend on the emulator version and the scenarios exercised by the consumer's functional tests. Snapshot provenance records a version tag or source ref. Each repository owns its own image version pins.

## Repository layout

| Path | Purpose |
| --- | --- |
| `ledger.json` | Versioned consumer contract |
| `schema/` | JSON Schemas for the ledger, source lock, aliases, and snapshots |
| `sources/` | Pinned upstream references and snapshot SHA-256 hashes |
| `snapshots/` | Normalized inputs for offline generation |
| `aliases.json` | Reviewed join, naming, and membership decisions |
| `generated/` | Markdown and JSON presentation views |
| `src/ServiceLedger/` and `tests/ServiceLedger.Tests/` | Generator and tests |
| `docs/` | Decision record and maintenance procedure |

## Consumer contract

The contract for each consumer is a byte-identical `catalog/ledger.json` and a `catalog.lock.json` with the repository, release tag, resolved commit, schema version and SHA-256 hash. At update time, resolve the tag to its commit, download the ledger from that immutable revision and check its hash against the release's `SHA256SUMS`. A checksum cannot establish who authorized the tag. Builds and pull request verification use the vendored bytes. Each consumer implements its own offline generation and verification in its own build tooling. A locally staged bundle is not a released pin.

An enum name, ordinal and `serviceId` stay fixed once released. A consumer may apply product-specific CLI name holds, select a subset for a view and add presentation. Never renumber the selected rows. Use `cliName` for the AWS CLI.

| Lock field | Required check |
| --- | --- |
| `repository` | `localstack-dotnet/aws-service-ledger` |
| `tag`, `commit` | At update, resolve the stable release tag to its full commit ID, peeling an annotated tag. Do not follow the branch tip. |
| `schemaVersion` | Matches the data file. Check the compatibility rules below separately from the release number. |
| `files["ledger.json"]` | SHA-256 of the exact bytes. Check locally on every build that consumes a new pin. Reject a missing or conflicting checksum at update. |

Before replacing the last good pin, verify the candidate and regenerate into a temporary location. A local override must have a reason and match a real row. Reject unused entries, invented services, changed identities and edits to vendor facts. Fix an incorrect mapping here rather than patching it independently in each product.

### From listing to readiness

`listings.<vendor>.keys` contains external service keys. Several identities can share a key. Floci's optional `configKey` identifies a different configuration switch; it does not say whether the external key appears in health. For example, `sts` uses the `iam` switch but is absent from the pinned status response.

Consumers that need Floci status visibility must also verify `sources/sources.lock.json` against `sourcesLockSha256` and `snapshots/floci.json` against the lock's `sources.floci.snapshotSha256` at the same commit. Use `includeInStatus` from that snapshot. Keep enough verified input to repeat the check offline. Do not substitute a configuration switch or CLI name for an absent health key.

### Compatibility

| Change | Version effect |
| --- | --- |
| New service or listing, removed listing, lifecycle transition, or plan value | Data change, release minor, same schema version |
| New optional property or vendor ID | Additive schema change, schema minor and release minor |
| Removed, renamed, or newly required property, changed type or meaning, or new closed enum value | Breaking schema change, schema major and release major |
| Removed service, changed `serviceId` or enum identity, or reused ordinal | Forbidden |

Release tags use `vMAJOR.MINOR.PATCH`, with MAJOR equal to the schema major. Use PATCH for fixes that change no row, such as matrix wording. A consumer reads `schemaVersion` in the ledger, accepts higher minors of its supported major, and ignores unknown properties and vendor IDs. It rejects other majors and unknown closed enum values. Producers validate strictly against the current schema.

[Ledger v1 schema](schema/ledger.v1.schema.json) · [Architecture decision](docs/adr/0001-own-the-shared-ledger.md) · [Maintenance](docs/maintenance.md)

## License

[MIT](LICENSE)
