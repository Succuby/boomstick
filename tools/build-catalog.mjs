// Generates Assets/catalog.json. Run: node tools/build-catalog.mjs
// These entries complement the daily quickget feed, which already covers about 40 systems.
// Each rule finds the newest image on the project's own server when the user selects it.
import { writeFileSync } from 'node:fs';
const out = [];
const add = (cat, id, name, home, desc, ...src) => out.push({ id, name, cat, home, desc, src });
// Crawl: follow each step (newest match first), then list links that match.
const idx = (url, match, ...steps) => ({ t: 'index', url, match, steps });
const sf = (project, match = '\\.iso$', path = '/') => ({ t: 'sourceforge', project, match, path });
const gh = (repo, match = '\\.iso$') => ({ t: 'github', repo, match });
const url = (label, u) => ({ t: 'direct', label, url: u });
const fido = (win, rel, archs) => ({ t: 'fido', win, rel, archs });
const evalc = (page) => ({ t: 'evalcenter', url: 'https://www.microsoft.com/en-us/evalcenter/' + page });
const VER = '/v?\\d+(\\.\\d+)*/$';

// ---------------------------------------------------------------- Windows
const W = 'Windows';
add(W, 'windows-11', 'Windows 11', 'https://www.microsoft.com/software-download/windows11', 'Home, Pro and Education in one installer. Downloaded from Microsoft.', fido('Windows 11', 'Latest', ['x64', 'ARM64']));
add(W, 'windows-10', 'Windows 10', 'https://www.microsoft.com/software-download/windows10ISO', 'Home, Pro and Education, version 22H2. Free support ended in October 2025.', fido('Windows 10', 'Latest', ['x64', 'x86']));
add(W, 'windows-11-enterprise', 'Windows 11 Enterprise (evaluation)', 'https://www.microsoft.com/en-us/evalcenter/evaluate-windows-11-enterprise', '90-day trial from the Microsoft Evaluation Center.', evalc('download-windows-11-enterprise'));
add(W, 'windows-11-iot-ltsc', 'Windows 11 IoT Enterprise LTSC (evaluation)', 'https://www.microsoft.com/en-us/evalcenter/evaluate-windows-11-iot-enterprise-ltsc-eval', '90-day trial of the long-term servicing release.', evalc('download-windows-11-iot-enterprise-ltsc-eval'));
for (const y of [2025, 2022, 2019, 2016])
  add(W, 'windows-server-' + y, `Windows Server ${y} (evaluation)`, `https://www.microsoft.com/en-us/evalcenter/evaluate-windows-server-${y}`, '180-day trial from the Microsoft Evaluation Center.', evalc('download-windows-server-' + y));
for (const [id, n] of [['81', 'Windows 8.1'], ['8', 'Windows 8'], ['7', 'Windows 7'], ['vista', 'Windows Vista'], ['server-2012r2', 'Windows Server 2012 R2'], ['server-2008r2', 'Windows Server 2008 R2']])
  add(W, 'windows-' + id, n, 'https://support.microsoft.com/windows', 'Microsoft no longer offers this download. Choose an ISO you already own and BootStick will write it.');

