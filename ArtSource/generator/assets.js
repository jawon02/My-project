// Phase 9-B 에셋 SVG 원본 생성기 (자체 제작). node assets.js → ArtSource/svg/*.svg
const fs = require('fs');
const path = require('path');
const {P, SANS, SERIF} = require('./design.js');
const OUT = path.join(__dirname, 'ArtSource', 'svg');
fs.mkdirSync(OUT, {recursive:true});

const METAL = {
  Common:   ['#4a4a55','#d6d7df','#5a5a66','#a3a3ae'],
  Rare:     ['#163463','#9cc8ff','#2b5ea8','#4F8FE0'],
  Legendary:['#5e400a','#fff0a8','#8a6414','#E0B040']
};
const svg = (w,h,vb,body)=>`<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}" viewBox="${vb}">${body}</svg>\n`;
const save = (name, s)=>fs.writeFileSync(path.join(OUT, name+'.svg'), s);

// ---------------- A. 카드 프레임 3종 (설계 좌표 380x570 → 출력 512x768) ----------------
// 레이어 구조(Unity): [그림 Image] 아래 → [프레임] 위 (그림 창은 투명 구멍) → [이름 띠] → [글자들]
// 프레임에 들어가는 것: 금속 테두리, 카드 몸체, 그림 창 테두리(구멍), 비용 구슬 자리, 구분선, 등급 보석, 모서리 장식
// 프레임에 들어가지 않는 것: 종류색(이름 띠가 담당), 공식 띠·설명 상자(UI가 그림), 모든 글자
function frame(rarity){
  const m = METAL[rarity];
  const gemFill = 'url(#gem)';
  let gem;
  const cx=190, cy=552;
  if(rarity==='Common') gem = `<circle cx="${cx}" cy="${cy}" r="13" fill="${gemFill}" stroke="${P.ink}" stroke-width="3"/>`;
  else if(rarity==='Rare') gem = `<path d="M${cx} ${cy-17} L${cx+14} ${cy} L${cx} ${cy+17} L${cx-14} ${cy} Z" fill="${gemFill}" stroke="${P.ink}" stroke-width="3"/>`;
  else { let pts=[]; for(let i=0;i<12;i++){const r=i%2?9:19; const a=Math.PI/6*i-Math.PI/2; pts.push((cx+r*Math.cos(a)).toFixed(1)+','+(cy+r*Math.sin(a)).toFixed(1));} gem=`<polygon points="${pts.join(' ')}" fill="${gemFill}" stroke="${P.ink}" stroke-width="2.5"/>`; }
  // 모서리 장식: 작은 삼각 룬
  const corner = (x,y,rx,ry)=>`<path d="M${x} ${y} l${rx*18} 0 l${-rx*18} ${ry*18} Z" fill="${m[1]}" opacity=".85"/>`;
  // 카드 몸체에서 그림 창(26,92,328,220)을 뚫는다 (evenodd)
  const body = `M13 27 Q13 13 27 13 L353 13 Q367 13 367 27 L367 543 Q367 557 353 557 L27 557 Q13 557 13 543 Z
                M34 92 L346 92 Q354 92 354 100 L354 304 Q354 312 346 312 L34 312 Q26 312 26 304 L26 100 Q26 92 34 92 Z`;
  const legendGlow = rarity==='Legendary'
    ? `<rect x="5" y="5" width="370" height="560" rx="20" fill="none" stroke="${m[3]}" stroke-width="6" opacity=".6" filter="url(#blur)"/>` : '';
  const body2 = `
  <defs>
    <linearGradient id="metal" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="${m[0]}"/><stop offset=".25" stop-color="${m[1]}"/><stop offset=".55" stop-color="${m[2]}"/><stop offset=".8" stop-color="${m[3]}"/><stop offset="1" stop-color="${m[0]}"/></linearGradient>
    <radialGradient id="gem" cx="40%" cy="35%" r="70%"><stop offset="0" stop-color="#fff"/><stop offset=".35" stop-color="${m[1]}"/><stop offset="1" stop-color="${m[2]}"/></radialGradient>
    <radialGradient id="orb" cx="40%" cy="35%" r="70%"><stop offset="0" stop-color="#d9fbff"/><stop offset=".4" stop-color="${P.cyan}"/><stop offset="1" stop-color="#174a54"/></radialGradient>
    <filter id="blur" x="-10%" y="-10%" width="120%" height="120%"><feGaussianBlur stdDeviation="4"/></filter>
  </defs>
  ${legendGlow}
  <path d="M3 23 Q3 3 23 3 L357 3 Q377 3 377 23 L377 547 Q377 567 357 567 L23 567 Q3 567 3 547 Z
           M34 92 L346 92 Q354 92 354 100 L354 304 Q354 312 346 312 L34 312 Q26 312 26 304 L26 100 Q26 92 34 92 Z" fill="url(#metal)" fill-rule="evenodd"/>
  <path d="${body}" fill="${P.surface}" stroke="${P.ink}" stroke-width="2" fill-rule="evenodd"/>
  <rect x="26" y="92" width="328" height="220" rx="8" fill="none" stroke="${m[3]}" stroke-width="3"/>
  <rect x="22" y="88" width="336" height="228" rx="11" fill="none" stroke="${P.ink}" stroke-width="2" opacity=".8"/>
  <line x1="26" y1="358" x2="354" y2="358" stroke="${P.border}" stroke-width="2"/>
  <rect x="20" y="20" width="340" height="530" rx="10" fill="none" stroke="${m[3]}" stroke-width="1" opacity=".35"/>
  ${corner(20,20,1,1)}${corner(360,20,-1,1)}${corner(20,550,1,-1)}${corner(360,550,-1,-1)}
  <circle cx="52" cy="52" r="38" fill="url(#metal)" stroke="${P.ink}" stroke-width="2"/>
  <circle cx="52" cy="52" r="31" fill="url(#orb)" stroke="${P.ink}" stroke-width="2"/>
  ${gem}`;
  return svg(512, 768, '0 0 380 570', body2);
}
for(const r of ['Common','Rare','Legendary']) save('CardFrame_'+r, frame(r));

