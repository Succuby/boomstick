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
// sum: the image's checksum, or the address of a checksum file. A #name.iso ending names the file when the address does not.
const url = (label, u, sum) => ({ t: 'direct', label, url: u, sum });
// Text: every match of a pattern on a page fills in the label, the address and the checksum.
const text = (page, match, label, path, sum) => ({ t: 'text', url: page, match, label, path, sum });
// Backup: used only when the other rules find nothing.
const backup = (rule) => ({ ...rule, backup: true });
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
// Old Windows. Microsoft's pages no longer link these evaluation images, but its download server still has them.
// Full editions come from the Internet Archive. Each SHA-1 is the one of the original MSDN disc (Windows 7 August 2018: of the file Microsoft's server used to offer).
const ms = (label, path) => url(label + ' (evaluation, from Microsoft)', 'https://download.microsoft.com/download/' + path);
const ia = (label, path, sha1) => url(label + ' (Internet Archive)', 'https://archive.org/download/' + path, sha1);
const KEY = ' You need your own product key for the full edition.';
add(W, 'windows-81', 'Windows 8.1', 'https://support.microsoft.com/windows', 'Support ended in January 2023.' + KEY,
  ia('Full, x64', 'en_windows_8.1_with_update_x64_dvd_6051480/en_windows_8.1_with_update_x64_dvd_6051480.iso', 'a8b5df0b0816280ae18017bc4b119c77b6c6eb79'),
  ia('Full, 32-bit', 'en_windows_8.1_with_update_x86_dvd_6051550_202305/en_windows_8.1_with_update_x86_dvd_6051550.iso', 'c7fa828e01e98b601e0aca8019f1cb223eb23223'),
  ms('Enterprise, x64', 'B/9/9/B999286E-0A47-406D-8B3D-5B5AD7373A4A/9600.17050.WINBLUE_REFRESH.140317-1640_X64FRE_ENTERPRISE_EVAL_EN-US-IR3_CENA_X64FREE_EN-US_DV9.ISO'));
add(W, 'windows-8', 'Windows 8', 'https://support.microsoft.com/windows', 'Support ended in January 2016.' + KEY,
  ia('Full, x64', 'en_windows_8_x64_dvd_915440_202107/en_windows_8_x64_dvd_915440.iso', '1ce53ad5f60419cf04a715cf3233f247e48beec4'),
  ia('Full, 32-bit', 'en_windows_8_x86_dvd_915417/en_windows_8_x86_dvd_915417.iso', '22d680ec53336bee8a5b276a972ceba104787f62'),
  ms('Enterprise, x64', '5/3/C/53C31ED0-886C-4F81-9A38-F58CE4CE71E8/9200.16384.WIN8_RTM.120725-1247_X64FRE_ENTERPRISE_EVAL_EN-US-HRM_CENA_X64FREE_EN-US_DV5.ISO'));
add(W, 'windows-7', 'Windows 7 SP1', 'https://support.microsoft.com/windows', 'Support ended in January 2020. Best on older PCs that start in BIOS mode.' + KEY,
  ia('Ultimate, x64, updated August 2018', 'win7homeproultix86x64sp1aug2018/Windows%207%20August%202018/Ultimate/x64/Windows%207%20Ultimate%20Build%207601.24214%20x64%20English.iso', '7cc76b0015220de956328fb934d61b710a94293d'),
  ia('Professional, x64', 'en_windows_7_professional_with_sp1_x64_dvd_u_676939_201906/en_windows_7_professional_with_sp1_x64_dvd_u_676939.iso', '0bcfc54019ea175b1ee51f6d2b207a3d14dd2b58'),
  ia('Ultimate, x64', 'en_windows_7_ultimate_with_sp1_x64_dvd_u_677332_202006/en_windows_7_ultimate_with_sp1_x64_dvd_u_677332.iso', '36ae90defbad9d9539e649b193ae573b77a71c83'),
  ia('Ultimate, 32-bit', 'en_windows_7_ultimate_with_sp1_x86_dvd_u_677460_202006/en_windows_7_ultimate_with_sp1_x86_dvd_u_677460.iso', '65fce0f445d9bf7e78e43f17e441e08c63722657'));
add(W, 'windows-vista', 'Windows Vista SP2', 'https://support.microsoft.com/windows', 'Support ended in April 2017. Best on older PCs that start in BIOS mode.' + KEY,
  ia('All editions, x64', 'en_windows_vista_sp2_x64_dvd_342267_201906/en_windows_vista_sp2_x64_dvd_342267.iso', 'aaee3c04533899f9f8c4ae0c4250ef5fafbe29a3'),
  ia('All editions, 32-bit', 'en_windows_vista_sp2_x86_dvd_342266/en_windows_vista_sp2_x86_dvd_342266.iso', '25ad9a776503e6a583bec07879dbcc5dfd20cd6e'));
