// 시안 HTML 생성: node build.js > sheets.html
const D = require('./design.js');
const {P, card, slime, intentIcon, INTENTS, magicCircle, SANS, SERIF, COMMON_DEFS} = D;

// WCAG 대비율
function lum(hex){const c=[1,3,5].map(i=>parseInt(hex.substr(i,2),16)/255).map(v=>v<=0.03928?v/12.92:Math.pow((v+0.055)/1.055,2.4));return 0.2126*c[0]+0.7152*c[1]+0.0722*c[2];}
function contrast(a,b){const l1=lum(a),l2=lum(b);return ((Math.max(l1,l2)+0.05)/(Math.min(l1,l2)+0.05)).toFixed(1);}

const multiply = {name:'곱셈 증폭', cost:1, type:'buff', target:'자신', rarity:'rare', formula:'×2', desc:['이번 턴 공격 피해 ×2']};
const multiplyUp = {...multiply, upgraded:true, formula:'×3', desc:['이번 턴 공격 피해 ×3']};
const strike = {name:'타격', cost:1, type:'attack', target:'단일', rarity:'common', desc:['적 1명에게 피해 6']};
const guard  = {name:'수비', cost:1, type:'defend', target:'자신', rarity:'common', desc:['방어도 5']};
const add    = {name:'덧셈 강화', cost:1, type:'buff', target:'자신', rarity:'common', formula:'+2', desc:['이번 턴 공격 피해 +2']};
const reorder= {name:'재정렬', cost:1, type:'special', target:'자신', rarity:'rare', desc:['카드 2장 뽑기']};
const legendDemo = {...multiply, rarity:'legendary', name:'곱셈 증폭', artLabel:'전설 프레임 예시(가상)'};

const css = `
body{margin:0;background:#05040a;font-family:${SANS};color:${P.text}}
.sheet{background:${P.ink};padding:48px;margin:0 0 40px 0;box-sizing:border-box}
h1{font-family:${SERIF};font-weight:700;font-size:40px;margin:0 0 6px;color:${P.text}}
h2{font-family:${SERIF};font-weight:700;font-size:26px;margin:28px 0 14px;color:${P.gold}}
.sub{color:${P.text2};font-size:18px;margin-bottom:20px}
.row{display:flex;gap:28px;align-items:flex-start;flex-wrap:wrap}
.sw{width:250px;background:${P.surface};border:1px solid ${P.border};border-radius:10px;overflow:hidden}
.sw .c{height:78px;display:flex;align-items:flex-end;justify-content:flex-end;padding:6px 10px;box-sizing:border-box;font-weight:700;font-size:15px}
.sw .t{padding:10px 12px;font-size:14px;line-height:1.5;color:${P.text2}}
.sw .t b{color:${P.text};font-size:16px}
.no{color:#d98a93}
.cap{color:${P.text2};font-size:16px;text-align:center;margin-top:10px;line-height:1.4}
.box{background:${P.surface};border:1px solid ${P.border};border-radius:10px;padding:18px}
.tag{display:inline-block;padding:2px 10px;border-radius:12px;font-size:14px;font-weight:700}
table{border-collapse:collapse;font-size:16px}
td,th{border:1px solid ${P.border};padding:8px 12px;text-align:left}
th{color:${P.gold};font-weight:700;background:${P.surface}}
`;

function swatch(name, hex, use, no, fg){
  const c1 = contrast(P.text, hex), c2 = contrast(hex, P.ink);
  return `<div class="sw"><div class="c" style="background:${hex};color:${fg||P.text}">${hex}</div><div class="t"><b>${name}</b><br>${use}<br><span class="no">✕ ${no}</span><br><span style="color:${P.muted}">잉크 바탕 대비 ${c2}:1</span></div></div>`;
}