// ---------------------------------------------------------------- Linux
const L = 'Linux';
add(L, 'linuxmint', 'Linux Mint', 'https://linuxmint.com', 'Friendly desktop that suits people coming from Windows.', idx('https://pub.linuxmint.io/stable/', '/linuxmint-[^/]*\\.iso$', VER));
add(L, 'lmde', 'Linux Mint Debian Edition', 'https://www.linuxmint.com/download_lmde.php', 'Linux Mint built directly on Debian.', idx('https://pub.linuxmint.io/debian/', '/lmde-[^/]*\\.iso$'));
add(L, 'popos', 'Pop!_OS', 'https://system76.com/pop', 'Developer and creator desktop from System76.', ...['24.04', '22.04'].flatMap(v => ['generic', 'nvidia'].map(e => idx(`https://api.pop-os.org/builds/${v}/${e}`, '\\.iso$'))));
add(L, 'zorin', 'Zorin OS', 'https://zorin.com/os/', 'Polished desktop with Windows-like layouts.', idx('https://plug-mirror.rcac.purdue.edu/zorin-iso/', '/Zorin-OS-[^/]*\\.iso$', '/\\d+/$'));
add(L, 'elementary', 'elementary OS', 'https://elementary.io', 'Elegant desktop with its own app suite. Download it from the website, then choose the ISO here.');
add(L, 'kali', 'Kali Linux', 'https://www.kali.org', 'Penetration testing and security auditing.', idx('https://cdimage.kali.org/current/', '/kali-linux-[^/]*\\.iso$'));
add(L, 'parrot', 'Parrot OS', 'https://www.parrotsec.org', 'Security, privacy and development.', idx('https://download.parrot.sh/parrot/iso/', '/Parrot-[^/]*\\.iso$', VER));
add(L, 'opensuse-leap', 'openSUSE Leap', 'https://get.opensuse.org/leap/', 'Stable release closely related to SUSE Linux Enterprise.', idx('https://download.opensuse.org/distribution/leap/', '/Leap-[^/]*x86_64[^/]*\\.iso$', '/1[56]\\.\\d+/$', '/offline/$'));
add(L, 'opensuse-tumbleweed', 'openSUSE Tumbleweed', 'https://get.opensuse.org/tumbleweed/', 'Tested rolling release.', url('DVD installer', 'https://download.opensuse.org/tumbleweed/iso/openSUSE-Tumbleweed-DVD-x86_64-Current.iso'), url('Network installer', 'https://download.opensuse.org/tumbleweed/iso/openSUSE-Tumbleweed-NET-x86_64-Current.iso'), url('GNOME live', 'https://download.opensuse.org/tumbleweed/iso/openSUSE-Tumbleweed-GNOME-Live-x86_64-Current.iso'), url('KDE live', 'https://download.opensuse.org/tumbleweed/iso/openSUSE-Tumbleweed-KDE-Live-x86_64-Current.iso'));
add(L, 'opensuse-microos', 'openSUSE MicroOS', 'https://microos.opensuse.org', 'Immutable system for containers.', url('DVD installer', 'https://download.opensuse.org/tumbleweed/iso/openSUSE-MicroOS-DVD-x86_64-Current.iso'));
add(L, 'geckolinux', 'GeckoLinux', 'https://geckolinux.github.io', 'openSUSE spin with ready-to-use live images.', sf('geckolinux', '/GeckoLinux[^/]*\\.iso$'));
add(L, 'manjaro', 'Manjaro', 'https://manjaro.org', 'Arch-based and ready to use.', idx('https://manjaro.org/products/download/x86/_payload.json', 'download\\.manjaro\\.org/.*\\.iso$'));
add(L, 'mxlinux', 'MX Linux', 'https://mxlinux.org', 'Fast, stable Debian-based desktop.', sf('mx-linux', '/MX-[^/]*\\.iso$', '/Final'));
add(L, 'rocky', 'Rocky Linux', 'https://rockylinux.org', 'Enterprise Linux compatible with RHEL.', ...[10, 9, 8].map(v => idx(`https://dl.rockylinux.org/pub/rocky/${v}/isos/x86_64/`, `/Rocky-${v}\\.[^/]*\\.iso$`)));
add(L, 'oracle', 'Oracle Linux', 'https://www.oracle.com/linux/', 'Enterprise Linux from Oracle.', idx('https://yum.oracle.com/oracle-linux-isos.html', '/OracleLinux-[^/]*x86_64[^/]*\\.iso$'));
add(L, 'rhel', 'Red Hat Enterprise Linux', 'https://developers.redhat.com/products/rhel/download', 'Needs a free Red Hat developer account. Download it there, then choose the ISO here.');
add(L, 'sles', 'SUSE Linux Enterprise', 'https://www.suse.com/download/sles/', 'Needs a SUSE account. Download it there, then choose the ISO here.');
add(L, 'nobara', 'Nobara', 'https://nobaraproject.org', 'Fedora tuned for gaming and streaming.', idx('https://nobaraproject.org/download.html', '/Nobara-[^/]*\\.iso$'));
add(L, 'bazzite', 'Bazzite', 'https://bazzite.gg', 'Gaming system with a SteamOS-like experience.', ...[['KDE Plasma', 'bazzite-stable'], ['KDE Plasma, NVIDIA', 'bazzite-nvidia-open-stable'], ['GNOME', 'bazzite-gnome-stable'], ['GNOME, NVIDIA', 'bazzite-gnome-nvidia-open-stable'], ['Handheld / Steam Deck', 'bazzite-deck-stable'], ['Handheld, GNOME', 'bazzite-deck-gnome-stable']].map(([l, f]) => url(l, `https://download.bazzite.gg/${f}-amd64.iso`)));
add(L, 'bluefin', 'Bluefin', 'https://projectbluefin.io', 'Low-maintenance GNOME workstation.', ...[['Stable', 'bluefin-stable-x86_64'], ['Stable, NVIDIA', 'bluefin-nvidia-open-stable-x86_64'], ['LTS', 'bluefin-lts-x86_64']].map(([l, f]) => url(l, `https://download.projectbluefin.io/${f}.iso`)));
add(L, 'aurora', 'Aurora', 'https://getaurora.dev', 'Low-maintenance KDE workstation.', idx('https://dl.getaurora.dev/', '/aurora-[^/]*\\.iso$'));
add(L, 'ultramarine', 'Ultramarine Linux', 'https://ultramarine-linux.org', 'Fedora-based desktop with friendly defaults.', ...['gnome-', '', 'xfce-', 'niri-'].map(e => ({ ...idx('https://ultramarine-linux.org/download/', `/ultramarine-${e}\\d+-live[^/]*\\.iso\\.sha256sum$`), strip: '.sha256sum' })));
add(L, 'qubes', 'Qubes OS', 'https://www.qubes-os.org', 'Security through isolated virtual machines.', idx('https://mirrors.edge.kernel.org/qubes/iso/', '/Qubes-R[\\d.]+-x86_64\\.iso$'));
add(L, 'tails', 'Tails', 'https://tails.net', 'Portable system that protects against surveillance.', idx('https://download.tails.net/tails/stable/', '/tails-amd64-[\\d.]+\\.img$', '/tails-amd64-[\\d.]+/$'));
add(L, 'solus', 'Solus', 'https://getsol.us', 'Independent desktop for home computing.', idx('https://downloads.getsol.us/isos/', '/Solus-[^/]*\\.iso$', '/\\d{4}-\\d{2}-\\d{2}/$'));
add(L, 'void', 'Void Linux', 'https://voidlinux.org', 'Independent rolling release using runit.', idx('https://repo-default.voidlinux.org/live/current/', '/void-live-[^/]*\\.iso$'));
add(L, 'slackware', 'Slackware', 'http://www.slackware.com', 'The oldest maintained distribution.', idx('https://mirrors.slackware.com/slackware/slackware-iso/', '/slackware64-[\\d.]+-install-dvd\\.iso$', '/slackware64-\\d+\\.\\d+-iso/$'));
add(L, 'slackel', 'Slackel', 'https://www.slackel.gr', 'Based on Slackware and Salix.', sf('slackel'));
add(L, 'salix', 'Salix', 'https://www.salixos.org', 'Simplified Slackware.', sf('salix'));
add(L, 'slint', 'Slint', 'https://slint.fr', 'Accessible Slackware-based system.', idx('https://slackware.uk/slint/x86_64/', '/slint64-[^/]*\\.iso$', '/slint-\\d[\\d.]*/$', '/iso/$'));
add(L, 'slax', 'Slax', 'https://www.slax.org', 'Pocket-sized live system.', idx('https://ftp.fi.muni.cz/pub/linux/slax/', '/slax-64bit-[^/]*\\.iso$', '/Slax-\\d+\\.x/$'));
add(L, 'porteus', 'Porteus', 'https://www.porteus.org', 'Small, portable live system.', idx('https://mirrors.dotsrc.org/porteus/x86_64/', '/Porteus-[^/]*\\.iso$', '/Porteus-v[\\d.]+/$'));
add(L, 'puppy', 'Puppy Linux', 'https://puppylinux-woof-ce.github.io', 'Tiny live system for old PCs.', idx('https://distro.ibiblio.org/puppylinux/puppy-bookwormpup/BookwormPup64/', '\\.iso$', VER), idx('https://distro.ibiblio.org/puppylinux/puppy-fossa/', '\\.iso$'));
add(L, 'tinycore', 'Tiny Core Linux', 'http://www.tinycorelinux.net', 'Minimal desktop in about 20 MB.', idx('http://www.tinycorelinux.net/downloads.html', '\\.iso$'));
add(L, 'pclinuxos', 'PCLinuxOS', 'https://www.pclinuxos.com', 'Independent rolling desktop.', idx('https://ftp.fau.de/pclinuxos/iso/', '/pclinuxos64-[^/]*\\.iso$'));
add(L, 'mageia', 'Mageia', 'https://www.mageia.org', 'Community successor to Mandriva.', idx('https://mirrors.kernel.org/mageia/iso/', '/Mageia-[^/]*x86_64\\.iso$', '/\\d+/$', '/Mageia-[^/]*x86_64/$'));
add(L, 'openmandriva', 'OpenMandriva Lx', 'https://www.openmandriva.org', 'Desktop built with LLVM/Clang.', sf('openmandriva', '/OpenMandriva[^/]*x86_64[^/]*\\.iso$', '/release'));
add(L, 'rosa', 'ROSA Fresh', 'https://rosa.ru', 'Desktop from the Mandriva family.', idx('https://mirror.rosa.ru/rosa/rosa13/iso/', '\\.iso$', '/ROSA\\.FRESH\\.\\d+/$', '/(plasma6?|gnome|xfce|lxqt)/$'), idx('https://rosa.ru/rosa-linux-download-links/', '/ROSA[^/]*x86_64[^/]*\\.iso$'));
add(L, 'alt', 'ALT Linux', 'https://en.altlinux.org', 'Independent distribution with its own repository.', idx('https://download.basealt.ru/pub/distributions/ALTLinux/', '/alt-[^/]*x86_64\\.iso$', '/p1\\d/$', '/images/$', '/(workstation|education|kworkstation)/$', '/x86_64/$'));
add(L, 'bunsenlabs', 'BunsenLabs', 'https://www.bunsenlabs.org', 'Lightweight Openbox desktop on Debian.', idx('https://ddl.bunsenlabs.org/ddl/', '\\.iso$'));
add(L, 'peppermint', 'PeppermintOS', 'https://peppermintos.com', 'Lean Debian or Devuan desktop.', sf('peppermintos', '/isos/.*\\.iso$', '/isos'));
add(L, 'sparky', 'SparkyLinux', 'https://sparkylinux.org', 'Lightweight Debian-based system.', sf('sparkylinux', '/sparkylinux-[^/]*\\.iso$'));
add(L, 'spiral', 'SpiralLinux', 'https://spirallinux.github.io', 'Ready-to-use Debian with sensible defaults.', sf('spirallinux'));
add(L, 'siduction', 'siduction', 'https://siduction.org', 'Rolling desktop on Debian unstable.', idx('https://mirrors.dotsrc.org/siduction/iso/', '/siduction-[^/]*\\.iso$', '/iso/[^/?]+/$', '/(kde|xfce|lxqt|gnome|cinnamon|nox)/$'));
add(L, 'q4os', 'Q4OS', 'https://q4os.org', 'Fast desktop with a classic Windows look.', sf('q4os', '/q4os-[^/]*\\.iso$', '/stable'));
add(L, 'pureos', 'PureOS', 'https://pureos.net', 'Fully free system from Purism.', idx('https://www.pureos.net/download/', '\\.iso$'));
add(L, 'trisquel', 'Trisquel', 'https://trisquel.info', 'Fully free system for home and schools.', idx('https://mirrors.ocf.berkeley.edu/trisquel-images/', '/(trisquel|triskel)[^/]*amd64\\.iso$'));
add(L, 'parabola', 'Parabola', 'https://www.parabola.nu', 'Arch with free software only.', idx('https://repo.parabola.nu/iso/', '\\.iso$', '/x86_64-[^/]*/$'));
add(L, 'guix', 'Guix System', 'https://guix.gnu.org', 'GNU system with declarative configuration.', idx('https://ftp.gnu.org/gnu/guix/', '/guix-system-install-[^/]*x86_64-linux\\.iso$'));
add(L, 'linuxlite', 'Linux Lite', 'https://www.linuxliteos.com', 'Simple first Linux for Windows users.', sf('linux-lite', '/linux-lite-[^/]*\\.iso$'));
add(L, 'kdeneon', 'KDE neon', 'https://neon.kde.org', 'Latest KDE software on Ubuntu LTS.', ...['user', 'testing', 'unstable', 'developer'].map(e => idx(`https://files.kde.org/neon/images/desktop/${e}/current/`, '/neon-[^/]*\\d{8}[^/]*\\.iso$')));
add(L, 'tuxedo', 'TUXEDO OS', 'https://www.tuxedocomputers.com/os', 'KDE desktop from TUXEDO Computers.', idx('https://os.tuxedocomputers.com/', '\\.iso$'));
add(L, 'nitrux', 'Nitrux', 'https://nxos.org', 'Immutable Debian-based desktop.', sf('nitruxos', '\\.iso$', '/Release'));
add(L, 'deepin', 'deepin', 'https://www.deepin.org', 'Stylish desktop environment.', idx('https://cdimage.deepin.com/releases/', '/deepin-[^/]*amd64\\.iso$', VER, '/amd64/$'));
add(L, 'vanilla', 'Vanilla OS', 'https://vanillaos.org', 'Immutable and reliable.', gh('Vanilla-OS/live-iso'));
add(L, 'regolith', 'Regolith', 'https://regolith-desktop.com', 'Tiling desktop on Ubuntu.', gh('regolith-linux/regolith-ubuntu-iso-builder'));
add(L, 'rhino', 'Rhino Linux', 'https://rhinolinux.org', 'Rolling release based on Ubuntu.', sf('rhino-linux-builder', '/Rhino-Linux-[^/]*\\.iso$'));
add(L, 'voyager', 'Voyager', 'https://voyagerlive.org', 'Xfce and GNOME desktop with many extras.', sf('voyagerlive'));
add(L, 'feren', 'Feren OS', 'https://ferenos.weebly.com', 'KDE desktop with familiar layouts.', sf('ferenoslinux'));
add(L, 'emmabuntus', 'Emmabuntüs', 'https://emmabuntus.org', 'For refurbished computers.', sf('emmabuntus'));
add(L, 'primtux', 'PrimTux', 'https://primtux.fr', 'For primary schools.', sf('primtux', '\\.iso$', '/Distribution'));
add(L, 'makulu', 'MakuluLinux', 'https://www.makululinux.com', 'Desktop with AI features. Download it from the website, then choose the ISO here.');
add(L, 'biglinux', 'BigLinux', 'https://www.biglinux.com.br', 'Brazilian Manjaro-based desktop.', idx('https://iso.biglinux.com.br/', '/biglinux_[^/]*\\.iso$'));
add(L, 'mabox', 'Mabox Linux', 'https://maboxlinux.org', 'Openbox desktop on Manjaro.', sf('mabox-linux'));
add(L, 'archbang', 'ArchBang', 'https://archbang.org', 'Minimal Arch live system.', sf('archbang'));
add(L, 'arcolinux', 'ArcoLinux', 'https://www.arcolinux.info', 'This project has ended. Choose an ISO you already have.');
add(L, 'archman', 'Archman', 'https://archman.org', 'Arch with a graphical installer. Download it from the website, then choose the image here.');
add(L, 'rebornos', 'RebornOS', 'https://rebornos.org', 'Arch with a choice of desktops. Download it from the website, then choose the image here.');
add(L, 'bluestar', 'Bluestar Linux', 'https://sourceforge.net/projects/bluestarlinux/', 'Arch-based KDE desktop.', sf('bluestarlinux'));
add(L, 'parchlinux', 'Parch Linux', 'https://parchlinux.com', 'Persian Arch-based desktop.', idx('https://parchlinux.com/en/download', '\\.iso$'));
add(L, 'nwgshell', 'nwg-shell Live', 'https://nwg-piotr.github.io/nwg-shell/', 'Arch with Sway and Hyprland.', sf('nwg-iso'));
add(L, 'blackarch', 'BlackArch', 'https://blackarch.org', 'Security research tools on Arch.', idx('https://ftp.halifax.rwth-aachen.de/blackarch/iso/', '/blackarch-linux-[^/]*x86_64\\.iso$'));
add(L, 'calculate', 'Calculate Linux', 'https://www.calculate-linux.org', 'Gentoo-based desktops and servers.', idx('https://mirror.calculate-linux.org/release/', '/cl[^/]*x86_64\\.iso$', '/\\d{8}/$'));
add(L, 'redcore', 'Redcore Linux', 'https://redcorelinux.org', 'Gentoo made easy. Download it from the website, then choose the ISO here.');
add(L, 'kaos', 'KaOS', 'https://kaosx.us', 'Independent KDE-focused system.', sf('kaosx'));
add(L, 'clearlinux', 'Clear Linux (discontinued)', 'https://www.clearlinux.org', 'Intel ended this project in 2025. Choose an ISO you already have.');
add(L, 'nutyx', 'NuTyX', 'https://nutyx.org', 'Built from Linux From Scratch. Download it from the website, then choose the ISO here.');
add(L, 'exherbo', 'Exherbo', 'https://www.exherbolinux.org', 'Source-based system for developers. There is no installer ISO; it installs from another live system.');
add(L, 'crux', 'CRUX', 'https://crux.nu', 'Lightweight and BSD-like.', idx('https://www.mirrorservice.org/sites/crux.nu/crux/latest/iso/', '\\.iso$'));
add(L, 'knoppix', 'KNOPPIX', 'https://www.knopper.net/knoppix/', 'The classic live system.', idx('https://ftp.gwdg.de/pub/linux/knoppix/dvd/', '/KNOPPIX_[^/]*EN\\.iso$'));
add(L, 'azurelinux', 'Azure Linux', 'https://github.com/microsoft/azurelinux', "Microsoft's own server distribution.", url('3.0 x86_64', 'https://aka.ms/azurelinux-3.0-x86_64.iso'));
add(L, 'photon', 'Photon OS', 'https://vmware.github.io/photon/', 'Container host from VMware.', idx('https://packages.vmware.com/photon/5.0/GA/iso/', '\\.iso$'));
add(L, 'flatcar', 'Flatcar Container Linux', 'https://www.flatcar.org', 'Immutable container host.', url('Stable', 'https://stable.release.flatcar-linux.net/amd64-usr/current/flatcar_production_iso_image.iso'));
add(L, 'talos', 'Talos Linux', 'https://www.talos.dev', 'Kubernetes operating system.', gh('siderolabs/talos', 'metal-(amd64|arm64)\\.iso$'));
add(L, 'proxmox-ve', 'Proxmox VE', 'https://www.proxmox.com', 'Virtualization server.', idx('https://enterprise.proxmox.com/iso/', '/proxmox-ve_\\d[^/]*\\.iso$'));
add(L, 'proxmox-bs', 'Proxmox Backup Server', 'https://www.proxmox.com', 'Backup server for virtual machines.', idx('https://enterprise.proxmox.com/iso/', '/proxmox-backup-server_[^/]*\\.iso$'));
add(L, 'xcpng', 'XCP-ng', 'https://xcp-ng.org', 'Xen virtualization server.', idx('https://mirrors.xcp-ng.org/isos/', '/xcp-ng-[^/]*\\.iso$', '/\\d+\\.\\d+/$'));
add(L, 'truenas', 'TrueNAS', 'https://www.truenas.com', 'Network storage server.', idx('https://www.truenas.com/download-truenas-community-edition/', '/TrueNAS-[^/]*\\.iso$'));
add(L, 'openmediavault', 'openmediavault', 'https://www.openmediavault.org', 'Network storage on Debian.', sf('openmediavault', '/iso/.*\\.iso$', '/iso'));
add(L, 'nethserver', 'NethServer', 'https://www.nethserver.org', 'Server for small offices.', sf('nethserver'));
add(L, 'ipfire', 'IPFire', 'https://www.ipfire.org', 'Firewall and router.', idx('https://www.ipfire.org/downloads', '\\.iso$', '/downloads/ipfire-2\\.\\d+-core\\d+$'));
add(L, 'openwrt', 'OpenWrt (x86)', 'https://openwrt.org', 'Router system for PCs.', idx('https://downloads.openwrt.org/releases/', '/openwrt-[^/]*ext4-combined(-efi)?\\.img\\.gz$', '/\\d+\\.\\d+\\.\\d+/$', '/targets/$', '/x86/$', '/64/$'));
add(L, 'libreelec', 'LibreELEC', 'https://libreelec.tv', 'Just enough system to run Kodi.', idx('https://libreelec.tv/downloads/', '/LibreELEC-Generic[^/]*\\.img\\.gz$'));
add(L, 'lakka', 'Lakka', 'https://www.lakka.tv', 'RetroArch game console system.', idx('https://www.lakka.tv/get/windows/generic/', '/Lakka-[^/]*x86_64[^/]*\\.img\\.gz$'));
add(L, 'recalbox', 'Recalbox', 'https://www.recalbox.com', 'Retro gaming system.', url('PC 64-bit', 'https://upgrade.recalbox.com/latest/download/x86_64/recalbox-x86_64.img.xz'));
add(L, 'chimeraos', 'ChimeraOS', 'https://chimeraos.org', 'Couch gaming with Steam.', gh('ChimeraOS/install-media'));
add(L, 'androidx86', 'Android-x86', 'https://www.android-x86.org', 'Android for PCs.', sf('android-x86', '/android-x86[^/]*\\.iso$'));
add(L, 'blissos', 'Bliss OS', 'https://blissos.org', 'Android-based system for PCs.', sf('blissos-x86', '\\.iso$'));
add(L, 'chromeosflex', 'ChromeOS Flex', 'https://chromeos.google/products/chromeos-flex/', 'ChromeOS for ordinary PCs.', idx('https://dl.google.com/dl/edgedl/chromeos/recovery/cloudready_recovery2.json', 'chromeos_[^/]*reven[^/]*\\.bin\\.zip$'));

