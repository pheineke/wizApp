# wizApp

WiZ lamp controller built with WPF.

<p align="center">
	<img src="preview/main-page.png" alt="Main page" width="600" />
</p>
<p align="center">Main page</p>

<p align="center">
	<img src="preview/settings-page.png" alt="Settings page" width="600" />
</p>
<p align="center">Settings page</p>

<p align="center">
	<img src="preview/light-mode.png" alt="Light mode" width="600" />
</p>
<p align="center">Light mode</p>

## Run (dev)
```powershell
dotnet run
```

## Publish (single-file)
```powershell
dotnet publish -c Release -r win-x64
```
Output: `bin\Release\net8.0-windows\win-x64\publish\`

## Publish (ARM64)
```powershell
dotnet publish -c Release -r win-arm64
```
Output: `bin\Release\net8.0-windows\win-arm64\publish\`
