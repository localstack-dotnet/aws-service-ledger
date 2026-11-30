# AWS Service Ledger

The AWS Service Ledger is the shared catalog of AWS service identities and emulator listings used by LocalStack.Client and the Aspire integration. It gives both consumers the same AWS SDK service IDs, enum names, and explicit ordinals.

The `v1.0.0` bootstrap contains the 133 existing LocalStack.Client service identities, with lifecycle and listings derived from pinned upstream snapshots. See the [generated service matrix](generated/service-catalog.md).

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

Consumers check in byte-identical `catalog/ledger.json` and a `catalog.lock.json` with the repository, release tag, resolved commit, schema version, and SHA-256 hash. A Cake update target resolves the tag, downloads the ledger at the immutable commit, and checks the hash against the release's `SHA256SUMS`. Builds and pull request verification use the vendored bytes. Each consumer generates its own code and checks the lock hash and schema version locally.

An enum name, ordinal, and `serviceId` stay fixed once released. A consumer may apply product-specific CLI name holds, omit entries from its output, and add presentation. Vendor listings and catalog identity come from the ledger. Use the keys under `listings.<vendor>.keys` for emulator configuration and health checks. Use `cliName` for the AWS CLI. In Client 3.1, listings can appear in generated XML documentation. The public API has no `ListedBy` member.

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
