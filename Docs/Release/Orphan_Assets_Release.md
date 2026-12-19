# T06 미사용 리소스 정리 — 삭제 승인 요청 (2026-12-18)

> **아직 아무것도 지우지 않았다.** 아래 "삭제 권장" 묶음과 "확인 필요" 항목 중 승인한 것만 지운다(승인: 정윤성).
> 전체 목록: [`Orphan_Assets_Release.csv`](Orphan_Assets_Release.csv) (경로, 크기, 종류, 마지막 커밋일, 분류, 사유, 미사용 에셋끼리 참조 수)

## 추출 방법

- 에디터 도구 `Tools/Release/Orphan Asset Report` (`-executeMethod OrphanAssetReport.Run`) → `Logs/orphan_assets_raw.tsv` → `python -I Docs/Release/orphan_report.py` → CSV.
- **빌드에 들어가는 것** = 아래 시작점의 `AssetDatabase.GetDependencies(…, true)` 전체 (1,892개)
  - 빌드 씬 3개(Lobby, Playable, MainScene_Map)
  - Resources 폴더 에셋 42개 (`Resources.Load` 문자열 경로 16곳은 모두 `Assets/Resources` 안을 가리킨다)
  - Addressables 항목 49개 (Localization 테이블·로케일)
  - PlayerSettings 아이콘·커서·스플래시·Preloaded, 렌더 파이프라인, EditorBuildSettings 설정 오브젝트 7개
- 스크립트(.cs·.asmdef·.dll)는 목록에서 뺐다.
- **12/14 분석본(`Orphan_Assets_Report.csv`, 312개·28.8MB)은 저장소·PC에서 찾지 못해 비교하지 못했다.** 파일을 주면 경로 기준으로 비교표를 붙이겠다.

## 결과

| 분류 | 개수 | 용량 | 설명 |
|---|---|---|---|
| **삭제 권장** | 255 | 16.5MB | 어디에서도 참조 없음 (아래 A·B) |
| 확인 필요 | 74 | 20.9MB | 담당자·용도 확인 후 결정 (아래 C) |
| 보류 | 225 | 2.3MB | DOTween, 11_Localization, Editor 폴더, Plugins, Addressables 설정, TMP 기본 에셋 |

### A. 삭제 권장 — 참조 없는 에셋 135개 (16.4MB)

큰 것 위주. 전체는 CSV에서 `분류 = 삭제 권장`.

| 경로 | KB |
|---|---|
| Assets/Settings/Lit2DSceneTemplate.scenetemplate (URP 템플릿 잔여물) | 3850 |
| Assets/Contents/02_Sprites/02_Biome/B01_Forest_Graded_SoftLight.png | 2993 |
| Assets/Contents/06_UI/Sprites/Panel/GameOverPanel.png | 2786 |
| Assets/Contents/06_UI/Sprites/DiceTable_Pixel2.png | 951 |
| Assets/Contents/06_UI/Sprites/Panel/Setting_Panel_Wood.png | 927 |
| Assets/Contents/06_UI/Sprites/Encounter/Encounter_Dialog_Panel.png | 758 |
| Assets/Contents/06_UI/Sprites/Icon셀_.ico ⚠️ | 264 |
| Assets/Contents/02_Sprites/01_Characters/12_Abyss/Seahorse_/ (png·anim·controller) | 205 |
| Assets/Contents/02_Sprites/07_Figure/**/FigMon_*.png 등 피규어 스프라이트 88개 | 3,070 |
| Assets/Contents/02_Sprites/01_Characters/15_Circus - 바로 가기.lnk (윈도우 바로가기) | 2 |

- ⚠️ `Icon셀_.ico`: 게임 아이콘으로 만든 파일일 수 있다. 지금 Standalone 아이콘은 `Coating_Prism_px.png`이다(T01 보고). 이 파일을 아이콘으로 쓸 거면 삭제하지 말고 T01에서 아이콘으로 지정한다.

### B. 삭제 권장 — `10_Resources/Data/DiceData` 옛 SO 120개 (0.08MB)

