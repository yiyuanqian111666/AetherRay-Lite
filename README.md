# AetherRay Lite

**A lightweight Windows proxy client with a water-shadow inspired interface.**

AetherRay Lite is a customized Windows GUI client based on [v2rayN](https://github.com/2dust/v2rayN), starting from upstream version 6.45.

The project focuses on a clean, professional interface while retaining the underlying proxy client functionality.

## Features

- Water-shadow inspired interface design
- Dark and light appearance
- Node and subscription management inherited from the upstream project
- Support for compatible proxy cores provided by the upstream project
- Integrated update application
- Windows desktop application

> Features and compatibility may change as development continues.
>
> Security-related update verification should be considered subject to ongoing testing until independently verified.

## Requirements

- Windows 10 or later
- Microsoft .NET 8 Desktop Runtime
- Compatible proxy core files, where required

.NET 8 Desktop Runtime:

https://dotnet.microsoft.com/en-us/download/dotnet/8.0

## Download

Official AetherRay Lite releases:

https://github.com/yiyuanqian111666/AetherRay-Lite/releases

Download the Windows x64 ZIP package from the Releases page and extract it before running `AetherRayLite.exe`.

### Verify Download Integrity

Official release packages include a SHA256 checksum file.

You can verify the downloaded ZIP using PowerShell:

```powershell
Get-FileHash .\AetherRay-Lite-windows-x64.zip -Algorithm SHA256
```

Compare the resulting SHA256 value with the value published in the corresponding `.sha256` file.

Do not use a package if its checksum does not match.

## Build from Source

### Requirements

- Visual Studio 2022
- .NET 8 SDK
- .NET desktop development workload

### Build

1. Clone this repository.
2. Open PowerShell in the repository directory.
3. Enter the `v2rayN` directory.
4. Run the build script:

```powershell
.\build.ps1 -OutputPath .\bin\AetherRay-CI
```

5. After a successful build, the output will be available in:

```text
v2rayN\bin\AetherRay-CI
```

### Package

To create and verify a Windows x64 ZIP package:

```powershell
.\Package-AetherRay.ps1 `
    -PublishPath .\bin\AetherRay-CI `
    -OutputZip .\AetherRay-Lite-windows-x64.zip
```

The packaging script checks the required files and verifies their SHA256 hashes against the contents of the ZIP archive.

## Upstream Project and License

AetherRay Lite is based on the open-source project [v2rayN](https://github.com/2dust/v2rayN).

The upstream project is licensed under the GNU General Public License v3.0. This repository retains the applicable upstream license and notices.

- Upstream source: https://github.com/2dust/v2rayN
- License: [GNU GPL v3.0](LICENSE)

AetherRay Lite is an independent modified project and is not an official release of the upstream v2rayN project.

## Bug Reports and Feedback

Please report bugs and submit suggestions through the GitHub Issues page:

https://github.com/yiyuanqian111666/AetherRay-Lite/issues

## Disclaimer

This software is provided "AS IS", without warranty of any kind.

Users are responsible for complying with applicable laws and regulations when using the software.