// ---------- 1. 팔레트 시트 ----------
const palette = `<div class="sheet" id="palette" style="width:1720px">
<h1>Phase 9-A · 색상 팔레트</h1><div class="sub">다크 판타지 + 수학 마법 · "어둠은 배경, 빛은 수학" · 대비율은 WCAG 기준 (본문 4.5:1 이상 권장)</div>
<h2>바탕 · 패널</h2><div class="row">
${swatch('잉크 (가장 깊은 바탕)', P.ink,'화면 바탕, 공식 띠 바탕','글자색으로 사용')}
${swatch('면 (카드·창 바탕)', P.surface,'카드 몸체, 큰 창 바탕','배경 그림 위 직접 사용(대비 부족)')}
${swatch('패널', P.panel,'설명 상자, 상태창, 버튼 바탕','정보 강조용')}
${swatch('테두리', P.border,'구분선, 비활성 테두리','글자색으로 사용')}
</div>
<h2>글자</h2><div class="row">
${swatch('양피지 (기본 글자)', P.text,'본문, 이름, 수치','밝은 바탕 위 사용', P.ink)}
${swatch('보조 글자', P.text2,'종류 줄, 부가 설명','핵심 수치 표시', P.ink)}
${swatch('흐린 글자', P.muted,'비활성, 메모','읽어야 하는 정보 (대비 '+contrast(P.muted,P.ink)+':1)')}
</div>
<h2>마법 강조 (화면에서 가장 밝은 색 — 정보에만)</h2><div class="row">
${swatch('비전 금색', P.gold,'수학 공식, 룬, 강화 "+", 선택 대상','넓은 면 칠하기, 일반 글자', P.ink)}
${swatch('비전 청록', P.cyan,'에너지·비용 구슬, 마나, 적 눈빛','HP·피해 표시', P.ink)}
</div>
<h2>상태</h2><div class="row">
${swatch('HP 적색', P.hp,'HP 막대, 받은 피해, 공격 예고','버튼 기본색')}
${swatch('방어도 강철 청색', P.block,'방어도, 방어 예고','카드 등급 표시(희귀 청색과 혼동)')}
${swatch('회복 녹색 (추가 제안)', P.heal,'아군 회복 예고, 회복 수치','강화 카드 배경(현재 게임의 초록 강화색은 폐지)')}
</div>
<h2>카드 종류 (이름 띠 색 + 종류 아이콘 함께)</h2><div class="row">
${swatch('공격 진홍', P.attack,'공격 카드 이름 띠·아이콘','HP 표시와 함께 같은 줄에')}
${swatch('방어 강청', P.defend,'방어 카드 이름 띠·아이콘','희귀 등급 표시')}
${swatch('강화 보라', P.buff,'강화(버프) 카드 이름 띠·아이콘','"강화된 카드" 표시 (그건 금색 +)')}
${swatch('특수 청록', P.special,'특수 카드 이름 띠·아이콘','회복 표시')}
</div>
<h2>카드 등급 (테두리 금속 + 보석 모양 + 등급 글자 함께)</h2><div class="row">
${swatch('일반 은회색 · 원 보석', P.common,'일반 테두리·보석','단독으로 등급 구분', P.ink)}
${swatch('희귀 비전 청색 · 마름모 보석', P.rare,'희귀 테두리·보석','방어 카드 띠와 같은 위치', P.ink)}
${swatch('전설 금색 · 별 보석 + 빛', P.legendary,'전설 테두리·보석·바깥 빛','공식 글자 옆에 붙여 쓰기', P.ink)}
</div>
<h2>색약 대비 원칙</h2>
<div class="box" style="font-size:17px;line-height:1.7">종류 = <b>이름 띠 색 + 종류 아이콘 + "공격 · 단일" 글자</b> · 등급 = <b>테두리 금속감 + 보석 모양(원/마름모/별) + "희귀" 글자</b> · 강화 = <b>금색 "+" + 안쪽 빛 테두리</b>. 어느 정보도 색 하나로만 전달하지 않는다.</div>
</div>`;