- FigureItemSO **71개** (`DiceData/FIG/MonsterFig` 59, `FIG/Shop` 8, `FIG/` 4), MonsterDataSO **49개** (`DiceData/MonsterData/<바이옴>`).
- 계획서의 "FigureItemSO 71개·MonsterDataSO 49개 중복"과 같은 묶음이다.
- 빌드(씬·Resources·Addressables)와 실제 사용 중인 `05_DataSO` 어디에서도 이 SO의 GUID를 참조하지 않는다. 이 SO끼리만 서로 참조한다(옛 몬스터 SO → 옛 피규어 SO).
- 46개는 `05_DataSO`에 같은 이름의 에셋이 있다(옮기기 전 사본). 나머지는 `Monster_Sample` 등 옛 샘플.
- `DiceDataImporter`는 이 폴더에 `DiceDatabase`만 만들고 이 SO들은 다시 만들지 않는다.

### C. 확인 필요 (74개)

| 묶음 | 개수 | 용량 | 확인할 것 |
|---|---|---|---|
| 09_Developers 개인 폴더 (02_Soobin 8, 05_Geon-myeong 21, 08_KimSiWon 1) | 30 | 8.65MB | 각 담당자 확인. DOTween 설치본은 보류로 따로 뺐다 |
| `10_Resources/Fonts/NotoSansKR-Bold.ttf` | 1 | 5.90MB | 정적 KR 아틀라스의 원본. 빌드에는 안 들어가지만 아틀라스를 다시 만들 때 필요 → **보류 권장** |
| `01_Characters/16_Void/DevilDice` (Awaken·Mouth·IdleB png·anim·controller) | 7 | 5.29MB | 악마주사위 각성·입 연출용으로 만든 원본인지. 지금 빌드에서 참조 없음 |
| `01_Characters/06_Ruins` 옛 몬스터 스프라이트 (Blind_Priest, Dart_Totem, Gargoyle_Totem, Gold_Skeleton, Mimic, Tormentor) | 18 | 0.65MB | 리메이크 전 원본으로 보임. Idle 클립 빌더가 폴더를 읽으므로 빌더 재실행 계획 확인 |
| `10_Resources/Data` JSON·TXT 원본 (Old_Monster_Data_List.json, DiceData.json.TXT 등) | 10 | 0.17MB | 임포터·시트 원본인지 |
| 빌드에 없는 씬 (MonsterResolutionTest, UIDesign/SynergyWiki, HPBarEffectsTest, URP2DSceneTemplate) | 4 | 0.17MB | 테스트용이면 삭제 가능 |
| `12_NPC` 256 초상 3개 (Nyaon_Dilemma, Opell, BaronRonen) | 3 | 0.06MB | 다른 크기로 대체됐는지 |
| `05_DataSO/FiguresSO/17_Skyisland/Fig_Test.asset` | 1 | 0.00MB | d5ee3f9에서 상점 진열에서 뺀 테스트 피규어 → 삭제해도 됨 |

<details><summary>확인 필요 전체 목록</summary>

