# Mutation coverage matrix

Source of truth: `MutationSupportMatrix` + ENV-09 execution live proof + ENV-15 `proof/mutation-coverage`.

| Artifact | Create | Update | Delete | Notes |
| --- | --- | --- | --- | --- |
| DocumentType | PASS | PASS | PASS | Live execution proof |
| ElementType | PASS | PASS | PASS | Live execution proof |
| DataType | PASS | PASS | PASS | Live execution proof |
| Template | PASS | PASS | PASS | Live execution proof |
| DictionaryItem | PASS | PASS | PASS | Live execution proof |
| Language | PASS | PASS | PASS | Live execution proof |
| Composition | NOT SUPPORTED | NOT SUPPORTED | NOT SUPPORTED | Applied via owner DT/ET update |
| Domain | NOT SUPPORTED | NOT SUPPORTED | NOT SUPPORTED | Needs site/root binding |
| Content | NOT SUPPORTED | NOT SUPPORTED | NOT SUPPORTED | Non-goal |
| Media | NOT SUPPORTED | NOT SUPPORTED | NOT SUPPORTED | Non-goal |

Rename is modelled as update of alias/name fields where Umbraco services allow; not a separate operation.
