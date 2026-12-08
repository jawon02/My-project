// Phase 9-C 최종 샘플 합성 (검토용, 게임 코드 아님)
const fs=require('fs'); const {P,SANS,SERIF}=require('./design.js');
const b64=f=>fs.existsSync(f)?'data:image/png;base64,'+fs.readFileSync(f).toString('base64'):'';
const IMG={}; const img=f=>IMG[f]||(IMG[f]=b64(f));
let SLIME='art/Enemy_Slime_cleaned.png';
const BANNER={attack:'#A83242',defend:'#355F8C',buff:'#6E45A4',special:'#236F62'};
const TYPEC={attack:P.attack,defend:P.defend,buff:P.buff,special:P.special};
const TYPEKO={attack:'공격',defend:'방어',buff:'증폭',special:'특수'};
const TYPEFILE={attack:'Attack',defend:'Defend',buff:'Buff',special:'Special'};
const RAR={Common:['일반',P.common],Rare:['희귀',P.rare],Legendary:['전설',P.legendary]};
// Unity Image.color(곱하기)와 같은 색 입힘
const tinted=(file,color,style)=>`<div style="position:absolute;${style}"><img src="${img(file)}" style="position:absolute;inset:0;width:100%;height:100%"><div style="position:absolute;inset:0;background:${color};mix-blend-mode:multiply;-webkit-mask:url(${img(file)}) center/100% 100% no-repeat"></div></div>`;

// 카드: 설계 좌표 380x570, W = 표시 폭
function card(o,W,font){
  const k=W/380, px=v=>(v*k).toFixed(2)+'px';
  const hasF=!!o.formula; const dY=hasF?452:372, dH=hasF?80:160;
  const art = o.art ? `<img src="${img(o.art)}" style="position:absolute;left:${px(26)};top:${px(92)};width:${px(328)};height:${px(220)};object-fit:cover">`
                    : `<div style="position:absolute;left:${px(26)};top:${px(92)};width:${px(328)};height:${px(220)};background:radial-gradient(circle,#2a2040,#0E0B16)"></div>`;
  return `<div style="position:relative;width:${px(380)};height:${px(570)};flex:none">
   ${art}
   <img src="${img('png/Cards/Frames/CardFrame_'+o.rarity+'.png')}" style="position:absolute;inset:0;width:100%;height:100%">
   ${tinted('png/Cards/Frames/CardNameBanner.png', BANNER[o.type], `left:${px(92)};top:${px(26)};width:${px(270)};height:${px(50)}`)}
   <div style="position:absolute;left:${px(100)};top:${px(26)};width:${px(254)};height:${px(50)};display:flex;align-items:center;justify-content:center;font:700 ${px(29)} ${font};color:${P.text};white-space:nowrap">${o.name}${o.upgraded?`<span style="color:${P.gold}">+</span>`:''}</div>
   <div style="position:absolute;left:${px(14)};top:${px(14)};width:${px(76)};height:${px(76)};display:flex;align-items:center;justify-content:center;font:900 ${px(40)} ${SANS};color:${P.ink}">${o.cost}</div>
   ${tinted('png/Icons/CardType/CardType_'+TYPEFILE[o.type]+'.png', TYPEC[o.type], `left:${px(28)};top:${px(320)};width:${px(30)};height:${px(30)}`)}
   <div style="position:absolute;left:${px(64)};top:${px(318)};font:500 ${px(23)} ${SANS};color:${P.text2};white-space:nowrap">${TYPEKO[o.type]} · ${o.target}</div>
   <div style="position:absolute;right:${px(26)};top:${px(320)};font:700 ${px(21)} ${SANS};color:${RAR[o.rarity][1]}">${RAR[o.rarity][0]}</div>
   ${hasF?`<div style="position:absolute;left:${px(26)};top:${px(366)};width:${px(328)};height:${px(78)};background:${P.ink};border-top:${px(o.upgraded?3:2)} solid ${P.gold};border-bottom:${px(o.upgraded?3:2)} solid ${P.gold};box-sizing:border-box;display:flex;align-items:center;justify-content:center;font:900 ${px(60)} ${SANS};color:${P.gold};text-shadow:0 0 ${px(8)} ${P.gold}">${o.formula}</div>`:''}
   <div style="position:absolute;left:${px(26)};top:${px(dY)};width:${px(328)};height:${px(dH)};background:${P.panel};border-radius:${px(6)};display:flex;align-items:center;justify-content:center;text-align:center;font:500 ${px(25)} ${SANS};color:${P.text}">${o.desc}</div>
   ${o.upgraded?`<div style="position:absolute;left:${px(17)};top:${px(17)};width:${px(346)};height:${px(536)};border:${px(3)} solid ${P.gold};border-radius:${px(12)};box-sizing:border-box;box-shadow:0 0 ${px(8)} ${P.gold}, inset 0 0 ${px(8)} ${P.gold}"></div>`:''}
   ${o.key?`<div style="position:absolute;top:-22px;left:50%;transform:translateX(-50%);font:14px ${SANS};color:${P.text2};background:${P.ink};border:1px solid ${P.border};border-radius:8px;padding:0 8px">[${o.key}]</div>`:''}
   ${o.alpha?`<div style="position:absolute;inset:0;background:${P.ink};opacity:${1-o.alpha}"></div>`:''}
  </div>`;
}
const MUL={name:'곱셈 증폭',cost:1,type:'buff',target:'자신',rarity:'Rare',formula:'×2',desc:'이번 턴 공격 피해 ×2',art:'art/Card_MathMultiply.png'};
const MULUP={...MUL,formula:'×3',desc:'이번 턴 공격 피해 ×3',upgraded:true};
const STRIKE={name:'타격',cost:1,type:'attack',target:'단일',rarity:'Common',desc:'적 1명에게 피해 6'};
const GUARD={name:'수비',cost:1,type:'defend',target:'자신',rarity:'Common',desc:'방어도 5'};
const ADD={name:'덧셈 강화',cost:1,type:'buff',target:'자신',rarity:'Common',formula:'+2',desc:'이번 턴 공격 피해 +2'};

