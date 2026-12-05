# OZLIN deployment source

This branch tracks the deployed SwiftlyS2 MapChooser build
`1.5.0-ozlin.3-test-notices1-extendrtv1`, originally built from historical
revision `ee0d17b3e9bc918897655a8ad50ed3a7a9d91fa6` with later fixes.
It preserves the upstream MIT license and restores readable C# from the
deployed assembly where historical C# was not available. A new build
reproduces the code paths, not byte-identical compiler output.

The deployed plugin uses MapChooser.Contract **1.1.0** (assembly identity
1.0.0.0). This branch deliberately does not silently change the API on
`master`, which already includes the newer `IMapChooserApi.NextMap` API.

## Build

Use the .NET 10 SDK and the pinned SwiftlyS2.CS2 dependency:

```sh
dotnet build MapChooser.csproj -c Release
dotnet publish MapChooser.csproj -c Release
```

The plugin DLL and exported contract are packaged together. Keep the
existing per-server map pool, configuration and server-specific files
when deploying. The reference plugin DLL SHA-256 (for identification, not
a promise of a bit-identical rebuild) is:

```text
a7bad7177508124b07e665a2cd556e9e1dcfe429052ff8a83f83bfbf67086c57
```

The deployed variant contains duplicate match-start protection, keypad
menu support, partial-name nomination, per-recipient RTV messages,
vote deadline recovery, a 180-second map-switch timeout, a Workshop
download notice, a next-map name on the already-scheduled RTV reply and
a fresh RTV window after a successful extension.

The branch includes the packaged 28058 default templates and eight
translation resources; it does not include the active server
configurations or their map pools.

## Offline smoke checks

After building the plugin, run:

```sh
dotnet run --project tests/DeploymentSmoke/Verify.csproj -c Release -- \
  build/net10.0/MapChooser.dll "${NUGET_PACKAGES:-$HOME/.nuget/packages}"
```

The optional third argument points to a matching contract DLL if it is
not beside the plugin. The smoke checks do not simulate an in-game
client or Steam Workshop availability.
