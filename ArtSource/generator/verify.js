// 9-B 검증 시트: PNG 에셋을 Unity와 같은 순서로 겹쳐 실제 표시 크기에서 확인
const fs=require('fs'); const {P,SANS,SERIF}=require('./design.js');
const b64=f=>'data:image/png;base64,'+fs.readFileSync('png/'+f).toString('base64');
const BANNER={attack:'#A83242',defend:'#355F8C',buff:'#6E45A4',special:'#236F62'};
const TYPEKO={attack:'공격',defend:'방어',buff:'증폭',special:'특수'};
const TYPEFILE={attack:'Attack',defend:'Defend',buff:'Buff',special:'Special'};
const RAR={Common:['일반',P.common],Rare:['희귀',P.rare],Legendary:['전설',P.legendary]};
// 흰색 이미지에 색 입히기 = Unity Image.color(곱하기)와 같은 결과: 원본 위에 같은 모양으로 multiply
const tinted=(file,color,style)=>`<div style="position:relative;${style}"><img src="${b64(file)}" style="position:absolute;inset:0;width:100%;height:100%"><div style="position:absolute;inset:0;background:${color};mix-blend-mode:multiply;-webkit-mask:url(${b64(file)}) center/100% 100% no-repeat"></div></div>`;
const tintedMul=(file,color,style)=>`<div style="${style};position:absolute"><img src="${b64(file)}" style="width:100%;height:100%;position:absolute"><div style="position:absolute;inset:0;background:${color};mix-blend-mode:multiply;-webkit-mask:url(${b64(file)}) center/100% 100% no-repeat"></div></div>`;

