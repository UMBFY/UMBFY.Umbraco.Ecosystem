        # A standalone package must pull in nothing of ours: installing it never brings the Hub,
        # licensing or portal connectivity with it. Assert the absence rather than skipping the
        # check, so a dependency added by accident still fails the release.
        if (Test-IsStandalonePackage $Name) {
            foreach ($umbfyId in $UmbfyPackageIds) {
                $hit = $dependencies | Where-Object { $_.id -eq $umbfyId } | Select-Object -First 1
                if ($hit) {
                    $failures.Add("$Name is a standalone package and must not depend on $umbfyId (found '$($hit.version)')")
                }
            }
        }
        else {
            # Every other extension installs the UMBFY Hub with it (backoffice section, portal
            # connection, licences, updates).
            if ($Name -ne 'Shared' -and $Name -ne 'Hub') {
                $hubDependency = $dependencies | Where-Object { $_.id -eq 'UMBFY.Umbraco.Hub' } | Select-Object -First 1
                if (-not $hubDependency) {
                    $failures.Add('UMBFY.Umbraco.Hub dependency missing from nuspec')
                }
                elseif ($hubDependency.version -ne $UmbfyHubDependencyRange) {
                    $failures.Add("UMBFY.Umbraco.Hub version is '$($hubDependency.version)', expected $UmbfyHubDependencyRange")
                }
            }

            if ($Name -ne 'Shared') {
                $sharedDependency = $dependencies | Where-Object { $_.id -eq 'UMBFY.Umbraco.Shared' } | Select-Object -First 1
                if (-not $sharedDependency) {
                    $failures.Add('UMBFY.Umbraco.Shared dependency missing from nuspec')
                }
                elseif ($sharedDependency.version -ne $UmbfySharedDependencyRange) {
                    $failures.Add("UMBFY.Umbraco.Shared version is '$($sharedDependency.version)', expected $UmbfySharedDependencyRange")
                }
            }
        }