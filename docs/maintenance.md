# Maintaining the ledger

## Generate and verify

The repository uses the exact SDK in `global.json`. Build with `dotnet build` and run the suite with `dotnet test`. The build uses the .NET SDK's recommended analyzer set pinned to analysis level 10.0 and treats warnings as errors. This selects the recommended correctness and maintainability rules consistently across both projects.

Generate from the repository root after changing fixtures, pins, or aliases.

```sh
dotnet run --project src/ServiceLedger --no-build -- generate
dotnet run --project src/ServiceLedger --no-build -- verify
```

`generate` validates the normalized inputs and writes `ledger.json` and both files in `generated/`. It reads any existing ledger to preserve service IDs, enum names, ordinals, and first-release versions. Give `generate` an output directory to write elsewhere with the same inputs.

`verify` validates the schemas, checks the raw snapshot bytes against `sources/sources.lock.json`, generates into a temporary directory, and compares all three artifacts byte for byte. The ledger records the SHA-256 of the lock file. Verify accepts the path to an earlier ledger to check released identities. CI uses the latest local `v1.*` release tag if one exists.

## Review source and alias changes

- Pin an upstream Git source to a commit alongside its tag. Record a SHA-256 for fetched documents and an index digest for emulators. The lock records the hash of each normalized snapshot separately from its upstream integrity anchor.
- Keep an existing row when its SDK client or vendor listing disappears. The generator records the SDK tag and the last package version on a removal transition. The normalized SDK snapshot provides the last package version for that transition. Old rows with unknown history can carry a lifecycle note.
- Admit a new service only if the pinned AWS SDK has a client and LocalStack current or Floci lists it. The legacy snapshot only enriches rows already admitted. Assign new ordinals starting after the highest existing ordinal, in ordinal-ignore-case service ID order.
- Join SDK service IDs to botocore IDs. Join LocalStack keys to botocore directory names. For Floci, use CBOR service IDs, then Smithy target names, then botocore directory or endpoint prefixes. Record ambiguous joins and exceptions in `aliases.json`. Each entry has a reason and the deciding PR. Verification rejects unused entries.
- Commit snapshot, lock, alias, ledger, matrix, and documentation changes together where affected. Generated JSON uses UTF-8 without a BOM, LF, two-space indentation, schema property order, and a final newline.

## Bootstrap and release

The checked-in fixtures and the `1.0.0-fixture` row markers are synthetic. When bootstrapping `v1.0.0`, replace the fixture ledger with the seed ledger of imported identities and replace the fixture inputs with pinned snapshots. Keep the fixture scenarios available to the test suite. The first released ledger establishes the immutable identity baseline.

For a release, record new rows, lifecycle transitions, listing changes, and pin moves in the changelog. After verification, publish `ledger.json`, both matrix views, and `SHA256SUMS` at the release tag. [Versioning and compatibility](../README.md#compatibility)