// ---------------- B. 이름 띠 (흰색 기반 → Unity Image.color로 종류색 입힘) ----------------
// 설계 270x50 → 출력 364x68 (프레임과 같은 배율 1.347). 흰색 = 입힌 색 그대로, 회색 = 그 색의 어두운 단계
save('CardNameBanner', svg(364, 68, '-2 -2 274 54', `
  <defs><linearGradient id="g" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffffff"/><stop offset=".6" stop-color="#e6e6e6"/><stop offset="1" stop-color="#9a9a9a"/></linearGradient></defs>
  <path d="M1 1 L259 1 L269 25 L259 49 L1 49 L11 25 Z" fill="url(#g)" stroke="#141018" stroke-width="2" stroke-linejoin="round"/>
  <path d="M8 6 L255 6" stroke="#ffffff" stroke-width="1.5" opacity=".9"/>`));

// ---------------- C. 행동 예고 아이콘 5종 (외곽 모양이 모두 다름) ----------------
// 128x128 투명. 외곽: Attack=마름모 / Defend=방패 / SelfBuff=위로 뾰족한 오각형 / AllyBuff=육각형 / AllyHeal=원
function poly(n, r, rot, cx=64, cy=64){let p=[];for(let i=0;i<n;i++){const a=(rot+360/n*i)*Math.PI/180;p.push((cx+r*Math.cos(a)).toFixed(1)+','+(cy+r*Math.sin(a)).toFixed(1));}return p.join(' ');}
const badge = (outer, color, inner)=>svg(128,128,'0 0 128 128',`
  <g>${outer(`fill="${P.ink}" stroke="${color}" stroke-width="7" stroke-linejoin="round"`)}${outer(`fill="${color}" opacity=".38" transform="translate(64 64) scale(.84) translate(-64 -64)"`)}</g>${inner}`);