add(W, 'windows-server-2012r2', 'Windows Server 2012 R2 (evaluation)', 'https://support.microsoft.com/windows', '180-day trial. Support ended in October 2023.',
  ms('x64', '6/2/A/62A76ABB-9990-4EFC-A4FE-C7D698DAEB96/9600.17050.WINBLUE_REFRESH.140317-1640_X64FRE_SERVER_EVAL_EN-US-IR3_SSS_X64FREE_EN-US_DV9.ISO'));
add(W, 'windows-server-2008r2', 'Windows Server 2008 R2 SP1 (evaluation)', 'https://support.microsoft.com/windows', '180-day trial. Support ended in January 2020.',
  ms('x64', '4/1/D/41DEA7E0-B30D-4012-A1E3-F24DC03BA1BB/7601.17514.101119-1850_x64fre_server_eval_en-us-GRMSXEVAL_EN_DVD.iso'));

// ---------------------------------------------------------------- Linux
const L = 'Linux';
add(L, 'linuxmint', 'Linux Mint', 'https://linuxmint.com', 'Friendly desktop that suits people coming from Windows.', idx('https://pub.linuxmint.io/stable/', '/linuxmint-[^/]*\\.iso$', VER));
add(L, 'lmde', 'Linux Mint Debian Edition', 'https://www.linuxmint.com/download_lmde.php', 'Linux Mint built directly on Debian.', idx('https://pub.linuxmint.io/debian/', '/lmde-[^/]*\\.iso$'));
add(L, 'popos', 'Pop!_OS', 'https://system76.com/pop', 'Developer and creator desktop from System76.', ...['26.04', '24.04', '22.04'].flatMap(v => ['generic', 'nvidia'].map(e => idx(`https://api.pop-os.org/builds/${v}/${e}`, '\\.iso$'))));
add(L, 'zorin', 'Zorin OS', 'https://zorin.com/os/', 'Polished desktop with Windows-like layouts.', idx('https://plug-mirror.rcac.purdue.edu/zorin-iso/', '/Zorin-OS-[^/]*\\.iso$', '/\\d+/$'));
add(L, 'elementary', 'elementary OS', 'https://elementary.io', 'Elegant desktop with its own app suite.', idx('https://elementary.io/', 'dl\\.elementaryos\\.org/.*/elementaryos-[^/]*\\.iso$'));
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
add(L, 'rosa', 'ROSA Fresh', 'https://rosa.ru', 'Desktop from the Mandriva family.', idx('https://mirror.yandex.ru/rosa/rosa13/iso/', '\\.iso$', '/ROSA\\.FRESH\\.\\d+/$', '/(plasma6?|gnome|xfce|lxqt)/$'), backup(idx('https://rosa.ru/rosa-linux-download-links/', '/ROSA[^/]*x86_64[^/]*\\.iso$')));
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
add(L, 'kdeneon', 'KDE neon', 'https://neon.kde.org', 'Latest KDE software on Ubuntu LTS.', idx('https://neon.kde.org/download', '/neon-user-desk-[^/]*\\.iso$'), idx('https://neon.kde.org/download', '/neon-(testing|unstable|developer)-desk-[^/]*\\.iso$'));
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
add(L, 'makulu', 'MakuluLinux', 'https://www.makululinux.com', 'Desktop with AI features.', sf('makulu', '/Makulu[^/]*\\.iso$'));
add(L, 'biglinux', 'BigLinux', 'https://www.biglinux.com.br', 'Brazilian Manjaro-based desktop.', idx('https://iso.biglinux.com.br/', '/biglinux_[^/]*\\.iso$'));
add(L, 'mabox', 'Mabox Linux', 'https://maboxlinux.org', 'Openbox desktop on Manjaro.', sf('mabox-linux'));
add(L, 'archbang', 'ArchBang', 'https://archbang.org', 'Minimal Arch live system.', sf('archbang'));
add(L, 'arcolinux', 'Kiro (follows ArcoLinux)', 'https://kiroproject.be', 'ArcoLinux ended in 2025. This is the Arch-based system its author makes now.', sf('kiro', '/kiro-[^/]*\\.iso$'));
add(L, 'archman', 'Archman', 'https://archman.org', 'Arch with a graphical installer.', sf('archman-os', '/Archman[^/]*\\.iso$', '/stable-iso'));
add(L, 'rebornos', 'RebornOS', 'https://rebornos.org', 'Arch with a choice of desktops.', idx('https://downloads.rebornos.org/', '/rebornos_iso-[^/]*\\.iso$'));
add(L, 'bluestar', 'Bluestar Linux', 'https://sourceforge.net/projects/bluestarlinux/', 'Arch-based KDE desktop.', sf('bluestarlinux'));
add(L, 'parchlinux', 'Parch Linux', 'https://parchlinux.com', 'Persian Arch-based desktop.', idx('https://parchlinux.com/en/download', '\\.iso$'));
add(L, 'nwgshell', 'nwg-shell Live', 'https://nwg-piotr.github.io/nwg-shell/', 'Arch with Sway and Hyprland.', sf('nwg-iso'));
add(L, 'blackarch', 'BlackArch', 'https://blackarch.org', 'Security research tools on Arch.', idx('https://ftp.halifax.rwth-aachen.de/blackarch/iso/', '/blackarch-linux-[^/]*x86_64\\.iso$'));
add(L, 'calculate', 'Calculate Linux', 'https://www.calculate-linux.org', 'Gentoo-based desktops and servers.', idx('https://mirror.calculate-linux.org/release/', '/cl[^/]*x86_64\\.iso$', '/\\d{8}/$'));
add(L, 'redcore', 'Redcore Linux', 'https://redcorelinux.org', 'Gentoo made easy.', idx('http://mirror.yandex.ru/mirrors/redcorelinux/amd64/iso/', '/Redcore[^/]*\\.iso$'));
add(L, 'kaos', 'KaOS', 'https://kaosx.us', 'Independent KDE-focused system.', sf('kaosx'));
add(L, 'clearlinux', 'Clear Linux (discontinued)', 'https://www.clearlinux.org', "Intel ended this project in 2025. This is the last build, kept by the Internet Archive and checked against Intel's own checksum.", url('43800 desktop, last build', 'https://archive.org/download/clear-linux-iso-43800/clear-43800-live-desktop.iso', '12c25a55f167816ffefe99c12bbf785985fb335750c17127d691bd53ee659b9710df461da484778f70c9041a8f5caf6fef57c75b526aac2d59f95697ef7fd1ff'));
add(L, 'nutyx', 'NuTyX', 'https://nutyx.org', 'Built from Linux From Scratch.', sf('nutyx', '/NuTyX[^/]*\\.iso$', '/ISOs'));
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
add(B, 'pfsense', 'pfSense CE', 'https://www.pfsense.org', "Firewall and router. Newer versions need a Netgate account, so this is 2.7.2, kept by the Internet Archive and checked against Netgate's checksum.", url('2.7.2', 'https://archive.org/download/pfsense-ce-2.7.2-release-amd64.iso_202603/pfSense-CE-2.7.2-RELEASE-amd64.iso.gz', '883fb7bc64fe548442ed007911341dd34e178449f8156ad65f7381a02b7cd9e4'));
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
add(R, 'kasperskyrescue', 'Kaspersky Rescue Disk', 'https://support.kaspersky.com/krd18', 'Scans an infected PC.', url('2024', 'https://rescuedisk.s.kaspersky-labs.com/updatable/2024/krd.iso'), url('2018, for older PCs', 'https://rescuedisk.s.kaspersky-labs.com/updatable/2018/krd.iso'));
add(R, 'ventoy', 'Ventoy LiveCD', 'https://www.ventoy.net', 'Creates multi-boot sticks.', gh('ventoy/Ventoy', 'livecd\\.iso$'));

