FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS source
WORKDIR /repo
COPY Directory.Build.props ./
COPY Xbox360Build/ Xbox360Build/
COPY Xbox360Build.Tests/ Xbox360Build.Tests/

FROM source AS test
RUN dotnet test Xbox360Build.Tests --nologo

FROM source AS publish
# What "--version" shows. The repo's history is not copied into the build, so whoever starts it passes the commit.
ARG VERSION=0.0.0-dev
ARG COMMIT=
RUN dotnet publish Xbox360Build --nologo --configuration Release --output /out -p:Version="$VERSION" -p:SourceRevisionId="$COMMIT"

# Wine 9's cmd runs "a && b" also when a fails, and gives 1 for every failing "call". Wine 11's cmd does not.
FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS cmd
ARG WINE_CMD_VERSION=11.0.0.0~noble-1
ARG WINE_CMD_SHA256=b322b50f9e8bd59687840d9a7bad10d70b12ef9bdb873298e858ff93a6205e56
RUN curl --fail --silent --show-error --output /wine.deb \
      "https://dl.winehq.org/wine-builds/ubuntu/pool/main/w/wine/wine-stable-i386_${WINE_CMD_VERSION}_i386.deb" \
 && echo "$WINE_CMD_SHA256  /wine.deb" | sha256sum --check \
 && dpkg-deb --extract /wine.deb /wine \
 && cp /wine/opt/wine-stable/lib/wine/i386-windows/cmd.exe /cmd.exe

# The programs in Wine that hand their work to a Linux program.
FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS shim
RUN apt-get update \
 && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends gcc-mingw-w64-i686 \
 && rm -rf /var/lib/apt/lists/*
COPY shim/linux-command.c /shim/
RUN i686-w64-mingw32-gcc -O2 -Wall -Werror -municode -s -static -o /shim/linux-command.exe /shim/linux-command.c

FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS powershell
ARG POWERSHELL_VERSION=7.6.8
RUN dotnet tool install PowerShell --version "$POWERSHELL_VERSION" --tool-path /opt/powershell

FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS runtime
# winbind provides ntlm_auth: the XDK's PDB tools sign in to their helper process with NTLM.
RUN dpkg --add-architecture i386 \
 && apt-get update \
 && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends \
      wine wine32:i386 winbind cabextract git \
 && rm -rf /var/lib/apt/lists/*

# The compiler takes C++ type names for the debug information from msvcr100. Wine's own version writes them
# differently, so the one next to the compiler in the XDK is used.
ENV WINEPREFIX=/opt/wineprefix WINEARCH=win32 WINEDEBUG=-all WINEDLLOVERRIDES="mshtml=;msvcr100=n,b;powershell.exe,robocopy.exe=n,b"

COPY --from=cmd /cmd.exe /usr/lib/i386-linux-gnu/wine/i386-windows/cmd.exe
COPY --from=powershell /opt/powershell /opt/powershell
COPY --from=shim /shim/linux-command.exe /opt/xbox360-build-shim/

# xuipkg opens a sound device and writes hundreds of errors when there is none.
RUN printf 'pcm.!default { type null }\nctl.!default { type null }\n' >/etc/asound.conf

# The project and the XDK get the same Windows paths as in a normal Windows build. Everybody may write, because
# builds run as the user who starts them.
RUN wineboot --init && wineserver --wait \
 && ln -s /src "$WINEPREFIX/drive_c/src" \
 && mkdir -p "$WINEPREFIX/drive_c/Program Files (x86)" \
 && ln -s /xdk/sdk "$WINEPREFIX/drive_c/Program Files (x86)/Microsoft Xbox 360 SDK" \
 && cp /opt/xbox360-build-shim/linux-command.exe "$WINEPREFIX/drive_c/windows/system32/robocopy.exe" \
 && cp /opt/xbox360-build-shim/linux-command.exe "$WINEPREFIX/drive_c/windows/system32/WindowsPowerShell/v1.0/powershell.exe" \
 && chmod -R a+rwX "$WINEPREFIX"

COPY --from=publish /out /opt/xbox360-build
COPY --chmod=755 shim/entrypoint shim/run-linux-command /opt/xbox360-build/

# Scripts such as SetVer.ps1 ask git for the version. In Docker Desktop the project folder can belong to another user than the container's.
RUN git config --system --add safe.directory '*'

# Without it "git status" in such a script would write to the user's repository.
ENV GIT_OPTIONAL_LOCKS=0

COPY vctargets/ /opt/xbox360-build/vctargets/

# The rest of the build rules comes from the XDK each user supplies.
RUN ln -s /xdk/msbuild/Platforms /opt/xbox360-build/vctargets/Platforms

ENV VCTargetsPath=/opt/xbox360-build/vctargets POWERSHELL_TELEMETRY_OPTOUT=1 POWERSHELL_UPDATECHECK=Off \
    DOTNET_SKIP_WORKLOAD_INTEGRITY_CHECK=1

ENTRYPOINT ["/opt/xbox360-build/entrypoint"]