const INT = {
  Attack:  badge(a=>`<polygon points="64,4 124,64 64,124 4,64" ${a}/>`, P.hp,
    `<path d="M40 88 L84 44 L92 36 L88 44 L44 92 Z" fill="#fff" stroke="#fff" stroke-width="6" stroke-linejoin="round"/><path d="M36 80 L48 92" stroke="#fff" stroke-width="9" stroke-linecap="round"/><path d="M33 95 L39 89" stroke="#fff" stroke-width="7" stroke-linecap="round"/>`),
  Defend:  badge(a=>`<path d="M64 5 L116 22 L116 62 C116 92 94 112 64 123 C34 112 12 92 12 62 L12 22 Z" ${a}/>`, P.block,
    `<path d="M64 30 L90 39 L90 62 C90 80 78 92 64 98 C50 92 38 80 38 62 L38 39 Z" fill="#fff"/><path d="M64 38 L64 92" stroke="${P.block}" stroke-width="5"/>`),
  SelfBuff:badge(a=>`<polygon points="${poly(5,60,-90,64,68)}" ${a}/>`, P.gold,
    `<path d="M64 32 L90 64 L74 64 L74 98 L54 98 L54 64 L38 64 Z" fill="#fff"/>`),
  AllyBuff:badge(a=>`<polygon points="${poly(6,60,0)}" ${a}/>`, P.buff,
    `<circle cx="44" cy="84" r="13" fill="#fff"/><circle cx="84" cy="84" r="13" fill="#fff"/><path d="M64 26 L84 50 L72 50 L72 68 L56 68 L56 50 L44 50 Z" fill="#fff"/><path d="M38 102 L90 102" stroke="#fff" stroke-width="5" stroke-linecap="round"/>`),
  AllyHeal:badge(a=>`<circle cx="64" cy="64" r="58" ${a}/>`, P.heal,
    `<path d="M64 24 C80 46 92 62 92 80 A28 28 0 0 1 36 80 C36 62 48 46 64 24 Z" fill="#fff"/><path d="M64 64 L64 94 M49 79 L79 79" stroke="${P.heal}" stroke-width="8" stroke-linecap="round"/>`)
};
for(const k in INT) save('Intent_'+k, INT[k]);

// ---------------- D. 카드 종류 아이콘 4종 (흰색 실루엣 → Unity에서 종류색 입힘) ----------------
// 어두운 외곽선 포함: 밝은 띠 위에서도 형태 유지
const typeSvg = (d)=>svg(128,128,'0 0 24 24',`<g stroke="#0E0B16" stroke-width="1.2" stroke-linejoin="round" paint-order="stroke">${d}</g>`);
save('CardType_Attack',  typeSvg(`<path d="M4.5 19.5 L7 17 M5.5 14.5 L9.5 18.5 M8 16 L19.5 4.5 L19.5 7.5 L9.5 17.5 Z" fill="#fff" stroke-width="1.2"/><path d="M4.5 19.5 L7 17" stroke="#fff" stroke-width="2.2" stroke-linecap="round"/><path d="M5.5 14.5 L9.5 18.5" stroke="#fff" stroke-width="2" stroke-linecap="round"/>`));
save('CardType_Defend',  typeSvg(`<path d="M12 2 L20 5 L20 11 C20 16 16.5 20 12 22 C7.5 20 4 16 4 11 L4 5 Z" fill="#fff"/>`));
save('CardType_Buff',    typeSvg(`<circle cx="12" cy="12" r="9.5" fill="none" stroke="#fff" stroke-width="2"/><path d="M12 4.5 L18 12.5 L14.2 12.5 L14.2 19 L9.8 19 L9.8 12.5 L6 12.5 Z" fill="#fff"/>`));
save('CardType_Special', typeSvg(`<path d="M5 9 A7 7 0 0 1 18 7 L20 4 L20 11 L13 11 L16 8.5 A5 5 0 0 0 7 10 Z M19 15 A7 7 0 0 1 6 17 L4 20 L4 13 L11 13 L8 15.5 A5 5 0 0 0 17 14 Z" fill="#fff"/>`));

