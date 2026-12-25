# ADR-0030: Installing a provider package allows the fixed host of its service

- **Status:** Accepted 2026-12-24 (owner)
- **Scope:** Content Studio product family (core, AI abstraction, AI provider packages)
- **Amends:** [ADR-0027](0027-content-studio-modular-ai-providers.md), the outbound rule of its section on credentials and egress

## Context

ADR-0027 lets the server call only hosts that the operator lists in `UMBFY:ContentStudio:Ai:AllowedOutboundHosts`. The list
protects against an address that somebody enters in the backoffice. The OpenAI package has no such address: its host is a
constant and it refuses any other. Listing it by hand was one more step before the first connection worked, and added no
protection that installing the package did not already need.

## Decision

- A provider package may declare the one fixed public host of its own service with `AddContentStudioAiProviderHost`.
- Core then allows exactly that host, over HTTPS on port 443. No wildcard, IP address, other port or subdomain.
- Every other rule stays: resolved addresses are checked at connect time, private and metadata addresses are blocked, and
  a connection, a key and consent are still needed before anything is sent.
- `AllowProviderPackageHosts: false` turns this off for a deployment. It cannot be changed from the backoffice.
- A package whose address can be entered, such as the OpenAI-compatible one, must not declare a host.

## Consequences

- Less setup: install the package, attest the key ring, add a key.
- A site that installed the OpenAI package but left the list empty can now reach `api.openai.com`, once somebody adds a key
  and gives consent. The changelog says so.
