# Build Xbox 360 projects in a Linux container

This builds Visual Studio 2010 solutions for the Xbox 360 without Visual Studio. The tools are in a Docker container, so nothing else has to be installed on your Windows or Linux computer. The build itself runs in your own project folder, and the results are there afterwards. You bring your own XDK installer, and your solution, projects and sources stay as they are.

> **This project was made with AI.** Claude, Anthropic's AI model, did most of the work: the design, the code, the tests and this README. Swizzy steered. See [How this was made](#how-this-was-made).

## What you need

- Docker. On Windows that is Docker Desktop, set to Linux containers (its normal setting).
- The XDK installer, version 21256.17: `XDKSetupXenon21256.17.exe`. No other version has been tested. This repo does not contain the XDK and cannot tell you where to get it.
- About 10 GB of free disk space for Docker. The image and its build cache take about 6 GB, and the XDK takes 3 GB. Your project is not copied.
- Internet access for the first setup.

## Download

Take the zip of the newest version from [Releases](../../releases) and unpack it. Its setup script downloads the finished Docker image of that version.

If you clone this repo instead, the setup script builds the image on your computer from the code you have. That takes a few minutes longer.

`docker run --rm xbox360-build --version` shows the version of the image and the commit it was built from. Name both when you report a problem.

## Windows

Open PowerShell in this folder. Set up the XDK once:

```powershell
powershell -ExecutionPolicy Bypass -File .\setup-xdk.ps1 C:\Downloads\XDKSetupXenon21256.17.exe
```

