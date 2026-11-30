# Contributing

Branch from `release/1.0` and target it in your pull request. Use Conventional Commits. Include the documentation for every changed contract or maintenance step. Describe any data changes and pin moves in the pull request.

Install the SDK pinned in `global.json` and run these commands from the repository root.

```sh
dotnet restore
dotnet build --no-restore
dotnet test --no-build
dotnet run --project src/ServiceLedger --no-build -- verify
```

Commit the generated files with the input change that produced them. Add a reason and a deciding PR to each alias. [Maintenance](docs/maintenance.md)
