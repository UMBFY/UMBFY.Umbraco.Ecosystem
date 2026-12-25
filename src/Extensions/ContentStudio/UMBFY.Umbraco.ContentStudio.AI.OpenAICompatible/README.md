# UMBFY.Umbraco.ContentStudio.AI.OpenAICompatible

Connects Content Studio to any AI service, gateway or self-hosted model server that offers a Chat Completions
compatible API. You bring your own key and choose the model.

## Install

```bash
dotnet add package UMBFY.Umbraco.ContentStudio
dotnet add package UMBFY.Umbraco.ContentStudio.AI.OpenAICompatible
```

Allow the service host in the deployment configuration, then restart:

```json
{ "UMBFY": { "ContentStudio": { "Ai": { "DurableKeyRingAttested": true, "AllowedOutboundHosts": [ "ai.example.com" ] } } } }
```

## Connect

1. In Content Studio → AI connectors, choose **Add connection** and **Any compatible AI service**.
2. Enter the service's base URL **including its version path**, for example `https://ai.example.com/v1`. The package adds
   `chat/completions`, `models` and, for pictures, `images/generations`.
3. Add your key, pick or type a model id, and test the connection. The test calls `GET models`; a service without that
   route fails the test.

A local server needs `AllowLocalOllamaEndpoints: true` and its host and port in the allowlist (`localhost:11434`).

## If a model rejects the request

| Setting | When to change it |
| --- | --- |
| Structured output | The service rejects JSON schema: use **JSON object**, then **Prompt only** |
| Output limit parameter | The service rejects `max_tokens` |
| Image answer format | The service rejects `response_format` for pictures |
| API key header | The gateway expects `api-key` instead of `Authorization` |

Pictures need an **image model** on the connection and a service that returns image data. Links in an answer are not
followed.

Content Studio validates every answer in every mode, and retries with the reasons when an answer is rejected.

## Security

Secrets stay in Content Studio core. All calls use the core egress client, so the host allowlist, TLS and private-address
rules apply. Error text is length-capped and the key is redacted.
