# 0001. Own the shared AWS service ledger

**Status** Accepted

## Context

LocalStack.Client and the Aspire integration need the same AWS service IDs, enum names, and ordinals. Either product could own the upstream pipeline, but that would tie the other product's data updates to the owner's code and release process.

## Decision

The public AWS Service Ledger owns the source pins, normalization rules, aliases, append-only catalog, and generated vendor matrix. Released service IDs, enum names, and ordinals are immutable. Vendor listings describe the named snapshots.

Publish semver tags with MAJOR equal to the schema major. A new schema major is required for breaking structural or semantic changes. Each consumer vendors the ledger by tag, commit, schema and SHA-256, then generates its own code offline. The consumer owns the update mechanism. Requiring a shared build tool would couple the two build systems without improving identity checks.

## Consequences

Consumers can take releases on independent schedules and reviewers can see the data diff in each consumer. A change to a released catalog identity is prohibited. Changes to catalog data go through this repository. Product code and functional support evidence stay with each consumer. [Consumer contract](../../README.md#consumer-contract)
