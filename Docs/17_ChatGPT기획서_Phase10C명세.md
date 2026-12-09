# Phase 10-C 구현 승인 및 작업 명세서

## 1. 작업 목표

손패 카드와 보상 카드의 외형을 전면 리디자인한다.

- 신규 `CardFaceUI` 구현
- 손패와 보상 카드의 시각적 표현 통일
- `CardData.artwork` 연결
- 카드 프레임, 이름 띠, 종류 아이콘, 등급 표시 적용
- 손패 카드 수에 따른 자동 축소 구현
- 카드의 2:3 비율 유지

## 2. 기존 확정 사항

- GitHub main 기준: `601712e`
- Phase 10-B 완료
- UITheme ScriptableObject 및 UITheme.asset 존재
- 기존 테스트 기준: 18종 989 PASS / 0 FAIL
- 카드 프레임은 Common / Rare / Legendary 3종
- 카드 종류는 Attack / Defend / Buff / Special
- Buff의 UI 표시명은 "증폭"
- C# enum 이름은 `Buff` 유지
- 강화 카드 테두리는 비전 금색 `#D4A84B`
- 카드 원본 에셋은 수정하지 않음

## 3. 구현 대상

- 신규: `Scripts/UI/CardFaceUI.cs`
- 수정: `Scripts/UI/CardSlotUI.cs`
- 수정: `Scripts/UI/RewardCardSlotUI.cs`
- 수정: `Scripts/Battle/CardData.cs`
- 수정: `Editor/BattleUISceneBuilder.cs`
- 필요하다면 관련 테스트 코드 추가

## 4. 구현 요구사항

### A. CardFaceUI

카드 한 장의 시각적 표현만 담당한다.

표시 요소:
- 등급별 카드 프레임
- 카드 종류에 따른 이름 띠 색상
- 카드 이름
- 비용
- 카드 일러스트
- 카드 종류 아이콘 및 표시명
- 수학 공식 또는 카드 효과 설명
- 등급 표시
- 강화 표시

주의:
- 카드 사용 및 클릭 로직을 구현하지 않는다.
- 카드 효과 계산을 구현하지 않는다.
- 손패와 보상 카드가 동일한 시각 컴포넌트를 공유한다.

### B. CardData.artwork

- Sprite 필드 추가
- 기존 데이터의 기본값은 null
- MathMultiply 카드에 Card_MathMultiply 연결
- 나머지 카드에 그림이 없으면 기본 마법진 및 종류 아이콘 표시
- 원본 CardData 에셋의 기존 값은 보존

### C. 카드 종류 표시

| 내부 enum | UI 표시 |
|---|---|
| Attack | 공격 |
| Defend | 방어 |
| Buff | 증폭 |
| Special | 특수 |

`Buff`를 `증폭`으로 변경하는 것은 UI 표시 문자열에만 적용한다.

### D. 강화 카드 표시

- 강화 카드에는 `#D4A84B` 금색 테두리 적용
- 강화 여부는 기존 CardInstance 데이터를 사용
- 강화 수치 및 비용 계산 로직은 변경하지 않는다.

### E. 손패 자동 축소

- 기준 해상도: 1920×1080
- 손패 영역의 실제 가용 너비를 기준으로 카드 너비 계산
- 카드 비율 2:3 유지
- 카드 겹침 금지
- 카드 수가 증가하면 카드 크기와 간격을 조절
- 카드가 적을 때는 최대 너비 190px 사용
- 10장일 때 약 134px 수준을 목표로 하되 실제 영역에 맞춰 계산
- 해상도 및 Canvas Scaler 설정을 고려할 것

### F. 보상 카드

- 손패와 동일한 CardFaceUI 사용
- 보상 카드 선택 및 건너뛰기 로직은 유지
- 보상 화면의 기존 배치와 기능은 최대한 보존

## 5. 변경 금지 사항

- PlayerController의 카드 사용 로직
- CardManager의 드로우/버림/덱 관리
- 카드 비용 및 에너지 계산
- 카드 효과 및 수학 공식 계산
- 보상 선택 로직
- CardInstance 강화 로직
- RunManager 및 런 진행
- 휴식 시스템

기존 UI 상호작용을 시각 컴포넌트 변경과 분리할 것.

## 6. 테스트 기준

기존 18종 989 PASS / 0 FAIL 유지.

추가 확인:
- 손패 1장, 5장, 7장, 8장, 9장, 10장 표시
- 카드 비율 2:3 유지
- 카드 간 겹침 및 영역 이탈 없음
- MathMultiply 일러스트 표시
- 그림이 없는 카드의 기본 표시
- Common / Rare / Legendary 프레임 구분
- Attack / Defend / 증폭 / Special 표시
- 강화 카드 금색 테두리
- 손패 카드 클릭 및 사용
- 보상 카드 선택 및 건너뛰기
- 기존 휴식 카드 강화 비교 표시 `6 → 9` 유지

## 7. 완료 보고 형식

1. 변경 파일 목록
2. CardFaceUI 구조 및 역할
3. 손패 자동 축소 계산 방식
4. 카드별 외형 적용 결과
5. 자동 테스트 결과
6. 수동 테스트 결과
7. 발견된 문제 및 미해결 사항
8. Git 커밋 해시
9. Phase 10-D 진행 전 확인이 필요한 사항

구현 중 기존 카드 사용 및 보상 기능에 영향을 주는 구조 변경이 필요하다면 임의로 진행하지 말고 먼저 보고할 것.