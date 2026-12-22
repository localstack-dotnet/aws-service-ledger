# Maintaining the ledger

## Check emulator health captures

From the repository root, compare a saved `/_localstack/health` JSON response from the selected emulator with its locked source snapshot:

```sh
dotnet run --project src/ServiceLedger -- health-check floci ../floci-health.json
dotnet run --project src/ServiceLedger -- health-check localstack-current ../localstack-health.json
```

Floci must report exactly the registry keys with `includeInStatus: true`. Current LocalStack can report a nonempty subset of the coverage index because visibility depends on the license. `pinpoint` is a known additional health key and does not satisfy the nonempty requirement on its own. The check verifies the lock against `ledger.json`, compares keys regardless of their state, rejects empty, duplicate-key or malformed responses and names the unexpected and missing keys. It does not start containers, identify the running image, or establish operation support. Keep captures outside the repository.

## Review drift offline

After updating the pins, refreshing snapshots and regenerating, run `dotnet run --project src/ServiceLedger -- drift ../previous-release` from the candidate checkout. Supply a trusted directory with the previous `ledger.json` and matching `sources/sources.lock.json`. The command verifies the current artifacts against that ledger, checks the previous lock hash, reads the previous lock without requiring the current source set, and reports changed, added and removed sources, added identities, lifecycle transitions, CLI names and listing changes. An unresolved join fails verification; review the named decision in `aliases.json`. Drift reads local files only and does not select upstream versions or open a pull request.

## Generate and verify

The repository targets .NET 11 and uses the SDK selection in `global.json`. Build with `dotnet build` and run the xUnit v3 suite on Microsoft.Testing.Platform with `dotnet test --project tests/ServiceLedger.Tests/ServiceLedger.Tests.csproj`. The build uses the .NET SDK's recommended analyzer set pinned to analysis level 10.0 and treats warnings as errors. This selects the recommended correctness and maintainability rules consistently across both projects.

Generate from the repository root after changing fixtures, pins, or aliases.

```sh
dotnet run --project src/ServiceLedger --no-build -- generate
```

Select the baseline with `select-baseline`: it picks the highest stable `v<major>.<minor>.<patch>` release tag whose version is lower than the lock's `ledgerRelease`, or prints `none` when no tag qualifies:

```sh
mapfile -t tags < <(git tag --list 'v*')
baseline=$(dotnet run --project src/ServiceLedger --no-build -- select-baseline "${tags[@]}")
```

When `baseline` is a tag, extract `"${baseline}:ledger.json"` with `git show` into a temporary file, set `released_ledger` to that file (not the working-tree ledger), and verify against it:

```sh
dotnet run --project src/ServiceLedger --no-build -- verify "$released_ledger"
```

When `baseline` is `none`, use the approved import as the baseline:

```sh
dotnet run --project src/ServiceLedger --no-build -- verify sources/bootstrap-ledger.json
```

`generate` validates the normalized inputs and writes `ledger.json` and both files in `generated/`. It reads any existing ledger to preserve service IDs, enum names, ordinals, and first-release versions. Give `generate` an output directory to write elsewhere with the same inputs.

`verify` validates the schemas, checks the raw snapshot bytes against `sources/sources.lock.json`, generates into a temporary directory, and compares all three artifacts byte for byte. The ledger records the SHA-256 of the lock file. After bootstrap, verify derives membership and new ordinals from the pinned inputs and the supplied release ledger. CI passes the repository's `v*` tags to `select-baseline` and supplies `ledger.json` from the returned tag, or the bootstrap import when `select-baseline` prints `none`.

A published release does not change. When the tag for the lock's `ledgerRelease` exists, CI also requires `ledger.json` to be byte-identical to that tag. Raise `ledgerRelease` in the same change as the first edit that alters `ledger.json` after a release. `select-baseline` then returns the published tag, and `verify` protects all of its rows.

On a schema major bump, update the `release/1.0` branch triggers in [`verify.yml`](../.github/workflows/verify.yml) and the `ledgerRelease` major pattern in [`sources-lock.schema.json`](../schema/sources-lock.schema.json).

## Review source and alias changes

