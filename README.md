# LaunchBoard

A Windows program launcher built for ahmed: CLaunch's feature set, with live scaling, Arabic-aware search and multi-select moving with undo.

```
dotnet build
dotnet run -- --selftest          # logic tests, exit code 0 on pass
dotnet run -- --render shots      # renders the real windows to PNG
```

Windows binary: `dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true`

Data: `%APPDATA%\LaunchBoard\launchboard.json`
