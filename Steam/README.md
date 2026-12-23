# SteamPipe 업로드 (T11)

App **5522460** / Depot **5522461** (Windows). 파일은 Claude Code가 만들고, **업로드는 사람이 한다.**

## 폴더

| 경로 | 설명 |
|---|---|
| `scripts/app_build_5522460.vdf` | 앱 빌드 설정. `SetLive`는 비어 있다(자동 공개 안 함) |
| `scripts/depot_build_5522461.vdf` | Depot 파일 목록. `*.pdb`, `steam_appid.txt`, `*_DoNotShip*`, `*_ButDontShipItWithYourGame*` 제외 |
| `upload.bat` | 빌드 검사 → `output/`에 vdf 생성 → steamcmd 업로드 |
| `output/` | 생성된 vdf와 steamcmd 로그 (git 제외) |
| `steamcmd/` | steamcmd를 여기에 풀어 두면 자동으로 쓴다 (git 제외) |

## 업로드 순서

0. (처음 한 번) steamcmd 설치: Valve 공식 `https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip`을 `Steam\steamcmd\`에 풀고 `Steam\steamcmd\steamcmd.exe +quit`로 한 번 실행해 자체 업데이트를 마친다. 없으면 `upload.bat`이 계정 이름을 묻기 전에 멈춘다.
1. Unity 에디터를 닫고 릴리스 빌드를 만든다.
   ```
   "C:\Program Files\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe" -batchmode -quit -projectPath "C:\Project_TrickyYacht\TrickyYacht" -executeMethod ReleaseBuild.BuildSteamWindows -logFile Logs\build_release.log
   ```
2. 검사만 먼저 돌린다: `Steam\upload.bat --check`
   - `TrickyYacht.exe`, `build_info.txt`가 없거나, 정의 기호에 `ENABLE_DEV_KEY`가 있거나 `STEAM_BUILD`가 없거나, `steam_appid.txt`가 남아 있으면 멈춘다.
   - 빌드 설명(Desc)은 `Tricky Yacht v<버전> <커밋>`으로 채워진다. 커밋 뒤에 `(+dirty)`가 붙으면 커밋하지 않은 변경으로 만든 빌드다.
3. 업로드: `Steam\upload.bat`
   - Steam 계정 이름을 묻는다(`STEAM_USER` 환경 변수로 줄 수도 있다).
   - **비밀번호와 Steam Guard 코드는 steamcmd가 물을 때 직접 입력한다.** 스크립트·환경 변수에 저장하지 않는다.
4. Steamworks → SteamPipe → Builds에서 올린 빌드를 **`beta` 브랜치에 먼저** 적용해 테스트한다(T12).
5. 빌드 리뷰를 통과한 뒤 `default` 브랜치에 적용한다.

## Steamworks 설정 (사람)

- **설치 → 일반 설치 → 실행 옵션**: 실행 파일 `TrickyYacht.exe`, 운영체제 Windows, 64비트 전용.
- **재배포 패키지: 필요 없음.** IL2CPP 빌드의 exe·dll 가져오기 목록(2026-12-19 빌드 기준)에 `vcruntime*`·`msvcp*`·`api-ms-win-crt-*`가 없다(C 런타임 정적 링크). DirectX·VC++ 재배포 패키지를 체크하지 않는다.
- **Steam 클라우드(자동 클라우드)**: Root `WinAppDataLocalLow`, Subdirectory `Studio 10_6/TrickyYacht/save`, Pattern `*.json`. 회사명의 `&`가 폴더 이름에서는 `_`로 바뀐다. 자세한 값은 `Docs/Release/T03_SaveStore.md`.
- Depot 5522461의 언어는 "모든 언어"로 둔다(한 Depot에 4개 언어가 다 들어 있다).
