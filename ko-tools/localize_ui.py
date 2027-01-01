#!/usr/bin/env python3
"""Apply the KO build's main-menu and everyday settings labels to upstream resources.
Debugger technical terminology intentionally retains upstream text where not listed.
"""
from pathlib import Path
import html
import re

path = Path(__file__).resolve().parents[1] / 'UI/Localization/resources.en.xml'
common = {
    '_File':'파일', '_Game':'게임', '_Settings':'설정', '_Tools':'도구', '_Debug':'디버그', '_Help':'도움말',
    'General':'일반', 'Advanced':'고급', 'Display':'화면 표시', 'Settings':'설정', 'Preferences':'환경 설정',
    'OK':'확인', 'Cancel':'취소', 'CONFIRM':'확인', 'Yes':'예', 'No':'아니요', 'Close':'닫기',
    'Reset':'초기화', 'Reset to Defaults':'기본값 복원', 'Setup':'설정', 'Controllers':'컨트롤러',
    'Small':'작게', 'Large':'크게', 'Slow':'느리게', 'Fast':'빠르게', 'Disabled':'사용 안 함',
    'Enabled':'사용', 'Maximum':'최대', 'Default':'기본값', 'None':'없음', 'Custom':'사용자 지정',
    'Audio':'소리', 'Emulation':'에뮬레이션', 'Input':'입력', 'Video':'화면', 'Other systems':'기타 기종',
    'Open':'열기', 'Save':'저장', 'Save as...':'다른 이름으로 저장...', 'Exit':'종료',
    'Copy':'복사', 'Paste':'붙여넣기', 'Select All':'모두 선택', 'Undo':'되돌리기', 'Add...':'추가...',
    'Edit':'수정', 'Delete':'삭제', 'Move Up':'위로', 'Move Down':'아래로', 'Import...':'가져오기...',
    'Export...':'내보내기...', 'Refresh':'새로 고침', 'Zoom in':'확대', 'Zoom out':'축소',
    'Continue':'계속', 'Break':'중단', 'Power cycle':'전원 재시작', 'Reload ROM':'ROM 다시 열기',
    'Tools':'도구', 'History Viewer':'플레이 기록', 'Net Play':'넷플레이',
    'Start server...':'서버 시작...', 'Stop server':'서버 중지', 'Connect to server...':'서버 연결...',
    'Disconnect':'연결 끊기', 'Select Controller':'컨트롤러 선택', 'Movies':'입력 기록',
    'Play...':'재생...', 'Record...':'기록...', 'Stop':'중지', 'Sound Recorder':'소리 녹음',
    'Video Recorder':'화면 녹화', 'Cheats':'치트', 'Log Window':'로그 창',
    'Install HD Pack':'HD 팩 설치', 'HD Pack Builder':'HD 팩 만들기', 'Take Screenshot':'스크린샷 저장',
    'Save .SPC File':'SPC 음악 저장', 'Online Help':'온라인 도움말', 'Command-line options':'명령줄 옵션',
    'Check for updates':'업데이트 확인', 'Report a bug':'오류 보고', 'About':'프로그램 정보',
    'Speed':'속도', 'Normal (100%)':'기본 (100%)', 'Increase Speed':'속도 높이기',
    'Decrease Speed':'속도 낮추기', 'Maximum Speed':'최대 속도', 'Triple (300%)':'3배 (300%)',
    'Double (200%)':'2배 (200%)', 'Half (50%)':'0.5배 (50%)', 'Quarter (25%)':'0.25배 (25%)',
    'Show FPS':'FPS 표시', 'Video Size':'화면 크기', 'Aspect Ratio':'화면 비율',
    'Fullscreen':'전체화면', 'Video Filter':'화면 필터', 'Region / Model':'지역 / 모델',
    'Resume':'계속하기', 'Pause':'일시정지', 'Power Off':'게임 종료', 'Select Disk':'디스크 선택',
    'Eject Disk':'디스크 꺼내기', 'Save State':'상태 저장', 'Load State':'상태 불러오기',
    'Load Last Session':'이전 플레이 이어하기', 'Load State Menu':'불러오기 목록',
    'Load from file...':'파일에서 불러오기...', 'Save State Menu':'저장 목록',
    'Save to file...':'파일로 저장...', 'Recent Files':'최근 게임', 'Save ROM':'ROM 저장',
    'Save ROM as...':'ROM 다른 이름으로 저장...', 'Save edits as IPS patch...':'수정 내용을 IPS 패치로 저장...',
    'Create Save State':'현재 상태 저장', 'Resume Gameplay':'플레이 이어하기', 'Game Settings':'게임별 설정',
    'Cheat database':'치트 데이터베이스', 'Use bilinear interpolation':'화면 확대 시 보간',
    'Rotate left':'왼쪽 회전', 'Rotate right':'오른쪽 회전', 'Flip horizontal':'좌우 반전',
    'Flip vertical':'상하 반전', 'Theme:':'테마:', '(requires restart)':'(재시작 필요)',
    'Light':'밝게', 'Dark':'어둡게', 'Font Settings':'글꼴 설정', 'Keyboard':'키보드',
    'Controller Configuration':'컨트롤러 설정', 'Set Default Bindings':'기본키 복원',
    'Clear Key Bindings':'키 지정 지우기', 'Select Preset...':'프리셋 선택...',
    'Key Set #1':'키 세트 1', 'Key Set #2':'키 세트 2', 'Key Set #3':'키 세트 3', 'Key Set #4':'키 세트 4',
    'Turbo Speed:':'연사 속도:', 'WASD Layout':'WASD 방향키', 'Arrow Keys Layout':'방향키 배열',
    'Xbox Controller':'Xbox 게임패드', 'PS4 Controller':'PS4 게임패드',
    'No Stretching (default)':'픽셀 비율 유지 (기본)', 'Auto (NTSC/PAL)':'자동 (NTSC/PAL)',
    'Standard (4:3)':'표준 (4:3)', 'Widescreen (16:9)':'와이드 (16:9)', 'LCD Grid':'LCD 격자',
    'Action':'기능', 'Binding #1':'지정 키 1', 'Binding #2':'지정 키 2', 'Folder:':'폴더:',
    'Open Mesen folder':'설정 폴더 열기', 'Reset all settings':'모든 설정 초기화',
    'Port 1:':'포트 1:', 'Port 2:':'포트 2:', 'Port 3:':'포트 3:', 'Port 4:':'포트 4:',
    'Player 1':'1P', 'Player 2':'2P', 'Player 3':'3P', 'Player 4':'4P',
    'Player 5':'5P', 'Player 6':'6P', 'Player 7':'7P', 'Player 8':'8P',
    'Firmware':'펌웨어', 'Firmwares':'펌웨어', 'Scanlines':'주사선',
    'Brightness':'밝기', 'Contrast':'대비', 'Hue':'색조', 'Saturation':'채도',
    'Resolution':'해상도', 'Sharpness':'선명도', 'Gamma':'감마', 'Monochrome':'흑백',
}
forms = {
    'SetupWizardWindow': {
        'wndTitle':'MesenCE KO 2.2.1 R1', 'lblMesen':'MesenCE KO · 비공식 수정판',
        'lblConfigWizard':'처음 실행 설정', 'lblInitialSetup':'저장 위치와 기본 입력 방식을 선택하세요.',
        'lblStorageLocation':'데이터 저장 위치', 'lblStorageHint':'설정과 세이브를 저장할 위치:',
        'radStorageDocuments':'사용자 문서 폴더 (MesenCE-KO)', 'radStoragePortable':'실행 파일과 같은 폴더 (포터블)',
        'lblInputMappings':'기본 입력', 'lblInputHint':'사용할 키보드 / 게임패드를 선택하세요.',
        'lblMiscOptions':'기타 설정', 'chkCreateShortcut':'바탕화면에 바로가기 만들기',
        'chkCheckForUpdates':'실행 시 공식 업데이트 확인 (기본 끔)',
    },
    'PreferencesConfigView': {
        'lblDisplayLanguage':'표시 언어:', 'chkSingleInstance':'수정판을 한 번에 하나만 실행',
        'chkAutomaticallyCheckForUpdates':'공식 업데이트 자동 확인 (기본 끔)',
        'chkDeveloperMode':'개발자 모드', 'lblPauseBackgroundSettings':'일시정지 / 백그라운드',
        'lblMiscSettings':'기타 설정', 'chkAutoHideMenu':'메뉴 숨기기 (Alt / Esc로 복원)',
        'chkDisplayTitleBarInfo':'제목 표시줄에 화면 정보 표시',
        'chkConfirmExitResetPower':'초기화 / 전원 재시작 / 종료 전에 확인',
        'chkPauseOnMovieEnd':'입력 기록 재생이 끝나면 일시정지',
        'chkShowMovieIcons':'입력 기록 재생 / 녹화 아이콘 표시',
        'chkShowTurboRewindIcons':'빨리감기 / 되감기 아이콘 표시',
        'chkAllowBackgroundInput':'백그라운드 게임패드 입력 허용',
        'chkPauseWhenInBackground':'다른 창으로 전환하면 일시정지',
        'chkPauseInMenuAndConfig':'메뉴 / 설정창에서 일시정지',
        'chkPauseInDebugger':'디버그 도구', 'chkAutoLoadIps':'IPS / BPS 패치 자동 적용',
        'chkHidePauseOverlay':'일시정지 화면 숨기기', 'chkDisplayMovieIcons':'재생 / 기록 아이콘 표시',
        'tpgFiles':'폴더 / 파일', 'grpFileAssociations':'파일 연결', 'grpDataStorageLocation':'데이터 저장 폴더',
        'btnChangeStorageFolder':'폴더 변경...', 'grpPathOverrides':'저장 폴더 지정',
        'chkGameOverride':'게임:', 'chkAviOverride':'동영상:', 'chkScreenshotsOverride':'스크린샷:',
        'chkSaveDataOverride':'게임 세이브:', 'chkWaveOverride':'녹음:', 'chkSaveStatesOverride':'상태 저장:',
        'chkMoviesOverride':'입력 기록:', 'chkShowFullPathInRecents':'최근 게임에 전체 경로 표시',
        'chkShowFrameCounter':'프레임 수 표시', 'chkShowGameTimer':'게임 시간 표시', 'chkShowLagCounter':'지연 프레임 수 표시',
        'btnResetLagCounter':'지연 프레임 수 초기화', 'chkShowVsConfigOnLoad':'VS System 게임 실행 시 설정 표시',
        'lblFontAntialiasing':'글꼴 가장자리 처리:', 'lblRegularFont':'기본 글꼴:', 'lblMenuFont':'메뉴 글꼴:',
        'lblAdvancedMisc':'기타 설정', 'chkEnableAutoSaveState':'상태 자동 저장 간격:',
        'lblSaveStateMinutes':'분 (게임 시간)', 'lblRewind':'되감기 기록 메모리:',
        'lblRewindMinutes':'MiB (게임에 따라 기록 가능 시간 변동)',
        'tpgShortcuts':'단축키', 'lblUiDisplaySettings':'표시 설정', 'lblWindowSettings':'창 설정',
        'chkDisableMouseResize':'마우스로 창 크기를 바꾸지 않음', 'lblGameSelectionScreenSettings':'게임 선택 화면',
        'chkGameSelectionScreenResetGame':'이전 플레이를 이어가지 않고 처음부터 실행',
        'lblGameSelectionScreen':'게임 선택 화면:', 'chkDisableGameDatabase':'게임 데이터베이스 사용 안 함',
        'chkDisableHighResolutionTimer':'고해상도 타이머 사용 안 함', 'chkDisableOsd':'화면 안내 메시지 숨기기',
        'chkAlwaysOnTop':'항상 맨 위에 표시', 'lblHudDisplaySize':'화면 안내 크기:',
        'chkShowDebugInformation':'디버그 정보 표시', 'lblLastFolderUsed':'최근 사용 폴더',
    },
    'VideoConfigView': {
        'chkIntegerFpsMode':'정수 FPS 사용 (예: 60.1 대신 60 FPS)', 'chkVerticalSync':'수직 동기화',
        'lblDisplayRatio':'화면 비율:', 'lblCustomRatio':'사용자 비율:',
        'chkBilinearInterpolation':'확대 시 부드럽게 보간', 'chkUseSrgbTextureFormat':'보간 시 sRGB 사용',
        'lblFullscreenResolution':'전체화면 해상도:', 'chkFullscreenForceIntegerScale':'전체화면에서 정수 배율 유지',
        'chkUseExclusiveFullscreen':'독점 전체화면 사용', 'lblRequestedRefreshRateNtsc':'주사율 (NTSC / 60 Hz):',
        'lblRequestedRefreshRatePal':'주사율 (PAL / 50 Hz):', 'chkEnableGameSpecificOverscan':'게임별 가장자리 자르기 사용',
        'tpgPicture':'화질', 'lblPictureSettings':'기본 화질', 'lblFilterSettings':'필터 설정', 'lblVideoFilter':'필터:',
        'lblNtscBlarggSettings':'NTSC 설정 (blargg)', 'lblNtscBisqwitSettings':'NTSC 설정 (Bisqwit)',
        'trkArtifacts':'색 간섭', 'trkBleed':'색 번짐', 'trkFringing':'테두리 색 번짐',
        'chkMergeFields':'색 간섭 흔들림 줄이기', 'chkVerticalBlend':'세로 방향 혼합', 'lblNtscFilterScale':'배율:',
        'trkNtscYFilterLength':'Y 필터 (가로 흐림)', 'trkNtscIFilterLength':'I 필터 (가로 색 번짐)',
        'trkNtscQFilterLength':'Q 필터 (가로 색 번짐)', 'lblLcdGridSettings':'LCD 격자 설정',
        'trkLcdGridTopLeftBrightness':'왼쪽 위 밝기', 'trkLcdGridTopRightBrightness':'오른쪽 위 밝기',
        'trkLcdGridBottomLeftBrightness':'왼쪽 아래 밝기', 'trkLcdGridBottomRightBrightness':'오른쪽 아래 밝기',
        'mnuPresetComposite':'컴포지트', 'lblScreenRotation':'화면 회전:',
        'chkUseSoftwareRenderer':'확장 출력 경로 사용 (셰이더 지원 / 재시작 필요)',
    },
    'InputConfigView': {
        'lblDeadzone':'게임패드 축 데드존:', 'lblSensitivity':'마우스 속도:',
        'lblForceFeedbackIntensity':'게임패드 진동:', 'lblDisplayInputPorts':'입력 표시 포트:',
        'lblDisplayPosition':'입력 표시 위치:', 'chkDisplayInputHorizontally':'가로로 나열',
        'chkHidePointerForLightGuns':'광선총 사용 시 마우스 포인터 숨기기',
    },
    'EmulationConfigView': {
        'lblEmuSpeedHint':'% (0 = 최대 속도)', 'lblEmulationSpeed':'기본 실행 속도:',
        'lblTurboSpeedHint':'% (0 = 최대 속도)', 'lblTurboSpeed':'빨리감기 속도:',
        'lblRewindSpeedHint':'% (0 = 최대 속도)', 'lblRewindSpeed':'되감기 속도:',
        'lblRunAhead':'입력 지연 보정:', 'lblRunAheadFrames':'프레임 (CPU 사용량 증가)',
        'lblWrongHash':'예상한 펌웨어 파일과 다릅니다. 정상 동작하지 않을 수 있습니다.',
    },
    'ControllerConfigWindow': {
        'lblHint':'한 버튼에 키보드 / 게임패드 입력을 최대 4개까지 지정할 수 있습니다.',
    },
    'ShortcutKeysTabView': {
        'lblShortcutWarning':'동일한 키가 여러 기능에 지정되어 있습니다. 중복 지정을 확인하세요.',
    },
    'NesInputConfigView': {
        'chkAutoConfigureInput':'게임을 열 때 컨트롤러를 자동으로 선택',
        'chkAllowInvalidInput':'반대 방향 동시 입력 허용 (위+아래 / 왼쪽+오른쪽)',
        'lblLightDetectionRadius':'광선총 감지 범위:', 'grpHardware':'본체 버튼',
        'lblFourScoreConfig':'Four Score 설정', 'lblFourPlayerAdapterConfig':'4인용 어댑터 설정',
        'lblTwoPlayerAdapterConfig':'2인용 어댑터 설정', 'lblExpansionDevice':'확장 장치:', 'lblMapperInput':'카트리지:',
    },
    'SnesInputConfigView': {
        'grpMultitap':'멀티탭 설정',
        'lblKeyBinding':'키보드 / 게임패드의 동일한 입력이 여러 버튼에 지정되어 있습니다. 중복을 확인하세요.',
        'chkAllowInvalidInput':'반대 방향 동시 입력 허용 (위+아래 / 왼쪽+오른쪽)',
    },
    'AboutWindow': {
        'wndTitle':'MesenCE KO 정보', 'lblName':'Mesen Community Edition · KO R1',
        'lblWebsite':'원본 프로젝트:', 'lblVersion':'버전:', 'lblBuildDate':'코어 빌드 날짜:',
        'lblCommitId':'원본 커밋:', 'lblRuntimeVersion':'런타임:', 'grpAcknowledgements':'제작자 / 사용 구성요소',
        'lblAcknowledgeList':'Mesen 개발에 도움을 주신 제작자와 프로젝트:',
        'lblUsedSoftware':'Mesen에 사용된 오픈 소스 구성요소:',
        'lblSpecialThanks':'개발, 오류 보고, 테스트, 연구에 참여한 모든 분께 감사드립니다.',
    },
}

source = path.read_text(encoding='utf-8')
count = 0
def generic(match):
    global count
    value = html.unescape(match.group(2))
    if value in common:
        count += 1
        return match.group(1) + html.escape(common[value], quote=False) + match.group(3)
    return match.group(0)
source = re.sub(r'(<(?:Control|Value|Message)\s+ID="[^"]+">)([^<]*)(</(?:Control|Value|Message)>)', generic, source)
for form, entries in forms.items():
    pattern = r'(<Form ID="' + re.escape(form) + r'">)(.*?)(</Form>)'
    match = re.search(pattern, source, re.S)
    assert match, form
    block = match.group(2)
    for key, value in entries.items():
        p = r'(<Control ID="' + re.escape(key) + r'">)(.*?)(</Control>)'
        block, n = re.subn(p, lambda m: m.group(1)+html.escape(value, quote=False)+m.group(3), block, flags=re.S)
        assert n == 1, (form, key, n)
        count += n
    source = source[:match.start(2)] + block + source[match.end(2):]
path.write_text(source, encoding='utf-8')
print(f'Applied {count} Korean main-menu/settings labels.')
