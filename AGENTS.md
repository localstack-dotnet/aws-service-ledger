# AWS Service Ledger agent guide

**One verified list of AWS services, with identities that never change, for LocalStack.Client and the Aspire packages.** Every design, plan, and brief starts from this sentence. Only the maintainer changes it.

- Check Git status before edits and preserve work you did not make.
- Create feature branches from `release/1.0`. Target every pull request at `release/1.0`. Never commit, push, or open a pull request against `master`.
- Commit, push, open pull requests and dispatch CI without asking. Merge a pull request into `release/1.0` once CI is green and an independent review found nothing blocking. The maintainer decides release tags and GitHub releases, anything on `master`, repository settings and secrets, and posts outside the `localstack-dotnet` organization.
- Declare `permissions:` in every workflow. Use `contents: read` for verification and grant write permissions only to the job that needs them. Pin each action to its full commit SHA and include the version in a comment.
- Never print, log, or interpolate secrets. Catalog verification uses committed inputs and needs no secrets.
- Keep released service IDs, enum names, and ordinals immutable. Record alias decisions with a reason and the deciding pull request.
- Regenerate the ledger and matrix from the inputs. Check the schemas, hashes, output bytes, and released identities with `verify "$released_ledger"` after the first release. Select the baseline with `select-baseline`: use `ledger.json` from the highest stable release tag whose version is lower than the lock's `ledgerRelease`, or `sources/bootstrap-ledger.json` when `select-baseline` prints `none`. After a release, raise `ledgerRelease` in the first change that alters `ledger.json`. Use bare `verify` only before the first release and only when there is no baseline.
- Update the documentation in the same change as the behavior or contract it describes. Read the maintenance procedure before changing pins, aliases, or generated outputs. [Maintenance](docs/maintenance.md)
- A test protects the published ledger or a failure that happened. If nobody can name the defect that would go unnoticed without it, do not write it.
- Never delete, merge, shorten, skip or weaken an existing test, or test infrastructure, unless the maintainer approved that test by name. That another test also catches the defect is no reason. Tell the maintainer which tests you would remove, who wrote them and when, and what each one catches.
- Every review also asks which code, prose, or configuration in the diff is unnecessary, and whether the diff removes or weakens a test.
- Build nothing that nobody asked for. Fix a problem you find inside your change, and record only what you truly leave open.
