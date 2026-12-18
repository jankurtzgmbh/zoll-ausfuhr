# 0003 Declarative, teachable layout profiles

## Context
Invoice layouts differ between companies and change over time. Hard-coded parsing rules required code changes for every layout change.

## Decision
Extraction rules are stored as declarative layout profiles (anchors, regions, table columns, row rules, ignore rules) and interpreted by a generic engine. Profiles are created in a layout editor inside the application. No machine learning.

## Consequences
The engine must be expressive enough for real layouts; the first profile is written by hand as JSON before the editor exists. Every extracted value is traceable to a document position.

## Status
Accepted
