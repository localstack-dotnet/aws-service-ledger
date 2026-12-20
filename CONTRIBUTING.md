# Contributing

Branch from `release/1.0` and target it in your pull request. Use Conventional Commits. Include the documentation for every changed contract or maintenance step. Describe any data changes and pin moves in the pull request.

Install the SDK pinned in `global.json` and run these commands from the repository root.

```sh
dotnet restore
dotnet build --no-restore
dotnet test --project tests/ServiceLedger.Tests/ServiceLedger.Tests.csproj --no-build
```

Select the baseline from the highest stable release tag whose version is lower than the lock's `ledgerRelease`, or fall back to `sources/bootstrap-ledger.json` when no tag qualifies:

```sh
mapfile -t tags < <(git tag --list 'v*')
baseline=$(dotnet run --project src/ServiceLedger --no-build -- select-baseline "${tags[@]}")
```

When `baseline` is a tag, extract `"${baseline}:ledger.json"` with `git show` into a temporary file, set `released_ledger` to that file (not the working-tree ledger), and verify against it:

```sh
dotnet run --project src/ServiceLedger --no-build -- verify "$released_ledger"
```

When `baseline` is `none`, verify against the approved bootstrap import:

```sh
dotnet run --project src/ServiceLedger --no-build -- verify sources/bootstrap-ledger.json
```

Commit the generated files with the input change that produced them. Add a reason and a deciding PR to each alias. [Maintenance](docs/maintenance.md)