// W = 표시 폭(190 또는 380). 좌표는 설계 380x570 기준 × k
function card(o,W,font){
  const k=W/380, px=v=>(v*k)+'px';
  const hasF=!!o.formula; const dY=hasF?452:372, dH=hasF?80:160;
  return `<div style="position:relative;width:${px(380)};height:${px(570)};opacity:${o.alpha||1}">
   <div style="position:absolute;left:${px(26)};top:${px(92)};width:${px(328)};height:${px(220)};background:radial-gradient(circle,#3a2a5a,#0E0B16);overflow:hidden">
     ${tinted('MagicCircles/MagicCircle_Geometric.png', hasF?P.gold:BANNER[o.type], `position:absolute;left:${px(40)};top:${px(-14)};width:${px(248)};height:${px(248)};opacity:.55`)}
     <div style="position:absolute;inset:0;display:flex;align-items:center;justify-content:center;font:900 ${px(70)} ${SANS};color:${P.gold};text-shadow:0 0 ${px(10)} ${P.gold}">${hasF?o.formula.replace(/[0-9]/g,''):''}</div>
     <div style="position:absolute;right:${px(8)};bottom:${px(4)};font:${px(13)} ${SANS};color:${P.muted}">그림 자리 (ChatGPT 9-B)</div>
   </div>
   <img src="${b64('Cards/Frames/CardFrame_'+o.rarity+'.png')}" style="position:absolute;inset:0;width:100%;height:100%">
   ${tintedMul('Cards/Frames/CardNameBanner.png', BANNER[o.type], `left:${px(92)};top:${px(26)};width:${px(270)};height:${px(50)}`)}
   <div style="position:absolute;left:${px(100)};top:${px(26)};width:${px(254)};height:${px(50)};display:flex;align-items:center;justify-content:center;font:700 ${px(29)} ${font};color:${P.text};white-space:nowrap">${o.name}${o.upgraded?`<span style="color:${P.gold}">+</span>`:''}</div>
   <div style="position:absolute;left:${px(14)};top:${px(14)};width:${px(76)};height:${px(76)};display:flex;align-items:center;justify-content:center;font:900 ${px(40)} ${SANS};color:${P.ink}">${o.cost}</div>
   ${tinted('Icons/CardType/CardType_'+TYPEFILE[o.type]+'.png', BANNER[o.type]==='#355F8C'?P.defend:(o.type==='buff'?P.buff:(o.type==='special'?P.special:P.attack)), `position:absolute;left:${px(28)};top:${px(320)};width:${px(30)};height:${px(30)}`)}
   <div style="position:absolute;left:${px(64)};top:${px(318)};font:500 ${px(23)} ${SANS};color:${P.text2}">${TYPEKO[o.type]} · ${o.target}</div>
   <div style="position:absolute;right:${px(26)};top:${px(320)};font:700 ${px(21)} ${SANS};color:${RAR[o.rarity][1]}">${RAR[o.rarity][0]}</div>
   ${hasF?`<div style="position:absolute;left:${px(26)};top:${px(366)};width:${px(328)};height:${px(78)};background:${P.ink};border-top:${px(o.upgraded?3:2)} solid ${P.gold};border-bottom:${px(o.upgraded?3:2)} solid ${P.gold};box-sizing:border-box;display:flex;align-items:center;justify-content:center;font:900 ${px(60)} ${SANS};color:${P.gold};text-shadow:0 0 ${px(8)} ${P.gold}">${o.formula}</div>`:''}
   <div style="position:absolute;left:${px(26)};top:${px(dY)};width:${px(328)};height:${px(dH)};background:${P.panel};border-radius:${px(6)};display:flex;align-items:center;justify-content:center;text-align:center;font:500 ${px(25)} ${SANS};color:${P.text}">${o.desc}</div>
   ${o.upgraded?`<div style="position:absolute;left:${px(17)};top:${px(17)};width:${px(346)};height:${px(536)};border:${px(3)} solid ${P.gold};border-radius:${px(12)};box-sizing:border-box;box-shadow:0 0 ${px(8)} ${P.gold}, inset 0 0 ${px(8)} ${P.gold}"></div>`:''}
  </div>`;
}
const C={
 mul:{name:'곱셈 증폭',cost:1,type:'buff',target:'자신',rarity:'Rare',formula:'×2',desc:'이번 턴 공격 피해 ×2'},
 mulUp:{name:'곱셈 증폭',cost:1,type:'buff',target:'자신',rarity:'Rare',formula:'×3',desc:'이번 턴 공격 피해 ×3',upgraded:true},
 add:{name:'덧셈 강화',cost:1,type:'buff',target:'자신',rarity:'Common',formula:'+2',desc:'이번 턴 공격 피해 +2'},
 strike:{name:'타격',cost:1,type:'attack',target:'단일',rarity:'Common',desc:'적 1명에게 피해 6'},
 guard:{name:'수비',cost:1,type:'defend',target:'자신',rarity:'Common',desc:'방어도 5'},
 reorder:{name:'재정렬',cost:1,type:'special',target:'자신',rarity:'Rare',desc:'카드 2장 뽑기'},
 legend:{name:'곱셈 증폭',cost:1,type:'buff',target:'자신',rarity:'Legendary',formula:'×2',desc:'이번 턴 공격 피해 ×2'}
};
const cap=t=>`<div style="color:${P.text2};font:15px ${SANS};text-align:center;margin-top:8px">${t}</div>`;
const INT=['Attack','Defend','SelfBuff','AllyBuff','AllyHeal'], INTKO=['공격 7','방어 5','자기 강화 +2','아군 강화 +2','아군 회복 6'];
const css=`body{margin:0;background:#05040a;color:${P.text};font-family:${SANS}} .s{background:${P.ink};padding:44px;width:1720px;box-sizing:border-box;margin-bottom:30px} h1{font:700 38px ${SERIF};margin:0 0 6px} h2{font:700 24px ${SERIF};color:${P.gold};margin:26px 0 12px} .sub{color:${P.text2};font-size:17px} .row{display:flex;gap:14px;align-items:flex-end} .chk{background:repeating-conic-gradient(#ccc 0 25%,#fff 0 50%) 0 0/16px 16px}`;
const raw=(f,w,h)=>`<img src="${b64(f)}" style="width:${w}px;height:${h||w}px">`;
const sheet1=`<div class="s" id="v1"><h1>Phase 9-B · 에셋 조립 검증 (실제 PNG를 Unity 레이어 순서로 겹침)</h1>
<div class="sub">순서: 그림 → 프레임(그림 창 투명) → 이름 띠(흰색 × 종류색) → 글자 · 공식 띠·설명 상자는 UI가 그림 · Buff 표시명 = "증폭"</div>
<h2>원본 2배 (380×570)</h2><div class="row" style="gap:30px">${card(C.mul,380,SERIF)}${card(C.mulUp,380,SERIF)}
<div style="display:flex;flex-direction:column;gap:16px"><div class="chk" style="padding:10px">${raw('Cards/Frames/CardFrame_Common.png',150,225)}${raw('Cards/Frames/CardFrame_Rare.png',150,225)}${raw('Cards/Frames/CardFrame_Legendary.png',150,225)}</div>${cap('프레임 3종 단독 (투명 배경 확인: 체크무늬 = 투명, 그림 창 뚫림)')}
<div class="chk" style="padding:10px;width:fit-content">${raw('Cards/Frames/CardNameBanner.png',364,68)}</div>${cap('이름 띠 원본 (흰색 기반)')}
<div class="row">${['#A83242','#355F8C','#6E45A4','#236F62'].map((c,i)=>`<div style="position:relative;width:182px;height:34px">${tintedMul('Cards/Frames/CardNameBanner.png',c,'left:0;top:0;width:182px;height:34px')}<div style="position:absolute;inset:0;display:flex;align-items:center;justify-content:center;font:700 16px ${SERIF}">${['공격','방어','증폭','특수'][i]}</div></div>`).join('')}</div>${cap('색 입힌 결과 (공격 / 방어 / 증폭 / 특수)')}</div></div>
<h2>실제 표시 크기 190px — 카드 이름 세리프(Noto Serif KR) 버전</h2><div class="row">
${[['mul','곱셈 증폭'],['mulUp','곱셈 증폭+'],['add','덧셈 강화'],['strike','타격'],['guard','수비'],['reorder','재정렬'],['legend','전설 프레임(가상)']].map(([k,t])=>`<div>${card(C[k],190,SERIF)}${cap(t)}</div>`).join('')}
<div>${card({...C.strike,alpha:.4},190,SERIF)}${cap('에너지 부족')}</div></div>
<h2>실제 표시 크기 190px — 카드 이름 고딕(Noto Sans KR Bold) 버전 (비교용)</h2><div class="row">
${[['mul','곱셈 증폭'],['mulUp','곱셈 증폭+'],['add','덧셈 강화'],['strike','타격'],['guard','수비'],['reorder','재정렬']].map(([k,t])=>`<div>${card(C[k],190,SANS)}${cap(t)}</div>`).join('')}</div>
</div>`;
const sheet2=`<div class="s" id="v2"><h1>Phase 9-B · 아이콘·마법진 축소 검증</h1><div class="sub">행동 예고 = 외곽 모양 5종이 모두 다름 (마름모 / 방패 / 오각형 / 육각형 / 원) · 종류 아이콘 = 흰색 실루엣에 종류색을 입혀 사용</div>
<h2>행동 예고 아이콘 — 128 / 48 / 32px (어두운 바탕 + 밝은 바탕)</h2>
<div class="row" style="gap:40px">${INT.map((k,i)=>`<div style="text-align:center">${raw('Icons/Intent/Intent_'+k+'.png',128)}<div class="row" style="justify-content:center;margin-top:8px">${raw('Icons/Intent/Intent_'+k+'.png',48)}${raw('Icons/Intent/Intent_'+k+'.png',32)}<span style="background:#ddd;padding:4px;border-radius:4px">${raw('Icons/Intent/Intent_'+k+'.png',32)}</span></div>${cap('<b style="color:'+P.text+'">'+k+'</b><br>'+INTKO[i])}</div>`).join('')}</div>
<h2>실제 사용 모습 (48px + 수치)</h2><div class="row" style="gap:36px">${INT.map((k,i)=>`<div style="display:flex;align-items:center;gap:6px">${raw('Icons/Intent/Intent_'+k+'.png',48)}<b style="font-size:28px">${['7','5','+2','+2','6'][i]}</b></div>`).join('')}</div>
<h2>카드 종류 아이콘 — 원본(흰색) / 색 입힘 128 · 30(카드 안 실제) · 16px</h2>
<div class="row" style="gap:40px">${['Attack','Defend','Buff','Special'].map((k,i)=>{const c=[P.attack,P.defend,P.buff,P.special][i];const f='Icons/CardType/CardType_'+k+'.png';return `<div style="text-align:center"><div class="row"><div class="chk">${raw(f,128)}</div>${tinted(f,c,'width:128px;height:128px')}</div><div class="row" style="justify-content:center;margin-top:8px">${tinted(f,c,'width:30px;height:30px')}${tinted(f,c,'width:16px;height:16px')}</div>${cap(['공격 · 검','방어 · 방패','증폭 (Buff) · 상승 룬','특수 · 순환'][i])}</div>`;}).join('')}</div>
<h2>기하학 마법진 1024 — 원본(흰색) / 금색 / 청록 / 배경용 8%</h2>
<div class="row" style="gap:24px"><div class="chk">${raw('MagicCircles/MagicCircle_Geometric.png',300)}</div>${tinted('MagicCircles/MagicCircle_Geometric.png',P.gold,'width:300px;height:300px')}${tinted('MagicCircles/MagicCircle_Geometric.png',P.cyan,'width:300px;height:300px')}<div style="width:300px;height:300px;background:radial-gradient(circle,#1c1430,#0E0B16);position:relative">${tinted('MagicCircles/MagicCircle_Geometric.png',P.gold,'position:absolute;inset:0;opacity:.08')}</div><div>${tinted('MagicCircles/MagicCircle_Geometric.png',P.cyan,'width:140px;height:140px')}${cap('에너지 구슬 뒤 140px')}</div></div>
</div>`;
fs.writeFileSync('verify.html',`<!DOCTYPE html><html lang="ko"><head><meta charset="utf-8"><style>${css}</style></head><body>${sheet1}${sheet2}</body></html>`);
