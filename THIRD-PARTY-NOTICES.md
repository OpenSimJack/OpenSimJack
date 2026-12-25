# Third-party components

This inventory covers the Windows build of OpenSimJack 0.23.0-beta.1. The two OpenSimJack DLLs are built from the [corresponding source](https://github.com/OpenSimJack/OpenSimJack/tree/v0.23.0-beta.1). The package does not include third-party executables or libraries.

| Component | Purpose | Source and distribution |
|---|---|---|
| SimHub.Plugins.dll | Implements the host plugin and WPF settings interfaces | Referenced from the user's SimHub installation |
| GameReaderCommon.dll | Build reference in the plugin project | Resolved from SimHub at build time |
| WoteverLocalization.dll | Optional language detection by reflection | Uses the host's already loaded assembly when available |
| HidSharp.dll | Reads HID reports and sends configuration commands | Provided by the installed host. Tested with 2.6.4.0 |
| .NET Framework 4.8 and WPF | Windows runtime and interface | Microsoft runtime and developer tools, installed separately |
| cfgmgr32.dll and PnPUtil | Device detection and optional targeted USB recovery | Windows system components |

## SimHub

SimHub and its proprietary components remain subject to the publisher's [terms](https://www.simhubdash.com/terms-and-conditions/). Obtain SimHub from its [official website](https://www.simhubdash.com/). See the [plugin SDK documentation](https://github.com/SHWotever/SimHub/wiki/Plugin-and-extensions-SDKs). The [OpenSimJack linking exception](SIMHUB-EXCEPTION.md) grants permission only on behalf of participating OpenSimJack copyright holders.

## HidSharp

Copyright 2010-2025 James F. Bellinger. The upstream [HidSharp 2.6.4 license](https://www.nuget.org/packages/HidSharp/2.6.4/License) is the [Apache License, Version 2.0](https://www.apache.org/licenses/LICENSE-2.0). This package references the installed library. If you bundle or modify that library in a future distribution, review its license, attribution and notice requirements first.

## Release checks

Check build references and the contents of each archive separately. Keep host DLLs, local logs, personal profiles, device backups and USB traffic captures out of the release. Reassess this inventory when adding dependencies or third-party code, translations, graphics or sample data.
