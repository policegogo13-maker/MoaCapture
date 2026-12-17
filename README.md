# 모아캡처 (MoaCapture)

알캡처를 참고해 만든 Windows 화면 캡처 프로그램입니다. 캡처한 이미지를 **날짜별·프로젝트별 히스토리 목록**에 모아 둡니다.

## 다운로드 · 설치
1. **[설치 파일 받기](https://github.com/policegogo13-maker/MoaCapture/raw/download/MoaCapture_Setup.exe)**를 누르세요.
2. 받은 파일을 실행하세요. "Windows의 PC 보호" 창이 뜨면 **추가 정보 → 실행**을 누르면 됩니다(서명되지 않은 프로그램이라 나오는 경고).
3. 설치가 끝나면 시작 메뉴와 바탕화면에 **모아캡처**가 생깁니다. 관리자 권한은 필요 없습니다.

- 지원: Windows 10 / 11 (64비트)
- 제거: 설정 → 앱 → 모아캡처 → 제거. 캡처한 이미지는 지워지지 않습니다.
- 업데이트: 1.2.0부터는 프로그램을 켤 때 새 버전을 확인해 **자동으로 업데이트**합니다. 트레이 메뉴의 **업데이트 확인**으로 직접 확인할 수도 있습니다. 캡처 목록은 유지됩니다.

## 주요 기능
- 영역 / 창 / 전체 화면 / 지연 / 직전 영역 / **스크롤** 캡처 (Ctrl+Shift+1~6)
- 날짜·프로젝트별 히스토리, 검색, 메모, 즐겨찾기, 다른 프로그램으로 끌어다 놓기
- 편집: 펜, 형광펜, 도형, 화살표, 글자, 말풍선, 번호, 모자이크, 자르기
- 도면용: 축척 설정, 치수(m), 스케일바
- 스포이드와 색 팔레트(HEX 복사, 견본표 이미지)
- 여러 장을 격자로 한 장에 합치기

자세한 사용법은 [사용법.md](사용법.md)를 보세요.

## 직접 빌드하기
.NET 8 SDK가 필요합니다.
```
dotnet publish -c Release -o publish
```
설치 파일은 NSIS로 만듭니다: `makensis installer/setup.nsi`

## 새 버전 배포
1. `MoaCapture.csproj`의 `<Version>`과 `installer/setup.nsi`의 `VERSION`을 올립니다.
2. exe와 설치 파일을 빌드합니다.
3. `download` 브랜치에 `MoaCapture_Setup.exe`, `MoaCapture.exe`, `version.json`(version, url, sha256, size, notes)을 올립니다.
4. 실행 중인 앱들이 version.json을 보고 자동으로 업데이트합니다.
