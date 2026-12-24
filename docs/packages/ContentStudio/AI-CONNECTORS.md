# AI connectors

One page for everything about AI: **Content Studio → AI connectors**. Only administrators see it. Old links to
Settings → AI open it too.

## Set it up

1. **Add connection**: choose the service, enter the key, pick a model and give consent.
2. **Choose models** on the connection: tick every model that people may use. The first one is the main model.
3. Under **Which AI does what**, choose the model for each kind of work. This is optional: without it, forms start with the
   first model.

| Part | What it does |
| --- | --- |
| Installed connectors | Every installed AI package, with a switch. Off stops all its connections; on brings them back as they were |
| Connections | One key for one service. You can have several for the same service, for example one for tests |
| Which AI does what | For each website: the model for a new page, better text, translation and pictures |

## For editors

A form shows an **AI model** list when there is more than one to choose from. It starts with the model chosen by the
administrator. Each request keeps its own choice, so several can wait at the same time with different models. Pictures have
their own list. A page uses the same model for its plan and its text.

## When a limit is reached

Without a choice under **If its limit is reached**, a job stops and says so. With one, it goes on with that model when the
service reports that its credit or limit is used up, or that it is not available. The form shows the name beforehand, and the
request shows afterwards which model was left. A wrong key, a rejected answer or a timeout does not start another model.

The content then also goes to that second service, so it must have consent. A personal connection is never used this way.

Linking fields and filling the business profile always use the main model of the connection and have no next model yet.

## For developers

- Tables `umbfyContentStudioAiDefaults` and `umbfyContentStudioAiConnector`, and one new column each on the connections and
  jobs tables. The package migration adds them at the next start.
- `GET`/`PUT /umbraco/management/api/v1/umbfy/content-studio/ai/models`, `GET …/ai/models/connectors`,
  `PUT …/ai/models/connectors/{providerId}?enabled=`.
- A connector is any package that registers an `IContentStudioAiProvider`. It appears by itself. A provider that makes pictures
  reads the model from the setting `IAiImageGenerator.ImageModelSettingId`.
- Decision and limits: [ADR-0031](../../architecture/adr/0031-content-studio-ai-routing-and-fallback.md).
