# MSFS_Panel_and_Pedestal

[한국어](#한국어) · [English](#english)

## 한국어

MSFS_PAP(MSFS Panel and Pedestal)는 MSFS 2020 기체용 독립 실행형 Windows 패널입니다. 마우스로 조작하는
스위치·레버와 시뮬레이터 팝업 디스플레이를 붙이는 슬롯이 있고, SimConnect로 시뮬레이터에 바로 연결됩니다.
첫 기체는 A320(FlyByWire A32NX)입니다.

- 실행: [`dist/MSFS_PAP/MSFS_PAP.exe`](dist/MSFS_PAP/MSFS_PAP.exe) 파일 하나만 받아서 실행하면 됩니다(설치
  필요 없음). 필요한 것은 64비트 Windows 10/11과 MSFS 2020입니다. 설정은 exe 옆의 `MSFS_PAP.ini`에 저장됩니다.
- 빌드: `MSFS_PAP\build.cmd`를 실행합니다. Windows에 들어 있는 .NET Framework 4 컴파일러만 있으면 되고,
  `MSFS_PAP\lib`의 SimConnect 라이브러리를 넣은 exe 하나(`dist\MSFS_PAP\MSFS_PAP.exe`)를 만듭니다.
- 자세한 설명: [MSFS_PAP/README.md](MSFS_PAP/README.md)

## English

MSFS_PAP (MSFS Panel and Pedestal): a stand-alone Windows panel for aircraft in MSFS 2020, with controls worked
with the mouse and slots for the sim's pop-out displays, connected to the sim over SimConnect. The first aircraft
is the A320 (FlyByWire A32NX).

- Run: download [`dist/MSFS_PAP/MSFS_PAP.exe`](dist/MSFS_PAP/MSFS_PAP.exe) alone and run it (nothing to
  install). It needs 64-bit Windows 10/11 and MSFS 2020. Settings are kept in `MSFS_PAP.ini` beside the exe.
- Build: run `MSFS_PAP\build.cmd` (needs only the .NET Framework 4 compiler that comes with Windows); it makes a
  single `dist\MSFS_PAP\MSFS_PAP.exe` with the SimConnect libraries from `MSFS_PAP\lib` inside it.
- Full description: [MSFS_PAP/README.md](MSFS_PAP/README.md)