| 경로 | KB | 사유 |
|---|---|---|
| Assets/Contents/09_Developers/02_Soobin/몬스터이펙트이미지/noise.png | 634.4 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/02_Soobin/몬스터이펙트이미지/noise2.png | 597.5 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/02_Soobin/몬스터이펙트이미지/흰점.png | 2032.1 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/02_Soobin/족보별 VFX/Materials/MAT_FiveCard.mat | 2.4 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/02_Soobin/족보별 VFX/TwoPair1.png | 1319.7 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/02_Soobin/코팅 이미지/Ice.png | 1466.2 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/02_Soobin/코팅 이미지/Materials/Dark.mat | 1.4 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/02_Soobin/코팅 이미지/Prism1.png | 1451.6 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/HPBarTest/Prefabs/HPBar.prefab | 24.4 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/Mat_DiceBurn.mat | 1.6 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/New Folder/Desert Monster Image/Bactrian camel.png.png | 45.6 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/New Folder/Desert Monster Image/Desert Slime.png.png | 45.0 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/New Folder/Desert Monster Image/Echo Cactus.png.png | 48.7 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/New Folder/Desert Monster Image/Mirage Wisp.png.png | 68.1 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/New Folder/Desert Monster Image/Time-sand Turtle.png.png | 62.4 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/New Folder/Desert Monster Image/desert fox.png.png | 51.4 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/New Folder/Desert Monster Image/desert skeleton soldier.png.png | 52.1 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/New Folder/Desert Monster Image/sandboard skull.png.png | 59.1 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/New Folder/Desert Monster Image/sandworm.png.png | 44.7 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/New Folder/Desert Monster Image/sphinx.png.png | 59.7 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/New Folder/Volcano Monster Image/Ash Wraith.png.png | 54.3 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/New Folder/Volcano Monster Image/Ignis Wolf.png.png | 63.7 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/New Folder/Volcano Monster Image/Magma Slime.png.png | 63.0 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/New Folder/Volcano Monster Image/Obsidian Golem.png.png | 52.2 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/New Folder/Volcano Monster Image/Volcanic  Spider.png.png | 63.0 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/New Folder/Volcano Monster Image/Volcanic Tortoise.png.png | 61.0 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/Ticket/Left Ticket.png | 235.4 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/Ticket/Right Ticket.png | 193.9 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/UI_BurnDissolve.shader | 2.7 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/09_Developers/08_KimSiWon/아이템 아이디어(미작성).txt | 0.0 | 개인 작업 폴더 (담당자 확인) |
| Assets/Contents/01_Scenes/MonsterResolutionTest/MonsterResolutionTest.unity | 29.1 | 빌드에 없는 씬 (테스트·홍보용인지 팀 확인) |
| Assets/Contents/01_Scenes/UIDesign/SynergyWiki.unity | 105.2 | 빌드에 없는 씬 (테스트·홍보용인지 팀 확인) |
| Assets/Contents/09_Developers/05_Geon-myeong/HPBarTest/HPBarEffectsTest.unity | 33.3 | 빌드에 없는 씬 (테스트·홍보용인지 팀 확인) |
| Assets/Settings/Scenes/URP2DSceneTemplate.unity | 9.6 | 빌드에 없는 씬 (테스트·홍보용인지 팀 확인) |
| Assets/Contents/02_Sprites/01_Characters/06_Ruins/Blind_Priest/AC_Blind_Priest.anim | 3.2 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/06_Ruins) |
| Assets/Contents/02_Sprites/01_Characters/06_Ruins/Blind_Priest/AC_Blind_Priest.controller | 2.1 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/06_Ruins) |
| Assets/Contents/02_Sprites/01_Characters/06_Ruins/Blind_Priest/Blind_Priest.png | 141.2 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/06_Ruins) |
| Assets/Contents/02_Sprites/01_Characters/06_Ruins/Dart_Totem/AC_Dart_Totem.anim | 3.2 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/06_Ruins) |
| Assets/Contents/02_Sprites/01_Characters/06_Ruins/Dart_Totem/AC_Dart_Totem.controller | 2.1 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/06_Ruins) |
| Assets/Contents/02_Sprites/01_Characters/06_Ruins/Dart_Totem/Dart_Totem.png | 61.9 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/06_Ruins) |
| Assets/Contents/02_Sprites/01_Characters/06_Ruins/Gargoyle_Totem/AC_Gargoyle_Totem.controller | 2.1 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/06_Ruins) |
| Assets/Contents/02_Sprites/01_Characters/06_Ruins/Gargoyle_Totem/Gargoyle_Totem.png | 92.3 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/06_Ruins) |
| Assets/Contents/02_Sprites/01_Characters/06_Ruins/Gargoyle_Totem/Gargoyle_Totem_AC.anim | 3.2 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/06_Ruins) |
| Assets/Contents/02_Sprites/01_Characters/06_Ruins/Gold_Skeleton/AC_Gold_Skeleton.anim | 3.2 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/06_Ruins) |
| Assets/Contents/02_Sprites/01_Characters/06_Ruins/Gold_Skeleton/AC_Gold_Skeleton.controller | 2.1 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/06_Ruins) |
| Assets/Contents/02_Sprites/01_Characters/06_Ruins/Gold_Skeleton/Gold_Skeleton.png | 78.7 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/06_Ruins) |
| Assets/Contents/02_Sprites/01_Characters/06_Ruins/Mimic/AC_Mimic.anim | 3.2 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/06_Ruins) |
| Assets/Contents/02_Sprites/01_Characters/06_Ruins/Mimic/AC_Mimic.controller | 2.0 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/06_Ruins) |
| Assets/Contents/02_Sprites/01_Characters/06_Ruins/Mimic/Mimic.png | 141.8 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/06_Ruins) |
| Assets/Contents/02_Sprites/01_Characters/06_Ruins/Tormentor/AC_Tormentor.anim | 3.2 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/06_Ruins) |
| Assets/Contents/02_Sprites/01_Characters/06_Ruins/Tormentor/AC_Tormentor.controller | 2.1 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/06_Ruins) |
| Assets/Contents/02_Sprites/01_Characters/06_Ruins/Tormentor/Tormentor.png | 117.2 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/06_Ruins) |
| Assets/Contents/02_Sprites/01_Characters/16_Void/DevilDice/AC_DevilDice.controller | 9.2 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/16_Void) |
| Assets/Contents/02_Sprites/01_Characters/16_Void/DevilDice/Awaken/Devil_Dice_AwakenTransform.png | 1834.2 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/16_Void) |
| Assets/Contents/02_Sprites/01_Characters/16_Void/DevilDice/Awaken/Devil_Dice_EyeClose.png | 1100.0 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/16_Void) |
| Assets/Contents/02_Sprites/01_Characters/16_Void/DevilDice/IdleA/Devil_Dice_Anim.anim | 3.4 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/16_Void) |
| Assets/Contents/02_Sprites/01_Characters/16_Void/DevilDice/IdleB/DevilDice_IdleB.png | 336.1 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/16_Void) |
| Assets/Contents/02_Sprites/01_Characters/16_Void/DevilDice/IdleB/Devil_Dice_IdleB.anim | 3.4 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/16_Void) |
| Assets/Contents/02_Sprites/01_Characters/16_Void/DevilDice/Mouth/Devil_Dice_Mouth.png | 2130.8 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/01_Characters/16_Void) |
| Assets/Contents/02_Sprites/12_NPC/Nyaon_Dilemma/Nyaon_Dilemma_256.png | 20.3 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/12_NPC) |
| Assets/Contents/02_Sprites/12_NPC/Opell/Opell_256.png | 17.7 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/12_NPC) |
| Assets/Contents/02_Sprites/12_NPC/Ronen/BaronRonen_256.png | 28.3 | 에디터 도구가 폴더를 읽음(Assets/Contents/02_Sprites/12_NPC) |
| Assets/Contents/05_DataSO/FiguresSO/17_Skyisland/Fig_Test.asset | 0.9 | 에디터 도구가 폴더를 읽음(Assets/Contents/05_DataSO/FiguresSO) |
| Assets/Contents/10_Resources/Data/Coating_Table.json | 0.9 | 에디터 도구가 폴더를 읽음(Assets/Contents/10_Resources/Data) |
| Assets/Contents/10_Resources/Data/DiceData.json.TXT | 0.2 | 에디터 도구가 폴더를 읽음(Assets/Contents/10_Resources/Data) |
| Assets/Contents/10_Resources/Data/DiceData/Cotting/Normal.asset | 0.7 | 에디터 도구가 폴더를 읽음(Assets/Contents/10_Resources/Data) |
| Assets/Contents/10_Resources/Data/Dice_Sort.json | 8.7 | 에디터 도구가 폴더를 읽음(Assets/Contents/10_Resources/Data) |
| Assets/Contents/10_Resources/Data/Dice_Table_v2.json | 17.3 | 에디터 도구가 폴더를 읽음(Assets/Contents/10_Resources/Data) |
| Assets/Contents/10_Resources/Data/Figure_Table.json | 3.3 | 에디터 도구가 폴더를 읽음(Assets/Contents/10_Resources/Data) |
| Assets/Contents/10_Resources/Data/Localization_Master_Table.json | 66.1 | 에디터 도구가 폴더를 읽음(Assets/Contents/10_Resources/Data) |
| Assets/Contents/10_Resources/Data/Monster_Data_List.json | 41.5 | 에디터 도구가 폴더를 읽음(Assets/Contents/10_Resources/Data) |
| Assets/Contents/10_Resources/Data/Old_Monster_Data_List.json | 36.8 | 에디터 도구가 폴더를 읽음(Assets/Contents/10_Resources/Data) |
| Assets/Contents/10_Resources/Data/Stamp/Stamp_Data.json | 1.8 | 에디터 도구가 폴더를 읽음(Assets/Contents/10_Resources/Data) |
| Assets/Contents/10_Resources/Fonts/NotoSansKR-Bold.ttf | 6039.0 | 에디터 도구가 폴더를 읽음(Assets/Contents/10_Resources/Fonts) |
</details>

