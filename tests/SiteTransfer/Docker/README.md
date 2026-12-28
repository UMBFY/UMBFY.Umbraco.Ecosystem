# Platform Web Docker harness

Disposable local staging site for Site Transfer. The image publishes `src/Platform/UMBFY.Umbraco.Web` for Umbraco 17.6.2. It does not create a separate Umbraco project.

Build from the repository root:

```bash
tests/SiteTransfer/Docker/scripts/harness.sh new-env
tests/SiteTransfer/Docker/scripts/harness.sh build
tests/SiteTransfer/Docker/scripts/harness.sh start
```

Staging listens on `http://127.0.0.1:8085` only. SQLite, media, Data Protection keys, and Umbraco data live in named volumes. Credentials are generated into `tests/SiteTransfer/Docker/.env` and are not committed.

The host source process is the same published build on `http://127.0.0.1:44373` with identity `ENV-LOCAL`. Docker Staging uses `ENV-DOCKER-STAGING`. Operational detail is in `docs/site-transfer/docker-e2e/`.

Reset deletes only the disposable staging volumes and requires the confirmation token `ResetDisposableDockerE2E`.
