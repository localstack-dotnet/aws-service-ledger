# AWS Service Ledger agent guide

**One verified list of AWS services, with identities that never change, for LocalStack.Client and the Aspire packages.** Every design, plan, and brief starts from this sentence. Only the maintainer changes it.

## Approval

- Commit, push, open pull requests, and dispatch CI without asking. Merge a pull request into `release/1.0` once CI is green and an independent review found nothing blocking.
- The maintainer decides the sentence above, new suppressions, release tags and GitHub releases, anything on `master`, repository settings and secrets, and posts outside the `localstack-dotnet` organization.
- Create feature branches from `release/1.0` and target every pull request at it. Never commit, push, or open a pull request against `master`.

## The data

- Keep released service IDs, enum names, and ordinals immutable. Record alias decisions with a reason and the deciding pull request.
- Regenerate the ledger and matrix from the inputs; never edit them by hand.
- Check the schemas, hashes, output bytes, and released identities with `verify "$released_ledger"`. [Contributing](CONTRIBUTING.md) shows how to select that baseline. Use bare `verify` only when there is no baseline.
- After a release, raise `ledgerRelease` in the first change that alters `ledger.json`.
- Catalog verification uses committed inputs and needs no secrets. Never print, log, or interpolate one.

## Changes

- Check Git status before edits and preserve work you did not make.
- Build nothing that nobody asked for. Fix a problem you find inside your change, and record only what you truly leave open.
- Update the documentation in the same change as the behavior or contract it describes.
- A test protects the published ledger or a failure that happened. If nobody can name the defect that would go unnoticed without it, do not write it. The pull request names each new test with that defect, and each removed test with what catches its defect now.
- Only the maintainer decides about removing, skipping, or weakening a test that shipped in a published release, also when it was moved or renamed since.
- Tests added since then are pruned without asking when they protect nothing. A bulk removal needs two readers from two different model families, and a planted defect with all removals applied; without a second family there is none.
- Every review also answers "what can be deleted?" for the code, tests, prose, and configuration in the diff.
- Declare `permissions:` in every workflow. Use `contents: read` for verification and grant write permissions only to the job that needs them. Pin each action to its full commit SHA and include the version in a comment.

## Read first

| Task | Document |
| --- | --- |
| Build, test, and verify a change | [Contributing](CONTRIBUTING.md) |
| Pins, aliases, refreshes, and generated outputs | [Maintenance](docs/maintenance.md) |
| What consumers may rely on | [README](README.md#consumer-contract) |
| Why the ledger is a separate repository | [ADR 0001](docs/adr/0001-own-the-shared-ledger.md) |
| Priorities and open work | [Organization roadmap](https://github.com/localstack-dotnet/.github/blob/main/ROADMAP.md#shared-aws-service-catalog) |
