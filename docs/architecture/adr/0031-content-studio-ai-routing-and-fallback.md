# ADR-0031: AI models for each kind of work, and what continues when a limit is reached

- **Status:** Accepted 2026-12-24 (owner)
- **Scope:** Content Studio product family (core, AI abstraction, AI provider packages)
- **Amends:** [ADR-0027](0027-content-studio-modular-ai-providers.md), "no silent failover to another provider"

## Context

A connection had one text model and one picture model, and a job used the connection that somebody picked. Teams want a cheap
model for one kind of work and a better one for another, and several jobs that run with different services. They also want
work to go on when the credit or the daily limit of a service is used up.

ADR-0027 forbids silent failover. The reasons still hold: another service means another recipient of the content, another
price and another quality, and none of that may change without anybody knowing.

## Decision

- A connection lists the text models and picture models that jobs may use. A job can use nothing else.
- An administrator chooses for each website and each kind of work (create a page, improve, translate, pictures) one model, and
  optionally the ones that continue after it. Without that choice a job never changes to another model.
- A job continues with the next model only when the service reports that the credit or limit is used up, or that it is not
  available. A rejected key, a refused request, an unusable answer and a timeout do not count. After a timeout the first
  service may still finish and charge for the work.
- The models that may continue are fixed when a person confirms the job. The confirmation names them. A change of the list
  asks for a new confirmation.
- Consent, scope, the state of the connection and its configuration are checked again before each model is used. A connection
  without consent, a personal connection and a connector that is off never continue a job.
- The job, its requests and the audit log show which model was left and which one finished.
- An installed connector can be switched off. That stops all its connections and waiting jobs. Switching it on brings the
  connections back as they were.
- The setting `imageModel` is part of the provider contract (`IAiImageGenerator.ImageModelSettingId`). Core puts the picture
  model of the job there.

## Consequences

- Failover exists, but it is never silent: chosen by an administrator, shown before and after, and off by default.
- Work can cost more than expected when a paid model follows a free one. The confirmation shows the names of the models.
- Consent stays with the connection, so more models on one connection need no new consent.
- Field mapping and business discovery use the main model of the connection and stop at its limit. They can follow later.
