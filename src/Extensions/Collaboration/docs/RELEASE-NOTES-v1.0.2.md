# UMBFY Collaboration 1.0.2

Team Pulse badge loading fix.

## Root cause

After SignalR connected, Team Pulse treated the session as still initializing (`Connecting…` + spinner) because `presenceHydrated` was set **after** the presence snapshot notify. The header captured `presenceReady=false` and never received another update, so the online badge never appeared.

## Fix

- Flip `presenceHydrated` before notifying presence listeners.
- On snapshot failure, notify presence so the UI still leaves the Connecting loader.
- Header syncs transport/hydration when the element mounts after an already-connected client.

## Upgrade

```bash
dotnet add package UMBFY.Umbraco.Collaboration --version 1.0.2
```

Soft-reload the backoffice so App_Plugins updates. Confirm the header shows an online count badge (not an endless spinner) when Collaboration is connected.
