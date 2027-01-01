Mesen KO Windows x64 구성요소 고지

Mesen 본체와 수정 소스는 GPL 3 이상입니다. 원본 README, GPL 본문, About의 저작자 고지를 mesen-upstream에 보존했습니다.
.NET 및 Avalonia/Skia 등의 고지는 실제 Windows 배포 파일의 의존성 목록을 기준으로 모았습니다.
원래 NuGet 메타데이터와 포함된 라이선스/고지 파일을 그대로 복사했고, 필요한 소스 라이선스는 메타데이터의 저장소와 커밋을 기준으로 추가했습니다.

shaders 폴더는 별도 파일로 제공됩니다. 그 파일들의 라이선스는 Mesen 본체와 구분됩니다.
Gens KO 샘플 셰이더: GPL2. CRT-Pi: 원래 GPL2 이상 고지.
Real CRT Phosphor 1.4.3: 건군(gunkun)의 별도 비상업 이용 조건. 원본 LICENSE.txt / LICENSE_KR.txt를 보존해야 합니다.
CRT Mattias: 사용자 첨부 원본을 그대로 보존했습니다. shaders/CRT_MATTIAS_NOTICE.txt 참조.

R2의 Slang 출력은 librashader 0.12를 사용합니다. MPL 2.0 본문, C API 헤더의
별도 MIT 고지, 정확한 소스 버전과 의존 구성요소 고지를 librashader에 보존했습니다.
Microsoft VC / D3DX / DXC 런타임의 원문 고지와 출처도 각각의 폴더에 있습니다.
실행 압축에는 필요한 DLL을 함께 넣었으며, 별도 설치 프로그램은 포함하지 않습니다.

INDEX.md: 구성요소/버전/저장소/고지 위치
inventory.json: 실제 배포 의존성과 원본 메타데이터
SHA256SUMS.txt: 고지 파일 무결성 목록
