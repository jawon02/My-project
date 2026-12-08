# ArtSource (Unity 밖 원본 보관)

- `svg/` : Claude 자체 제작 에셋의 SVG 원본 (Phase 9-B). 수정은 여기서 하고 PNG로 다시 변환한다.
- `generator/` : SVG 생성·PNG 변환·시안 시트 스크립트 (Node.js + Python Playwright). 게임 코드가 아니며 Unity에 포함되지 않는다.
  - `assets.js` → svg/ 생성, `render.py` → 투명 PNG 변환, `build.js`/`verify.js` → Docs/Design 시안·검증 시트
- 게임에 들어가는 것은 `Assets/_Project/Art/`의 PNG뿐이다. 출처·라이선스는 `Docs/14_에셋_출처_및_라이선스.md`.