// ---------- 2. 카드 시트 ----------
const cardSheet = `<div class="sheet" id="cards" style="width:1720px">
<h1>Phase 9-A · 카드 디자인 시안 — 곱셈 증폭</h1><div class="sub">원본 크기 380×570 (게임 표시 190×285의 2배) · 프레임 = 등급, 이름 띠 = 종류, 공식 띠 = 수학 카드 정체성</div>
<div class="row" style="gap:40px">
<div>${card(multiply)}<div class="cap">기본 · 희귀 · ×2</div></div>
<div>${card(multiplyUp)}<div class="cap">강화됨 · 금색 + · 안쪽 빛 · ×3</div></div>
<div class="box" style="width:740px;font-size:17px;line-height:1.75">
<b style="color:${P.gold};font-size:20px">카드 구성 (위 → 아래)</b><br>
① <b>비용 구슬</b> 왼쪽 위 · 청록 구슬 + 등급 금속 고리 · 어두운 굵은 숫자<br>
② <b>이름 띠</b> 카드 종류색 · 세리프(Noto Serif KR 후보) · 강화 시 금색 "+"<br>
③ <b>그림 영역</b> 328×220 (카드 높이 약 39%) · 9-B에서 ChatGPT 그림으로 교체 · 지금은 마법진 자리표시<br>
④ <b>종류·대상 줄</b> 종류 아이콘 + "강화 · 자신" · 오른쪽 끝 등급 글자 "희귀"<br>
⑤ <b>수학 공식 띠</b> 수학 카드만 · 금색 굵은 글자 + 빛 · 카드에서 가장 밝은 요소<br>
⑥ <b>설명</b> 로직이 만든 자동 설명 그대로 (CardDescription)<br>
⑦ <b>등급 보석</b> 아래 가운데 · 일반 원 / 희귀 마름모 / 전설 별<br>
⑧ <b>강화 표시</b> 이름 "+" · 안쪽 금색 빛 테두리 · 공식 띠 선이 두꺼워짐 (현재 초록 배경 방식 대체)<br>
<span style="color:${P.text2}">숫자키 번호 [1]은 카드 바깥 위쪽 작은 표식(손패에서만) · 에너지 부족 시 투명도 0.4 (현재 규칙 유지)</span>
</div></div>
<h2>실제 표시 크기 190px (가독성 확인용, 1:1)</h2>
<div class="row" style="gap:10px;align-items:flex-end;flex-wrap:nowrap">
<div>${card({...multiply,w:190})}<div class="cap">곱셈 증폭</div></div>
<div>${card({...multiplyUp,w:190})}<div class="cap">곱셈 증폭+</div></div>
<div>${card({...add,w:190})}<div class="cap">덧셈 강화 · 일반</div></div>
<div>${card({...strike,w:190})}<div class="cap">타격 · 공식 없음</div></div>
<div>${card({...guard,w:190})}<div class="cap">수비</div></div>
<div>${card({...reorder,w:190})}<div class="cap">재정렬 · 특수 희귀</div></div>
<div>${card({...legendDemo,w:190})}<div class="cap">전설 프레임 예시<br>(가상, 전설 카드 없음)</div></div>
<div>${card({...strike,w:190,alpha:0.4})}<div class="cap">에너지 부족 (0.4)</div></div>
</div>
<h2>190px에서의 실제 글자 크기</h2>
<table><tr><th>요소</th><th>원본</th><th>190px 표시</th><th>판정</th></tr>
<tr><td>수학 공식 ×2</td><td>60px</td><td>30px</td><td style="color:${P.heal}">매우 잘 보임 (가장 눈에 띔)</td></tr>
<tr><td>비용 숫자</td><td>40px</td><td>20px</td><td style="color:${P.heal}">잘 보임</td></tr>
<tr><td>카드 이름 (세리프)</td><td>30px</td><td>15px</td><td style="color:${P.heal}">읽힘 · 5글자 이름까지 띠 안에 들어감</td></tr>
<tr><td>설명</td><td>25px</td><td>12.5px</td><td style="color:${P.gold}">읽힘 · 이 크기가 하한 (더 줄이지 않음)</td></tr>
<tr><td>종류·대상 / 등급 글자</td><td>23 / 21px</td><td>11.5 / 10.5px</td><td style="color:${P.gold}">보조 정보로 허용 · 아이콘·띠 색이 먼저 읽힘</td></tr>
</table>
</div>`;

