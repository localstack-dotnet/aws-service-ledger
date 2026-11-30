# AWS Service Ledger agent guide

- Check Git status before edits and preserve work you did not make.
- Create feature branches from `release/1.0`. Target every pull request at `release/1.0`. Never commit, push, or open a pull request against `master`.
- Declare `permissions:` in every workflow. Use `contents: read` for verification and grant write permissions only to the job that needs them. Pin each action to its full commit SHA and include the version in a comment.
- Never print, log, or interpolate secrets. Catalog verification uses committed inputs and needs no secrets.
- Keep released service IDs, enum names, and ordinals immutable. Record alias decisions with a reason and the deciding pull request.
- Regenerate the ledger and matrix from the inputs. Check the schemas, hashes, output bytes, and released identities with `verify "$released_ledger"` after the first release. Use `ledger.json` from the latest release tag as the baseline. Use bare `verify` only before the first release and only when there is no baseline.
- Update the documentation in the same change as the behavior or contract it describes. Read the maintenance procedure before changing pins, aliases, or generated outputs. [Maintenance](docs/maintenance.md)
