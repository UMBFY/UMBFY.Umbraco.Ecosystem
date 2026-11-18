# Compatibility

## Umbraco

| Umbraco | Support |
| --- | --- |
| 17.x | Supported |
| 18.x | Supported |
| < 17 or ≥ 19 | Not in range `[17.0.0,19.0.0)` |

## .NET / hosting OS

Follows the Umbraco host requirements for the installed CMS version.

## Topology

| Topology | Support |
| --- | --- |
| Single node | Supported |
| Multi-node shared DB | Architecturally supported; disposable Docker proof in ENV-13 |
| Multi-node without shared DB | Not supported for safe mutation |

## Hosting providers

See [hosting](hosting/README.md). Live cloud certification is **not** claimed.

## Companion packages

Environment Manager does not require Media Order, Content Guard or Collaboration. It installs the UMBFY Hub as a NuGet dependency; Free features work without connecting the Hub to the UMBFY portal, and the Hub supplies the paid licence context when connected.