// 적 슬롯
const hpBar=(hp,max,w)=>`<div style="width:${w}px;height:24px;background:${P.ink};border:2px solid ${P.border};border-radius:6px;position:relative;overflow:hidden;box-sizing:border-box"><div style="width:${hp/max*100}%;height:100%;background:${P.hp}"></div><div style="position:absolute;inset:0;text-align:center;font:700 15px/20px ${SANS};color:${P.text}">${hp} / ${max}</div></div>`;
const intent=(k,v,s)=>`<div style="display:flex;align-items:center;gap:6px"><img src="${img('png/Icons/Intent/Intent_'+k+'.png')}" style="width:${s}px;height:${s}px"><b style="font:900 ${Math.round(s*0.6)}px ${SANS};color:${P.text};text-shadow:0 0 4px #000,0 0 2px #000">${v}</b></div>`;
function enemy(o){ // o: {hp,max,block,intentK,intentV,size,target}
  const w=o.size;
  return `<div style="display:flex;flex-direction:column;align-items:center;gap:8px;width:${Math.max(w,200)}px">
   ${intent(o.intentK,o.intentV,o.iconSize||48)}
   <div style="position:relative;border:3px solid ${o.target?P.gold:'transparent'};border-radius:16px;box-shadow:${o.target?'0 0 18px '+P.gold+'99':'none'};padding:4px"><img src="${img(SLIME)}" style="width:${w}px;height:${w}px;display:block"></div>
   ${hpBar(o.hp,o.max,Math.max(w*0.9,170))}
   <div style="display:flex;gap:12px;align-items:center;font:700 19px ${SANS};color:${P.text};text-shadow:0 0 6px #000">슬라임 ${o.block?`<span style="display:flex;align-items:center;gap:4px;color:${P.block}"><img src="${img('png/Icons/CardType/CardType_Defend.png')}" style="width:20px;height:20px;filter:brightness(.9)">${o.block}</span>`:''}${o.target?`<span style="color:${P.gold};font-size:15px">◀ 대상</span>`:''}</div>
  </div>`;
}

