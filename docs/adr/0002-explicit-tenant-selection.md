# 0002 Explicit tenant selection

## Context
Several companies use the application. A declaration filed under the wrong company has legal consequences.

## Decision
The tenant is chosen explicitly before work starts (picker or `--tenant`). There is no automatic tenant detection from documents. Marker texts only produce a warning.

## Consequences
One extra click per session; no ambiguity about which company a declaration belongs to. All storage, logs and output paths are partitioned by tenant.

## Status
Accepted
