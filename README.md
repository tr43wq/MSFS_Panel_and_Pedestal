# MSFS_Panel_and_Pedestal

![MSFS_PAP A320 패널 / A320 panel](docs/screenshot.png)

A320 패널 전체 화면: 팝업 디스플레이 4개(PFD, ND, E/WD, SD), 오버헤드 띠, 스로틀 영역  
The A320 panel in full screen: the four pop-out displays (PFD, ND, E/WD, SD), the overhead strip and the control column

[한국어](#한국어) · [English](#english)

## 한국어

MSFS_PAP(MSFS Panel and Pedestal)는 MSFS 2020 기체용 독립 실행형 Windows 패널입니다. 마우스로 조작하는
스위치·레버와 시뮬레이터 팝업 디스플레이를 붙이는 슬롯이 있고, SimConnect로 시뮬레이터에 바로 연결됩니다.
기체는 C172(스카이호크 G1000), A320(FlyByWire A32NX, 배치가 다른 A320과 A320v2 패널 두 가지),
A380(FlyByWire A380X), B747(Salty 747-8i)입니다.

- 실행: [`dist/MSFS_PAP/MSFS_PAP.exe`](dist/MSFS_PAP/MSFS_PAP.exe) 파일 하나만 받아서 실행하면 됩니다(설치
  필요 없음). 필요한 것은 64비트 Windows 10/11과 MSFS 2020입니다. 설정은 exe 옆의 `MSFS_PAP.ini`에 저장됩니다.
- 빌드: `MSFS_PAP\build.cmd`를 실행합니다. Windows에 들어 있는 .NET Framework 4 컴파일러만 있으면 되고,
  `MSFS_PAP\lib`의 SimConnect 라이브러리를 넣은 exe 하나(`dist\MSFS_PAP\MSFS_PAP.exe`)를 만듭니다.
- 자세한 설명: [MSFS_PAP/README.md](MSFS_PAP/README.md)

### 저작권

저작권은 저작자 [github.com/tr43wq](https://github.com/tr43wq)에게 있습니다. 누구나 무료로 사용할 수 있지만, 복제본·수정본 배포, 판매, 다른 프로젝트에
넣기는 저작자의 허락이 필요합니다. 있는 그대로 제공되며 보증하지 않습니다. 자세한 내용: [LICENSE](LICENSE)

## English

MSFS_PAP (MSFS Panel and Pedestal): a stand-alone Windows panel for aircraft in MSFS 2020, with controls worked
with the mouse and slots for the sim's pop-out displays, connected to the sim over SimConnect. Its aircraft are
the C172 (Skyhawk G1000), the A320 (FlyByWire A32NX, with two panels laid out differently: A320 and A320v2),
the A380 (FlyByWire A380X) and the B747 (Salty 747-8i).

- Run: download [`dist/MSFS_PAP/MSFS_PAP.exe`](dist/MSFS_PAP/MSFS_PAP.exe) alone and run it (nothing to
  install). It needs 64-bit Windows 10/11 and MSFS 2020. Settings are kept in `MSFS_PAP.ini` beside the exe.
- Build: run `MSFS_PAP\build.cmd` (needs only the .NET Framework 4 compiler that comes with Windows); it makes a
  single `dist\MSFS_PAP\MSFS_PAP.exe` with the SimConnect libraries from `MSFS_PAP\lib` inside it.
- Full description: [MSFS_PAP/README.md](MSFS_PAP/README.md)

### Copyright

Copyright (c) 2026 [github.com/tr43wq](https://github.com/tr43wq). Free for anyone to use; distributing copies or modified versions, selling it, or
including it in another project requires the author's permission. Provided as is, without warranty. Details:
[LICENSE](LICENSE)