// ---------------------------------------------------------------- BSD and Unix
const B = 'BSD & Unix';
add(B, 'openbsd', 'OpenBSD', 'https://www.openbsd.org', 'Security-focused BSD.', idx('https://cdn.openbsd.org/pub/OpenBSD/', '/install\\d+\\.img$', '/\\d+\\.\\d+/$', '/amd64/$'));
add(B, 'netbsd', 'NetBSD', 'https://www.netbsd.org', 'Highly portable BSD.', idx('https://cdn.netbsd.org/pub/NetBSD/images/', '/NetBSD-[^/]*amd64-install\\.img\\.gz$', '/\\d+\\.\\d+/$'));
add(B, 'nomadbsd', 'NomadBSD', 'https://nomadbsd.org', 'Persistent live FreeBSD for USB sticks.', idx('https://nomadbsd.org/download.html', '/nomadbsd-[^/]*amd64[^/]*\\.img\\.(lzma|xz|gz)$'));
add(B, 'midnightbsd', 'MidnightBSD', 'https://www.midnightbsd.org', 'Desktop-oriented BSD.', idx('https://www.midnightbsd.org/ftp/MidnightBSD/releases/amd64/ISO-IMAGES/', '/MidnightBSD-[^/]*(memstick\\.img|disc1\\.iso)$', VER));
add(B, 'opnsense', 'OPNsense', 'https://opnsense.org', 'Firewall and router.', idx('https://mirror.ams1.nl.leaseweb.net/opnsense/releases/mirror/', '/OPNsense-[^/]*vga-amd64\\.img\\.bz2$'));
add(B, 'pfsense', 'pfSense CE', 'https://www.pfsense.org', 'Firewall and router. Download it from the website, then choose the image here.');
add(B, 'openindiana', 'OpenIndiana', 'https://www.openindiana.org', 'Community illumos (Solaris) system.', idx('https://dlc.openindiana.org/isos/hipster/', '/OI-hipster-[^/]*\\.usb$', '/\\d{8}/$'));
add(B, 'omnios', 'OmniOS', 'https://omnios.org', 'illumos server system.', idx('https://downloads.omnios.org/media/stable/', '\\.usb-dd$'));
add(B, 'tribblix', 'Tribblix', 'http://www.tribblix.org', 'Retro-styled illumos.', idx('http://www.tribblix.org/download.html', '/(omni)?tribblix-0[^/]*\\.iso$'));