## 빌드 용량에 대해

- 위 목록은 **정의상 빌드에 들어가지 않는 에셋**이라, 지워도 빌드 용량은 거의 변하지 않는다(저장소·임포트 시간만 준다). 빌드 전/후 MB는 T10 빌드 스크립트로 실측해 보고한다.
- 빌드 용량을 실제로 줄일 수 있는 것은 **Resources 폴더 안이지만 쓰지 않는 에셋**이다(Resources는 통째로 빌드에 들어간다).
  - `Assets/Resources/MonsterData.json` (25KB): 코드에서 읽는 곳이 없다 → 삭제 후보.
  - `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset` (2.2MB): TMP 기본 예제 폰트. 기본 폰트는 NotoSansKR로 바뀌어 있다. 씬·프리팹에서 쓰는 곳이 없으면 빌드에서 뺄 수 있지만 TMP 기본 에셋이라 **보류**(확인 후 결정).

## 함께 정리할 번역 키 (T05에서 발견)

- `CNT_Monster.csv`: `CNT_MON_CLOWN_NAME/DESC`, `CNT_MON_MADHATTER_NAME/DESC` — #147에서 몬스터 데이터를 지워 쓰는 곳이 없다. (`ENC_CLOWN_*`, `ENC_MAD_HATTER*`는 조우 NPC가 쓰므로 유지)