// ---------------- E. 기하학 마법진 (1024, 흰색 → Unity에서 금색·청록 등으로 입힘) ----------------
(function(){
  const c=512, R=480; let s=`<g fill="none" stroke="#ffffff">`;
  s+=`<circle cx="${c}" cy="${c}" r="${R}" stroke-width="6"/>`;
  s+=`<circle cx="${c}" cy="${c}" r="${R-26}" stroke-width="2"/>`;
  // 눈금 (자 눈금처럼 10단위 길게)
  for(let i=0;i<120;i++){const a=i*3*Math.PI/180; const l=i%10===0?34:(i%5===0?22:12); s+=`<line x1="${(c+(R-26)*Math.cos(a)).toFixed(1)}" y1="${(c+(R-26)*Math.sin(a)).toFixed(1)}" x2="${(c+(R-26-l)*Math.cos(a)).toFixed(1)}" y2="${(c+(R-26-l)*Math.sin(a)).toFixed(1)}" stroke-width="${i%10===0?3:1.5}"/>`;}
  s+=`<circle cx="${c}" cy="${c}" r="330" stroke-width="3"/>`;
  s+=`<circle cx="${c}" cy="${c}" r="300" stroke-width="1.5" stroke-dasharray="4 10"/>`;
  // 육각형 + 육각성
  s+=`<polygon points="${poly(6,300,-90,c,c)}" stroke-width="3"/>`;
  s+=`<polygon points="${poly(3,300,-90,c,c)}" stroke-width="2"/><polygon points="${poly(3,300,90,c,c)}" stroke-width="2"/>`;
  s+=`<circle cx="${c}" cy="${c}" r="150" stroke-width="3"/>`;
  // 좌표축 (화살표 포함)
  s+=`<line x1="${c-330}" y1="${c}" x2="${c+330}" y2="${c}" stroke-width="2"/><line x1="${c}" y1="${c+330}" x2="${c}" y2="${c-330}" stroke-width="2"/>`;
  s+=`<path d="M${c+330} ${c} l-16 -8 l0 16 Z M${c} ${c-330} l-8 16 l16 0 Z" fill="#ffffff" stroke="none"/>`;
  // 축 눈금
  for(let k=-4;k<=4;k++){ if(!k) continue; const d=k*60; s+=`<line x1="${c+d}" y1="${c-8}" x2="${c+d}" y2="${c+8}" stroke-width="2"/><line x1="${c-8}" y1="${c+d}" x2="${c+8}" y2="${c+d}" stroke-width="2"/>`; }
  // 단위원 위 포물선 (y = x² 일부)
  let pd=''; for(let x=-120;x<=120;x+=6){ const y=x*x/120; pd+=(pd?' L':'M')+(c+x)+' '+(c+30-y).toFixed(1);} s+=`<path d="${pd}" stroke-width="2" opacity=".8"/>`;
  s+=`</g>`;
  // 룬 고리: 실제 수학 기호 12개
  const runes=['∑','π','√','∞','∫','Δ','φ','θ','λ','∂','≈','x'];
  runes.forEach((t,i)=>{const a=(i*30-90)*Math.PI/180; const x=c+392*Math.cos(a), y=c+392*Math.sin(a); s+=`<text x="${x.toFixed(1)}" y="${(y+18).toFixed(1)}" font-family="${SERIF}" font-size="54" fill="#ffffff" text-anchor="middle" transform="rotate(${i*30} ${x.toFixed(1)} ${y.toFixed(1)})">${t}</text>`;});
  // 육각형 꼭짓점 작은 원
  for(let i=0;i<6;i++){const a=(-90+60*i)*Math.PI/180; s+=`<circle cx="${(c+300*Math.cos(a)).toFixed(1)}" cy="${(c+300*Math.sin(a)).toFixed(1)}" r="14" fill="#0E0B16" stroke="#ffffff" stroke-width="3"/>`;}
  save('MagicCircle_Geometric', svg(1024,1024,'0 0 1024 1024', s));
})();

console.log(fs.readdirSync(OUT).join('\n'));
