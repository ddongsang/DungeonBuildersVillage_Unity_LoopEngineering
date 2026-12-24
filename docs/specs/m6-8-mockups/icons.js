// 자체 제작 UI 아이콘 (M6.8 시안). 64x64, 굵은 외곽선 + 밝은 색 + 하이라이트. 어떤 게임이나 팩의 그림도 베끼지 않았다.
const LINE = '#5a3418';
const DEFS = `<svg width="0" height="0" style="position:absolute"><defs>
${[['gWood', '#f0b06a', '#b86a2c'], ['gStone', '#e3ebf5', '#92a2bb'], ['gGold', '#fff27a', '#f5a300'], ['gLeaf', '#a8ee5c', '#35a53c'],
  ['gRed', '#ff8a70', '#dc3327'], ['gBlue', '#9fe4ff', '#2f97e0'], ['gCream', '#fffdf2', '#f1d9a6']]
  .map(([id, a, b]) => `<linearGradient id="${id}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="${a}"/><stop offset="1" stop-color="${b}"/></linearGradient>`).join('')}
</defs></svg>`;
document.body.insertAdjacentHTML('afterbegin', DEFS);
const g = (id) => `url(#${id})`;
function svg(body) {
  return `<svg class="icon" viewBox="0 0 64 64" stroke="${LINE}" stroke-width="3.5" stroke-linejoin="round" stroke-linecap="round">${body}</svg>`;
}
const shine = (d) => `<path d="${d}" fill="none" stroke="#fff" stroke-width="4" opacity=".8"/>`;
const ICONS = {
  wood: svg(`<path d="M18 16h30c14 3 14 31 0 34H18z" fill="${g('gWood')}"/><ellipse cx="18" cy="33" rx="12" ry="17" fill="#ffe0a3"/><ellipse cx="18" cy="33" rx="5" ry="8" fill="none"/>${shine('M32 23h14')}`),
  stone: svg(`<path d="M6 48l7-22 16-14 19 7 11 20-7 13H14z" fill="${g('gStone')}"/><path d="M29 12l3 20-19-6M32 32l27 7" fill="none"/>${shine('M18 27l8-8')}`),
  gold: svg(`<circle cx="32" cy="32" r="25" fill="${g('gGold')}"/><circle cx="32" cy="32" r="15" fill="#ffd21f"/><path d="M32 23l3 6 7 1-5 5 1 7-6-3-6 3 1-7-5-5 7-1z" fill="#fff6b0" stroke-width="2.5"/>${shine('M15 25a19 19 0 0 1 11-12')}`),
  dungeon: svg(`<path d="M7 57V17h10v8h9v-8h12v8h9v-8h10v40z" fill="${g('gStone')}"/><path d="M23 57V44a9 9 0 0 1 18 0v13z" fill="${g('gWood')}"/><path d="M32 17V4l14 5-14 5" fill="${g('gRed')}"/>${shine('M13 30v12')}`),
  hammer: svg(`<path d="M27 28L8 52l8 7 22-24z" fill="${g('gWood')}"/><path d="M22 15L38 5l23 21-9 11-10-9-7 5-13-13z" fill="${g('gStone')}"/>${shine('M32 14l7-4')}`),
  chest: svg(`<path d="M7 30c0-24 50-24 50 0z" fill="${g('gRed')}"/><path d="M7 30h50v25H7z" fill="${g('gWood')}"/><path d="M26 26h12v15H26z" fill="${g('gGold')}"/>${shine('M14 21c3-5 8-7 12-7')}`),
  up: svg(`<path d="M32 5l25 27H43v26H21V32H7z" fill="${g('gLeaf')}"/>${shine('M19 27l12-13')}`),
  collect: svg(`<path d="M8 30h48l-6 27H14z" fill="${g('gWood')}"/><path d="M5 26h54v9H5z" fill="#e79a4b"/><circle cx="23" cy="20" r="11" fill="${g('gGold')}"/><circle cx="41" cy="18" r="11" fill="${g('gGold')}"/>`),
  check: svg(`<circle cx="32" cy="32" r="26" fill="${g('gLeaf')}"/><path d="M18 33l10 10 19-21" fill="none" stroke="#fff" stroke-width="9"/>`),
  close: svg(`<circle cx="32" cy="32" r="26" fill="${g('gRed')}"/><path d="M22 22l20 20M42 22L22 42" fill="none" stroke="#fff" stroke-width="8"/>`),
  globe: svg(`<circle cx="32" cy="32" r="25" fill="${g('gBlue')}"/><ellipse cx="32" cy="32" rx="11" ry="25" fill="none"/><path d="M7 32h50" fill="none"/>${shine('M15 22c3-5 7-8 11-9')}`),
  clock: svg(`<circle cx="32" cy="32" r="25" fill="${g('gCream')}"/><path d="M32 17v16l12 7" fill="none" stroke-width="6"/>`),
};
