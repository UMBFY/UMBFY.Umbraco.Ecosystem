# Support baseline

## Report paths

| Type | Where |
| --- | --- |
| Bug | GitHub Issues — use **Bug report** template |
| Compatibility (Umbraco / .NET / Redis) | GitHub Issues — use **Compatibility** template |
| Security | GitHub Issues — use **Security** template (do not include secrets) |
| Feature request | GitHub Issues — use **Feature request** template |

Issue tracker: https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/issues

## Before opening an issue

1. Confirm Umbraco major is 17.x or 18.x ([compatibility.md](compatibility.md)).
2. Capture package version from NuGet / `UMBFY.Umbraco.Collaboration` assembly.
3. Note whether Redis / distributed mode is enabled.
4. Check [troubleshooting.md](troubleshooting.md).

## Security reports

Do not paste Redis connection strings, tokens, or personal data into public issues. Describe impact and reproduction at a high level.