## 승인 방법

- "A 전체 / B 전체 / C 중 ○○" 식으로 알려 주면, 승인한 항목만 지우고 빌드 씬 3개 MissingReferenceAudit 0건과 컴파일을 확인한 뒤 커밋한다.

## 삭제 결과 (2026-12-18, A·B 승인)

- **삭제 253개** (에셋 + .meta, 약 16.4MB). A 133개, B 120개.
- 승인 목록 255개 중 **2개는 지우지 않았다.** 남는 에셋이 참조하고 있어서다.
  - `08_Audio/SFX/Dice/Sources/Chip_Plus.mp3`: `Cue_Chip_Plus.asset`이 참조한다. 이 Cue는 `BuildNewSfxLibrary` 에디터 도구의 템플릿이다.
  - `02_Sprites/04_Dice/00_Coating/Normal_Dice_C.png`: `10_Resources/Data/DiceData/Cotting/Normal.asset`이 참조한다.
- `01_Scenes/UIDesign/SynergyWiki.unity`(빌드에 없는 씬, 확인 필요)는 지운 옛 피규어 SO 71개를 참조하고 있었다. 이제 이 씬을 열면 Missing으로 보인다. 이 씬도 지울지 결정 필요.
- 검증
  - MissingReferenceAudit: 빌드 씬 3개 0건, 의존 프리팹·에셋 0건
  - EditMode 테스트 54/54 통과, 컴파일 에러 0