const css=`body{margin:0;background:#05040a;color:${P.text};font-family:${SANS}} .s{background:${P.ink};padding:44px;width:1720px;box-sizing:border-box;margin-bottom:30px} h1{font:700 36px ${SERIF};margin:0 0 6px} h2{font:700 23px ${SERIF};color:${P.gold};margin:26px 0 12px} .sub{color:${P.text2};font-size:17px;line-height:1.5} .row{display:flex;gap:16px;align-items:flex-end} .cap{color:${P.text2};font:15px ${SANS};text-align:center;margin-top:8px;line-height:1.4} .box{background:${P.surface};border:1px solid ${P.border};border-radius:10px;padding:16px;font-size:16px;line-height:1.7} .chk{background:repeating-conic-gradient(#bbb 0 25%,#fff 0 50%) 0 0/16px 16px}`;
const cap=t=>`<div class="cap">${t}</div>`;

// A. 완성 카드
const sheetA=`<div class="s" id="A"><h1>9-C · A. 완성 카드 — 곱셈 증폭</h1><div class="sub">ChatGPT 그림 + Claude 프레임(희귀)·이름 띠(증폭 #6E45A4) + UI 글자 · 강화 = 이름 + · ×3 · 안쪽 금빛 UI 테두리(#D4A84B)</div>
<h2>원본 (380×570 설계 = 에셋 512×768 비율)</h2><div class="row" style="gap:30px">${card(MUL,380,SERIF)}${card(MULUP,380,SERIF)}
<div class="box" style="width:740px">
<b style="color:${P.gold}">조립 순서 (Phase 10 레이어 그대로)</b><br>① 카드 그림 Card_MathMultiply (656×440 → 그림 창 328×220, 비율 동일 3:2, 잘림 없음)<br>② CardFrame_Rare (그림 창 투명) ③ CardNameBanner × 증폭색 ④ 이름·비용 글자 ⑤ 증폭 아이콘·"증폭 · 자신" ⑥ 공식 띠 ⑦ 설명 ⑧ 희귀 글자·마름모 보석<br><br>
<b style="color:${P.gold}">확인 결과</b><br>· 그림 중심의 × 가 프레임에 가려지지 않음 (그림 창이 그림 전체를 보여 줌)<br>· 그림의 금색 × 와 공식 띠 ×2 가 같은 금색 계열 → "곱셈 = 금빛" 의미 일치<br>· 그림이 밝고 채도가 높아 카드 안에서 공식 띠보다 먼저 눈에 들어옴 → 아래 "검토 결과" 참고</div></div>
<h2>실제 게임 표시 크기 190×285 (1:1)</h2><div class="row">
<div>${card(MUL,190,SERIF)}${cap('곱셈 증폭 · 세리프')}</div><div>${card(MULUP,190,SERIF)}${cap('곱셈 증폭+ · 세리프')}</div>
<div>${card(MUL,190,SANS)}${cap('곱셈 증폭 · 고딕')}</div><div>${card(MULUP,190,SANS)}${cap('곱셈 증폭+ · 고딕')}</div>
<div>${card(ADD,190,SERIF)}${cap('덧셈 강화 (그림 없음)')}</div><div>${card(STRIKE,190,SERIF)}${cap('타격 (그림 없음)')}</div><div>${card(GUARD,190,SERIF)}${cap('수비 (그림 없음)')}</div></div></div>`;

