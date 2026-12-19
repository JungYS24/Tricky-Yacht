# T08 크레딧·라이선스 최종 확인 (2026-12-19)

> Claude Code가 조사한 초안이다. **"사람" 표시 항목은 팀이 확인해서 고친다.**
> 게임과 함께 배포할 고지문: [`THIRD_PARTY_NOTICES.txt`](THIRD_PARTY_NOTICES.txt) — 릴리스 빌드 스크립트가 빌드 폴더에 복사한다(Depot에 포함).

## 1. 서드파티 라이선스

| 항목 | 버전·위치 | 라이선스 | 고지 의무 | 처리 | 담당 |
|---|---|---|---|---|---|
| DOTween Pro / DemiLib (Demigiant) | `09_Developers/05_Geon-myeong/Scirpts/Plugins/Demigiant` (DLL) | Unity Asset Store EULA (Pro, 유료판) | 없음 | 크레딧에 이미 표기. 고지문에 한 줄 | Claude Code ✅ |
| UIEffect (mob-sakai) | `com.coffee.ui-effect` 5.11.7 (git) | MIT | **있음** (저작권·허가 문구 포함) | 고지문에 MIT 전문 | Claude Code ✅ |
| Steamworks.NET (Riley Labrecque) | `com.rlabrecque.steamworks.net` 2025.165.0 | MIT | **있음** | 고지문에 MIT 전문. **크레딧에는 없었다 → 추가** | Claude Code ✅ |
| Steamworks SDK `steam_api64.dll` (Valve) | Steamworks.NET 동봉 | Steamworks SDK Access Agreement | 없음 | Steam 파트너 계약으로 사용 | — |
| Noto Sans KR / JP / SC Bold | `10_Resources/Fonts` | SIL OFL 1.1 | **있음** (저작권 + 라이선스 동봉) | 고지문에 저작권(폰트 name 테이블에서 확인: © 2014-2021 Adobe) + OFL 전문 | Claude Code ✅ |
| Liberation Sans | `TextMesh Pro/Resources` (Resources라 빌드에 포함) | SIL OFL 1.1 | **있음** | 고지문에 저작권 + OFL 전문 | Claude Code ✅ |
| EmojiOne 스프라이트 | `TextMesh Pro/Resources/Sprite Assets` | CC BY 4.0 (EmojiOne 무료판 기준) | 출처 표기 | 크레딧·고지문에 표기. TMP 동봉 파일에는 라이선스 명시가 없어 **조건 확인 필요** | 사람 |
| Unity, TextMesh Pro, Localization, Addressables, URP | Unity 6000.3.11f1 패키지 | Unity Companion License / Unity ToS | 없음 | "Made with Unity" 표기 있음 | — |
| Newtonsoft Json (Unity 패키지) | `com.unity.nuget.newtonsoft-json` | Unity Companion License | — | 런타임 코드에서 쓰지 않음(에디터 전용) | — |

## 2. AI 생성 콘텐츠 (사람 확인)

| 도구 | 쓴 곳 | 확인할 것 | 담당 |
|---|---|---|---|
| **Suno AI** | BGM (`08_Audio/BGM` 20곡) | **상업적 이용 가능한 유료 플랜(Pro/Premier)으로 생성했는지.** 무료 플랜 곡은 상업 이용 불가. mp3 태그로 Suno 확인되는 파일은 19개(SFX 포함 전체 97개 중) — 태그 없는 곡의 출처도 확인 | 사람 |
| **ElevenLabs** | 효과음·NPC 목소리 (`08_Audio/SFX` 77개 중 일부) | 생성 당시 유료 플랜인지(무료 플랜은 출처 표기 필요·상업 이용 제한). 목소리 클론을 썼다면 원 목소리 동의 | 사람 |
| Google Gemini | 일러스트·아이콘 초안 | 최종 에셋에 생성물이 그대로 남았는지, 사람이 다시 그렸는지 → AI 공개 문구 범위 | 사람 |
| Retro Diffusion | 픽셀 애니메이션 초안 | 위와 같음, 유료 라이선스 여부 | 사람 |
| Claude | 개발 작업 보조 | 공개 대상 아님(게임 콘텐츠 아님). 크레딧 표기는 유지 | — |

## 3. CreditsData.asset 점검 결과

- "TODO" 문자열: **0건**.
- 라이선스(`license`) 칸이 비어 있는 항목: Unity 6, TextMesh Pro, Unity Localization(Unity 제품이라 불필요), AI 도구 5개(라이선스 칸 대상 아님).
- **빠져 있던 항목: Steamworks.NET (MIT)** → 사용 에셋·도구 섹션에 추가했다.
- **화면에 안 나오는 기여자(사람 확인)**: 개발 섹션 메모에 git 기록상 추가 기여자 4명이 적혀 있다 — esuvean(02_Soobin, VFX), JaehyeonB(아기 고블린 스프라이트), hyn335(티켓 스크립트), ipcacc(08_KimSiWon). 실명·역할을 받아 넣을지 팀이 결정한다.
- 아트·사운드 담당 섹션이 따로 없다. 위 기여자 확인과 함께 결정.
