# Software in the image

The code in this repo has the MIT license, see [LICENSE](LICENSE). The published Docker image also contains software of others. None of it was changed, so the links lead to the original source code.

| Software | License | Source code |
|---|---|---|
| Ubuntu packages, among them Wine, git and Samba's winbind | Each package has its own, such as LGPL 2.1 for Wine and GPL 2 for git | https://launchpad.net/ubuntu/+source/wine, and the same address with the name of any other package |
| `cmd.exe` from WineHQ's package of Wine 11.0 | LGPL 2.1 | https://dl.winehq.org/wine-builds/ubuntu/pool/main/w/wine/ |
| .NET SDK | MIT | https://github.com/dotnet/dotnet |
| PowerShell | MIT | https://github.com/PowerShell/PowerShell |
| MSBuild | MIT | https://github.com/dotnet/msbuild |
| Spectre.Console | MIT | https://github.com/spectreconsole/spectre.console |

There are no files from an Xbox 360 XDK or from Visual Studio in it.

The license texts are in the image:

- Ubuntu packages and Wine: `/usr/share/doc/<package>/copyright`
- .NET SDK: `LICENSE.txt` and `ThirdPartyNotices.txt` in `/usr/share/dotnet`
- PowerShell: `LICENSE.txt` and `ThirdPartyNotices.txt` in the folders below `/opt/powershell`

This command lists all Ubuntu packages with the name and version of their source code:

```
docker run --rm --entrypoint dpkg-query xbox360-build --show --showformat '${Package}: ${source:Package} ${source:Version}\n'
```
