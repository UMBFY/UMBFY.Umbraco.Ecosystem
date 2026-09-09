# Apply NuGet package READMEs to UMBFY-Packages

Cloud agent push to `UMBFY/UMBFY-Packages` was denied (`cursor[bot]` 403). Apply this sync on a machine with write access:

```bash
cd /path/to/UMBFY-Packages
git checkout -b cursor/package-nuget-readmes-9f3e
git am /path/to/UMBFY.Umbraco.Ecosystem/docs/packages/UMBFY-Packages-sync/0001-package-nuget-readmes.patch
# or copy packages/ + updated README.md / SUPPORT.md / docs/*/README.md from this folder
git push -u origin HEAD
# open PR into main, merge, then docs.umbfy.com rebuilds from docs/
```

After merge, Ecosystem extension `README.md` files (already updated in this PR) match `packages/UMBFY.Umbraco.*/README.md`.
