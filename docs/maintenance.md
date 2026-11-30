# Maintaining the ledger

## Generate and verify

The repository targets .NET 11 and uses the SDK selection in `global.json`. Build with `dotnet build` and run the xUnit v3 suite on Microsoft.Testing.Platform with `dotnet test --project tests/ServiceLedger.Tests/ServiceLedger.Tests.csproj`. The build uses the .NET SDK's recommended analyzer set pinned to analysis level 10.0 and treats warnings as errors. This selects the recommended correctness and maintainability rules consistently across both projects.

Generate from the repository root after changing fixtures, pins, or aliases.

```sh
dotnet run --project src/ServiceLedger --no-build -- generate
```

After the first release, verify against `ledger.json` from the latest release tag. Set `released_ledger` to the path of that file, not the working-tree ledger:

```sh
dotnet run --project src/ServiceLedger --no-build -- verify "$released_ledger"
```

Before the first release, use bare `verify` only if there is no baseline:

```sh
dotnet run --project src/ServiceLedger --no-build -- verify
```

`generate` validates the normalized inputs and writes `ledger.json` and both files in `generated/`. It reads any existing ledger to preserve service IDs, enum names, ordinals, and first-release versions. Give `generate` an output directory to write elsewhere with the same inputs.

`verify` validates the schemas, checks the raw snapshot bytes against `sources/sources.lock.json`, generates into a temporary directory, and compares all three artifacts byte for byte. The ledger records the SHA-256 of the lock file. Verify derives membership and new ordinals from the pinned inputs and the supplied release ledger. It starts with no prior rows when called without a release ledger. CI supplies the ledger from the latest local `v1.*` release tag when one exists.

On a schema major bump, update the `v1.*` release tag selection (including its version regex) and the `release/1.0` branch triggers in [`verify.yml`](../.github/workflows/verify.yml).

## Review source and alias changes

To regenerate pinned upstream extracts, run `dotnet run --project src/ServiceLedger --no-build -- refresh`
from the repository root. First update `sources/sources.lock.json` with the reviewed refs, integrity
anchors and capture dates. Refresh uses only public unauthenticated GETs: AWS SDK for .NET and
botocore Git tags and commit archives, the LocalStack coverage index, and Floci's registry and docs at
the pinned tag. It validates the frozen legacy snapshot locally and leaves its bytes unchanged.
If a source requires login, a Git tag moves, or the coverage bytes, revision or date no longer match
the lock, stop and review the pin. Refresh does not publish snapshots until all inputs validate.
Refresh rejects malformed or empty Floci listings and reports the source and record position without quoting upstream data.
The LocalStack coverage index is a moving public document, so `refresh` fails closed when it changes and requires a reviewed pin update; `--bump` and the drift job are planned for S2.
`generate` and `verify` use the committed snapshots and do not fetch upstream content.

- Pin Git sources to a ref and commit and coverage documents to a source ref and SHA-256. The coverage pin also records the source revision and generation time. Pin a legacy health snapshot with a `MAJOR.MINOR.PATCH` version tag, optionally qualified as `repository:tag`. Do not use an image digest as the ref. The lock separately hashes each normalized snapshot.
- For a new vendor, add an entry to the generator's vendor table, register the ID in the source-lock schema's `sources` properties and required list and in the snapshot schema's source enums, and add a pinned snapshot fixture. The vendor drift test fails if any of those entries or the fixture is missing.
- Keep an existing row when its SDK client or vendor listing disappears. The generator records the SDK tag and the last package version on a removal transition. The normalized SDK snapshot provides the last package version for that transition. Old rows with unknown history can carry a lifecycle note.
- Admit a new service only if the pinned AWS SDK has a client and LocalStack current or Floci lists it. The legacy snapshot only enriches rows already admitted. Assign new ordinals starting after the highest existing ordinal, in ordinal-ignore-case service ID order.
- Join SDK service IDs to botocore IDs. Join LocalStack keys to botocore directory names. For Floci, use CBOR service IDs, then Smithy target names, then botocore directory or endpoint prefixes. Record ambiguous joins and exceptions in `aliases.json`. Each entry has a reason and the deciding PR. Verification rejects unused entries.
- Commit snapshot, lock, alias, ledger, matrix, and documentation changes together where affected. Generated JSON uses UTF-8 without a BOM, LF, two-space indentation, schema property order, and a final newline.

## Bootstrap and release

The checked-in fixtures and the `1.0.0-fixture` row markers are synthetic. When bootstrapping `v1.0.0`, replace the fixture inputs with pinned snapshots and supply the approved imported identities as the verification baseline until the first release tag exists. Keep the fixture scenarios available to the test suite. The first released ledger establishes the immutable identity baseline.

For a release, record new rows, lifecycle transitions, listing changes, and pin moves in the changelog. After verification, publish `ledger.json`, both matrix views, and `SHA256SUMS` at the release tag. [Versioning and compatibility](../README.md#compatibility)
