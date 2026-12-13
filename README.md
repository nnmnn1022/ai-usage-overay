# AI 사용량 오버레이

Windows 바탕 화면 위에 Codex와 Claude의 사용량을 표시하는 작은 오버레이입니다.
각 서비스의 5시간과 1주 사용률 및 초기화 시각을 표시합니다.

## 사전 준비

- Windows 10 버전 2004(빌드 19041) 이상 또는 Windows 11이 필요합니다.
- 아래 명령으로 저장소를 내려받으려면 Git이 필요합니다.
- [.NET 10 SDK](https://learn.microsoft.com/dotnet/core/install/windows)를 설치해야 합니다.
- [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)이 필요합니다.
- 사용량을 볼 서비스의 CLI를 설치한 뒤 [로그인과 설정](#로그인과-설정)을 진행합니다.

## CLI 경로 설정

오버레이는 `cmd.exe /d /c codex app-server`로 Codex CLI를 실행합니다.
새 PowerShell에서 다음 명령으로 설치 경로와 버전을 확인합니다.

```powershell
where.exe codex
cmd.exe /d /c codex --version
```

`codex`를 찾지 못하면 실행 파일이나 `codex.cmd`가 들어 있는 폴더를 사용자 `Path`에 추가합니다.

1. Windows 검색에서 `환경 변수`를 열고 `계정의 환경 변수 편집`을 선택합니다.
2. 사용자 변수의 `Path`를 선택하고 `편집`을 누릅니다.
3. Codex CLI 실행 파일이 들어 있는 폴더를 새 항목으로 추가합니다.
4. 저장 후 새 PowerShell에서 위 버전 확인 명령을 실행합니다.

CLI 설치 방식에 따라 실행 파일 위치가 다릅니다.
터미널에서 `claude`를 찾지 못하면 같은 방법으로 Claude Code CLI 폴더를 추가한 뒤 `claude --version`으로 확인합니다.

`PATH`를 변경한 뒤에는 새 터미널을 열고 설치된 오버레이도 다시 실행해야 합니다. 로그인 시 자동 시작 중인 앱에 새 환경 변수를 적용하려면 Windows에서 로그아웃한 뒤 다시 로그인합니다.

## 로그인과 설정

### Codex

[Codex CLI](https://developers.openai.com/codex/cli)를 설치한 뒤 `codex login`을 실행하고 브라우저에서 ChatGPT 계정으로 로그인합니다.
`codex login status`로 로그인 방식을 확인할 수 있습니다. [Codex 로그인 명령](https://learn.chatgpt.com/docs/developer-commands?surface=cli#codex-login)

오버레이는 ChatGPT 인증을 사용하고 OpenAI로 연결하는 Codex 세션의 구독 사용량을 표시합니다.

### Claude Code

[Claude Code CLI](https://code.claude.com/docs/en/overview)를 설치한 뒤 `claude auth login`으로 Claude 구독 계정에 로그인합니다. [Claude Code 로그인 명령](https://code.claude.com/docs/en/cli-reference#cli-commands)

오버레이가 읽는 기본 인증 파일은 `%USERPROFILE%\.claude\.credentials.json`입니다.
다른 폴더를 사용하면 Windows의 `계정의 환경 변수 편집`에서 사용자 변수 `CLAUDE_CONFIG_DIR`을 만들고, `.credentials.json`이 들어 있는 폴더의 전체 경로를 값으로 넣습니다.
설정 후 새 터미널에서 오버레이를 다시 실행합니다.

## 설치 및 업데이트

저장소를 내려받은 뒤 PowerShell에서 저장소 폴더로 이동해 설치 스크립트를 실행합니다.

```powershell
git clone https://github.com/nnmnn1022/ai-usage-overay.git
cd ai-usage-overay
powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1
```

스크립트는 Release 빌드를 `%LOCALAPPDATA%\UsageFloat\app\`에 게시합니다.
이어서 현재 사용자의 Windows 로그인 자동 시작을 등록하고 앱을 실행합니다.

업데이트할 때는 저장소 폴더에서 `git pull`을 실행한 뒤 같은 설치 명령을 다시 실행합니다.
스크립트가 실행 중인 앱을 닫고 같은 경로에 새 빌드를 게시한 다음 다시 시작합니다.

## 오버레이 조작

| 동작 | 결과 |
|---|---|
| 오버레이를 끌기 | 작업 영역 가장자리 16픽셀 안에 들어가면 창이 붙습니다. 화면 안쪽으로 끌면 스냅이 풀립니다. |
| 숫자 버튼 | 불투명도를 95%, 85%, 65% 사이에서 순환합니다. |
| `◐` 버튼 | 밝은 테마와 어두운 테마를 전환합니다. |
| `↻` 버튼 | 사용량을 새로 고칩니다. 자동 새로 고침은 5분 간격입니다. |
| `×` 버튼 | 앱을 종료하지 않고 알림 영역으로 숨깁니다. |
| 알림 영역 아이콘 왼쪽 클릭 또는 `표시` | 오버레이를 다시 표시합니다. |
| 알림 영역 메뉴의 `종료` | 앱을 종료합니다. |

테마와 투명도 설정은 앱을 다시 실행해도 유지됩니다.

## 제거

PowerShell에서 저장소 폴더로 이동한 뒤 제거 스크립트를 실행합니다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1 -Uninstall
```

스크립트는 실행 중인 앱을 닫고 현재 사용자 로그인 자동 시작 항목과 `%LOCALAPPDATA%\UsageFloat\app\` 폴더를 제거합니다.

## 문제 해결

| 증상 | 확인 방법 |
|---|---|
| Codex가 `Codex CLI not found`로 표시됨 | 새 명령 프롬프트에서 `cmd.exe /d /c codex --version`을 실행하고 `PATH` 설정을 확인합니다. 변경한 뒤 앱을 다시 실행합니다. |
| Codex가 로그인 필요 상태로 표시됨 | Codex CLI에서 ChatGPT 계정으로 로그인한 뒤 오버레이에서 `↻`를 누릅니다. |
| Codex 사용량이 없다고 표시됨 | ChatGPT 인증을 사용하고, 사용자 지정 모델 제공 주소를 쓴다면 HTTPS의 `api.openai.com` 또는 `chatgpt.com`으로 연결되는지 확인합니다. |
| Claude가 로그인 필요 또는 새로 고침 실패로 표시됨 | Claude Code CLI에서 로그인 상태를 확인합니다. `CLAUDE_CONFIG_DIR`를 사용한다면 그 폴더에 `.credentials.json`이 있는지 확인합니다. |
| 앱이 표시되지 않거나 시작 중 닫힘 | WebView2 Runtime 설치 여부를 확인합니다. 자세한 시작 오류는 `%TEMP%\usagefloat-err.txt`에서 확인합니다. |
| 설치 중 게시 오류가 발생함 | .NET 10 SDK 설치와 `dotnet --version` 실행 여부를 확인한 뒤 설치 스크립트를 다시 실행합니다. |
