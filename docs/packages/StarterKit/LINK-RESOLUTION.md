# Link Resolution

`IUmbfyLinkResolver` / `UmbfyLinkResolver` produces safe `UmbfyLink` models.

## Supported kinds

- Internal content (`ContentKey` → stable content path; host adapters may enrich)
- External absolute URL (`http`/`https`/`mailto`/`tel`)
- Media (`MediaKey`)
- Anchor (`#id`)
- Relative site paths

## Safety

- Rejects `javascript:`, `data:`, `vbscript:`
- Invalid URIs fail closed (`CanRender == false`, no empty `href`)
- `_blank` adds `rel="noopener noreferrer"`
- Labels required; HTML encoding applied at render time

Prefer native Umbraco link pickers at the schema layer; the resolver is the rendering contract.
