# T03 진행 데이터 파일 저장 이전 (Steam Cloud 대비)

PlayerPrefs는 Windows 레지스트리에 저장되므로 Steam Auto-Cloud로 동기화할 수 없다. 진행 데이터만 `SaveStore`(파일)로 옮기고, 설정값은 PlayerPrefs에 그대로 둔다.

## 저장 위치

| 환경 | 경로 |
|---|---|
| 빌드 | `%USERPROFILE%\AppData\LocalLow\Studio 10_6\TrickyYacht\save\progress.json` (회사명의 `&`는 폴더 이름에서 `_`로 바뀐다. T10 빌드 실행으로 확인) |
| 에디터 | `...\TrickyYacht\save_editor\progress.json` (빌드 세이브와 섞이지 않게 분리) |

- 쓰기: `progress.json.tmp`에 쓴 뒤 `File.Replace`로 교체한다. 이전 파일은 `progress.json.bak`로 남는다.
- 읽기: 본 파일이 깨졌으면 `.bak`에서 읽는다. 깨진 파일은 `progress.json.corrupt-<시각>`으로 옮겨 보관한다. 둘 다 실패하면 빈 데이터로 시작하고 LogError를 남긴다.
- `Save()`를 부르지 않은 변경은 PlayerPrefs와 같게 게임 종료 시(`Application.quitting`) 저장한다.

## PlayerPrefs 사용처 분류

| 스크립트 | 키 | 분류 | 처리 |
|---|---|---|---|
| GameSaveManager | `TrickYacht_Save` | 진행(이어하기) | SaveStore |
| DiceManager | `LoadGame`, `TrickYacht_Save` | 진행(이어하기 플래그) | SaveStore |
| LobbyManager | `TrickYacht_Save`, `LoadGame` | 진행 | SaveStore |
| CollectionDataManager | `TrickYacht_CollectionData` | 진행(도감) | SaveStore |
| UnlockConditionManager | `unlock`, `unlock_progress_{CHAR}` | 진행(해금) | SaveStore |
| TutorialMode | `TrickYacht_TutorialSeen`, `TrickYacht_Save`, `TrickYacht_CollectionData` | 진행 | SaveStore |
| DevKeyService (에디터·개발 빌드 전용) | `TrickYacht_Save`, `TrickYacht_Save_DevBackup` | 진행(이어하기 세이브를 직접 다룸) | SaveStore — 계획서상 범위 밖이지만, 안 바꾸면 에디터에서 개발자 키가 옛 PlayerPrefs 세이브를 건드려 동작이 깨지므로 함께 바꿈 |
| RewardLootDebug (에디터·개발 빌드 전용) | `LoadGame` | 진행 플래그 | SaveStore |
| SaveDataManager | `DeleteAll()` | 전체 초기화 | `SaveStore.DeleteAll()` 추가 + PlayerPrefs.DeleteAll 유지 |
| InventoryManager | (주석만 있음, 실제 호출 없음) | — | 변경 없음 |
| DevKeyState | `TrickYacht_DevKey_Active` | 개발 전용 상태 | PlayerPrefs 유지 (릴리스에서 컴파일 안 됨) |
| AudioControl | 볼륨 키 | 설정 | PlayerPrefs 유지 |
| LocalizationManager | 언어 키 | 설정 | PlayerPrefs 유지 |
| DialogueVoicePlayer | NPC 음성 on/off | 설정 | PlayerPrefs 유지 |

## 1회 마이그레이션 키 (`SaveStore.MigrationStringKeys` / `MigrationIntKeys`)

| 키 | 타입 |
|---|---|
| `TrickYacht_Save` | string |
| `TrickYacht_Save_DevBackup` | string |
| `TrickYacht_CollectionData` | string |
| `unlock` | int |
| `unlock_progress_PAWN` | int |
| `unlock_progress_BURNTHEAD` | int |
| `unlock_progress_CHRISTINA` | int |
| `unlock_progress_CLOVIS` | int |
| `unlock_progress_COBICO` | int |
| `TrickYacht_TutorialSeen` | int |

- `progress.json`과 `.bak`가 모두 없고, PlayerPrefs에 `TrickYacht_SaveMigrated_v1`이 없을 때만 실행한다.
- 복사 후 파일에 `__migrated_v1 = 1`, PlayerPrefs에 `TrickYacht_SaveMigrated_v1 = 1`을 기록한다. PlayerPrefs 원본은 지우지 않는다.
- PlayerPrefs 쪽 표시가 있으므로, `progress.json`을 지운 뒤 실행하면 옛 데이터가 되살아나지 않고 새 게임으로 시작한다.
- `LoadGame`은 씬 사이에서만 쓰는 일회성 플래그라 옮기지 않는다.
- 새 캐릭터에 고유 피규어 B 규칙을 추가하면 `unlock_progress_<CHAR>`를 `MigrationIntKeys`에 넣을 필요는 없다(데모에 없던 키라 옮길 값이 없다).

## Steam Auto-Cloud 설정값 (Steamworks → 앱 관리 → Steam Cloud, 사람이 입력)

| 항목 | 값 |
|---|---|
| Byte quota | 1 MB (1048576) |
| Number of files | 10 |
| Root | `WinAppDataLocalLow` |
| Subdirectory | `Studio 10_6/TrickyYacht/save` (`&` 아님) |
| Pattern | `*.json` |
| OS | Windows |
| Recursive | 아니오 |

- `*.json` 패턴이라 `.bak`, `.tmp`, `.corrupt-*`는 동기화되지 않는다.
- 에디터용 `save_editor` 폴더는 동기화 대상이 아니다.

## 검증

- EditMode 테스트 `SaveStoreTests` 7개 통과 (저장·재로드, .bak 생성·.tmp 미잔존, 본 파일 손상 시 .bak 복구, 본 파일 삭제 시 .bak 복구, 둘 다 손상 시 빈 데이터, 마이그레이션 1회·원본 유지·파일 삭제 후 새 시작, DeleteAll 후 마이그레이션 표시 유지).
- 사람 확인 필요: 기존 데모 세이브가 있는 PC에서 빌드를 실행해 이어하기·해금·도감이 유지되는지.