// D1. 폰트 비교 확대
const zoom=(file,label)=>`<div><div style="width:570px;height:270px;overflow:hidden;border:1px solid ${P.border}"><img src="${img(file)}" style="width:570px;height:855px;image-rendering:pixelated;display:block"></div>${cap(label+' · 190px로 그린 PNG를 그대로 3배 확대 (실제 픽셀)')}</div>`;
const sheetD=`<div class="s" id="D"><h1>9-C · D1. 카드 이름 폰트 비교 (최종 확정 아님)</h1><div class="sub">같은 카드를 190×285 실제 크기로 그린 PNG를 최근접 보간으로 3배 확대 — 실제 화면 픽셀 그대로의 획 선명도 확인용</div>
<div class="row" style="gap:40px;align-items:flex-start">
<div>${card(MULUP,190,SERIF)}${cap('Noto Serif KR')}</div><div>${card(MULUP,190,SANS)}${cap('Noto Sans KR Bold')}</div>
</div><div class="row" style="gap:30px;margin-top:20px;align-items:flex-start">${zoom('out/card_multiplyUp_190.png','세리프')}${zoom('out/card_multiplyUp_190_sans.png','고딕')}</div>
<h2>비교 결과</h2><table style="border-collapse:collapse;font-size:16px">
<tr>${['항목','Noto Serif KR','Noto Sans KR Bold'].map(t=>`<th style="border:1px solid ${P.border};padding:8px 12px;color:${P.gold};background:${P.surface};text-align:left">${t}</th>`).join('')}</tr>
${[['카드 이름 가독성 (15px)','읽힘. 받침·세로획이 가늘어 "곱셈" 같은 복잡한 글자가 약간 흐림','가장 또렷함. 획이 굵어 어두운 띠 위에서 대비가 큼'],
['작은 글자 획 선명도','세리프 끝장식이 1px 미만으로 뭉개짐 (확대 이미지)','획 끝이 깔끔. 뭉개짐 없음'],
['다크 판타지 분위기','강함. 마법서·고서 느낌','중립. 깔끔한 UI 느낌'],
['카드 프레임과의 조화','금속 테두리·룬 장식과 잘 맞음','무난. 프레임 장식에 비해 현대적']].map(r=>`<tr>${r.map(t=>`<td style="border:1px solid ${P.border};padding:8px 12px">${t}</td>`).join('')}</tr>`).join('')}
</table><div class="box" style="margin-top:14px">참고 의견 (결정 아님): 카드 이름은 손패에서 가장 자주 읽는 글자 중 하나라 가독성 차이가 체감됨. 절충안 = <b>카드 이름은 고딕, 제목·패널 제목(전투 2/3, 휴식, 보상 화면 제목)은 세리프</b>로 분위기 담당. 또는 세리프 유지 + 이름 글자 크기 15 → 16px.</div></div>`;

// B. 적 슬롯
const sheetB=`<div class="s" id="B"><h1>9-C · B. 적 슬롯 — 슬라임 (이름 유지)</h1><div class="sub">ChatGPT 슬라임(512×512 투명) + 행동 예고 아이콘 + HP 막대 + 방어도</div>
<div class="row" style="gap:50px;align-items:flex-end">
${enemy({hp:28,max:40,intentK:'Attack',intentV:'7',size:230,target:true})}
${enemy({hp:40,max:40,block:5,intentK:'Defend',intentV:'5',size:230})}
${enemy({hp:12,max:40,intentK:'SelfBuff',intentV:'+2',size:150,iconSize:40})}
${enemy({hp:40,max:40,intentK:'Attack',intentV:'10',size:110,iconSize:32})}
</div>${cap('230px (전투 화면 크기, 대상 선택 / 방어도) · 150px · 110px (축소 한계)')}
<h2>투명 배경 확인 — 같은 이미지를 4가지 바탕 위에</h2><div class="row" style="gap:20px">
${['#0E0B16','#5b5470','#ffffff','chk'].map(b=>`<div class="${b==='chk'?'chk':''}" style="${b!=='chk'?'background:'+b:''};padding:10px"><img src="${img(SLIME)}" style="width:220px;height:220px;display:block"></div>`).join('')}
<div style="position:relative;width:260px;height:260px;overflow:hidden;border:1px solid ${P.border}"><img src="${img(SLIME)}" style="width:1024px;height:1024px;position:absolute;left:-40px;top:-560px;image-rendering:pixelated;background:#ffffff"></div></div>
${cap('어두운 바탕 / 중간 / 흰 바탕 / 체크무늬 / 왼쪽 아래 가장자리 2배 확대(흰 바탕)')}</div>`;

