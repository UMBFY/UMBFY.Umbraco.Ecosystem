# UMBFY.Umbraco.ContentStudio.AI.OpenRouter

Connects Content Studio to [OpenRouter](https://openrouter.ai): one key for the models of many makers, free and paid. You
bring your own key and choose the model.

## Install

```bash
dotnet add package UMBFY.Umbraco.ContentStudio
dotnet add package UMBFY.Umbraco.ContentStudio.AI.OpenRouter
```

The address of OpenRouter is allowed automatically. Set `UMBFY:ContentStudio:Ai:AllowProviderPackageHosts` to `false` to switch
that off and list the host yourself.

## Connect

1. In Content Studio → AI connectors, choose **Add connection** and **OpenRouter**, and enter your key.
2. Choose who may handle your content.
3. Pick a text model, and a picture model if you want pictures. Filter the list by free or paid.

## Who may handle your content

OpenRouter passes each request on to a service that runs the model.

| Choice | Meaning |
| --- | --- |
| Only services that do not keep it or train on it (default) | OpenRouter leaves out services that may collect content |
| Any service | Needed for many free models. Do not use it for confidential content |

This follows what OpenRouter knows about each service. Your account settings there apply as well.

## Good to know

- A connection can allow several models. When a free one reaches its limit, the next model you chose can go on.
- Free models have limits for each minute and each day, are often busy, and can be slow or disappear. For daily work, choose a
  paid model.
- **Thinking before writing** (under More settings) is off by default. With it on, a page plan can take minutes.
- Prices and labels come from OpenRouter. This package has no price list.
- Content Studio validates every answer, and retries with the reasons when an answer is rejected.

## Security

Secrets stay in Content Studio core. The key is only ever sent to `openrouter.ai`. Error text is length-capped and the key is
redacted.