To regenerate pinned upstream extracts, run `dotnet run --project src/ServiceLedger --no-build -- refresh`
from the repository root. First update `sources/sources.lock.json` with the reviewed refs, integrity
anchors and capture dates. Refresh uses only public unauthenticated GETs: AWS SDK for .NET and
botocore Git tags and commit archives, the LocalStack coverage index, and Floci's registry and docs at
the pinned tag. It validates the frozen legacy snapshot locally and leaves its bytes unchanged.
When a client in the previous SDK snapshot is absent from the pinned SDK, refresh reads the package's last stable
version from the public NuGet index and records it under `removed` in the new snapshot. Later refreshes keep the
entry unless the client returns.
If a source requires login, a Git tag moves, or the coverage bytes, revision or date no longer match
the lock, stop and review the pin. Refresh does not publish snapshots until all inputs validate.
Refresh rejects malformed or empty Floci listings and reports the source and record position without quoting upstream data.
The LocalStack coverage index is a moving public document, so `refresh` fails closed when it changes and requires a reviewed pin update. `refresh` has no `--bump` option, and there is no scheduled drift job; `drift` runs locally against supplied inputs.
`generate` and `verify` use the committed snapshots and do not fetch upstream content.

- Pin Git sources to a ref and commit and coverage documents to a source ref and SHA-256. The coverage pin also records the source revision and generation time. Pin a legacy health snapshot with a `MAJOR.MINOR.PATCH` version tag, optionally qualified as `repository:tag`. Do not use an image digest as the ref. The lock separately hashes each normalized snapshot.
- For a new vendor, add an entry to the generator's vendor table, register the ID in the source-lock schema's `sources` properties and required list and in the snapshot schema's source enums, and add a pinned snapshot and its test fixture. `generate` fails when the pin, a schema source ID or the snapshot is missing.
- Keep an existing row when its SDK client or vendor listing disappears. The generator records the SDK tag and the last package version on a removal transition. The `removed` entry in the SDK snapshot provides the last package version for that transition. Old rows with unknown history can carry a lifecycle note.
- Admit a new service only if the pinned AWS SDK has a client and LocalStack current or Floci lists it. The legacy snapshot only enriches rows already admitted. Assign new ordinals starting after the highest existing ordinal, in ordinal-ignore-case service ID order.
- Join SDK service IDs to botocore IDs. Join LocalStack keys to botocore directory names. For Floci, use CBOR service IDs, then Smithy target names, then botocore directory or endpoint prefixes. Record ambiguous joins and exceptions in `aliases.json`. Each entry has a reason and the deciding PR. Verification rejects unused entries.
- Commit snapshot, lock, alias, ledger, matrix, and documentation changes together where affected. Generated JSON uses UTF-8 without a BOM, LF, two-space indentation, schema property order, and a final newline.

## Bootstrap and release

`sources/bootstrap-ledger.json` is the independent schema-v1 import from [LocalStack.Client at `6cd31d4`](https://github.com/localstack-dotnet/localstack-dotnet-client/tree/6cd31d47600bd8361584a20058e278302acb321b/src/LocalStack.Client/Enums). It keeps the shipped enum names, ordinals, service IDs and original CLI names. Do not regenerate it from the working ledger. The two approved CLI changes are `elasticsearch` to `es` and `eventbridge` to `events`. Synthetic S0 data remains under `tests/ServiceLedger.Tests/Fixtures/S0/`.

When verification uses the import, it checks the approved SHA-256 of the UTF-8 lines containing service ID, enum name, ordinal, and original CLI name, separated by tabs and ending in LF, in ordinal order.

For a release, record new rows, lifecycle transitions, listing changes, and pin moves in the changelog. After verification, publish `ledger.json`, both matrix views, and `SHA256SUMS` at the release tag. [Versioning and compatibility](../README.md#compatibility)

The first public release is `v1.1.0`, so the original rows keep `addedIn: 1.0.0` and the appended rows record `1.1.0`. The bootstrap needs no separate tag. Until a stable release tag lower than the lock's `ledgerRelease` exists, verify against the approved import as CI does. To reproduce the release bundle locally, choose a new output directory.

```sh
dotnet run --project src/ServiceLedger --no-build -- stage-release v1.1.0 sources/bootstrap-ledger.json ../ledger-candidate
(cd ../ledger-candidate && sha256sum -c SHA256SUMS)
```

For later releases, supply the proposed stable tag and the previous release's ledger as described above. The baseline cannot be the working-tree `ledger.json` or a ledger built from the current source lock. The tag must match `v` followed by the lock's `ledgerRelease`. Staging runs the offline verification, then writes the three verified files under their release names and a checksum manifest into a new directory. It does not authenticate the baseline, create a tag, or publish anything.
