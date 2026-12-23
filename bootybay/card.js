    {
      id: "boomstick", name: "BoomStick", caseId: "#BB-31",
      wanted: "Wanted: for blasting systems onto sticks", cat: "SYSTEM",
      classification: "Free: bootable USB maker for Windows", status: "live", hours: 9, logo: "boomstick",
      desc: "Load a USB stick, pick a system, pull the trigger. BoomStick lists 293 operating systems: Linux from Arch to Zorin, Windows, BSD, rescue disks and oddities like KolibriOS. For most of them it finds the current version on the maker's own servers, downloads it, compares it with the published checksum where there is one, then wipes the stick, makes it bootable and reads it back to be sure. For the other 54 you bring your own ISO or follow the steps on screen. Got your image in a 7z, RAR or ZIP? It unpacks it, and if it can't, it tells you what to do. It only lists USB drives and always refuses the disk Windows runs from. No account. Open source (GPL-3.0).",
      guide: "https://github.com/Succuby/boomstick#readme",
      route: "https://github.com/Succuby/boomstick/releases/download/v1.2.0/BoomStick.exe", module: "download", download: "BoomStick.exe",
      note: "Windows 10 and 11 · Single file, no install · 71 MB · Erases the whole stick · Needs admin to flash · New: tested on virtual disks, start with a stick you can spare · Unsigned, Windows may warn"
    },