// ---------------------------------------------------------------- Other
const O = 'Other systems';
add(O, 'reactos', 'ReactOS', 'https://reactos.org', 'Open-source system that runs Windows programs. Ships as a zipped ISO.', sf('reactos', '/ReactOS-[^/]*(-iso|-live)\\.zip$'));
add(O, 'haiku', 'Haiku', 'https://www.haiku-os.org', 'Inspired by BeOS.', idx('https://www.haiku-os.org/get-haiku/', '^https://mirrors\\.rit\\.edu/.*/haiku-[^/]*x86_64-anyboot\\.iso$'));
add(O, 'redox', 'Redox OS', 'https://www.redox-os.org', 'Unix-like system written in Rust.', idx('https://static.redox-os.org/img/x86_64/', '/redox_[^/]*livedisk\\.iso(\\.zst)?$'));
add(O, 'templeos', 'TempleOS', 'https://templeos.org', "Terry A. Davis's 64-bit system.", url('Final release', 'https://templeos.org/Downloads/TempleOS.ISO'));
add(O, 'aros', 'AROS', 'https://aros.sourceforge.io', 'Amiga-compatible system. Nightly build.', idx('https://sourceforge.net/projects/aros/files/nightly2/', '/AROS-\\d+-pc-(x86_64|i386)-boot-iso\\.zip/download$', '/files/nightly2/\\d{8}/$', '/Binaries/$'));
add(O, 'plan9', '9front', 'https://9front.org', 'Maintained fork of Plan 9.', idx('https://9front.org/iso/', '/9front-[^/]*amd64\\.iso\\.gz$'));

