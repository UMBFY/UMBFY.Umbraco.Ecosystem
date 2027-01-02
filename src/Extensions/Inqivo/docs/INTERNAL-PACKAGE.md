# Inqivo internal package validation

**Internal validation only — 0.1.0-alpha.1. Not a release or customer distribution.**

This disposable candidate is for UMBFY-authorized validation of a package-only consumer.
See the root LICENSE notice. No new licence grant, Marketplace listing, release channel,
pricing, payment, permission, schema or runtime entitlement policy is introduced.

From a clean repository checkout with the SDK from global.json, Node 24 and Python 3.10+:

```sh
npm ci
python3 -m unittest discover -s scripts/validation/InqivoPackagedHost -v
python3 scripts/validation/InqivoPackagedHost/validate.py --channel 17
python3 scripts/validation/InqivoPackagedHost/validate.py --channel 18
```

The gate creates a disposable feed outside the source tree, builds Shared, Hub, Starter Kit
and Inqivo from the same checkout on the pinned Umbraco 17 host. It builds every Vite frontend before MSBuild evaluates wwwroot, then disables duplicate client builds during pack, and restricts the candidate
to current Shared/Hub 1.2.0 minimums and the tested Umbraco 17 host pin through 18.
It rewrites only temporary nuspecs using the repository's existing range helper.
These are **candidate validation bounds**, not a promise about released dependencies.
Normal Inqivo packing stays disabled. The isolated internal pack property is required and
only the current alpha/17 build is accepted.

Each host restores with package-source mapping (all UMBFY packages from the disposable
feed), a fresh package cache and no project references. It publishes, boots, checks the
registry, compiled Razor form view, real static files, anonymous management denial and
all migration tables plus the final checkpoint. Both standalone and Starter Kit coexistence
are checked on SQLite, including restart with the same database/key ring and removal of
Inqivo in a newly published host while retaining Hub and any Starter Kit package.
Uninstall checks retained migration schema/state, not removal or retention of populated
customer records. Runtime delivery and remote ecosystem connection remain disabled.
No node/npm tooling is needed by the consumer itself.

CI logs only check outcomes and ordinary build output; no package, symbol, consumer
database, key ring, host log or cache is uploaded. The temporary directory is removed
on normal completion or failure. Never copy the internal package to an external feed.
Actual CI results, SQL Server packaged-host validation, populated-record and browser
acceptance, real Sandbox payment lifecycle and a reviewed commercial/distribution
decision remain required before any RC or public publication.
