# Changelog

## 0.1.0 - 2026-08-26

### Added

- COL-01 authenticated SignalR realtime runtime behind `ICollaborationRealtimeTransport`.
- `CollaborationHub` at `/umbraco/collaborationHub` with `BackOfficeAccess` authorization.
- Server-derived Umbraco user identity; client-claimed identifiers are ignored.
- Bounded transport ping/ack contracts and connection lifecycle tracking.
- Backoffice realtime client with start/stop/reconnect and duplicate-init protection.
- Header app transport status (Disconnected / Connecting / Connected / Reconnecting).

### Compatibility

- Targets Umbraco 17.x and 18.x (`[17.0.0,19.0.0)`).

## 0.1.0-col00 - 2026-08-25

### Added

- COL-00 dual-version package foundation for Umbraco 17.x and 18.x.
- Domain models for collaboration resources, sessions, and presence.
- Minimal service contracts for presence, sessions, resource resolution, and realtime transport abstraction.
- Umbraco composer registration with null foundation implementations.
- Backoffice header app proof extension (`👥 Collaboration`).
- Unit, architecture, integration, and Umbraco 17/18 compatibility test projects.
- NuGet packaging, marketplace metadata, and documentation source of truth.

### Compatibility

- Targets Umbraco 17.x and 18.x (`[17.0.0,19.0.0)`).