// ---------------------------------------------------------------- Second batch
add(L, 'dsl', 'Damn Small Linux', 'https://www.damnsmalllinux.org', 'Compact desktop for old PCs.', idx('https://www.damnsmalllinux.org/2024-download.html', '/dsl-[^/]*\\.iso$'));
add(L, 'backbox', 'BackBox', 'https://linux.backbox.org', 'Ubuntu-based penetration testing. This is 8.1, kept by the Internet Archive and checked against the checksum BackBox published. The website has newer versions.', url('8.1', 'https://archive.org/download/back-mult-is-32-64/backbox-8.1-desktop-amd64.iso', '8fad1ed43582fa8f9dde5fe5592d66dec37c75bd3cc5afc8810564266bf42122'));
add(L, 'caine', 'CAINE', 'https://www.caine-live.net', 'Digital forensics live system.', idx('https://www.caine-live.net/download.html', '^https://mirror\\..*/caine[^/]*\\.iso$'));
add(L, 'kodachi', 'Linux Kodachi', 'https://kodachi.cloud/downloads/', 'Privacy-focused live system.', text('https://kodachi.cloud/downloads/', 'installers/(desktop|terminal)/(kodachi-os-(xfce|terminal)-[\\d.]+-amd64)\\.iso\\.sha256', '$2', 'https://kodachi.cloud/downloads/download.php?f=$3-iso#$2.iso', 'https://kodachi.cloud/downloads/installers/$1/$2.iso.sha256'));
add(L, 'avlinux', 'AV Linux', 'https://www.bandshed.net/avlinux/', 'Audio and video production.', idx('https://downloads.bandshed.net/', '/AVL[^/]*\\.iso$', '/AVL_MXe_\\d+/$'), idx('https://downloads.bandshed.net/AVL_MXe_25/', '\\.iso$'));
add(L, 'zenwalk', 'Zenwalk', 'https://www.zenwalk.org', 'Slackware-based Xfce desktop.', idx('https://www.zenwalk.org/', '^https://.*/zenwalk-[^/]*\\.iso$'));
add(L, 'refracta', 'Refracta', 'https://get.refracta.org', 'Devuan-based live system you can remaster.', idx('https://get.refracta.org/files/stable/', '/refracta[^/]*\\.iso$'));
add(L, 'steamos', 'SteamOS recovery', 'https://store.steampowered.com/steamos', "Valve's gaming system. This image is made for Steam Deck and similar AMD handhelds.", url('Recovery image', 'https://steamdeck-images.steamos.cloud/recovery/steamdeck-repair-latest.img.bz2'));
add(L, 'nura', 'Nura (formerly postmarketOS)', 'https://nura.eco', 'Alpine-based system for phones and PCs. These are the PC images.', idx('https://images.nura.eco/bpo/', '/[^/]*generic-x86_64[^/]*\\.img\\.(xz|gz|zst)$', '/v\\d+\\.\\d+/$', '/generic-x86_64/$', '/(console|gnome|phosh|plasma-desktop)/$', '/\\d{8}-\\d+/$'));
add(L, 'horneroos', 'HorneroOS', 'https://www.horneroos.com', 'Arch-based Wayland workstation.', idx('https://raw.githubusercontent.com/HorneroOS/website/main/src/data/download.json', '\\.iso$'));
add(L, 'kanlinux', 'Kan-Linux', 'https://kan-linux.org', 'Small source-built system. A very new project, started in September 2026.', gh('kan-linux/kan'));
add(L, '4mlinux', '4MLinux', 'https://4mlinux.com', 'Miniature system for maintenance, media and games.', sf('linux4m', '/4MLinux-[^/]*\\.iso$'));
add(L, 'anduinos', 'AnduinOS', 'https://www.anduinos.com', 'Ubuntu-based desktop with a Windows 11 look.', idx('https://www.anduinos.com/', '/AnduinOS-[^/]*\\.iso$'));
add(L, 'armbian', 'Armbian (PC)', 'https://www.armbian.com/uefi-x86/', 'Lightweight Debian or Ubuntu build.', idx('https://www.armbian.com/uefi-x86/', '/Armbian_[^/]*\\.(iso|img\\.xz)$'));
add(L, 'axos', 'AxOS', 'https://axos-project.com', 'Arch-based desktop.', idx('https://axos-project.com/download', '\\.iso$'));
add(L, 'biokids', 'BioKids', 'https://biokids.bilalgurkansanli.com', 'Education for children.', idx('https://biokids.bilalgurkansanli.com/', '\\.iso$'));
add(L, 'berry', 'Berry Linux', 'https://berry-lab.net', 'Japanese live system.', sf('berryos', '/berry-[\\d.]+\\.iso$'));
add(L, 'blendos', 'blendOS', 'https://blendos.co', 'Immutable Arch system that runs apps from other distributions.', url('Latest', 'https://git.blendos.co/api/v4/projects/32/jobs/artifacts/main/raw/blendOS.iso?job=build-job#blendOS.iso'));
add(L, 'commodoreos', 'Commodore OS Vision', 'https://www.commodoreos.net/CommodoreOS.aspx', 'Retro-styled desktop with games.', idx('https://www.commodoreos.net/CommodoreOS.aspx', 'archive\\.org/download/.*/CommodoreOS[^/]*\\.iso$'));
add(L, 'coreos', 'Fedora CoreOS', 'https://fedoraproject.org/coreos/', 'Self-updating container host.', idx('https://builds.coreos.fedoraproject.org/streams/stable.json', '/fedora-coreos-[^/]*live[^/]*(x86_64|aarch64)\\.iso$'));
add(L, 'dietpi', 'DietPi (PC)', 'https://dietpi.com', 'Very light Debian for small PCs.', idx('https://dietpi.com/downloads/images/', '/DietPi_NativePC[^/]*x86_64[^/]*\\.(img|iso)(\\.xz)?$'));
add(L, 'dragora', 'Dragora', 'https://www.dragora.org', 'Independent, fully free system.', sf('dragora', '/dragora-[^/]*\\.iso$'));
add(L, 'endian', 'Endian Firewall Community', 'https://www.endian.com/community/', 'Firewall and gateway.', sf('efw', '\\.iso$'));
add(L, 'escuelas', 'Escuelas Linux', 'https://escuelaslinux.sourceforge.io', 'Desktop for schools.', sf('escuelaslinux'));
add(L, 'exegnu', 'Exe GNU/Linux', 'https://exegnulinux.net', 'Devuan with the Trinity desktop.', sf('exegnulinux'));
add(L, 'extix', 'ExTiX', 'https://www.extix.se', 'Ready-made desktop images with recent kernels.', sf('extix'));
add(L, 'freespire', 'Freespire', 'https://www.freespire.net', 'Free sibling of Linspire.', idx('https://www.freespire.net/', '/freespire/\\d+/Freespire-[^/]*\\.iso$'));
add(L, 'linspire', 'Freespire', 'https://www.linspirelinux.com', 'Free edition of Linspire. Linspire itself is a paid system.', idx('https://distro.ibiblio.org/blacklab/freespire/10/', '/Freespire-[^/]*\\.iso$'), idx('https://distro.ibiblio.org/blacklab/freespire/', '/freespire-[^/]*\\.iso$'));
add(L, 'fydeos', 'openFyde', 'https://openfyde.io', 'Open ChromiumOS build for PCs.', gh('openFyde/overlay-amd64-openfyde', '\\.img\\.xz$'));
add(L, 'gnoppix', 'Gnoppix', 'https://gnoppix.org', 'Debian-based privacy desktop.', sf('gnoppixng'));
add(L, 'gobolinux', 'GoboLinux', 'https://gobolinux.org', 'Rethinks the Linux folder layout.', gh('gobolinux/LiveCD'));
add(L, 'haos', 'Home Assistant OS', 'https://www.home-assistant.io/installation/generic-x86-64', 'Smart home server. Starts from the stick; internal storage is recommended for daily use.', gh('home-assistant/operating-system', '/?haos_generic-x86-64-[^/]*\\.img\\.xz$'));
add(L, 'hyperbola', 'Hyperbola', 'https://www.hyperbola.info/download/', 'Fully free, long-term support system.', idx('https://repo.hyperbola.info:50000/other/live_images/gnu-plus-linux-libre/hyperbola-milky-way-latest/', '/hyperbola-[^/]*\\.iso$'));
add(L, 'huayra', 'Huayra', 'https://huayra.educar.gob.ar', "Argentine education system. This is 6.5, the last version, kept by the Internet Archive and checked against the project's own checksum.", url('6.5', 'https://archive.org/download/huayra-amd64-6.5_202602/huayra-amd64-6.5.iso', 'f8cbcc9f65c8e35ee4430bb97ab7241b'));
add(L, 'canaima', 'Canaima', 'https://canaima.softwarelibre.gob.ve', 'Venezuelan public-sector system.', idx('https://canaima.softwarelibre.gob.ve/descargas/', '/canaima-[^/]*amd64\\.iso$'));
add(L, 'nova', 'Nova', 'https://www.nova.cu', "Cuban desktop system. Its own server is hard to reach, so this copy comes from the Internet Archive and is checked against the project's checksum.", url('9.0 desktop', 'https://archive.org/download/nova-escritorio-9.0-amd64/nova-escritorio-9.0-amd64.iso', '34ba909c7ac45e4e2a1a7ee5683352e4'), url('9.0 light', 'https://archive.org/download/nova-ligero-9.0-amd64/nova-ligero-9.0-amd64.iso', '8037b197672ce7c8ab9d839a7844ae2f'));
add(L, 'secureblue', 'secureblue', 'https://secureblue.dev/install', 'Hardened Fedora Atomic.', ...[['GNOME', 'silverblue'], ['KDE Plasma', 'kinoite'], ['Sway', 'sericea']].flatMap(([d, de]) => [['', 'main'], [', NVIDIA', 'nvidia-open'], [', older NVIDIA', 'nvidia']].map(([n, nv]) => url(d + n, `https://isos.secureblue.dev/download?de=${de}&nvidia=${nv}#secureblue-${de}-${nv}.iso`, `https://isos.secureblue.dev/downloadSHA256SUM?de=${de}&nvidia=${nv}`))));
add(L, 'lliurex', 'LliureX', 'https://portal.edu.gva.es/lliurex/', 'Valencian education system.', idx('https://portal.edu.gva.es/lliurex/va/descarregues/', '/isos/2[3-9]/.*/LliureX-[^/]*\\.iso$'));
add(L, 'kaisen', 'Kaisen Linux', 'https://kaisenlinux.org', 'Tools for IT professionals.', idx('https://iso.kaisenlinux.org/rolling/', '\\.iso$'));
add(L, 'kanotix', 'Kanotix', 'https://www.kanotix.com', 'Debian-based KDE and LXDE live system.', idx('https://iso.kanotix.com/', '/kanotix[^/]*\\.iso$'));
add(L, 'kdelinux', 'KDE Linux', 'https://kde.org/linux/', "KDE's own immutable system, in testing.", text('https://kde-linux-images.s3.kde.org/?list-type=2&prefix=testing/&delimiter=/', '<Key>testing/(kde-linux_\\d+)\\.iso</Key>', '$1', 'https://kde-linux-images.s3.kde.org/testing/$1.iso'));
add(L, 'kwort', 'Kwort', 'https://kwort.org', 'Fast CRUX-based system.', idx('https://kwort.org/content/downloads.md', '/kwort-[^/]*\\.iso$'));
add(L, 'lernstick', 'Lernstick', 'https://www.lernstick.ch', 'Swiss learning environment for USB sticks.', idx('https://releases.lernstick.ch/', '\\.iso$'));
add(L, 'locos', 'Loc-OS', 'https://loc-os.com', 'Debian without systemd, for old PCs.', sf('loc-os'));
add(L, 'lunar', 'Lunar Linux', 'https://lunar-linux.org', 'Source-based system.', idx('https://lunar-linux.org/download/', '/lunar-[^/]*\\.iso(\\.xz)?$'));
add(L, 'lxle', 'LXLE', 'https://lxle.net', 'Lightweight desktop for aging PCs.', sf('lxle', '/Final/.*\\.iso$'));
add(L, 'minios', 'MiniOS', 'https://minios.dev', 'Portable live system made for USB sticks.', gh('minios-linux/minios-live'));
add(L, 'mocaccino', 'MocaccinoOS', 'https://www.mocaccino.org', 'Successor to Sabayon.', sf('mocaccino'));
add(L, 'netrunner', 'Netrunner', 'https://www.netrunner.com', 'Debian-based KDE desktop.', idx('https://www.netrunner.com/download/', '/netrunner-[^/]*\\.iso$'), sf('netrunneros'));
add(L, 'omarchy', 'Omarchy', 'https://omarchy.org', 'Opinionated Arch and Hyprland setup.', idx('https://omarchy.org/', '/omarchy-[^/]*\\.iso$'));
add(L, 'openeuler', 'openEuler', 'https://www.openeuler.org/en/', 'Server system started by Huawei.', idx('https://repo.openeuler.org/', '/openEuler-[^/]*x86_64-dvd\\.iso$', '/openEuler-\\d+\\.\\d+-LTS-SP\\d+/$', '/ISO/$', '/x86_64/$'));
add(L, 'openmamba', 'openmamba', 'https://openmamba.org', 'Independent rolling desktop.', idx('https://openmamba.org/en/downloads/', '/openmamba-[^/]*x86_64\\.iso$'));
add(L, 'osgeolive', 'OSGeoLive', 'https://live.osgeo.org', 'Mapping and geospatial software.', sf('osgeo-live', '/osgeolive-[^/]*\\.iso$'));
add(L, 'paldo', 'paldo', 'https://www.paldo.org', 'Independent GNOME system.', idx('https://www.paldo.org/index-section-downloads.html', '\\.(img|iso)$'));
add(L, 'pardus', 'Pardus', 'https://pardus.org.tr/en/', 'Turkish national desktop based on Debian.', idx('https://indir.pardus.org.tr/ISO/Pardus25/', '\\.iso$'));
add(L, 'pentoo', 'Pentoo', 'https://www.pentoo.org', 'Gentoo-based security testing.', idx('https://pentoo.osuosl.org/latest-iso-symlinks/', '\\.iso$'));
add(L, 'ploplinux', 'Plop Linux', 'https://www.plop.at/en/ploplinux/', 'Small rescue and desktop system.', idx('https://www.plop.at/en/ploplinux/downloads/full.html', '/ploplinux-[^/]*(i486|x86_64)\\.iso$'));
add(L, 'predator', 'Predator-OS', 'https://predator-os.ir', 'Security, privacy and gaming editions.', idx('https://predator-os.ir/download/', '/Predator-OS-[^/]*\\.iso$'));
add(L, 'primeos', 'PrimeOS', 'https://primeos.in', 'Android for PC gaming.', sf('primeos'));
add(L, 'rockstor', 'Rockstor', 'https://rockstor.com/dls.html', 'Network storage on openSUSE.', idx('https://rockstor.com/dls/index.html', '/Rockstor-[^/]*x86_64[^/]*\\.iso$'));
add(L, 'runtu', 'Runtu', 'https://runtu.org', 'Light Ubuntu build with Russian support.', sf('runtu'));
add(L, 'securityonion', 'Security Onion', 'https://securityonion.net', 'Network security monitoring.', ...['3/main', '2.4/main'].map(b => text(`https://raw.githubusercontent.com/Security-Onion-Solutions/securityonion/${b}/DOWNLOAD_AND_VERIFY_ISO.md`, '(https://download\\.securityonion\\.net/\\S+/(securityonion-[\\w.-]+)\\.iso)\\s[\\s\\S]*?SHA256: *([0-9A-Fa-f]{64})', '$2', '$1', '$3')));
add(L, 'solydxk', 'SolydXK', 'https://solydxk.com', 'Debian with Xfce or KDE.', idx('https://downloads.solydxk.com/solydx/', '\\.iso$'), idx('https://downloads.solydxk.com/solydkee/', '\\.iso$'));
add(L, 'star', 'Star', 'https://sourceforge.net/projects/linnix/', 'Light Devuan spin.', sf('linnix'));
add(L, 'tsurugi', 'Tsurugi Linux', 'https://tsurugi-linux.org/downloads.php', 'Digital forensics and incident response.', idx('https://tsurugi-linux.org/mirrors/mirror1.php', '/tsurugi_[^/]*\\.iso$'), backup(idx('https://tsurugi-linux.org/mirrors/mirror2.php', '/tsurugi_[^/]*\\.iso$')));
add(L, 'turnkey', 'TurnKey Linux Core', 'https://www.turnkeylinux.org', 'Base for ready-made server appliances.', idx('https://www.turnkeylinux.org/core', '/turnkey-core-[^/]*\\.iso$'));
add(L, 'ubuntucore', 'Ubuntu Core', 'https://ubuntu.com/core', 'Minimal Ubuntu for devices.', ...[26, 24].map(v => idx('https://cdimage.ubuntu.com/ubuntu-core/' + v + '/stable/current/', '/ubuntu-core-\\d+-amd64\\.img\\.xz$')));
add(L, 'ubuntudde', 'UbuntuDDE Remix', 'https://ubuntudde.com', 'Ubuntu with the Deepin desktop.', sf('ubuntudde'));
add(L, 'ubuntusway', 'Ubuntu Sway Remix', 'https://ubuntusway.com', 'Ubuntu with the Sway tiling desktop.', idx('https://downloads.ubuntusway.com/stable/', '/ubuntusway-[^/]*\\.iso$', '/stable/\\d+\\.\\d+/$', '/(amd64|arm64)/$'), idx('https://downloads.ubuntusway.com/stable/', '/ubuntusway-[^/]*amd64\\.iso$', '/stable/\\d+\\.\\d+/$'));
add(L, 'umbrelos', 'umbrelOS', 'https://umbrel.com/umbrelos', 'Home server with an app store.', idx('https://umbrel.com/downloads', '/umbrelos-amd64[^/]*\\.(iso|img\\.xz)$'));
add(L, 'ucs', 'Univention Corporate Server', 'https://www.univention.com', 'Identity and infrastructure server.', idx('https://updates.software-univention.de/download/ucs-cds/', '/UCS_[^/]*amd64\\.iso$', '/ucs5\\.\\d+/$'));
add(L, 'uruk', 'Uruk', 'https://urukproject.org', 'Fully free desktop.', sf('urukos'));
add(L, 'venom', 'Venom Linux', 'https://venomlinux.org', 'Independent source-based system.', sf('venomlinux'));
add(L, 'volumio', 'Volumio', 'https://volumio.com/get-started/', 'Music player system, PC version.', idx('https://volumio.com/get-started/', '/Volumio-[^/]*x86_amd64\\.zip$'));
add(L, 'vyos', 'VyOS', 'https://vyos.io', 'Router and firewall. These are the free rolling builds.', gh('vyos/vyos-nightly-build'));
add(L, 'wattos', 'wattOS', 'https://www.planetwatt.com', 'Fast, light Debian desktop.', idx('https://www.planetwatt.com/r13-downloads/', '^https://planetwatt.*\\.iso$'));
add(L, 'kicksecure', 'Kicksecure', 'https://www.kicksecure.com', 'Hardened Debian desktop.', idx('https://www.kicksecure.com/wiki/ISO', '/Kicksecure-[^/]*\\.iso$'));
add(L, 'winux', 'Winux (Linuxfx)', 'https://winuxos.org', 'Ubuntu-based desktop that looks like Windows.', sf('windows-linux'));
add(L, 'xerolinux', 'XeroLinux', 'https://xerolinux.xyz/download/', 'Styled Arch desktop.', text('https://xerolinux.xyz/download/', 'https://dl\\.xerolinux\\.xyz/dl/\\w+\\?dl=(xerolinux-[\\w.-]+)\\.iso', '$1', '$0#$1.iso'));
add(L, 'yunohost', 'YunoHost', 'https://yunohost.org', 'Self-hosting server.', idx('https://repo.yunohost.org/images/', '/yunohost-[^/]*amd64[^/]*\\.iso$'));
add(L, 'zentyal', 'Zentyal', 'https://zentyal.com', 'Windows-compatible server for small offices.', idx('https://zentyal.com/community/', '/zentyal-[^/]*\\.iso$'));
add(L, 'zimaos', 'ZimaOS', 'https://www.zimaspace.com/zimaos', 'Home server and storage.', gh('IceWhaleTech/ZimaOS', '_installer\\.iso$'));
add(L, 'aosc', 'AOSC OS', 'https://aosc.io', 'Independent desktop from China.', idx('https://releases.aosc.io/os-amd64/installer/', '/aosc-os_installer_[^/]*\\.iso$'));
add(L, 'arch32', 'Arch Linux 32', 'https://archlinux32.org', 'Arch for 32-bit PCs.', idx('https://mirror.archlinux32.org/archisos/', '/archlinux32-[^/]*\\.iso$'));
add(L, 'pmg', 'Proxmox Mail Gateway', 'https://www.proxmox.com', 'Email security gateway.', idx('https://enterprise.proxmox.com/iso/', '/proxmox-mail-gateway_[^/]*\\.iso$'));