// ---------------------------------------------------------------- Rescue
const R = 'Rescue & tools';
add(R, 'systemrescue', 'SystemRescue', 'https://www.system-rescue.org', 'Repair systems and recover data.', idx('https://www.system-rescue.org/Download/', '/systemrescue-[^/]*\\.iso$'));
add(R, 'gparted', 'GParted Live', 'https://gparted.org', 'Partition editor.', sf('gparted', '/gparted-live-[^/]*\\.iso$', '/gparted-live-stable'));
add(R, 'clonezilla', 'Clonezilla Live', 'https://clonezilla.org', 'Disk cloning and imaging.', sf('clonezilla', '/clonezilla-live-[^/]*\\.iso$', '/clonezilla_live_stable'));
add(R, 'rescuezilla', 'Rescuezilla', 'https://rescuezilla.com', 'Easy backup and restore.', gh('rescuezilla/rescuezilla'));
add(R, 'supergrub', 'Super GRUB2 Disk', 'https://www.supergrubdisk.org', 'Start systems with a broken boot loader.', sf('supergrub2', '\\.iso$'));
add(R, 'bootrepair', 'Boot-Repair-Disk', 'https://sourceforge.net/projects/boot-repair-cd/', 'Automatic boot repair.', sf('boot-repair-cd'));
add(R, 'memtest', 'Memtest86+', 'https://www.memtest.org', 'Memory tester.', idx('https://www.memtest.org/', '/mt86plus_[^/]*x86_64\\.iso\\.zip$'));
add(R, 'shredos', 'ShredOS', 'https://github.com/PartialVolume/shredos.x86_64', 'Securely erases disks. Take care: it wipes the drives in the PC you start it on.', gh('PartialVolume/shredos.x86_64', '\\.(iso|img)$'));
add(R, 'netbootxyz', 'netboot.xyz', 'https://netboot.xyz', 'Install many systems over the network.', url('PC (BIOS and UEFI)', 'https://boot.netboot.xyz/ipxe/netboot.xyz.img'));
add(R, 'finnix', 'Finnix', 'https://www.finnix.org', 'Small live system for administrators.', idx('https://www.finnix.org/', '/finnix-\\d+\\.iso$'));
add(R, 'grml', 'Grml', 'https://grml.org', 'Debian live system for administrators.', idx('https://download.grml.org/', '/grml-[^/]*\\.iso$'));
add(R, 'kasperskyrescue', 'Kaspersky Rescue Disk', 'https://support.kaspersky.com/krd18', 'Scans an infected PC. Download it from the website, then choose the ISO here.');
add(R, 'ventoy', 'Ventoy LiveCD', 'https://www.ventoy.net', 'Creates multi-boot sticks.', gh('ventoy/Ventoy', 'livecd\\.iso$'));

