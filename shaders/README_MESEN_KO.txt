Mesen KO R2 셰이더 폴더 · 2026-11-23
==================================

RetroArch의 shaders_glsl / shaders_slang 폴더를 여기에 복사하세요.
원래 하위 폴더와 참조 파일을 함께 유지해야 합니다.
설정 → 셰이더 / CRT 출력 → 목록 새로고침에서 확인할 수 있습니다.
GPU 셰이더 사용을 켜고 프리셋을 선택한 뒤 적용하세요.

지원 파일: .glsl, .glslp, .slang, .slangp.
프리셋이 있으면 .glslp / .slangp를 선택하세요.
개별 셰이더 파일은 단일 패스이므로 전체 프리셋과 결과가 다를 수 있습니다.
구형 .cg / .cgp는 지원하지 않습니다.

GLSL은 최대 64패스, LUT, 이전 입력 프레임, 피드백, include,
#reference, 배율, mipmap 및 sRGB 중간 화면을 처리합니다.
Slang은 동봉된 librashader 런타임을 사용합니다.
GPU가 지원하지 않는 기능이나 에뮬레이터 메모리 import 등을 요구하는
파일은 적용되지 않을 수 있습니다. 모든 프리셋의 호환성을 보장하지 않습니다.

조절값은 프리셋별로 기억합니다. 다른 이름으로 프리셋을 저장할 수도 있습니다.
CRT Mattias는 첨부된 원본 GLSL과 연결 프리셋을 함께 제공합니다.
화면 곡률(CURVATURE), 주사선 이동 속도(SCANSPEED)를 조절할 수 있습니다.

Real CRT Phosphor v1.4.3 기본 제공 파일은 건군(gunkun)의 원본 수식,
14패스 및 피드백을 유지한 기존 GLSL 변환본입니다.
이 파일들의 원작자 LICENSE.txt / LICENSE_KR.txt를 함께 보존하세요.
해당 셰이더의 비상업 이용 조건은 Mesen 본체의 라이선스와 구분됩니다.

실패한 파일/패스는 설정창에 표시하고, 상세 기록은 설정 폴더의
Mesen-KO-shader.log에 남깁니다. 마지막 정상 출력 또는 원본 화면으로 복구합니다.
전체 사용법과 검증 범위: 상위 폴더의 README_KO_R2.txt, QA_KO_R2.txt.