// ---------- 3. 슬라임 + 아이콘 시트 ----------
const hpBar = (hp,max,w)=>`<div style="width:${w}px;height:22px;background:${P.ink};border:2px solid ${P.border};border-radius:6px;position:relative;overflow:hidden"><div style="width:${hp/max*100}%;height:100%;background:${P.hp}"></div><div style="position:absolute;inset:0;text-align:center;font-size:15px;font-weight:700;line-height:20px">${hp} / ${max}</div></div>`;
const intentBadge = (i,w,val)=>`<div style="display:flex;align-items:center;gap:6px">${intentIcon(INTENTS[i],w)}<span style="font-weight:900;font-size:${w*0.6}px;color:${P.text}">${val}</span></div>`;
const enemySheet = `<div class="sheet" id="enemy" style="width:1720px">
<h1>Phase 9-A · 적 디자인 방향 — 슬라임 (이름 유지)</h1><div class="sub">수식에서 태어난 마법 생명체 · 어두운 반투명 점액 + 빛나는 미지수 x 핵 + 몸 안을 떠도는 숫자 조각 · 단순한 돔 실루엣</div>
<div class="row" style="gap:48px;align-items:center">
<div>${slime(420)}<div class="cap">방향 시안 (512×512 원본, 투명 배경) — 9-B에서 ChatGPT가 이 규칙으로 그림 제작</div></div>
<div style="display:flex;flex-direction:column;gap:24px">
 <div class="box" style="display:flex;gap:40px;align-items:flex-end">
  <div style="display:flex;flex-direction:column;align-items:center;gap:8px">${intentBadge(0,48,'7')}${slime(170)}${hpBar(32,40,170)}<div style="font-size:16px">슬라임</div></div>
  <div style="display:flex;flex-direction:column;align-items:center;gap:8px">${intentBadge(1,48,'5')}${slime(170)}${hpBar(40,40,170)}<div style="font-size:16px">슬라임 · <span style="color:${P.block}">⛊ 5</span></div></div>
  <div style="display:flex;flex-direction:column;align-items:center;gap:8px">${intentBadge(0,40,'10')}${slime(110)}${hpBar(12,40,120)}<div style="font-size:14px">축소 110px</div></div>
 </div>
 <div class="box" style="width:700px;font-size:17px;line-height:1.7">
 <b style="color:${P.gold}">규칙</b><br>· 실루엣: 넓은 돔 + 아래 물결. 110px에서도 "슬라임"으로 읽힘<br>· 밝은 곳은 x 핵(금색)과 눈(청록)뿐 — 나머지는 어둡게<br>· 숫자 조각은 흐리게(장식). 실제 수치와 혼동되지 않게 HP·예고 숫자보다 작고 투명<br>· 머리 위: 행동 예고 아이콘 + 최종 수치 / 아래: HP 막대 + 숫자, 방어도는 방패 + 숫자<br>· 선택된 대상: 금색 테두리 (현재 주황 배경 대체)</div>
</div></div>
<h2>행동 예고 아이콘 5종 (원 배지 + 모양으로 구분, 색은 보조)</h2>
<div class="row" style="gap:36px">
${INTENTS.map(it=>`<div style="text-align:center">${intentIcon(it,128)}<div style="display:flex;gap:10px;justify-content:center;margin-top:10px">${intentIcon(it,48)}${intentIcon(it,32)}</div><div class="cap"><b style="color:${P.text}">${it.key}</b><br>${it.ko}</div></div>`).join('')}
<div class="box" style="width:520px;font-size:16px;line-height:1.7">· Attack = 검 / Defend = 방패 / SelfBuff = 위 화살표 1개 / AllyBuff = 두 동료 + 위 화살표 / AllyHeal = 물방울 + 십자<br>· 아군 강화와 아군 회복은 모양·색 모두 다름<br>· 원본 128×128, 게임 표시 48px(최소 32px)<br>· 수치는 아이콘 오른쪽에 굵은 숫자 (로직의 최종 수치 그대로)<br>· 기존 글자 예고("다음 행동 공격 7")는 보조 설명으로 유지</div>
</div></div>`;

