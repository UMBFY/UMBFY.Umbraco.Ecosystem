# Changelog

## 0.2.0

### Added

- ENV-01 environment registration with connection metadata
- Secure outbound API-key storage via ASP.NET Core DataProtection
- Read-only remote protocol API (`identity`, `health`, `capabilities`)
- Remote connection client with timeout, auth, SSRF, and same-host redirect controls
- Connection status model including Unauthorized, IdentityMismatch, Incompatible
- Management API CRUD + test-connection / health / capabilities
- Backoffice Environments management UI (add/edit/remove/test)
- Protocol version negotiation (`ProtocolVersion = 1`)
- ENV-00 → ENV-01 package migration (`environment-manager-connectivity-v2`)

### Notes

ENV-01 remote communication is read-only. Environment Manager cannot modify a remote Umbraco environment in this phase.

## 0.1.0

### Added

- ENV-00 foundation for UMBFY Environment Manager
- Domain models for environments, capabilities, snapshots, and comparison
- Package-owned environment metadata persistence and migration
- Management API for local environment metadata and safety status
- Backoffice section foundation with Overview and Environments
- Deny-by-default remote mutation safety gate
- Local Hub package discovery registration without requiring Hub connectivity

### Notes

ENV-00 does not perform environment promotion, synchronization, or remote environment mutation.
