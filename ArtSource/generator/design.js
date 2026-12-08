// Phase 9-A 시안 생성기 (프로젝트 밖 시안 전용. 게임 코드 아님)
const P = {
  ink:'#0E0B16', surface:'#1A1426', panel:'#241B33', border:'#3A2E4F',
  text:'#E8E1D3', text2:'#A89F91', muted:'#6B6476',
  gold:'#D4A84B', cyan:'#5EC8D8',
  hp:'#B23A48', block:'#6C8EBF', heal:'#5BAA7A',
  attack:'#A83242', defend:'#3E6E9E', buff:'#7B4FB5', special:'#2F8F7A',
  common:'#9A9AA6', rare:'#4F8FE0', legendary:'#E0B040'
};
const SANS = "'Noto Sans CJK KR','Noto Sans KR',sans-serif";
const SERIF = "'Noto Serif CJK KR','Noto Serif KR',serif";

const METAL = {
  common:   ['#4a4a55','#d6d7df','#5a5a66','#a3a3ae'],
  rare:     ['#163463','#9cc8ff','#2b5ea8','#4F8FE0'],
  legendary:['#5e400a','#fff0a8','#8a6414','#E0B040']
};
const RARITY_KO = {common:'일반', rare:'희귀', legendary:'전설'};
const TYPE_KO = {attack:'공격', defend:'방어', buff:'강화', special:'특수'};

// 카드 종류 아이콘 (24x24 기준 path, 가운데 12,12)
function typeIcon(type, x, y, s, color){
  const g = (d)=>`<g transform="translate(${x},${y}) scale(${s/24})">${d}</g>`;
  if(type==='attack') return g(`<path d="M4 20 L7 17 M6 15 L9 18 M8 16 L20 4 L20 8 L10 18 Z" fill="${color}" stroke="${color}" stroke-width="1.6" stroke-linejoin="round"/>`);
  if(type==='defend') return g(`<path d="M12 2 L20 5 L20 11 C20 16 16 20 12 22 C8 20 4 16 4 11 L4 5 Z" fill="${color}"/>`);
  if(type==='buff')   return g(`<circle cx="12" cy="12" r="10" fill="none" stroke="${color}" stroke-width="2"/><path d="M12 5 L18 13 L14 13 L14 19 L10 19 L10 13 L6 13 Z" fill="${color}"/>`);
  return g(`<path d="M5 9 A7 7 0 0 1 18 7 L20 4 L20 11 L13 11 L16 8.5 A5 5 0 0 0 7 10 Z M19 15 A7 7 0 0 1 6 17 L4 20 L4 13 L11 13 L8 15.5 A5 5 0 0 0 17 14 Z" fill="${color}"/>`);
}

// 등급 보석: 일반=원, 희귀=마름모, 전설=육각 별
function gem(rarity, cx, cy, id){
  const m = METAL[rarity];
  const fill = `url(#gem${id})`;
  let shape;
  if(rarity==='common') shape = `<circle cx="${cx}" cy="${cy}" r="13" fill="${fill}" stroke="${P.ink}" stroke-width="3"/>`;
  else if(rarity==='rare') shape = `<path d="M${cx} ${cy-17} L${cx+14} ${cy} L${cx} ${cy+17} L${cx-14} ${cy} Z" fill="${fill}" stroke="${P.ink}" stroke-width="3"/>`;
  else { let pts=[]; for(let i=0;i<12;i++){const r=i%2?9:19; const a=Math.PI/6*i-Math.PI/2; pts.push((cx+r*Math.cos(a)).toFixed(1)+','+(cy+r*Math.sin(a)).toFixed(1));} shape=`<polygon points="${pts.join(' ')}" fill="${fill}" stroke="${P.ink}" stroke-width="2.5"/>`; }
  return `<radialGradient id="gem${id}" cx="40%" cy="35%" r="70%"><stop offset="0" stop-color="#fff"/><stop offset=".35" stop-color="${m[1]}"/><stop offset="1" stop-color="${m[2]}"/></radialGradient>${shape}`;
}