// ---------- 4. 전투 화면 1920x1080 ----------
const R = (ax0,ay0,ax1,ay1)=>`left:${ax0*1920}px;top:${(1-ay1)*1080}px;width:${(ax1-ax0)*1920}px;height:${(ay1-ay0)*1080}px`;
let eq = ''; const eqs = ['∑ 1/n²  = π²/6','e^(iπ) + 1 = 0','∫ x dx = x²/2','a² + b² = c²','√2 ≈ 1.414','lim n→∞ (1+1/n)ⁿ','Δ = b² − 4ac','φ = (1+√5)/2'];
eqs.forEach((t,i)=>{eq+=`<text x="${120+(i*233)%1700}" y="${130+(i*137)%900}" font-family="${SERIF}" font-size="${26+(i%3)*8}" fill="${P.text}" opacity=".06" transform="rotate(${(i%5)-2} 0 0)">${t}</text>`;});
const bg = `<svg width="1920" height="1080" style="position:absolute;inset:0"><defs>${COMMON_DEFS}<radialGradient id="vig" cx="50%" cy="45%" r="70%"><stop offset="0" stop-color="#1c1430"/><stop offset=".6" stop-color="${P.ink}"/><stop offset="1" stop-color="#050309"/></radialGradient></defs><rect width="1920" height="1080" fill="url(#vig)"/>${eq}${magicCircle(1180,420,330,P.gold,'',0.08)}</svg>`;

const handCards = [
  {...multiply,key:'1'},{...strike,key:'2'},{...strike,key:'3'},{...guard,key:'4'},{...multiplyUp, key:'5'}
];
const panelStyle = `position:absolute;background:${P.surface}e6;border:2px solid ${P.border};border-radius:12px;box-sizing:border-box`;
const layout = `<div id="layout" style="width:1920px;height:1080px;position:relative;overflow:hidden;font-family:${SANS};color:${P.text}">${bg}
<div style="${panelStyle};${R(0.01,0.83,0.99,0.99)};background:${P.ink}cc;padding:14px 22px;display:flex;gap:30px">
 <div style="min-width:230px;border-right:1px solid ${P.border};padding-right:20px"><div style="font-family:${SERIF};font-size:30px;font-weight:700;color:${P.gold}">전투 2 / 3</div><div style="font-size:20px;color:${P.text2};margin-top:6px">턴 3 · 플레이어 턴</div></div>
 <div style="font-size:19px;line-height:1.55;color:${P.text2}">곱셈 증폭 사용 → 이번 턴 공격 피해 ×2<br>타격 → 슬라임에게 피해 <b style="color:${P.text}">12</b><br><span style="color:${P.text}">슬라임이 방어도 5를 얻었다</span></div>
</div>
<div style="${panelStyle};${R(0.01,0.41,0.22,0.81)};padding:22px">
 <div style="font-family:${SERIF};font-size:30px;font-weight:700">수학 마법사</div>
 <div style="margin-top:18px;font-size:17px;color:${P.text2}">HP</div>${hpBar(49,70,360)}
 <div style="margin-top:16px;display:flex;gap:18px;font-size:22px"><span style="color:${P.block};font-weight:700">⛊ 방어도 0</span></div>
 <div style="margin-top:18px;font-size:17px;color:${P.text2}">상태 효과</div>
 <div style="margin-top:6px;display:flex;gap:8px;flex-wrap:wrap"><span class="tag" style="background:${P.gold};color:${P.ink}">× 2 (이번 턴)</span><span class="tag" style="background:${P.buff}">공격력 +2 (2턴)</span></div>
</div>
<div style="position:absolute;${R(0.24,0.41,0.99,0.81)};display:flex;justify-content:center;gap:160px;align-items:flex-end;padding-bottom:20px;box-sizing:border-box">
 <div style="display:flex;flex-direction:column;align-items:center;gap:10px">${intentBadge(0,52,'7')}<div style="border:3px solid ${P.gold};border-radius:16px;padding:4px;box-shadow:0 0 18px ${P.gold}88">${slime(230)}</div>${hpBar(28,40,240)}<div style="font-size:20px">슬라임 <span style="color:${P.gold};font-size:16px">◀ 대상</span></div></div>
 <div style="display:flex;flex-direction:column;align-items:center;gap:10px">${intentBadge(1,52,'5')}<div style="padding:7px">${slime(230)}</div>${hpBar(40,40,240)}<div style="font-size:20px">슬라임 <span style="color:${P.block}">⛊ 5</span></div></div>
</div>
<div style="position:absolute;${R(0.13,0.02,0.87,0.39)}">
 <div style="margin:4px auto 0;width:760px;height:44px;background:${P.ink}e6;border-top:2px solid ${P.gold};border-bottom:2px solid ${P.gold};display:flex;align-items:center;justify-content:center;gap:16px;font-size:24px">
  <span style="color:${P.text2};font-size:18px">마지막 계산</span><b style="color:${P.gold};letter-spacing:1px">6 × 2 = 12</b></div>
 <div style="display:flex;justify-content:center;gap:12px;margin-top:22px">
 ${handCards.map(c=>`<div style="position:relative"><div style="position:absolute;top:-20px;left:50%;transform:translateX(-50%);font-size:15px;color:${P.text2};background:${P.ink};border:1px solid ${P.border};border-radius:8px;padding:0 8px">[${c.key}]</div>${card({...c,w:190})}</div>`).join('')}
 </div>
</div>
<div style="${panelStyle};${R(0.01,0.02,0.12,0.39)};padding:20px;font-size:19px;line-height:2.1">
 <div style="font-family:${SERIF};font-size:22px;color:${P.gold}">마법서</div>덱 <b>11</b>장<br>뽑을 더미 <b>4</b><br>버린 더미 <b>2</b>
</div>
<div style="${panelStyle};${R(0.88,0.02,0.99,0.39)};display:flex;flex-direction:column;align-items:center;justify-content:space-around;padding:18px">
 <svg width="140" height="140" viewBox="0 0 140 140"><defs><radialGradient id="eo" cx="40%" cy="35%" r="70%"><stop offset="0" stop-color="#d9fbff"/><stop offset=".45" stop-color="${P.cyan}"/><stop offset="1" stop-color="#174a54"/></radialGradient></defs>${magicCircle(70,70,66,P.cyan,'',0.6)}<circle cx="70" cy="70" r="44" fill="url(#eo)"/><text x="70" y="84" text-anchor="middle" font-family="${SANS}" font-weight="900" font-size="40" fill="${P.ink}">2/3</text></svg>
 <div style="font-size:16px;color:${P.text2}">에너지</div>
 <div style="width:170px;height:62px;border-radius:10px;background:${P.panel};border:2px solid ${P.gold};display:flex;align-items:center;justify-content:center;font-family:${SERIF};font-size:24px;font-weight:700">턴 종료 <span style="font-size:14px;color:${P.text2};margin-left:6px">Space</span></div>
</div>
</div>`;