The first time, this takes a few minutes plus the downloads. Then build. Give the folder that contains the `.sln` file:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 C:\Projects\MyGame
```

Windows blocks downloaded scripts by default, and `-ExecutionPolicy Bypass` allows this one call only. If your PowerShell already runs scripts, `.\build.ps1 C:\Projects\MyGame` is enough.

Use PowerShell for this, not Git Bash. The `build.sh` script stops there with a message.

## Linux

Your user must be allowed to run `docker`. Set up the XDK once, then build:

```bash
./setup-xdk.sh ~/Downloads/XDKSetupXenon21256.17.exe
./build.sh ~/projects/mygame
```

The first setup takes a few minutes plus the downloads. The build runs as your user, so the new files belong to you.

If you use WSL, build a project that is on a Windows drive with either `build.ps1` or `build.sh`, not with both in turn. After a build with `build.ps1`, `build.sh` can fail there, because WSL does not let it replace the files of the first build.

## Without the scripts

The scripts only start Docker. To use the published image directly, for example in your own CI, run these in PowerShell or bash. They set up the XDK once, and then build:

```
docker run --rm -v "C:\Downloads:/installer:ro" -v xbox360-xdk:/xdk ghcr.io/swizzy/xbox360-build:1.0.0 install-xdk /installer/XDKSetupXenon21256.17.exe /xdk
docker run --rm --init -v "C:\Projects\MyGame:/src" -v xbox360-xdk:/xdk:ro ghcr.io/swizzy/xbox360-build:1.0.0 build
```

Replace `1.0.0` with the newest version. The options are the ones in the Linux column below. On Linux, add `--user "$(id -u):$(id -g)"` to the second command, so that the new files belong to you.

Always give the top folder of the project's git repository, with `--solution` if the solution is in a folder below. The scripts notice when a project is only a part of a repository, and then keep old results that git may track. The image cannot see that.

## Options

| Windows | Linux | What it does |
|---|---|---|
| `-Configuration Release` | `--configuration Release` | Which configuration to build. Without it, `Release_LTCG`. |
| `-Solution MyGame.sln` | `--solution MyGame.sln` | Which solution, if the folder has several or it is in a folder below. |
| `-IncludeDisabled` | `--include-disabled` | Also builds the projects that the solution switches off in this configuration. |
| `-Rebuild` | `--rebuild` | Runs every custom build command again, also those that are up to date, and deletes their old outputs first. |

In a terminal the output is in color. Set the environment variable `NO_COLOR` to `1` to switch that off, for example when Windows PowerShell writes it to a file.

## Where the results are

The build works directly in your project folder. Objects, libraries, programs and logs appear in the same places where Visual Studio puts them. If the build fails or you stop it with Ctrl-C, the files made so far stay there, as with Visual Studio. The project's own build commands run in your folder too.

A full log of each build goes to the `logs` folder in this repo. The last lines on the screen give its name.

Projects that the container cannot build, such as one whose files are missing, are left out and named. The others are built, but the command still ends with exit code 1.

The container sees only the folder you give it. Links that lead out of that folder do not work in the build, and on Windows no junctions do.

## What the build deletes

Before it compiles, the build deletes its own old results from your project folder, so that an old file cannot hide that a new one is missing. It deletes only files that the projects of this build are about to make, by the names in their settings:

- object files, the compiler's `.pdb` and `.idb`, and precompiled headers
- libraries, `.exe`, `.dll` and `.xex` files, and the linker's `.pdb`, `.map` and `.ilk`
- an import library, if the linker's `.exp` file is next to it
- with `--rebuild`, also the outputs of custom build commands

A file counts only if the project's settings ask for it. For example, a `.map` file is left alone if the project does not make one.

Even then, these are never deleted:

- a source or other input of any project in the solution
- a file that git tracks, in your repository or in a submodule
- anything in a `.git` folder
- a file outside the project folder, or one reached through a link
- a read-only file
- a folder

The build names each old result that it kept for one of these reasons, on the screen or in the log. The compiler and linker can still replace such a file, as they do in Visual Studio. In the container that includes read-only files, which the linker can remove before it fails.

If your project folder is only a part of a git repository, the container cannot ask git which files it tracks. The build then deletes no old results there. To avoid that, give the top folder of the repository and name the solution with `--solution`.

## How long it takes

Every build compiles everything, so a second build is not faster than the first. It matters a lot where the project is. These are the times for Aurora, a large project, on the same computer with 16 processors:

| Project folder | Time |
|---|---|
| On a Linux disk, here the one of WSL | 18 minutes |
| On a Windows disk | 59 minutes |

Docker Desktop is slow at opening files on a Windows disk, and the compiler looks for each header in many folders. Small projects hardly notice: one with 3 source files took 13 seconds instead of 11.

For a large project on Windows, clone it into the file system of WSL, for example to `~/projects/mygame` in Ubuntu, switch on that Ubuntu under "WSL integration" in Docker Desktop's settings, and run the Linux script there. Windows programs reach the files under `\\wsl.localhost\Ubuntu`. A folder under `/mnt/c` is still on the Windows disk and just as slow.

## Visual Studio 2010 keeps working

The build does not change your solution, projects or sources. If it has to leave out or switch on projects, it does that in a changed copy of the solution inside the container. Others can go on using Visual Studio 2010 on the same files.

Both write their results to the same folders, so do not build in both at the same time. After a container build, use Rebuild in Visual Studio, not Build. Nobody has tested whether Visual Studio's own check for changed files copes with the container's object files and logs.

## Line ends

The build uses your text files exactly as they are on disk. Git on Windows often turns line ends into CRLF when you clone (`core.autocrlf`), and Git on Linux does not. If your project ships text files as they are, such as scripts or web pages, those files can differ between two computers although the source is the same. Use the same Git setting on both if that matters to you.

## Update

Get the new version, as a zip or in your clone, and run the setup command again with the same installer. It downloads or builds the new image and keeps the XDK that is already there.

## What has not been tested

- Linux without Windows. The Linux scripts were tested in WSL only.
- Rootless Docker, and systems with SELinux.
- Visual Studio's Build command on top of a container build, as described above.
- XDK versions other than 21256.17.

Some project features are not supported yet, such as resource files and MIDL. The build then stops and names what it does not support.

## No XDK files in this repo

The repo contains only its own code, a Dockerfile and a list of checksums. The setup script unpacks your installer into a Docker volume named `xbox360-xdk` on your computer, and builds read it from there. The image does not contain XDK files either, whether you download or build it. Keep it that way: do not add XDK files to this repo, and do not share your volume.

Before you share a change, check it. In PowerShell or bash, in a clone of this repo:

```
docker run --rm -v "${PWD}:/repo:ro" xbox360-build check-leaks /repo/xdk-checksums.txt /repo
```

This compares every file in the folder and in all commits with `xdk-checksums.txt`, and fails if one is the same as an XDK file. The list has the SHA-256 checksums of the files of XDK 21256.17. It has no names or contents, and nobody can make a file from its checksum. The check finds whole files only, so a piece of an XDK header pasted into another file gets past it.

To use another volume, set the environment variable `XBOX360_XDK_VOLUME` to its name before you run the scripts, and use that name in the command here. To remove everything, run `docker volume rm xbox360-xdk` and `docker image rm --force $(docker image ls --quiet xbox360-build)`.

## Tests

```
docker build --target test .
```

`ci/check.sh` runs these tests, builds the image, and looks for XDK files in the repo and in the image. GitHub does the same for every push and pull request.

## Releases

Push a tag such as `v1.0.0`. GitHub then runs all checks, publishes the image, and makes a release with the zip.

GitHub makes a new package private, so the first release stops after publishing. Set the package `xbox360-build` to public in its settings, and run the job again.

[THIRD-PARTY.md](THIRD-PARTY.md) lists the software of others in the image, with its licenses.

## How this was made

Claude did the heavy lifting, working in [Claude Code](https://claude.com/claude-code): it worked out how to run the Xbox 360 tools on Linux, wrote the code, tests and documentation, and compared the results. Swizzy had the idea, set the goals and rules, and made the decisions along the way.

The result was checked against real Visual Studio 2010 builds. All finished files of Aurora were compared, and only build times and similar values differed, plus line ends in one text file when the source came from a fresh clone. If something looks wrong, please report it.

## License

MIT, see [LICENSE](LICENSE). It covers this repo only, not the XDK or the projects you build.