// C. 전투 화면
const R=(ax0,ay0,ax1,ay1)=>`left:${ax0*1920}px;top:${(1-ay1)*1080}px;width:${(ax1-ax0)*1920}px;height:${(ay1-ay0)*1080}px`;
const panel=`position:absolute;background:${P.surface}e6;border:2px solid ${P.border};border-radius:12px;box-sizing:border-box`;
function battle(dim,bg='art/Background_Battle01.png'){
 const hand=[{...MUL,key:'1'},{...STRIKE,key:'2'},{...STRIKE,key:'3'},{...GUARD,key:'4'},{...ADD,key:'5'}];
 return `<div style="width:1920px;height:1080px;position:relative;overflow:hidden;font-family:${SANS};color:${P.text}">
 <img src="${img(bg)}" style="position:absolute;inset:0;width:1920px;height:1080px">
 ${dim?`<div style="position:absolute;inset:0;background:radial-gradient(ellipse 70% 65% at 55% 62%, rgba(14,11,22,.72), rgba(14,11,22,.35))"></div>`:''}
 <div style="${panel};${R(0.01,0.83,0.99,0.99)};background:${P.ink}d9;padding:14px 22px;display:flex;gap:30px">
  <div style="min-width:230px;border-right:1px solid ${P.border};padding-right:20px"><div style="font:700 30px ${SERIF};color:${P.gold}">전투 2 / 3</div><div style="font-size:20px;color:${P.text2};margin-top:6px">턴 3 · 플레이어 턴</div></div>
  <div style="font-size:19px;line-height:1.55;color:${P.text2}">덧셈 강화 사용 → 이번 턴 공격 피해 +2<br>곱셈 증폭 사용 → 이번 턴 공격 피해 ×2<br><span style="color:${P.text}">타격 → 슬라임에게 피해 <b>16</b></span></div></div>
 <div style="${panel};${R(0.01,0.41,0.22,0.81)};padding:22px">
  <div style="font:700 30px ${SERIF}">플레이어</div><div style="margin-top:18px;font-size:17px;color:${P.text2}">HP</div>${hpBar(49,70,360)}
  <div style="margin-top:16px;font:700 22px ${SANS};color:${P.block}">방어도 0</div>
  <div style="margin-top:18px;font-size:17px;color:${P.text2}">상태 효과</div>
  <div style="margin-top:6px;display:flex;gap:8px;flex-wrap:wrap"><span style="padding:2px 10px;border-radius:12px;font:700 15px ${SANS};background:${P.gold};color:${P.ink}">× 2 (이번 턴)</span><span style="padding:2px 10px;border-radius:12px;font:700 15px ${SANS};background:${P.buff}">+2 (이번 턴)</span></div></div>
 <div style="position:absolute;${R(0.24,0.41,0.99,0.81)};display:flex;justify-content:center;gap:150px;align-items:flex-end;padding-bottom:14px;box-sizing:border-box">
  ${enemy({hp:24,max:40,intentK:'Attack',intentV:'7',size:220,target:true})}${enemy({hp:40,max:40,block:5,intentK:'Defend',intentV:'5',size:220})}</div>
 <div style="position:absolute;${R(0.13,0.02,0.87,0.39)}">
  <div style="margin:4px auto 0;width:760px;height:44px;background:${P.ink}eb;border-top:2px solid ${P.gold};border-bottom:2px solid ${P.gold};display:flex;align-items:center;justify-content:center;gap:16px;font-size:24px">
   <span style="color:${P.text2};font-size:18px">마지막 계산</span><b style="color:${P.gold};letter-spacing:1px">(6 + 2) × 2 = 16</b></div>
  <div style="display:flex;justify-content:center;gap:12px;margin-top:24px">${hand.map(c=>card(c,190,SANS)).join('')}</div></div>
 <div style="${panel};${R(0.01,0.02,0.12,0.39)};padding:20px;font-size:19px;line-height:2.1"><div style="font:700 22px ${SERIF};color:${P.gold}">마법서</div>덱 <b>11</b>장<br>뽑을 더미 <b>4</b><br>버린 더미 <b>2</b></div>
 <div style="${panel};${R(0.88,0.02,0.99,0.39)};display:flex;flex-direction:column;align-items:center;justify-content:space-around;padding:18px">
  <div style="position:relative;width:140px;height:140px">${tinted('png/MagicCircles/MagicCircle_Geometric.png',P.cyan,'inset:0;opacity:.7')}<div style="position:absolute;left:26px;top:26px;width:88px;height:88px;border-radius:50%;background:radial-gradient(circle at 40% 35%,#d9fbff,${P.cyan} 45%,#174a54);display:flex;align-items:center;justify-content:center;font:900 34px ${SANS};color:${P.ink}">1/3</div></div>
  <div style="font-size:16px;color:${P.text2}">에너지</div>
  <div style="width:170px;height:62px;border-radius:10px;background:${P.panel};border:2px solid ${P.gold};display:flex;align-items:center;justify-content:center;font:700 24px ${SERIF}">턴 종료 <span style="font:14px ${SANS};color:${P.text2};margin-left:6px">Space</span></div></div>
</div>`;}

