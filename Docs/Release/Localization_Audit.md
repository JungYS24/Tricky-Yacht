# 다국어 최종 QA 결과 (LocalizationAudit)

- 생성: 2026-12-18 14:27 · `Tools/Release/Localization Audit` / `-executeMethod LocalizationAudit.Run`
- 테이블 9개 (CNT_Biome_StringTable, CNT_Item_StringTable, CNT_Monster_StringTable, ENC_StringTable, GP_Hand_StringTable, Satellite_StringTable, SYS_StringTable, TUT_StringTable, UI_StringTable), 키 1323개 × 로케일 4개
- 글리프 검사 순서: NotoSansKR-Bold SDF(정적) → NotoSansJP-Bold SDF(동적) → NotoSansSC-Bold SDF(동적)

| 항목 | 결과 |
|---|---|
| 빈 값 | 0 |
| 인자 불일치·중괄호 오류 | 0 |
| 누락 글리프 (ko) | 0 / 사용 글자 832 |
| 누락 글리프 (en) | 0 / 사용 글자 85 |
| 누락 글리프 (ja) | 0 / 사용 글자 1163 |
| 누락 글리프 (zh-Hans) | 0 / 사용 글자 1475 |

## 빈 값

없음.

## 인자 불일치·중괄호 오류

없음.

## 누락 글리프

없음.

## 로케일별로 글자를 그리는 폰트 (처음 찾은 폰트 기준, 참고)

중국어(zh-*)는 런타임 CjkFontFallbackOrder와 같게 SC를 JP보다 먼저 찾은 결과다. 기본 폰트(KR)에 있는 한자는 그래도 KR 자형으로 그려진다.

| 로케일 | 폰트별 글자 수 |
|---|---|
| ko | NotoSansKR-Bold SDF 828, NotoSansJP-Bold SDF 4 |
| en | NotoSansKR-Bold SDF 80, NotoSansJP-Bold SDF 5 |
| ja | NotoSansJP-Bold SDF 1096, NotoSansKR-Bold SDF 67 |
| zh-Hans | NotoSansSC-Bold SDF 1408, NotoSansKR-Bold SDF 67 |

### 기본 폰트(NotoSansKR-Bold SDF)에 없어 Fallback으로 그리는 글자 (ko·en)

- ko: `·`(U+00B7, SYS_StringTable/SYS_DEVIL_PHASE2) `×`(U+00D7, CNT_Item_StringTable/CNT_Stamp_Diamond_DESC) `…`(U+2026, ENC_StringTable/ENC_DEVIL_DICE_INTRO_DLG_01) `→`(U+2192, CNT_Item_StringTable/CNT_TICKET_ONE_PAIR_DESC)
- en: `·`(U+00B7, UI_StringTable/UI_MONSTER_APPEARANCE) `×`(U+00D7, CNT_Item_StringTable/CNT_Stamp_Diamond_DESC) `—`(U+2014, CNT_Item_StringTable/CNT_SYN_SMALL_CREATURES_DESC) `…`(U+2026, ENC_StringTable/ENC_DEVIL_DICE_ENC_V0_DLG_02) `→`(U+2192, CNT_Item_StringTable/CNT_TICKET_ONE_PAIR_DESC)

## 빌드 씬이 쓰는 TMP 폰트별 누락 글자 수 (참고)

각 폰트에서 시작했을 때(자기 → 자기 Fallback → TMP Settings 전역 Fallback) 그릴 수 없는 글자 수. 숫자·로고 전용 폰트는 많아도 괜찮다. 본문 글자를 쓰는 폰트에서 0이 아니면 확인이 필요하다.

| 폰트 | 방식 | Fallback | ko | en | ja | zh-Hans |
|---|---|---|---|---|---|---|
| NotoSansJP-Bold SDF | 동적 | NotoSansSC-Bold SDF | 763 | 0 | 0 | 0 |
| NotoSansKR-Bold SDF | 정적 | NotoSansJP-Bold SDF, NotoSansSC-Bold SDF | 0 | 0 | 0 | 0 |
| NotoSansSC-Bold SDF | 동적 | NotoSansJP-Bold SDF | 763 | 0 | 0 | 0 |

