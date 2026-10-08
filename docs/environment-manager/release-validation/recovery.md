# Recovery

ENV-11 live proof covers:

- Update rollback
- Created item removal
- Deleted item restoration
- Partial deployment recovery
- Subsequent unrelated change conflict
- Identity mismatch
- Idempotent recovery retry
- Independent post-recovery verification

Recovery requires approval and uses current target state + approved recovery plan (not blind snapshot overwrite).
