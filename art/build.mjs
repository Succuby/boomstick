// Draws the handcannon once and writes the app icon and the BootyBay logo from it.
import { writeFileSync } from 'node:fs';
const grads = u => `
    <linearGradient id="bsBrass${u}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff0b8"/><stop offset=".35" stop-color="#f0b63c"/><stop offset="1" stop-color="#8a4f0e"/></linearGradient>
    <linearGradient id="bsIron${u}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#dfe8f2"/><stop offset=".4" stop-color="#7f8fa3"/><stop offset="1" stop-color="#2d3847"/></linearGradient>
    <linearGradient id="bsWood${u}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#c9793a"/><stop offset="1" stop-color="#5a2a10"/></linearGradient>`;
// Muzzle points right. Drawn flat, then tilted by the caller.
const gun = u => `
    <path d="M58 92L166 100V132L118 137C104 140 99 151 94 170C89 191 68 201 50 193C36 186 35 170 43 158C53 142 54 122 58 92Z" fill="url(#bsWood${u})" stroke="#1d0d05" stroke-width="5" stroke-linejoin="round"/>
    <path d="M72 112C70 136 64 154 56 170" fill="none" stroke="#f0a868" stroke-width="4" stroke-linecap="round" opacity=".55"/>
    <path d="M46 160C35 172 38 187 50 193C66 200 84 193 91 178Z" fill="url(#bsBrass${u})" stroke="#1d0d05" stroke-width="5" stroke-linejoin="round"/>
    <path d="M108 138C106 164 140 166 141 134" fill="none" stroke="#1d0d05" stroke-width="13" stroke-linecap="round"/><path d="M108 138C106 164 140 166 141 134" fill="none" stroke="#f0b63c" stroke-width="6" stroke-linecap="round"/>
    <path d="M122 134C120 142 122 147 127 150" fill="none" stroke="#dfe8f2" stroke-width="5" stroke-linecap="round"/>
    <path d="M62 76H168C180 76 188 70 198 62V128C188 120 180 114 168 114H62C48 114 48 76 62 76Z" fill="url(#bsIron${u})" stroke="#0d131b" stroke-width="5" stroke-linejoin="round"/>
    <path d="M62 84H168C178 84 185 80 191 76" fill="none" stroke="#fff" stroke-width="4" stroke-linecap="round" opacity=".55"/>
    <path d="M78 73H92V117H78ZM146 73H160V117H146Z" fill="url(#bsBrass${u})" stroke="#0d131b" stroke-width="4" stroke-linejoin="round"/>
    <path d="M194 56H208V134H194Z" fill="url(#bsBrass${u})" stroke="#0d131b" stroke-width="5" stroke-linejoin="round"/>
    <path d="M74 78C62 72 56 58 62 44L74 48C72 56 78 62 90 66L88 78Z" fill="url(#bsIron${u})" stroke="#0d131b" stroke-width="4.500" stroke-linejoin="round"/>`;

writeFileSync('art/icon.svg', `<svg viewBox="0 0 240 240" xmlns="http://www.w3.org/2000/svg">
  <defs>${grads('')}
  </defs>
  <g transform="translate(-1 -7) rotate(-24 120 120) translate(-7.500 -4.500) scale(1.06)">${gun('')}
  </g>
</svg>
`);

const u = '__UID__';
const logo = `<svg viewBox="0 0 240 240" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
  <defs>
    <radialGradient id="bsSky${u}" cx=".72" cy=".28" r=".9"><stop offset="0" stop-color="#6b2a12"/><stop offset=".45" stop-color="#2a1420"/><stop offset="1" stop-color="#070914"/></radialGradient>
    <radialGradient id="bsFire${u}"><stop offset="0" stop-color="#fff6d0"/><stop offset=".4" stop-color="#ffb13d"/><stop offset="1" stop-color="#ff5a1f" stop-opacity="0"/></radialGradient>
    <linearGradient id="bsRim${u}" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#ffe7a8"/><stop offset=".45" stop-color="#d98a1c"/><stop offset="1" stop-color="#4a2408"/></linearGradient>${grads(u)}
  </defs>
  <circle cx="120" cy="125" r="104" fill="#000" opacity=".35"/>
  <circle cx="120" cy="120" r="104" fill="url(#bsSky${u})"/>
  <path class="lg-blink" d="M58 74h.01M92 46h.01M44 112h.01M196 158h.01M176 190h.01" stroke="#ffe2b0" stroke-width="3.6" stroke-linecap="round" opacity=".8"/>
  <circle class="lg-glow" cx="164" cy="86" r="50" fill="url(#bsFire${u})"/>
  <g transform="translate(7 2) rotate(-30 120 120) translate(10.5 39.5) scale(.68)">
    <path class="lg-blink" d="M210 95L236 66L232 86L262 78L246 95L262 112L232 104L236 124Z" fill="#ff8a1f" stroke="#ffd56b" stroke-width="4" stroke-linejoin="round"/>${gun(u)}
    <g stroke="#0d131b" stroke-width="4.500" stroke-linejoin="round"><path d="M222 78H258V112H222Z" fill="#1fb6d9"/><path d="M258 83H280V107H258Z" fill="#e6edf5"/></g><path d="M265 90h7M265 100h7" stroke="#2d3847" stroke-width="5"/><path d="M229 86H248" stroke="#c5f5ff" stroke-width="4" stroke-linecap="round"/>
  </g>
  <circle cx="120" cy="120" r="101" fill="none" stroke="#02060d" stroke-width="13" opacity=".55"/>
  <circle cx="120" cy="120" r="103" fill="none" stroke="url(#bsRim${u})" stroke-width="10"/>
  <circle cx="120" cy="120" r="107.5" fill="none" stroke="#fff" stroke-width="1" opacity=".3"/>
  <circle cx="120" cy="120" r="97.5" fill="none" stroke="#000" stroke-width="1.5" opacity=".6"/>
  <path d="M38 92A86 86 0 0 1 104 36A110 110 0 0 0 38 92Z" fill="#fff" opacity=".13"/>
</svg>`;
writeFileSync('bootybay/logo.svg', logo + '\n');