// 기하학 마법진 (그림 영역 자리표시 + 장식)
function magicCircle(cx, cy, r, color, glyph, opacity=1){
  let s = `<g opacity="${opacity}" fill="none" stroke="${color}">`;
  s += `<circle cx="${cx}" cy="${cy}" r="${r}" stroke-width="2"/>`;
  s += `<circle cx="${cx}" cy="${cy}" r="${r*0.86}" stroke-width="1" stroke-dasharray="2 5"/>`;
  s += `<circle cx="${cx}" cy="${cy}" r="${r*0.62}" stroke-width="1.5"/>`;
  // 정삼각형 2개 = 육각성
  for(const off of [-90,90]){ let pts=[]; for(let i=0;i<3;i++){const a=(off+120*i)*Math.PI/180; pts.push((cx+r*0.62*Math.cos(a)).toFixed(1)+','+(cy+r*0.62*Math.sin(a)).toFixed(1));} s+=`<polygon points="${pts.join(' ')}" stroke-width="1.2"/>`; }
  // 눈금
  for(let i=0;i<36;i++){const a=i*10*Math.PI/180; const r1=r*(i%3?0.93:0.89), r2=r; s+=`<line x1="${(cx+r1*Math.cos(a)).toFixed(1)}" y1="${(cy+r1*Math.sin(a)).toFixed(1)}" x2="${(cx+r2*Math.cos(a)).toFixed(1)}" y2="${(cy+r2*Math.sin(a)).toFixed(1)}" stroke-width="1"/>`;}
  s += `</g>`;
  // 고리 위 수학 기호 룬
  const runes = ['∑','π','√','∞','∫','Δ'];
  runes.forEach((t,i)=>{const a=(i*60-90)*Math.PI/180; s+=`<text x="${(cx+r*0.74*Math.cos(a)).toFixed(1)}" y="${(cy+r*0.74*Math.sin(a)+r*0.05).toFixed(1)}" font-family="${SERIF}" font-size="${r*0.14}" fill="${color}" opacity="${0.9*opacity}" text-anchor="middle">${t}</text>`;});
  if(glyph) s += `<text x="${cx}" y="${cy+r*0.2}" font-family="${SANS}" font-weight="700" font-size="${r*0.62}" fill="${color}" text-anchor="middle" filter="url(#glow)">${glyph}</text>`;
  return s;
}

const COMMON_DEFS = `
<filter id="glow" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="4" result="b"/><feMerge><feMergeNode in="b"/><feMergeNode in="SourceGraphic"/></feMerge></filter>
<filter id="softglow" x="-30%" y="-30%" width="160%" height="160%"><feGaussianBlur stdDeviation="9"/></filter>`;