const layoutSheet = `<div class="sheet" id="layoutsheet" style="width:1720px">
<h1>Phase 9-A · 전투 화면 배치 시안 (1920×1080)</h1><div class="sub">현재 BattleUI 영역 위치(앵커)를 그대로 유지하고 외형만 교체 · 손패 위 "마지막 계산" 띠 = Phase 10 적용 대상(이번엔 시안만)</div>
<div style="transform:scale(0.84);transform-origin:top left;width:1920px;height:1080px;margin-bottom:-173px">${layout}</div>
<table style="margin-top:20px"><tr><th>영역</th><th>현재 위치 (화면 비율)</th><th>Phase 10 외형</th></tr>
<tr><td>진행·로그</td><td>위 0.83~0.99</td><td>왼쪽에 "전투 2/3·턴", 오른쪽 로그 3줄</td></tr>
<tr><td>플레이어 상태</td><td>왼쪽 0.01~0.22</td><td>HP 막대, 방어도 방패, 상태 효과 태그</td></tr>
<tr><td>적 영역</td><td>오른쪽 0.24~0.99</td><td>그림 + 예고 아이콘 + HP 막대, 선택 대상 금색 테두리</td></tr>
<tr><td>손패 + 마지막 계산</td><td>아래 0.13~0.87</td><td>카드 190×285, 위쪽 44px 계산 띠</td></tr>
<tr><td>덱·더미</td><td>왼쪽 아래</td><td>글자 유지, 패널만 교체</td></tr>
<tr><td>에너지·턴 종료</td><td>오른쪽 아래</td><td>청록 마나 구슬 + 마법진, 금테 버튼</td></tr>
</table></div>`;

process.stdout.write(`<!DOCTYPE html><html lang="ko"><head><meta charset="utf-8"><title>Phase 9-A 비주얼 시안</title><style>${css}</style></head><body>${palette}${cardSheet}${enemySheet}${layoutSheet}</body></html>`);
// 전투 화면 단독 페이지
require('fs').writeFileSync(__dirname+'/layout_only.html', `<!DOCTYPE html><html lang="ko"><head><meta charset="utf-8"><style>${css}body{background:${P.ink}}</style></head><body style="margin:0">${layout}</body></html>`);
