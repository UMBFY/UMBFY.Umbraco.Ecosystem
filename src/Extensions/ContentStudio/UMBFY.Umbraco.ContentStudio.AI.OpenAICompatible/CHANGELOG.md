# Changelog

## Unreleased

### 0.1.0
- First version: text and structured generation, model listing and connection testing for any Chat Completions
  compatible service, including trusted local endpoints. JSON schema, JSON object and prompt-only output modes.
- Reads names, prices for a token and abilities from the model list of a gateway, and labels models as free or paid. Models of a
  local service are labelled as running on your own server.
- A model that charges for pictures or requests next to a token price of zero is labelled paid, not free.
- An error that a gateway puts in the body of a successful answer is treated as that error.
- An account without credit gives `QuotaExceeded` at once, without retries.
- Pictures through `images/generations` when an image model is entered on the connection.
