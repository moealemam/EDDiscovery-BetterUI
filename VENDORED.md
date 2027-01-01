# Vendored sources

This fork no longer uses git submodules. Source folders are plain directories:

| Folder | Source | Version |
|---|---|---|
| ExtendedControls | github.com/EDDiscovery/ExtendedControls | 23e6091d (exact pin) |
| BaseUtilities | github.com/EDDiscovery/BaseUtilities | c7fbfd28 (exact pin) |
| ActionLanguage | github.com/EDDiscovery/ActionLanguage | a15c90e7 (exact pin) |
| EDD | github.com/EDDiscovery/EDDiscovery history, folder `EDDiscovery/` at 573bf2e1^ (v20.0.6) | older than the pinned 5178ccb (20.1.1); lacks 20.0.7-20.1.1 changes |

## Prebuilt DLLs (`lib/`)
EliteDangerousCore, CAPI and EDDIcons sources are unreachable (codeberg repos gone, no github mirror), so
`lib/` holds the binaries from the official EDDiscovery 20.0.6 portable release
(github.com/EDDiscovery/EDDiscovery/releases/tag/Release_20.0.6): `EliteDangerous.dll`, `EDDDLLInterfaces.dll`,
`CAPI.dll`, `EDDiscovery.Icons.dll`. `EDD/EDDiscovery.csproj` references them via HintPath; the matching
projects were removed from `EDDiscovery.sln`.

Caveats: EDD source and lib DLLs are both 20.0.6 (swapped from 20.1.1, which threw a NullReferenceException in EngineeringRecipe at runtime); BaseUtilities/ExtendedControls/ActionLanguage are the newer pinned source; the
post-build zip step globs for `EliteDangerousCore\...\*.tlp` and just matches nothing; two design-time `None`
items point at missing `EDDIcons\Controls\Fakes`.

Build: `MSBuild EDDiscovery.sln -t:Restore -p:RestorePackagesConfig=true` then
`MSBuild EDD/EDDiscovery.csproj -p:Configuration=Debug -p:SolutionDir=<repo>\`.