let cardId = 0;
// 카드 1장 (viewBox 380x570 = 화면 190x285의 2배)
function card(o){
  const id = ++cardId;
  const m = METAL[o.rarity];
  const tc = P[o.type];
  const hasF = !!o.formula;
  const descY = hasF ? 452 : 372, descH = hasF ? 80 : 160;
  let s = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 380 570" width="${o.w||380}" height="${(o.w||380)*1.5}" style="opacity:${o.alpha||1};overflow:visible">`;
  s += `<defs>${COMMON_DEFS}
    <linearGradient id="metal${id}" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="${m[0]}"/><stop offset=".25" stop-color="${m[1]}"/><stop offset=".55" stop-color="${m[2]}"/><stop offset=".8" stop-color="${m[3]}"/><stop offset="1" stop-color="${m[0]}"/></linearGradient>
    <linearGradient id="band${id}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="${tc}"/><stop offset="1" stop-color="${tc}" stop-opacity=".55"/></linearGradient>
    <radialGradient id="orb${id}" cx="40%" cy="35%" r="70%"><stop offset="0" stop-color="#d9fbff"/><stop offset=".4" stop-color="${P.cyan}"/><stop offset="1" stop-color="#174a54"/></radialGradient>
    <radialGradient id="art${id}" cx="50%" cy="50%" r="60%"><stop offset="0" stop-color="${tc}" stop-opacity=".35"/><stop offset="1" stop-color="${P.ink}"/></radialGradient>
  </defs>`;
  if(o.rarity==='legendary') s += `<rect x="0" y="0" width="380" height="570" rx="22" fill="${P.legendary}" opacity=".55" filter="url(#softglow)"/>`;
  // 1. 등급 금속 테두리
  s += `<rect x="3" y="3" width="374" height="564" rx="20" fill="url(#metal${id})"/>`;
  s += `<rect x="13" y="13" width="354" height="544" rx="14" fill="${P.surface}" stroke="${P.ink}" stroke-width="2"/>`;
  // 8. 강화 표시: 안쪽 금색 빛 테두리
  if(o.upgraded) s += `<rect x="17" y="17" width="346" height="536" rx="12" fill="none" stroke="${P.gold}" stroke-width="3" opacity=".9" filter="url(#glow)"/>`;
  // 3. 그림 영역
  s += `<rect x="26" y="92" width="328" height="220" rx="8" fill="url(#art${id})" stroke="${m[3]}" stroke-width="2"/>`;
  s += `<clipPath id="clip${id}"><rect x="26" y="92" width="328" height="220" rx="8"/></clipPath><g clip-path="url(#clip${id})">`;
  s += magicCircle(190, 202, 92, hasF ? P.gold : tc, hasF ? o.formula.replace(/[0-9]/g,'') : '', hasF?0.9:0.55);
  if(!hasF) s += typeIcon(o.type, 166, 178, 48, P.text);
  s += `</g>`;
  if(o.artLabel) s += `<text x="344" y="304" font-family="${SANS}" font-size="14" fill="${P.muted}" text-anchor="end">${o.artLabel}</text>`;
  // 2. 이름 띠 (카드 종류색)
  s += `<path d="M92 26 L352 26 L362 51 L352 76 L92 76 L102 51 Z" fill="url(#band${id})" stroke="${P.ink}" stroke-width="2"/>`;
  s += `<text x="232" y="62" font-family="${SERIF}" font-weight="700" font-size="30" fill="${P.text}" text-anchor="middle">${o.name}${o.upgraded?`<tspan fill="${P.gold}">+</tspan>`:''}</text>`;
  // 1. 비용 구슬
  s += `<circle cx="52" cy="52" r="38" fill="url(#metal${id})"/><circle cx="52" cy="52" r="31" fill="url(#orb${id})" stroke="${P.ink}" stroke-width="2"/>`;
  s += `<text x="52" y="66" font-family="${SANS}" font-weight="900" font-size="40" fill="${P.ink}" text-anchor="middle">${o.cost}</text>`;
  // 4. 종류·대상 줄 (+ 등급 글자)
  s += typeIcon(o.type, 30, 322, 26, tc);
  s += `<text x="64" y="343" font-family="${SANS}" font-weight="500" font-size="23" fill="${P.text2}">${TYPE_KO[o.type]} · ${o.target}</text>`;
  s += `<text x="352" y="343" font-family="${SANS}" font-weight="700" font-size="21" fill="${P[o.rarity]}" text-anchor="end">${RARITY_KO[o.rarity]}</text>`;
  s += `<line x1="26" y1="358" x2="354" y2="358" stroke="${P.border}" stroke-width="2"/>`;
  // 5. 수학 공식 띠
  if(hasF){
    s += `<rect x="26" y="366" width="328" height="78" fill="${P.ink}"/>`;
    s += `<line x1="26" y1="367" x2="354" y2="367" stroke="${P.gold}" stroke-width="${o.upgraded?3:2}"/><line x1="26" y1="443" x2="354" y2="443" stroke="${P.gold}" stroke-width="${o.upgraded?3:2}"/>`;
    for(const x of [46,334]) s += `<path d="M${x} 396 l6 9 l-6 9 l-6 -9 Z" fill="${P.gold}" opacity=".8"/>`;
    s += `<text x="190" y="425" font-family="${SANS}" font-weight="900" font-size="60" fill="${P.gold}" text-anchor="middle" filter="url(#glow)">${o.formula}</text>`;
  }
  // 6. 설명
  s += `<rect x="26" y="${descY}" width="328" height="${descH}" rx="6" fill="${P.panel}"/>`;
  const lines = o.desc;
  const lh = 31, startY = descY + descH/2 - (lines.length-1)*lh/2 + 9;
  lines.forEach((t,i)=> s += `<text x="190" y="${startY+i*lh}" font-family="${SANS}" font-weight="500" font-size="25" fill="${P.text}" text-anchor="middle">${t}</text>`);
  // 7. 등급 보석
  s += gem(o.rarity, 190, 552, id);
  s += `</svg>`;
  return s;
}

