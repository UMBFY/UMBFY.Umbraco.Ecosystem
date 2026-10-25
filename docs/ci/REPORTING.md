# Evidence and reporting

Each UI run writes:

```text
artifacts/<run-id>/
  summary/report.md
  summary/report.html
  screenshots/
  playwright-report/
  test-results/
  logs/
  seed.json
```

Failure traces stay under `test-results/` because Playwright writes them there. Backend runs write TRX and logs and do not invent screenshots.

Every executed UI scenario captures the page before the meaningful action and after it. A failed assertion also captures a failure screenshot when the page is still open. Frontend scenarios run at:

| Name | Viewport |
| --- | --- |
| desktop | 1440 × 900 |
| tablet | 834 × 1112 |
| mobile | 390 × 844 |

Filenames include repository, scenario, Umbraco channel, browser and viewport. A JSON sidecar records the URL and capture time. Screenshot files are evidence. Passing assertions are the proof of behaviour.

Reports include repository, branch, commit, runner, host kind, Umbraco version, package versions, counts, durations, screenshot links and blocked reasons. Workflow artifact retention is 14 days. That is separate from deleting the disposable workspace. Artifacts stay on the private GitHub Actions run. They are not published to a website and they are not sent to email or Slack.

If the host exits before the site responds, the report says screenshots were not captured and points at the startup logs.

Visual comparison is a separate manual workflow, `self-hosted-visual-baseline.yml`. It does not update baselines and does not turn a new screenshot into a pass.