const F1=`<div class="s" id="F1"><h1>9-C 최종 · 완성 카드 (카드 이름 = Noto Sans KR Bold)</h1><div class="sub">최종 폰트 규칙 적용: 카드 이름·공식·숫자 = Noto Sans KR Bold / 설명 = Noto Sans KR / 화면·패널 제목 = Noto Serif KR · 강화 = UI 테두리 #D4A84B</div>
<h2>원본 380×570</h2><div class="row" style="gap:30px">${card(MUL,380,SANS)}${card(MULUP,380,SANS)}</div>
<h2>게임 표시 190×285 (1:1)</h2><div class="row">${[[MUL,'곱셈 증폭'],[MULUP,'곱셈 증폭+'],[ADD,'덧셈 강화'],[STRIKE,'타격'],[GUARD,'수비'],[{...STRIKE,alpha:.4},'에너지 부족']].map(([c,t])=>`<div>${card(c,190,SANS)}${cap(t)}</div>`).join('')}</div></div>`;
const z=(f,x,y,w,h,s,bg)=>`<div style="width:${w*s}px;height:${h*s}px;overflow:hidden;background:${bg};border:1px solid ${P.border};position:relative"><img src="${img(f)}" style="position:absolute;left:${-x*s}px;top:${-y*s}px;width:${512*s}px;height:${512*s}px;image-rendering:pixelated"></div>`;
const F2=`<div class="s" id="F2"><h1>9-C 최종 · 슬라임 수정 전후 (P3)</h1><div class="sub">OpenCV inpaint로 몸 안의 의미 없는 글자(L, γ, T, ε, o 등 7곳)만 지움 · x 핵·청록 눈·반투명 몸체·실루엣·투명 배경 유지 · 새 숫자·기호 삽입 없음</div>
<div class="row" style="gap:30px;align-items:flex-start">
<div>${z('art/Enemy_Slime.png',70,170,380,220,2,'#0E0B16')}${cap('수정 전 (2배)')}</div><div>${z('art/Enemy_Slime_cleaned.png',70,170,380,220,2,'#0E0B16')}${cap('수정 후 (2배)')}</div></div>
<h2>수정 후 투명 배경 확인 + 가장자리 확대</h2><div class="row" style="gap:18px">
${['#0E0B16','#5b5470','#ffffff','chk'].map(b=>`<div class="${b==='chk'?'chk':''}" style="${b!=='chk'?'background:'+b:''};padding:8px"><img src="${img('art/Enemy_Slime_cleaned.png')}" style="width:200px;height:200px;display:block"></div>`).join('')}
<div>${z('art/Enemy_Slime_cleaned.png',20,300,110,110,2.4,'#ffffff')}${cap('왼쪽 아래 가장자리 2.4배 (흰 바탕)')}</div></div>
<h2>표시 크기</h2><div class="row" style="gap:40px">${enemy({hp:28,max:40,intentK:'Attack',intentV:'7',size:230,target:true})}${enemy({hp:40,max:40,block:5,intentK:'Defend',intentV:'5',size:150,iconSize:40})}${enemy({hp:12,max:40,intentK:'SelfBuff',intentV:'+2',size:110,iconSize:32})}</div></div>`;
const corner=(f,x,y,label)=>`<div><div style="width:240px;height:160px;overflow:hidden;position:relative;border:1px solid ${P.border}"><img src="${img(f)}" style="position:absolute;left:${-x*4}px;top:${-y*4}px;width:${1920*4}px;height:${1080*4}px;image-rendering:pixelated"></div>${cap(label)}</div>`;
const F3=`<div class="s" id="F3"><h1>9-C 최종 · 배경 수정 전후 (P1 보정 / P2 비교안)</h1><div class="sub">P1: 가장자리 4px 잘라 1920×1080으로 다시 맞춤 (가로 0.4%·세로 0.7% 확대, 눈에 띄지 않는 수준) · P2는 ChatGPT 재생성 대기 — 아래 "중앙 어둡게 비교안"은 재생성 기준을 보여 주는 참고용 후보정</div>
<div class="row" style="gap:16px;align-items:flex-start">${[['art/Background_Battle01.png','원본'],['art/Background_Battle01_edgefix.png','P1 보정본 (edgefix)'],['art/Background_Battle01_centerdark_candidate.png','P2 참고 비교안 (중앙 어둡게 후보정, 최종 아님)']].map(([f,t])=>`<div><img src="${img(f)}" style="width:540px;height:304px;display:block;border:1px solid ${P.border}">${cap(t)}</div>`).join('')}</div>
<h2>왼쪽 아래 모서리 4배 확대 — 밝은 선 제거 확인</h2><div class="row" style="gap:20px">${corner('art/Background_Battle01.png',0,1040,'원본: 아래·왼쪽 밝은 선')}${corner('art/Background_Battle01_edgefix.png',0,1040,'보정본: 선 없음')}${corner('art/Background_Battle01.png',1860,0,'원본 오른쪽 위')}${corner('art/Background_Battle01_edgefix.png',1860,0,'보정본 오른쪽 위')}</div>
<h2>밝기 측정 (0~255 평균)</h2><table style="border-collapse:collapse;font-size:16px">${[['','전체','중앙(손패·적)','적 영역'],['원본','49.3','49.9','63.0'],['P1 보정본','48.8','49.9','63.1'],['P2 참고 비교안','39.7','33.7','42.6']].map((r,i)=>`<tr>${r.map(t=>`<${i?'td':'th'} style="border:1px solid ${P.border};padding:8px 14px;${i?'':'color:'+P.gold+';background:'+P.surface}">${t}</${i?'td':'th'}>`).join('')}</tr>`).join('')}</table></div>`;
fs.writeFileSync('c9final.html',`<!DOCTYPE html><html lang="ko"><head><meta charset="utf-8"><style>${css}</style></head><body>${F1}${F2}${F3}</body></html>`);
fs.writeFileSync('battle_final.html',`<!DOCTYPE html><html><head><meta charset="utf-8"><style>${css}body{background:#000}</style></head><body>${battle(false,'art/Background_Battle01_edgefix.png')}</body></html>`);
fs.writeFileSync('battle_candidate.html',`<!DOCTYPE html><html><head><meta charset="utf-8"><style>${css}body{background:#000}</style></head><body>${battle(false,'art/Background_Battle01_centerdark_candidate.png')}</body></html>`);
for(const [n,o,w] of [['final_card_380',MUL,380],['final_cardUp_380',MULUP,380],['final_card_190',MUL,190],['final_cardUp_190',MULUP,190]])
  fs.writeFileSync(n+'.html',`<!DOCTYPE html><html><head><meta charset="utf-8"><style>body{margin:0;background:transparent}</style></head><body><div id="c" style="display:inline-block">${card(o,w,SANS)}</div></body></html>`);
fs.writeFileSync('c9.html',`<!DOCTYPE html><html lang="ko"><head><meta charset="utf-8"><style>${css}</style></head><body>${sheetA}${sheetD}${sheetB}</body></html>`);
fs.writeFileSync('battle_raw.html',`<!DOCTYPE html><html><head><meta charset="utf-8"><style>${css}body{background:#000}</style></head><body>${battle(false)}</body></html>`);
fs.writeFileSync('battle_dim.html',`<!DOCTYPE html><html><head><meta charset="utf-8"><style>${css}body{background:#000}</style></head><body>${battle(true)}</body></html>`);
// 카드 단독 (원본·190px 각각)
for(const [n,o,w,f] of [['card_multiply_380',MUL,380,SERIF],['card_multiplyUp_380',MULUP,380,SERIF],['card_multiply_190',MUL,190,SERIF],['card_multiplyUp_190',MULUP,190,SERIF],['card_multiplyUp_190_sans',MULUP,190,SANS]])
  fs.writeFileSync(n+'.html',`<!DOCTYPE html><html><head><meta charset="utf-8"><style>body{margin:0;background:transparent}</style></head><body><div id="c" style="display:inline-block">${card(o,w,f)}</div></body></html>`);
