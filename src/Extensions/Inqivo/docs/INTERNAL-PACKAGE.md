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
# Requires Docker; each command starts/removes its own SQL Server container.
python3 scripts/validation/InqivoPackagedHost/validate.py --channel 17 --database sqlserver
python3 scripts/validation/InqivoPackagedHost/validate.py --channel 18 --database sqlserver
```

The gate creates a disposable feed outside the source tree, builds Shared, Hub, Starter Kit
and Inqivo from the same checkout on the pinned Umbraco 17 host. It builds every Vite frontend before MSBuild evaluates wwwroot, then disables duplicate client builds during pack, and restricts the candidate
to current Shared/Hub 1.2.0 minimums and the tested Umbraco 17 host pin through 18.
It rewrites only temporary nuspecs using the repository's existing range helper.
These are **candidate validation bounds**, not a promise about released dependencies.
Normal Inqivo packing stays disabled. The isolated internal pack property is required and
only the current alpha/17 build is accepted.

Each host in the default internal mode restores with package-source mapping (all UMBFY packages from the disposable
feed), a fresh package cache and no project references. It publishes, boots, checks the
registry, compiled Razor form view, real static files, anonymous management denial and
all migration tables plus the final checkpoint. Both standalone and Starter Kit coexistence
are checked on SQLite and SQL Server, including restart with the same database/key ring,
removal of Inqivo in a newly published host while retaining Hub and any Starter Kit package,
and fresh package reinstall. The SQL Server case exclusively starts its own 2022 container
on a dynamically allocated numeric loopback port, with random credentials and generated
database names; no external connection setting is accepted. The test waits for native
unattended migration completion before proceeding.

For the joint release, retain the simultaneous clean coexistence install and additionally
provision a distinct Starter Kit + Hub-only database and key ring. Assert the native
Contact Form content/settings identities and single Block Grid entry, no Inqivo table,
optional element, picker or grid entry. Install Inqivo into that same database with the
same key ring using the independently published package-only host: assert the optional
content/settings/picker identities, one Inqivo grid entry, matching cold catalogue and
all original entries. Check the existing site again after removing and reinstalling Inqivo,
with exact synthetic rows retained. Separate physical application folders isolate local
site caches; package removal may retain native optional schema. The cold coexistence
restart/recovery also verifies the native grid catalogue. No new route exists in a
shipped package; the schema read endpoint is disposable loopback-only. These checks
validate native schema and data retention, not a full previous-version Starter Kit
content upgrade or real authenticated browser journey.

Once a new host has stopped, create synthetic relational migration-fixture records for
form, version, nonempty submission, consent, contact, lead and source association. Verify
exact inserted values and counts after restart, uninstall and reinstall. These are direct
fixture rows in the actual migrated schema, not authenticated API or browser creation.
Rehearse database recovery into a separate new database (SQLite backup API; SQL Server
COPY_ONLY backup, checksum verification and RESTORE with new file paths), copy the
private disposable key ring and boot the restored host. Recheck both restored and original
records. No production backup, database, key or account is used. Runtime delivery and remote
ecosystem connection remain disabled.
No node/npm tooling is needed by the consumer itself.

CI logs only check outcomes and ordinary build output; no package, symbol, consumer
database, key ring, host log or cache is uploaded. The temporary directory is removed
on normal completion or failure. Never copy the internal package to an external feed.
For the manual **published-dependency** variant, use `--dependency-source published` on
all four channel/provider commands only after the exact Shared and Hub 1.2.0 exist on
nuget.org. It deliberately does not pack local Shared/Hub, maps those exact package IDs
to nuget.org, uses a fresh consumer cache without the existing HTTP cache or fallback
folders, and verifies the restore graph and recorded package source. Inqivo and optional
Starter Kit remain the internal checkout candidates. This mode is not enabled by default
in CI and does not publish anything. See [RC1 preparation](RC1-PREPARATION.md) for the
commands, observed dependency availability and remaining distribution gates.

Actual CI results for all four jobs, authenticated populated-record browser acceptance,
real Sandbox payment lifecycle, actual production-like deployment and a reviewed
commercial/distribution decision remain required before any RC or public publication.
