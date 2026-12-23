# BootStick

A Windows app that downloads an operating system and makes a bootable USB stick from it.

1. Pick a system and a version.
2. Insert a USB stick.
3. Click **Erase and flash**, then confirm.

The image is downloaded and checked before the stick is touched. After writing, the stick is read back and compared.

## Build

Needs the .NET 10 SDK.

    dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o dist

## Where the list comes from

- `Assets/catalog.json`: rules that find the newest image on each project's server. Edit `tools/build-catalog.mjs`, then run `node tools/build-catalog.mjs`.
- The [quickget feed](https://github.com/quickemu-project/quickget_configs), refreshed daily by the app. A copy is bundled for offline starts.
- Windows 10 and 11 links come from Microsoft through [Fido](https://github.com/pbatard/Fido). Evaluation editions come from the Microsoft Evaluation Center.

Systems without a public download are marked "Bring your own ISO" and show the steps to follow.

## Archives

BootStick unpacks images from 7z, RAR, ZIP, TAR, gz, xz, bz2, zst and lzma files, including split archives and an archive inside another. Your own file is inspected as soon as you choose it. If it is locked, damaged or holds no disk image, the app lists what to do next.

## Safety

- Only USB disks are listed. External hard drives stay hidden until you ask for them.
- The disk Windows runs from is always refused.
- The window runs without admin rights. A separate elevated process does the writing, and checks the disk's identity again right before erasing.

## How images are written

- Images with their own boot record (most Linux and BSD): copied sector by sector.
- Windows and other UEFI installers: files copied to a FAT32 partition of up to 32 GB. An `install.wim` over 4 GB is split with DISM.

## Checks

    BootStick.exe --self-test report.txt
    BootStick.exe --check-links report.txt [id ...]
    BootStick.exe --fetch report.txt id ...

`--flash-virtual image log.txt` flashes the only attached virtual disk. It never accepts a physical disk.

## Third-party parts

- `Assets/Fido.ps1`: GPL-3.0, Pete Batard. Unmodified, run as a separate process.
- `Assets/quickget_data.json`: GPL-3.0, quickemu-project.
- SharpCompress: MIT.