// ---------------------------------------------------------------- Other
const O = 'Other systems';
add(O, 'reactos', 'ReactOS', 'https://reactos.org', 'Open-source system that runs Windows programs. Ships as a zipped ISO.', sf('reactos', '/ReactOS-[^/]*(-iso|-live)\\.zip$'));
add(O, 'haiku', 'Haiku', 'https://www.haiku-os.org', 'Inspired by BeOS.', idx('https://www.haiku-os.org/get-haiku/', '^https://mirrors\\.rit\\.edu/.*/haiku-[^/]*x86_64-anyboot\\.iso$'));
add(O, 'redox', 'Redox OS', 'https://www.redox-os.org', 'Unix-like system written in Rust.', idx('https://static.redox-os.org/img/x86_64/', '/redox_[^/]*livedisk\\.iso(\\.zst)?$'));
add(O, 'serenity', 'SerenityOS', 'https://serenityos.org', 'Built from source; no official images. Choose an image you built.');
add(O, 'templeos', 'TempleOS', 'https://templeos.org', "Terry A. Davis's 64-bit system.", url('Final release', 'https://templeos.org/Downloads/TempleOS.ISO'));
add(O, 'aros', 'AROS', 'https://aros.sourceforge.io', 'Amiga-compatible system. Download it from the website, then choose the image here.');
add(O, 'plan9', '9front', 'https://9front.org', 'Maintained fork of Plan 9.', idx('https://9front.org/iso/', '/9front-[^/]*amd64\\.iso\\.gz$'));
add(O, 'esxi', 'VMware ESXi', 'https://support.broadcom.com', 'Needs a Broadcom account. Download it there, then choose the ISO here.');

const ids = new Set(); for (const e of out) { if (ids.has(e.id)) throw Error('duplicate ' + e.id); ids.add(e.id); for (const s of e.src) for (const r of [s.match, ...(s.steps ?? [])]) if (r) new RegExp(r); }
writeFileSync(new URL('../Assets/catalog.json', import.meta.url), '[\n' + out.map(e => JSON.stringify(e)).join(',\n') + '\n]\n');
console.log(out.length, 'entries');