add(B, 'fuguita', 'FuguIta', 'https://fuguita.org', 'OpenBSD live system.', idx('https://jp1.dl.fuguita.org/LiveDVD/', '/FuguIta-[^/]*\\.iso\\.gz$'));
add(B, 'hardenedbsd', 'HardenedBSD', 'https://hardenedbsd.org', 'FreeBSD with extra security.', idx('https://installers.hardenedbsd.org/pub/current/amd64/amd64/installer/LATEST/', '/(mini-)?memstick\\.img(\\.xz)?$'));
add(B, 'hellosystem', 'helloSystem', 'https://hellosystem.github.io', 'FreeBSD desktop with a Mac-like design.', gh('helloSystem/ISO'));
add(B, 'xigmanas', 'XigmaNAS', 'https://xigmanas.com', 'Network storage on FreeBSD.', sf('xigmanas', '/XigmaNAS-x64-LiveUSB[^/]*\\.img(\\.(gz|xz))?$'), sf('xigmanas', '/XigmaNAS-x64-LiveCD[^/]*\\.iso$'));
add(B, 'smartos', 'SmartOS', 'https://www.tritondatacenter.com/smartos', 'illumos virtualization host that runs from the stick.', url('Latest USB image', 'https://us-central.manta.mnx.io/Joyent_Dev/public/SmartOS/smartos-latest-USB.img.gz'));

