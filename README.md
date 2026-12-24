<img src="art/icon.svg" width="96" alt="">

# BoomStick

A Windows app that downloads an operating system and makes a bootable USB stick from it.

1. Pick a system and a version.
2. Insert a USB stick.
3. Click **Erase and flash**, then confirm.

Every system in the list downloads automatically. **Download only** saves the checked image to `Downloads\BoomStick` without touching a stick.

BoomStick shows its handcannon icon next to the clock while it is open. Click it to bring the window back. If you are in another window, it tells you when a stick is done.

The image is downloaded and checked before the stick is touched. After writing, the stick is read back and compared.

## Download

Get `BoomStick.exe` from [Releases](https://github.com/Succuby/boomstick/releases/latest). It is a single file with nothing to install, for 64-bit Windows 10 and 11. It is not signed, so Windows may show a warning the first time.

Writing has been tested on virtual disks. Tests on real sticks are still limited, so start with one you do not mind erasing.

## Build

Needs the .NET 10 SDK.

    dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o dist

## Where the list comes from

- `Assets/catalog.json`: rules that find the newest image on each project's server. Edit `tools/build-catalog.mjs`, then run `node tools/build-catalog.mjs`.
- The [quickget feed](https://github.com/quickemu-project/quickget_configs), refreshed daily by the app. A copy is bundled for offline starts.
- Windows 10 and 11 links come from Microsoft through [Fido](https://github.com/pbatard/Fido). Evaluation editions come from the Microsoft Evaluation Center.

The maker's own server always comes first. Some systems are no longer offered by their maker: full editions of Windows Vista, 7, 8 and 8.1, Clear Linux, Huayra, Nova, and the last pfSense and BackBox images that need no account. These come from the [Internet Archive](https://archive.org), and the app only accepts a file that matches the checksum written in the catalog. For the Linux and BSD images that is the project's own published checksum. For Windows it is the SHA-1 known for the original Microsoft disc. Microsoft no longer publishes those, so they were compared with public lists; for 8.1 and Vista fewer sources could be found.

BoomStick does not include product keys. Full Windows editions need your own. The evaluation editions come from Microsoft and need none.

Systems that cannot be downloaded without an account, or cannot start from a USB stick, are not listed. You can still flash your own copy with **Use my own ISO**.

## Archives

BoomStick unpacks images from 7z, RAR, ZIP, TAR, gz, xz, bz2, zst and lzma files, including split archives and an archive inside another. Your own file is inspected as soon as you choose it. If it is locked, damaged or holds no disk image, the app lists what to do next.

## Safety

- Only USB disks are listed. External hard drives stay hidden until you ask for them.
- The disk Windows runs from is always refused.
- The window runs without admin rights. A separate elevated process does the writing, and checks the disk's identity again right before erasing.

## How images are written

- Images with their own boot record (most Linux and BSD): copied sector by sector.
- Windows and other UEFI installers: files copied to a FAT32 partition of up to 32 GB. An `install.wim` over 4 GB is split with DISM.

## Checks

    BoomStick.exe --self-test report.txt
    BoomStick.exe --check-links report.txt [id ...]
    BoomStick.exe --fetch report.txt id ...

`--flash-virtual image log.txt` flashes the only attached virtual disk. It never accepts a physical disk.

## Third-party parts

- `Assets/Fido.ps1`: GPL-3.0, Pete Batard. Unmodified, run as a separate process.
- `Assets/quickget_data.json`: GPL-3.0, quickemu-project.
- SharpCompress, System.Management and the .NET runtime: MIT.

Full notices are in `THIRD-PARTY-NOTICES.txt`.

## Icon

`node art/build.mjs` draws the handcannon. `art/build-ico.ps1` turns it into `app.ico`.

## License

GPL-3.0. See `LICENSE`.