// 슬라임 (512x512)
function slime(w, opts={}){
  const id = 'sl'+(++cardId);
  let s = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512" width="${w}" height="${w}"><defs>${COMMON_DEFS}
  <radialGradient id="${id}b" cx="45%" cy="35%" r="75%"><stop offset="0" stop-color="#3b3f6e" stop-opacity=".95"/><stop offset=".55" stop-color="#221b3d" stop-opacity=".92"/><stop offset="1" stop-color="#0b0714" stop-opacity=".95"/></radialGradient>
  <radialGradient id="${id}c" cx="50%" cy="50%" r="50%"><stop offset="0" stop-color="#fff6d6"/><stop offset=".35" stop-color="${P.gold}"/><stop offset="1" stop-color="${P.gold}" stop-opacity="0"/></radialGradient></defs>`;
  s += `<ellipse cx="256" cy="448" rx="170" ry="26" fill="#000" opacity=".55"/>`;
  // 몸체 실루엣: 넓은 물방울 돔 (작게 봐도 읽히는 단순 형태)
  const body = "M70 430 C58 330 120 160 256 120 C392 160 454 330 442 430 C420 452 380 440 360 452 C340 462 320 444 300 452 C276 462 236 462 212 452 C192 444 172 462 152 452 C132 440 92 452 70 430 Z";
  s += `<path d="${body}" fill="url(#${id}b)" stroke="${P.cyan}" stroke-opacity=".55" stroke-width="4"/>`;
  // 가장자리 빛
  s += `<path d="M120 250 C140 190 190 150 236 138" fill="none" stroke="${P.cyan}" stroke-width="6" stroke-linecap="round" opacity=".5"/>`;
  // 몸 안 숫자 조각
  const frags = [['7',150,300,40,.55],['3',350,270,34,.5],['π',300,380,38,.45],['2',190,395,30,.45],['−',380,360,34,.4],['9',250,210,26,.35],['√',135,365,30,.4]];
  for(const [t,x,y,fs,op] of frags) s += `<text x="${x}" y="${y}" font-family="${SERIF}" font-size="${fs}" fill="${P.cyan}" opacity="${op}" text-anchor="middle" transform="rotate(${(x%17)-8} ${x} ${y})">${t}</text>`;
  // 미지수 x 핵
  s += `<circle cx="256" cy="320" r="70" fill="url(#${id}c)" opacity=".55"/>`;
  s += `<circle cx="256" cy="320" r="40" fill="none" stroke="${P.gold}" stroke-width="2" opacity=".8"/>`;
  s += `<text x="256" y="344" font-family="${SERIF}" font-style="italic" font-weight="700" font-size="76" fill="#fff3cc" text-anchor="middle" filter="url(#glow)">x</text>`;
  // 눈
  s += `<path d="M196 232 Q212 220 228 232 Q212 240 196 232 Z" fill="${P.cyan}" filter="url(#glow)"/><path d="M284 232 Q300 220 316 232 Q300 240 284 232 Z" fill="${P.cyan}" filter="url(#glow)"/>`;
  s += `</svg>`;
  return s;
}

// 행동 예고 아이콘 (128x128, 원형 배지)
const INTENTS = [
  {key:'Attack', ko:'공격', color:P.hp, val:'7',
   d:`<path d="M34 96 L44 86 M40 80 L50 90 M46 84 L92 38 L96 32 L90 36 L44 82 Z" stroke="#fff" stroke-width="7" stroke-linecap="round" stroke-linejoin="round" fill="#fff"/><path d="M30 88 L42 100" stroke="#fff" stroke-width="10" stroke-linecap="round"/>`},
  {key:'Defend', ko:'방어', color:P.block, val:'5',
   d:`<path d="M64 26 L94 37 L94 62 C94 82 80 96 64 104 C48 96 34 82 34 62 L34 37 Z" fill="#fff"/><path d="M64 38 L64 92" stroke="${P.block}" stroke-width="5"/>`},
  {key:'SelfBuff', ko:'자기 강화', color:P.gold, val:'+2',
   d:`<path d="M64 26 L92 60 L74 60 L74 100 L54 100 L54 60 L36 60 Z" fill="#fff"/>`},
  {key:'AllyBuff', ko:'아군 강화', color:P.buff, val:'+2',
   d:`<circle cx="44" cy="84" r="14" fill="#fff"/><circle cx="84" cy="84" r="14" fill="#fff"/><path d="M64 24 L84 48 L72 48 L72 66 L56 66 L56 48 L44 48 Z" fill="#fff"/><path d="M44 104 L84 104" stroke="#fff" stroke-width="5" stroke-linecap="round"/>`},
  {key:'AllyHeal', ko:'아군 회복', color:P.heal, val:'6',
   d:`<path d="M64 22 C80 46 94 62 94 80 A30 30 0 0 1 34 80 C34 62 48 46 64 22 Z" fill="#fff"/><path d="M64 64 L64 96 M48 80 L80 80" stroke="${P.heal}" stroke-width="8" stroke-linecap="round"/>`}
];
function intentIcon(it, w){
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 128 128" width="${w}" height="${w}"><circle cx="64" cy="64" r="60" fill="${P.ink}" stroke="${it.color}" stroke-width="6"/><circle cx="64" cy="64" r="51" fill="${it.color}" opacity=".35"/>${it.d}</svg>`;
}

if(typeof module!=='undefined') module.exports = {P, card, slime, intentIcon, INTENTS, magicCircle, typeIcon, SANS, SERIF, COMMON_DEFS};