add(R, 'hirens', "Hiren's BootCD PE", 'https://www.hirensbootcd.org', 'Windows-based rescue environment with many tools.', idx('https://www.hirensbootcd.org/download/', '/HBCD_PE_[^/]*\\.iso$'));
add(R, 'dban', 'DBAN', 'https://dban.org', 'Erases hard disks. Take care: it wipes the drives in the PC you start it on.', sf('dban', '/dban-2\\.3[^/]*\\.iso$'));
add(R, 'redorescue', 'Redo Rescue', 'https://redorescue.com', 'Simple backup and restore.', sf('redobackup', '/redorescue-[^/]*\\.iso$'));
add(R, 'drweb', 'Dr.Web LiveDisk', 'https://free.drweb.com/aid_admin/', 'Scans an infected PC.', idx('https://free.drweb.com/aid_admin/', '/drweb-livedisk-[^/]*\\.(iso|img)$'));
add(R, 'foxclone', 'Foxclone', 'https://foxclone.org', 'Disk imaging and cloning.', text('https://foxclone.org/downloads.html', '(downloads/(foxclone[\\w-]+)\\.iso)[\\s\\S]*?([0-9a-f]{32})', '$2', 'https://foxclone.org/$1', '$3'));

add(O, 'kolibrios', 'KolibriOS', 'https://kolibrios.org/en/', 'Tiny system written in assembly. BoomStick unpacks its 7z file for you.', url('English, disk image', 'https://builds.kolibrios.org/en_US/latest-raw.7z'), url('English, CD image', 'https://builds.kolibrios.org/en_US/latest-iso.7z'));
add(O, 'minix', 'MINIX 3', 'http://download.minix3.org/iso/', 'Microkernel system for teaching.', idx('http://download.minix3.org/iso/', '/minix_R3[^/]*\\.iso\\.bz2$'));
add(O, 'routeros', 'MikroTik RouterOS', 'https://mikrotik.com/download', 'Router system for PCs. Runs in trial mode until you add a license.', ...['stable', 'long-term'].map(c => text('https://upgrade.mikrotik.com/routeros/NEWESTa7.' + c, '^([\\d.]+) ', c + ' $1', 'https://download.mikrotik.com/routeros/$1/install-image-$1.zip')));

for (const e of out) if (!e.src.length) throw Error(e.id + ' has no download. Every listed system must have one.');
const ids = new Set(); for (const e of out) { if (ids.has(e.id)) throw Error('duplicate ' + e.id); ids.add(e.id); for (const s of e.src) for (const r of [s.match, ...(s.steps ?? [])]) if (r) new RegExp(r); }
writeFileSync(new URL('../Assets/catalog.json', import.meta.url), '[\n' + out.map(e => JSON.stringify(e)).join(',\n') + '\n]\n');
console.log(out.length, 'entries');
