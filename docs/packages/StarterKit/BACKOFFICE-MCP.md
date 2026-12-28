# Umbraco backoffice MCP (Cursor)

Use the official **Umbraco CMS Developer MCP** so the agent can read/update Document Types, Data Types, content and media through the Management API (same API as the backoffice).

**Do not point this at production.** Local CleanHost / isolated staging only.

## 1. Create an API User (backoffice)

1. Open **Users** in the backoffice.
2. **Create → API User** (not a normal user).
3. Name / email e.g. `Cursor MCP` / `cursor-mcp@local.test`.
4. Add to **Administrators** if the agent must change Document Types / Data Types. Use a narrower group if you only want content edits.
5. Create the user.

API Users have **no password** and cannot log into the UI. They authenticate with Client Credentials only. Client IDs are always prefixed with `umbraco-back-office-`.

## 2. Add Client Credentials

On the API User:

1. Open **Client Credentials** (or equivalent tab).
2. Create credentials, for example:
   - **Client ID:** `umbraco-back-office-mcp` (must start with `umbraco-back-office-`)
   - **Client Secret:** generate a long random secret and store it once (Umbraco will not show it again).

Token endpoint (Client Credentials grant):

```http
POST /umbraco/management/api/v1/security/back-office/token
Content-Type: application/x-www-form-urlencoded

grant_type=client_credentials&client_id=umbraco-back-office-mcp&client_secret=<secret>
```

## 3. Cursor MCP config

Match the MCP package major to the site: Umbraco **18** → `@umbraco-cms/mcp-dev@latest` (or `@18`); Umbraco **17** → `@umbraco-cms/mcp-dev@lts-17`. Requires Node.js 22+.

### Cursor Desktop / IDE

User or project MCP settings (example — put the secret in Cursor secrets / env, not in git):

```json
{
  "mcpServers": {
    "umbraco-mcp": {
      "command": "npx",
      "args": ["-y", "@umbraco-cms/mcp-dev@latest"],
      "env": {
        "NODE_TLS_REJECT_UNAUTHORIZED": "0",
        "UMBRACO_CLIENT_ID": "umbraco-back-office-mcp",
        "UMBRACO_CLIENT_SECRET": "<paste-secret>",
        "UMBRACO_BASE_URL": "https://127.0.0.1:55219",
        "UMBRACO_INCLUDE_TOOL_COLLECTIONS": "document,media,document-type,data-type,template,language,dictionary,redirect"
      }
    }
  }
}
```

A committed template lives at [`.cursor/mcp.json.example`](../../../.cursor/mcp.json.example). Copy to your user MCP config and fill the secret + base URL.

### Cursor Cloud Agents

1. Open the Cloud Agent / team **MCP** settings (not the repo file alone — Cloud Agents load MCP from Cursor’s MCP configuration).
2. Add the same `umbraco-mcp` server with env vars above.
3. Set secrets: `UMBRACO_CLIENT_SECRET` (and optionally `UMBRACO_BASE_URL` if the host is not localhost).
4. Restart / re-run the agent so the MCP namespace appears.
5. Confirm tools show under an `umbraco` / `umbraco-mcp` namespace (document-type, data-type, document, …).

Until those credentials are saved in Cursor MCP settings, this agent **cannot** call Umbraco MCP tools — only Playwright / Management API via scripts against a running CleanHost.

## 4. What to grant for SK-08.13

| Task | Tool collections | User group |
| --- | --- | --- |
| Inspect / edit Document Types & Data Types | `document-type`, `data-type` | Administrators |
| Fix kit content / Component library page | `document`, `media` | Editors or Administrators |
| Templates (rare) | `template` | Administrators |

Start with a tight `UMBRACO_INCLUDE_TOOL_COLLECTIONS` list; widen only when needed.

## 5. CleanHost smoke (this environment)

On the libqa CleanHost an API User `cursor-mcp@local.test` (kind `Api`, Administrators) was created and client credentials registered as `umbraco-back-office-mcp`. Credentials for that ephemeral host are written to:

`/opt/cursor/artifacts/screenshots/sk-mcp-setup/mcp-credentials.local.json`

(not in git). Paste `clientSecret` into Cursor MCP, set `UMBRACO_BASE_URL` to the live host URL, then re-run the agent.

## References

- [API Users](https://docs.umbraco.com/umbraco-cms/17.latest/manage-and-publish-content/users-and-members/users/api-users)
- [Management API external access](https://docs.umbraco.com/umbraco-cms/17.latest/develop-with-umbraco/headless-and-apis/management-api/external-access)
- [CMS Developer MCP](https://docs.umbraco.com/umbraco-in-ai/mcp/mcp-servers/cms-developer-mcp)
