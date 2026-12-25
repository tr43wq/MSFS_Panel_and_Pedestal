# MSFS_PAP (MSFS Panel and Pedestal)

![MSFS_PAP A320 패널 / A320 panel](../docs/screenshot.png)

A320 패널 전체 화면: 팝업 디스플레이 4개(PFD, ND, E/WD, SD), 오버헤드 띠, 스로틀 영역  
The A320 panel in full screen: the four pop-out displays (PFD, ND, E/WD, SD), the overhead strip and the control column

[한국어](#한국어) · [English](#english)

## 한국어

MSFS 2020 기체용 독립 실행형 Windows 패널입니다. 마우스로 조작하는 스위치·레버와 시뮬레이터 팝업 디스플레이를
붙이는 슬롯이 있고, 데이터는 SimConnect로 시뮬레이터에서 바로 받아옵니다. 지금은 C172(스카이호크 G1000),
A320(FlyByWire A32NX, A320과 A320v2 패널 두 가지), A380(FlyByWire A380X), B747(Salty 747-8i)이 들어 있습니다.

앱은 기체 선택 화면으로 시작합니다. 패널이 있는 기체마다 카드가 하나씩 있어서 나중에 기체를 더 넣을 수 있습니다.
처음 실행할 때 이 화면이 나오고, 그 다음부터는 마지막으로 고른 기체를 바로 엽니다(`MSFS_PAP.ini`의 `aircraft=`).
선택 화면으로 돌아가려면 전체 화면일 때 위쪽에 나타나는 띠에서 창 모드·닫기 버튼 왼쪽의 격자 버튼을 누르거나,
오른쪽 클릭 메뉴에서 "기체 선택"을 고릅니다. 선택 화면이 떠 있는 동안 붙어 있던 팝업창은 창틀이 다시 생기고,
패널을 다시 열면 원래 슬롯으로 돌아갑니다. 카드를 클릭하면(또는 화살표 키로 고르고 Enter) 그 기체의 패널이
열리고, Esc를 누르거나 선택 화면을 닫으면 앱이 끝납니다. 기체를 추가하려면 그 기체의 패널을 만들고
`MSFS_PAP.cs`의 `Aircrafts.All`에 항목을 넣습니다. 선택 화면 아래에는 저작권 문구가 있습니다.

### A320 패널 (FlyByWire A32NX)

스로틀 영역(패널 3개)과 팝업 디스플레이 슬롯 4개(PFD, ND, E/WD, SD)로 되어 있습니다.

- 스로틀 영역의 패널 3개:
  - 추력 레버와 ENG MODE, ENG MASTER 1 / 2, 1+2·A/THR 램프, 피치 트림 휠
  - 러더 트림, 파킹 브레이크, TCAS 패널의 TRAFFIC 선택기, 스피드 브레이크, 플랩, 트랜스폰더(XPDR) 코드 창
  - RMP 1, 랜딩 기어, 오토브레이크, 브레이크 압력계, BRK FAN, A/SKID & N/W STRG
- BRK FAN은 키(클릭, HOT과 ON은 실제 패널처럼 켜짐)이고, A/SKID & N/W STRG는 위로(ON)·아래로(OFF) 끄는
  스위치입니다. TRAFFIC(THRT / ALL / ABV / BLW)은 좌우로 끌면 돌아가고, 위치 글자를 클릭하면 그 위치로 바로
  갑니다. 스피드 브레이크 레버가 RET(0)에 있을 때 ARMED 표시등을 클릭하면 ARMED가 켜지고 꺼집니다.
- RMP 1: ACTIVE와 STBY/CRS 창이 나란히 있고 그 사이에 전환 키, 아래에 키들이 있습니다. VHF 1 / 2 / 3은 보여 줄
  VHF를 고르고(A32NX의 RMP 1도 그렇게 설정), LOAD는 ATSU가 제안하는 주파수를 불러오며, HF 1, HF 2, AM은
  동작하지 않습니다(A32NX와 같음). SEL은 실제 패널처럼 켜집니다.
- STBY NAV: NAV는 항법 장비 튜닝을 RMP로 넘기고(A32NX와 같음), 그 뒤 VOR / ILS / ADF가 각자의 주파수를 보여
  줍니다. 전환 키는 대기 주파수를 튜닝하고(VOR 1, ILS(양쪽 RMP가 모두 NAV일 때), ADF 1) 이어서 코스(C-ddd)를
  보여 주며, 다음 전환 때 그 코스가 설정됩니다. GLS와 MLS는 A32NX처럼 808.080을 표시합니다.
- 주파수 창을 클릭하면 보이는 VHF의 주파수를 입력할 수 있습니다(VOR, ILS, ADF는 대기 주파수, 코스가 보이는
  동안은 코스). TRAFFIC 선택기 위의 XPDR 창도 같은 방식으로, 클릭해서 스쿽 코드 네 자리(0~7)를
  입력하고 Enter를 누르면 설정됩니다(8, 9는 받지 않고 빨간색으로 표시).
- 피치 트림 휠: 위아래로 끌어 돌립니다. 쥐고 있는 동안은 오토트림이 돌리려 해도 그 자리에 머물고, 놓으면 다시
  오토트림이 맡습니다.
- 러더 트림: 숫자 오른쪽의 노브는 누르고 있는 동안 NOSE L 또는 NOSE R로 돌리고(좌우로 끌거나 NOSE L / NOSE R
  위에서 마우스를 누르고 있기), 놓으면 제자리로 돌아옵니다. 숫자(버튼)를 클릭하면 트림이 0으로 돌아갑니다.
- 마우스 휠: 조작부 위에서 휠을 돌리면 한 칸씩 움직입니다. 레버는 손잡이가 아니라 홈 어디에서나 됩니다. 위로
  돌리면 레버는 위로, 다이얼은 시계 방향으로 갑니다.
  - 추력 레버: 1도씩(빠르게 돌리면 2.5도씩) CL까지, 그 위로는 FLX/MCT, TOGA. CL과 FLX/MCT에 닿으면 휠을
    잠깐 멈췄다가 다시 돌려야 넘어갑니다. 리버스는 끌어서만 넣고, 휠을 위로 돌리면 IDLE로 풀립니다.
  - 스피드 브레이크: RET, 1/4, 1/2, 3/4, FULL. RET에서 잠깐 멈췄다가 위로 돌리면 ARMED, ARMED에서 아래로 돌리면
    해제됩니다.
  - 플랩, ENG MODE, TRAFFIC: 한 위치씩
  - 피치 트림: 위로 돌리면 기수 내림 0.1도씩(빠르게 돌리면 0.5도씩). 러더 트림: 노브를 잠깐씩 돌립니다(위로
    NOSE R, 아래로 NOSE L).
  - RMP의 STBY/CRS 창: 점 왼쪽은 MHz, 오른쪽은 다음 채널(빠르게 돌리면 25 kHz씩), 코스는 1도씩(빠르게 10도씩)
  - 랜딩 기어, 파킹 브레이크, ENG MASTER, 오토브레이크, A/SKID, ACTIVE 창, XPDR 창은 잘못 돌아가면 위험하므로
    휠을 받지 않습니다.
- 각 조작 방법과 보내는 명령은 `MSFS_PAP.cs`의 "controls" 부분에 있습니다. 패널은 왼쪽 위 모서리의 손잡이로
  옮깁니다(다른 자리로, 또는 창의 반대쪽으로).
- 디스플레이 슬롯: 비어 있는 슬롯에 팝업창을 끌어다 놓으면 그 슬롯에 붙고(창틀 제거) 창을 따라 움직입니다.
  제목에 디스플레이 이름(PFD / ND / EWD / SD)이 있는 창은 알아서 자기 슬롯으로 갑니다. 붙은 창을 끌어내면 다시
  떨어집니다.
- 오버헤드 띠(디스플레이 4개 배치에서만): 위쪽에 EXT LT 스위치(STROBE, BEACON, WING, NAV & LOGO, RWY TURN OFF,
  LAND L / R, NOSE)와 객실 표시등 두 개(SEAT BELTS, NO PORTABLE ELEC DEVICE), 그 아래 띠 맨 아래까지 ECAM 컨트롤
  패널의 키(T.O CONFIG, 가드 밑의 EMER CANC, SD 페이지 키 ENG .. F CTL과 ALL, 실제 패널처럼 켜짐)가 있습니다.
  스위치는 스로틀 영역의 레버처럼 위아래로 끌고(또는 그 위에서 마우스 휠을 돌리면 한 칸씩), 키는 클릭합니다
  (EMER CANC는 첫 클릭에 가드가 열림). NAV & LOGO, NOSE, ECAM 키는 시뮬레이터가 늘 목록을 주지는 않는 A32NX
  자체 입력 이벤트가 필요 없습니다. 왼쪽 위 모서리의 손잡이로 띠를 옮깁니다: 디스플레이와 스로틀 영역 사이,
  스로틀 영역 바깥쪽, 디스플레이 바깥쪽. 디스플레이 4개는 정사각형 칸에 들어가므로, 띠는 정사각형인 A32NX
  디스플레이 옆의 검은 여백을 쓰고 디스플레이 크기는 줄지 않습니다.
- 배치는 창의 모양에 따라 정해집니다: 디스플레이 4개와 스로틀 영역, 디스플레이 2개와 스로틀 영역, 스로틀
  영역만, 또는 디스플레이 2개를 나란히 두고 추력 패널. 오른쪽 클릭 메뉴에는 전체 화면(F11), 팝업창 모두 떼기,
  스로틀 영역 순서 초기화, 스로틀 영역의 좌우 위치, 디스플레이 2개 배치에서 보여 줄 디스플레이가 있습니다.
  스로틀 영역의 순서는 처음에(그리고 초기화하면) 맨 위 랜딩 기어, 가운데 스로틀, 맨 아래 스피드 브레이크입니다.
  설정(창, 스로틀 영역의 순서와 위치, 띠의 위치)은 exe 옆 `MSFS_PAP.ini`에 저장됩니다.
- 창은 바뀐 부분만 다시 그립니다. 스로틀 영역의 세 패널과 띠는 각자 보여 주는 값이 바뀌었을 때나 마우스·키보드로
  조작할 때만 다시 그리고, 브레이크 압력처럼 늘 조금씩 흔들리는 값은 화면에서 1픽셀도 안 되는 변화를 무시합니다.
  아무것도 바뀌지 않으면 CPU를 거의 쓰지 않습니다.

### C172 패널 (Skyhawk G1000)

G1000 두 대(PFD, MFD)가 나란히 있고, 창이 세로로 길면 위아래로 놓입니다. 가운데 화면 자리가 팝업창 슬롯이고, 둘레의
버튼과 노브는 조종석의 버튼과 같은 입력 이벤트를 보냅니다. 시뮬레이터에 따로 설치할 것은 없습니다.

- 버튼: 클릭합니다. CLR(기본 지도)과 COM 전환 키(121.5)는 조종석처럼 2초 이상 누르고 있을 수도 있습니다.
- 노브: 돌릴 링(바깥쪽 또는 안쪽) 위에서 마우스 휠을 돌리면 한 칸씩 돌아갑니다. 좌우로 끌어도 되고, 바깥쪽 링은
  왼쪽·오른쪽 절반을 클릭해도 한 칸 돌아갑니다. 안쪽 노브를 클릭하면 누르기입니다(HDG는 노브 전체). ALT 노브는
  바깥쪽이 1000 ft, 안쪽이 100 ft 단위이고 누르기는 없습니다. VOL 노브도 누르기가 없고 양쪽 절반 클릭으로 돌아갑니다.
- RANGE: 휠로 확대·축소, 노브를 클릭하면 PAN, 둘레의 화살표로 지도를 옮깁니다(누르고 있으면 계속).
- 디스플레이 바로 아래 한 줄은 오디오 패널입니다(세로로 긴 창에서는 두 줄). 버튼은 클릭하고, 켜진 버튼 위에는 조종석처럼 흰 삼각형이
  표시됩니다. 오른쪽 노브는 조종사 음량(휠, 좌우로 끌기, 절반 클릭), 빨간 버튼은 DISPLAY BACKUP입니다. 이 기체의
  시뮬레이터에 기능이 없는 COM3, COM3 MIC, COM 1/2, TEL, AUX는 흐리게 그림만 있습니다.
- 그 아래에는 조종석의 스위치, 레버, 예비 계기가 있고 시뮬레이터의 상태를 그대로 보여 줍니다.
  - 클릭: 조명, FUEL PUMP, PITOT HEAT, 주차 브레이크(손잡이가 세로면 SET, 가로면 RELEASED),
    ALT STATIC AIR. MAGNETOS, WING FLAPS는 원하는 위치를 클릭합니다(휠로도 한 칸씩).
    MAGNETOS는 가로 슬라이더라 손잡이를 좌우로 끌어도 됩니다.
  - MAGNETOS의 START는 누르고 있는 동안만 시동기가 돌고, 놓으면 BOTH로 돌아갑니다.
  - THROTTLE, MIXTURE, CABIN HT, CABIN AIR, 엘리베이터 트림 휠은 위아래로 끌거나 휠을 돌립니다. MIXTURE와 CABIN
    손잡이의 가운데 버튼은 조종석처럼 레버를 움직이는 동안 들어갔다가 나옵니다. 트림 휠은 끌어서 쥐고 있는 동안
    오토파일럿이 돌리려 해도 그 자리에 머뭅니다.
  - 속도계·자세계·고도계 왼쪽 아래의 노브는 각각 TAS 눈금, 기준 막대, 기압 설정입니다(휠, 좌우로 끌기, 절반 클릭).
    자세계는 진공 압력이 낮으면 GYRO 깃발을 보여 줍니다.
  - 플랩의 파란 삼각형은 플랩의 실제 위치입니다. CABIN PWR 12V는 시뮬레이터에 기능이 없어 그림만 있습니다.
- 팝업창은 A320처럼 슬롯에 끌어다 놓습니다. 제목에 PFD / MFD가 있으면 알아서 자기 슬롯으로 갑니다.
- 창의 위치와 전체 화면 여부는 `c172.`으로 시작하는 키로 따로 저장되고, 처음에는 A320 패널이 있던 자리에 열립니다.
- 맨 위의 장식 판은 전체 화면에서 창 단추(기체 선택, 창 모드, 닫기)가 나타나는 자리라서 그 아래의 노브를 가리지 않습니다.
- G1000이 있는 기체를 찾기 전까지는 "WAITING FOR THE SKYHAWK G1000"을 보여 줍니다.

### A320v2 패널 (FlyByWire A32NX)

같은 A32NX를 다르게 배치한 패널입니다. 왼쪽은 디스플레이 4개(PFD, ND, E/WD, SD)이고 오른쪽 조작부는 자리가 모두
고정되어 있으며, 16:9 화면 전체가 창 크기에 맞춰 커지고 작아집니다. A320 패널에 있던 조작부는 조작 방법과 보내는
명령이 같습니다(끌기, 클릭, 휠, 주파수·스쿽 입력).

- 위에서 아래로: EXT LT와 INT LT 스위치 한 줄(LAND는 스위치 하나로 좌우를 함께 움직이고
  왼쪽 위치를 보여 줌) / RMP 1, ECAM 컨트롤 패널, 랜딩 기어·오토브레이크·브레이크 /
  스피드 브레이크, 추력 레버와 피치 트림, 플랩 / 기상 레이더, 파킹 브레이크, ENG 1·ENG MODE·ENG 2와 러더 트림,
  ATC·TCAS
- 추력 레버의 위치 이름(TO GA ~ 0, REV)과 피치 트림은 왼쪽에만 있습니다. ENG 1 / 2는 지금 상태(ON 또는 OFF)만 보여
  주고, 조작은 A320 패널처럼 클릭하면 켜지고 더블클릭하면 꺼집니다.
- RMP 1은 ACTIVE, STBY, 전환 키, VHF 1 / 2 / 3만 있습니다.
- ECAM 키는 실제 패널의 자리에 있고 CLR(양쪽), STS, RCL이 더 있습니다. CLR과 STS는 실제 패널처럼 켜집니다.
- ATC: MODE(STBY / AUTO / ON), SYS(1 / 2), ALT RPTG(OFF / ON), 코드 창, IDENT 버튼. TCAS: 표시 범위(THRT / ALL /
  ABV / BLW)와 모드(STBY / TA / TA/RA). ATC FAIL은 A32NX에서 램프 시험 때만 켜지므로 이 패널에서는 늘 꺼져
  있습니다.
- 기상 레이더: MULTISCAN, GCS, MODE(WX / WX+T / TURB / MAP), SYS(1 / OFF / 2), PWS. 조종석의 스위치를 같이
  움직이지만, 대부분은 A32NX가 아직 읽지 않아 화면에 달라지는 것이 없습니다.
- 다이얼과 옆으로 눕는 스위치는 위치 글자를 클릭하거나 좌우로 끌거나 휠을 돌립니다(한 칸에 한 위치, 위로 돌리면
  오른쪽).
- 이 패널에 없는 것(A320 패널에는 있음): RMP의 LOAD와 STBY NAV, 패널 자리 옮기기, 창 모양에 따라 바뀌는 배치
- 두 패널은 붙어 있던 팝업창을 서로 넘겨받습니다. 창 위치는 `MSFS_PAP.ini`에 `a320v2.`로 따로 저장되고, 처음에는
  A320 패널의 창 자리에 열립니다.

### A380 패널 (FlyByWire A380X)

위쪽에 세로로 긴(3:4) 디스플레이 슬롯 4개(PFD, ND, E/WD, SD)가 나란히 있고, 그 아래 가운데에 스로틀이 있습니다. 스로틀
왼쪽에는 오버헤드 스위치와 트림, 스피드 브레이크가, 오른쪽에는 플랩과 ECAM 키, RMP, 랜딩 기어 패널, ENG START,
파킹 브레이크가 있습니다.

- 추력 레버 4개: 손잡이를 위아래로 끕니다. 1-4 램프가 켜져 있으면(처음 상태, 클릭하면 바뀜) 네 개가 함께 움직입니다.
  손잡이로는 IDLE까지만 내려갑니다.
- 리버스: 리버서가 있는 엔진 2, 3의 레버 위에 있는 REV 레버를 잡고 IDLE 아래로 끕니다. REV 레버는 CL로
  올라가는 동안 손잡이 뒤로 들어갑니다. 엔진 1, 4는 IDLE에 남습니다.
  레버를 따로 움직일 때는 나머지 레버가 IDLE이어야 리버스가 들어가고, 리버스 중에는 다른 레버를 올릴 수 없습니다.
- 마우스 휠: A320의 추력 레버와 같습니다(CL까지 1도씩, 빠르게 2.5도씩, 그 위로 FLX/MCT, TOGA). 리버스는 휠로 넣을
  수 없고, 위로 돌리면 IDLE로 풀립니다.
- 레버 양 끝의 빨간 버튼은 A/THR 해제(누르고 있는 동안), ENG 버튼 왼쪽의 A/THR 램프는 FCU의 A/THR 키입니다.
- ENG 1~4(ENG MASTER): ON / OFF를 보여 주는 버튼입니다. 클릭하면 켜지고, 끄려면 더블 클릭합니다.
- 스피드 브레이크: 끌거나 휠을 돌립니다(휠은 1/4씩). RET에서 위로 올리거나 GND SPLRS ARMED를 클릭하면 ARMED가 되고,
  다시 내리거나 클릭하면 풀립니다.
- 플랩: 끌거나 휠을 돌립니다(한 위치씩).
- 피치 트림: A380은 휠이 아니라 스위치입니다. 위쪽 절반을 누르고 있으면 NOSE DN, 아래쪽 절반은 NOSE UP으로 움직이고,
  휠은 잠깐씩 움직입니다. 옆의 숫자는 수평안정판 각도입니다(조종석 패널에는 없는 표시).
- 러더 트림: 노브의 왼쪽·오른쪽 절반을 누르고 있으면 NOSE L / NOSE R로 움직이고, RESET은 0으로 되돌립니다. 숫자는
  조종석 표시창과 같습니다.
- 파킹 브레이크: 손잡이를 오른쪽(ON)이나 왼쪽(OFF)으로 끌거나 ON / OFF 글자를 클릭합니다. 휠은 받지 않습니다.
- 오버헤드 스위치: A320 띠에 있는 등과 표시만 있습니다. 위아래로 끌거나 휠을 돌립니다(한 위치씩). A380X의 스위치에
  맞춰 NAV와 LOGO가 나뉘고, LAND는 하나이며(RETRACT 없음), SEAT BELTS에 AUTO가 있습니다.
- ECAM 키: 페이지 키는 SD에 그 페이지를 띄우고, 떠 있는 페이지의 키를 다시 누르면 자동 선택으로 돌아갑니다(초록 줄이
  켜진 키가 띄운 페이지). STS는 STATUS가 여러 쪽이면 다음 쪽으로 넘기고, MORE는 STATUS에 더 볼 내용이 있을 때만
  동작합니다. ALL은 누르고 있는 동안 페이지를 차례로 넘기고, CLEAR는 지울 경고가 있으면 켜집니다. EMER CANC는 지금의
  A380X에 읽는 곳이 없어 눌러도 아무 일이 없습니다.
- RMP: VHF 1~3과 스쿼크만 있는 축소판입니다. STBY 창이나 SQWK 창을 클릭하고 키보드로 입력한 뒤 Enter로
  넣습니다. Backspace는 한 자리를 지우고, Esc나 다른 곳 클릭은 입력을 취소합니다. 맨 앞의 1은 생략할 수 있어 215는
  121.500이 되고, 넣을 수 없는 값은 주황색으로 남습니다. 화살표 키는 ACTIVE와 STBY를 맞바꿉니다. STBY 창의 왼쪽 절반에서
  휠을 돌리면 MHz, 오른쪽 절반에서는 kHz가 바뀝니다. VHF1~3 키는 송신 선택(초록 줄이 켜짐)이고, IDENT는 트랜스폰더 IDENT입니다.
  SQWK 아래의 STBY는 트랜스폰더가 대기 중이라는 뜻입니다. RMP 1이 꺼져 있으면 RMP 1 OFF가 나오고 동작하지 않습니다.
- 랜딩 기어 레버: 위아래로 끕니다(실수 방지를 위해 클릭과 휠은 받지 않습니다). 표시등은 노즈 기어 하나와 왼쪽 둘, 오른쪽
  둘이며, A380X가 같은 쪽 두 기어를 하나로 알려 주어 같은 쪽 둘은 함께 켜집니다.
- AUTO BRK: RTO ARM은 클릭하고, 선택 노브는 위치 이름을 클릭하거나 좌우로 끌거나 휠을 돌립니다.
- A-SKID: 위(ON)나 아래(OFF)로 끕니다.
- BRK 압력계: 조종석 계기와 같은 값(어큐뮬레이터 4000 psi, 좌우 브레이크 3000 psi까지)을 가리킵니다.
- ENG START: CRANK / NORM / IGN START. 선택 노브와 같은 방법으로 돌립니다.
- 팝업창은 제목(A380X_PFD_1, WASMINSTRUMENT(ND), A380X_EWD, SD)을 보고 알아서 자기 슬롯으로 갑니다. A380X의 MFD는
  좌우 두 대가 가로로 긴 창 하나로 나오기 때문에 슬롯이 없습니다.
- 창의 위치와 전체 화면 여부는 `a380.`으로 시작하는 키로 따로 저장됩니다. 엔진이 4개인 기체를 찾기 전까지는
  "WAITING FOR THE A380X"를 보여 줍니다.

### B747 패널 (Salty 747-8i)

왼쪽은 디스플레이 슬롯 4개(2 x 2: PFD, ND, EICAS, LOWER EICAS)이고, 오른쪽 맨 위에 외부 라이트 스위치, 그 아래에
STAB TRIM과 A/P DISENG, 라디오, 랜딩기어·오토브레이크, 그 아래에 스피드 브레이크, 추력 레버와 연료 스위치, 플랩이 있습니다. 맨 아래는 왼쪽부터
파킹 브레이크와 좌석벨트, 러더 트림(눈금판 아래에 에일러론 트림과 러더 노브), TCAS입니다.

- 라이트: LANDING OUTBD, LANDING INBD, RWY TURNOFF, TAXI, BEACON, NAV, STROBE, WING, LOGO. 실제처럼 위가 OFF, 아래가
  ON입니다. 조종석에서 좌우로 나뉜 스위치(OUTBD, INBD, RWY TURNOFF)는 하나로 좌우를 함께 켜고 끄며, 한쪽만 켜져 있어도
  ON으로 보입니다. BEACON은 LWR, OFF, BOTH이고 누른 쪽(위/아래)으로 한 칸 움직입니다. 클릭하거나 위아래로 끕니다.
- STAB TRIM: 조종간의 트림 스위치입니다. 위쪽(NOSE DN)이나 아래쪽(NOSE UP)을 누르고 있는 동안 움직이고 놓으면 멈춥니다.
  아래 숫자는 EICAS와 같은 단위의 트림 값입니다. 조종석의 스위치도 함께 움직입니다.
- A/P DISENG: 오토파일럿을 해제합니다. 글자는 오토파일럿이 켜져 있으면 초록색, 해제 경고가 떠 있으면 주황색이고, 이때 한 번
  더 누르면 경고가 꺼집니다.
- 랜딩기어: 레버를 위아래로 끕니다. 조종석처럼 지상에서는 UP으로 올라가지 않습니다.
- 오토브레이크: RTO, OFF, DISARM, 1~4, MAX AUTO. 위치 이름을 클릭하거나 노브를 좌우로 끕니다. 시뮬레이터는 DISARM과
  OFF를 구분하지 않아서, DISARM은 패널에서 골랐을 때만 DISARM으로 보입니다.
- 라디오: VHF L, C, R은 COM 1, 2, 3입니다. VHF 버튼이나 L/C/R 글자로 표시할 라디오를 고르고, 대기 주파수(아래 줄)
  위에서 휠을 돌려 맞춘 뒤 화살표 버튼으로 활성 주파수와 바꿉니다. 소수점 왼쪽에서는 1 MHz씩, 오른쪽에서는 한 채널씩
  (빠르게 25 kHz씩) 바뀝니다. MIC는 송신할 라디오를 고릅니다. 표시할 라디오는 조종석 라디오의 화면과 따로 고릅니다.
  주파수를 클릭하면 숫자를 직접 입력할 수 있습니다(대기 주파수). 점 없이 치고 Enter로 넣거나 ACT/STBY 키를 누르고,
  Esc로 취소합니다. 뒤의 0은 생략할 수 있습니다(1215 → 121.500).
- 파킹 브레이크: 손잡이를 클릭하면 걸리거나 풀립니다. 아래로 당기면 걸리고(SET) 위로 밀면 풀립니다(OFF).
- 좌석벨트: OFF, AUTO, ON. 위치 이름을 클릭하거나 노브를 좌우로 끕니다. AUTO에서는 기체가 플랩, 기어, 고도를 보고 켜고
  끕니다. 기체의 표시등이 노브와 반대로 어긋나 있으면 위치를 고를 때 함께 맞추므로 1초쯤 걸릴 수 있습니다.
- 러더 트림: 노브의 왼쪽/오른쪽 절반을 클릭하면 0.1 유닛, 누르고 있으면 초당 1 유닛(3초 뒤부터 2 유닛)씩 움직입니다. 누른 채
  반대쪽으로 끌면 방향이 바뀝니다(에일러론 트림과 STAB TRIM도 같습니다). 눈금판을 클릭하면 0이 됩니다.
  좌석벨트와 러더 트림은 조종석의 노브도 함께 돌아갑니다.
- 에일러론 트림: 스위치의 왼쪽(LEFT WING DOWN)/오른쪽(RIGHT WING DOWN) 절반을 클릭하거나 누르고 있습니다. 움직이는 양은 러더
  트림과 같습니다. 조종석처럼 두 스위치가 함께 움직입니다. 내려가는 날개 쪽에 트림 값이 보이고, 그 숫자를 클릭하면 0이 됩니다.
- TCAS: 위쪽 노브는 ABV, N, BLW, 아래쪽 노브는 STBY, XPNDR, TA, TA/RA, ALT RPTG OFF입니다. 위치 이름을 클릭하거나 노브를
  좌우로 끌면 조종석의 노브도 함께 돌아갑니다. 스쿽 코드는 디스플레이를 클릭하고 0~7 숫자 네 개를 친 뒤 Enter로 넣고, Esc로
  취소합니다.
- FUEL CONTROL: 클릭하면 RUN이 됩니다. CUTOFF는 실수로 엔진을 끄지 않도록 더블클릭하거나 아래로 끌어야 들어갑니다.
- 추력 레버 4개: 손잡이를 위아래로 끕니다. 747은 IDLE과 최대 사이에 디텐트가 없어 손잡이에 레버 위치를 %로 보여
  줍니다. 위쪽 가운데의 THR 1-4 램프가 켜져 있으면(처음 상태, 클릭하면 바뀜) 네 개가 함께 움직입니다.
- 리버스: 레버가 IDLE일 때 손잡이 위쪽(앞쪽)의 작은 리버스 레버를 잡고 아래로 끕니다. 위로 끌거나 레버를 클릭하면
  풀립니다. 공중이거나 엔진이 꺼져 있으면 기체가
  REV IDLE(10%)에서 막습니다. 함께 움직일 때는 네 레버가 모두 IDLE이어야 합니다.
- 리버스 버튼: 스로틀 쿼드런트의 리버스가 버튼이면 오른쪽 클릭 메뉴의 "리버스 버튼 지정..."에서 왼쪽, 오른쪽 버튼을 차례로
  누릅니다. TCA Quadrant Boeing이 연결돼 있고 아직 지정하지 않았으면 지상에서 패널을 켤 때 먼저 물어봅니다. 누르고 있는 동안 왼쪽은 1, 2번, 오른쪽은 3, 4번 엔진이 최대 리버스가 되고 놓으면 IDLE로 돌아갑니다. 레버가
  IDLE일 때만 걸립니다. MSFS 조작 설정에서 같은 버튼에 지정된 리버스 추력 기능은 지우는 것이 좋습니다(남아 있으면 패널이 되돌립니다. 747의 계기가 그 신호를
  처리하지 않아 좌우가 나뉘지 않고 IDLE로 돌아오지 않습니다).
- 스피드 브레이크: DN, ARM, UP. ARM 근처에 놓으면 ARM에 맞춰지고, 장전되면 ARM 글자가 초록색이 됩니다. 지상에서
  리버스를 넣으면 UP으로, 추력을 올리면 DN으로 기체가 레버를 움직입니다. FLIGHT DETENT는 표시만 있고
  걸리는 곳은 아닙니다(이 기체에 구현된 것을 찾지 못했습니다). 표시 위치는 ARM과 UP의 중간입니다.
- 플랩: 0, 1, 5, 10, 20, 25, 30.
- 마우스 휠: 추력 레버는 2%씩(빠르게 5%씩) 움직이고 IDLE에서 멈춥니다. 리버스는 휠로 넣을 수 없고, 위로 돌리면
  IDLE로 풀립니다. 스피드 브레이크는 DN, ARM, 그 다음 1/4씩, 플랩, 라이트, 랜딩기어, 오토브레이크, 좌석벨트, 파킹 브레이크는
  한 위치씩, TCAS 노브도 한 위치씩, 러더 트림과 에일러론 트림은 0.2 유닛씩, STAB TRIM은 한 번에 조금씩(위로 돌리면 NOSE DN) 움직입니다. 연료 스위치는 휠로 움직이지 않습니다.
- 오토스로틀이 레버를 움직이는 동안에는 크게 밀어야 수동 조작으로 넘어갑니다(기체의 동작).
- 팝업창은 제목(WTB748_PFD_1, WTB748_MFD_1(ND), WTB748_MFD_3(EICAS), WTB748_MFD_4(LOWER EICAS))을 보고 자기
  슬롯으로 갑니다.
- 같은 Working Title 계기를 쓰는 MSFS 기본 747-8i에서도 같은 값과 이벤트를 씁니다. 창의 위치와 전체 화면 여부는
  `b747.`으로 시작하는 키로 따로 저장되고, 747-8을 찾기 전까지는 "WAITING FOR THE 747-8"을 보여 줍니다.

### 실행

1. MSFS 2020에서 패널이 있는 기체(FlyByWire A32NX, 스카이호크 G1000, FlyByWire A380X, Salty 747-8i)를 띄웁니다.
2. `dist\MSFS_PAP\MSFS_PAP.exe`를 실행합니다(처음에는 기체를 고릅니다). 패널은 알아서 시뮬레이터에 연결되고
   (시뮬레이터를 다시 시작해도 다시 연결), 그 전까지는 "WAITING FOR MSFS2020"을 보여 줍니다. exe 하나가 앱
   전체라서 어디에 복사해도 되고, 설정은 exe 옆 `MSFS_PAP.ini`에 저장합니다. SimConnect 라이브러리가 exe 안에
   들어 있어서, 실행할 때마다 그것을(`SimConnect.cfg`와 함께) `%LOCALAPPDATA%\MSFS_PAP\run-<프로세스 id>`에
   풀어 놓고, 창이 없는 두 번째 MSFS_PAP 프로세스가 패널이 끝나면(정상 종료든 아니든) 그 폴더를 지웁니다.
   그래도 남은 폴더(두 프로세스가 모두 강제 종료되었거나 PC가 꺼진 경우)는 다음 실행 때 지워집니다.
3. 시뮬레이터에서 디스플레이를 팝업으로 띄워 슬롯에 끌어다 놓습니다.

환경 변수 `MSFS_PAP_DRYRUN`에 파일을 지정하면(테스트용) 명령을 시뮬레이터에 보내지 않고 그 파일에 쓰며,
시뮬레이터의 팝업창은 건드리지 않습니다. 이때 `MSFS_PAP_DRYRUN_POPUPS`에 프로세스 이름을 지정하면 그 프로세스의
팝업 같은 창(class AceApp, owned)을 시뮬레이터의 팝업창 대신 씁니다.

### 빌드

`MSFS_PAP\build.cmd`를 실행합니다. `MSFS_PAP.cs`(C# 5, .NET Framework 4, x64)를 컴파일해서 `MSFS_PAP\lib`의
SimConnect 라이브러리를 넣은 exe 하나(`dist\MSFS_PAP\MSFS_PAP.exe`)를 만들고, 예전 빌드가 exe 옆에 남긴
라이브러리 복사본을 지웁니다. 먼저 MSFS_PAP를 닫으세요. `build.cmd <폴더>`로 다른 폴더에 빌드할 수 있습니다.

### 파일

- `MSFS_PAP.cs`: 앱 전체. 시작 부분(모든 기체 공통: 앱, 설정, 라이브러리, 기체 목록과 선택 화면) 다음에 A320
  부분: 창, 조작(controls), 오버헤드(띠의 스위치와 키), 팝업창, sim(SimConnect), art(스로틀 영역과 오버헤드 띠의
  그림, 앱이 시작할 때 그림). 마지막 네 부분(skyhawk, a380, a320v2, b747)이 C172, A380, A320v2, B747 패널입니다
- `MSFS_PAP.ico`: 앱 아이콘(exe와 창), 빌드할 때 exe에 들어감. `icon\MakeIcon.cs`가 그립니다
- `build.cmd`: 빌드
- `lib\`: SimConnect 라이브러리(와 그것이 쓰는 C++ 런타임), 빌드할 때 exe에 들어감

### 저작권

저작권은 저작자 [github.com/tr43wq](https://github.com/tr43wq)에게 있습니다. 누구나 무료로 사용할 수 있지만, 복제본·수정본 배포, 판매, 다른 프로젝트에
넣기는 저작자의 허락이 필요합니다. 있는 그대로 제공되며 보증하지 않습니다. 자세한 내용: [LICENSE](../LICENSE)

## English

A stand-alone Windows panel for aircraft in MSFS 2020: controls worked with the mouse, and slots for the sim's
pop-out displays. Data comes straight from the sim over SimConnect. For now it has four aircraft, the C172
(Skyhawk G1000), the A320 (FlyByWire A32NX, with two panels: A320 and A320v2), the A380 (FlyByWire A380X) and the
B747 (Salty 747-8i).

The app has an aircraft picker, a card per aircraft it has a panel for, so that more can be added later. It shows
the first time, and after that the app opens the aircraft picked last at once (`aircraft=` in `MSFS_PAP.ini`).
Back to the picker: the grid button left of the window-mode and close buttons on the strip that appears at the
top in full screen, or "기체 선택" in the right-click menu. The snapped pop-outs get their frames back while the
picker is up, and go back into the same slots when the panel opens again. Click a card (or pick it with the arrow
keys and press Enter) to open that aircraft's panel; Esc or closing the picker ends the app. An aircraft is added
with its own panel and an entry in `Aircrafts.All` in `MSFS_PAP.cs`. The picker shows the copyright notice at its
bottom.

### The A320 panel (FlyByWire A32NX)

A control column and four slots for the pop-out displays (PFD, ND, E/WD, SD).

- Control column, three panels: thrust levers with ENG MODE, ENG MASTER 1 / 2, the 1+2 and A/THR lamps and the
  pitch trim wheels; rudder trim, parking brake, the TCAS panel's TRAFFIC selector, speed brake, flaps and
  the transponder (XPDR) code window; RMP 1,
  landing gear, autobrake, brake pressure, BRK FAN and A/SKID & N/W STRG. BRK FAN is a key (a click; HOT and ON
  light as on the panel), A/SKID & N/W STRG a switch dragged up (ON) or down (OFF). TRAFFIC (THRT / ALL / ABV /
  BLW) turns when dragged left or right, or straight to a position when its legend is clicked. With the speed brake
  lever at RET (0), a click on its ARMED light arms or disarms the spoilers. RMP 1 shows ACTIVE
  and STBY/CRS side by side with the transfer key between them, and its keys under them: VHF 1 / 2 / 3 pick the
  VHF it shows (and set the A32NX's RMP 1 to it), LOAD loads the frequency the ATSU offers, HF 1, HF 2 and AM do
  nothing (as in the A32NX); SEL lights as on the panel. STBY NAV: NAV hands the navaids' tuning to the RMP (as in
  the A32NX), then VOR / ILS / ADF show their frequencies; the transfer key tunes the standby one (VOR 1, ILS (with
  NAV on both RMPs), ADF 1) and then shows the course (C-ddd), which the next transfer sets. GLS and MLS show
  808.080, as in the A32NX. A click on a window lets a frequency be typed for the VHF shown (for VOR, ILS and ADF
  the standby one, or the course while it is shown). The XPDR window over the TRAFFIC selector works the
  same way: a click, a squawk of four digits 0 .. 7 (8 and 9 are not taken and show red), Enter sets it. The
  pitch trim wheels are dragged up and down; while held they stay where they are, whatever the autotrim does, and
  it takes over again when they are let go. The rudder trim knob right of its number turns NOSE L or
  NOSE R while held (drag it left or right, or hold the mouse down on NOSE L / NOSE R) and springs back when let
  go; a click on the number (a button) sets the trim back to 0. How each control is worked and what it sends: the
  "controls" section of `MSFS_PAP.cs`. A panel is moved by the grip in its top-left corner (into another place, or
  to the other side of the window).
- Mouse wheel: turned over a control it moves it a step a notch; a lever takes it anywhere over its slot, not only
  on the handle. Up moves a lever up and a dial clockwise.
  - Thrust levers: 1 degree (2.5 when spun quickly) up to CL, then FLX/MCT and TOGA. At CL and FLX/MCT the
    wheel has to rest for a moment before it goes on. Reverse is only set by dragging; the wheel up takes it out, to
    IDLE.
  - Speed brake: RET, 1/4, 1/2, 3/4, FULL. Up at RET, after a moment's rest, arms; down when armed disarms.
  - Flaps, ENG MODE, TRAFFIC: a position.
  - Pitch trim: up is nose down, 0.1 degree (0.5 when spun quickly). Rudder trim: turns the knob for a moment (up
    NOSE R, down NOSE L).
  - The RMP's STBY/CRS window: MHz left of the point, the next channel right of it (25 kHz when spun quickly); a
    course 1 degree (10 when spun quickly).
  - Landing gear, parking brake, ENG MASTER, autobrake, A/SKID, the ACTIVE window and the XPDR window do not take the
    wheel, since a stray notch there would do harm.
- Display slots: a pop-out window dropped onto a free slot is snapped into it (frame removed) and follows the
  window; one whose title names its display (PFD / ND / EWD / SD) goes to its slot by itself. Dragging a
  snapped one away takes it out again.
- Overhead strip (four-display layout only): the EXT LT switches (STROBE, BEACON, WING, NAV & LOGO, RWY TURN OFF,
  LAND L / R, NOSE) and two cabin signs (SEAT BELTS, NO PORTABLE ELEC DEVICE), at the top; under them the ECAM
  control panel's keys (T.O CONFIG, EMER CANC under its guard, and the SD page keys ENG .. F CTL and ALL, lit as
  the panel lights them), down to the bottom of the strip. Drag a switch up or down as the column's
  levers (or turn the mouse wheel over it for one position); click a key (EMER CANC: a first click lifts its
  guard). NAV & LOGO, NOSE and the ECAM keys do not need the A32NX's own input events, which the sim does not
  always list. The grip in its top-left corner moves the strip:
  between the displays and the column, beside the column's outer side, or beside the displays' outer side. The
  four displays sit in square cells, so the strip takes the black margins beside the square A32NX displays and
  the displays keep their size.
- The window's shape picks the layout: four displays and the column, two displays and the column, the column
  alone, or two displays side by side and the thrust panel. Right-click for full screen (F11), releasing all
  pop-outs, resetting the column's order, its side, and which two displays the two-display layouts show. The
  column's order starts (and resets to) landing gear at the top, thrust in the middle and speed brake at the
  bottom. Settings (the window, the column's order and side, the strip's place) are kept in `MSFS_PAP.ini` next
  to the exe.
- The window repaints only what changed: each of the column's three panels and the strip is drawn again only when
  a value it shows changes (values that drift all the time, as brake pressures, are kept to under a pixel of what
  is drawn), or under the mouse. Nothing changing, it uses next to no CPU.

### The C172 panel (Skyhawk G1000)

Two G1000 units, PFD and MFD, side by side, or one above the other in a tall window. The screen of each is a slot for
its pop-out; the keys and knobs round it send the same input events as the cockpit's. Nothing has to be installed in
the sim.

- Keys: a click. CLR (default map) and the COM transfer key (121.5) can also be held for 2 s, as in the cockpit.
- Knobs: the mouse wheel over a ring, outer or inner, turns that ring one step a notch. So does dragging it left or
  right, or a click on the left or right half of an outer ring. A click on the inner knob pushes it (HDG: anywhere on
  the knob). ALT: the outer ring by 1000 ft, the inner by 100 ft, no push. VOL has no push either; a click on either
  half turns it.
- RANGE: the wheel zooms, a click on the knob is PAN, the arrows round it move the map (again while held).
- The row right under the displays is the audio panel (two rows in a tall window). Its keys are clicked; one that is on has a white
  triangle over it, as in the cockpit. The knob at the right is the pilot's volume (the wheel, dragging left or right,
  or a click on either half) and the red button is DISPLAY BACKUP. COM3, COM3 MIC, COM 1/2, TEL and AUX have no
  function in the sim's aircraft and are only drawn, dimmed.
- Under it are the cockpit's switches, levers and standby instruments, showing what the sim says.
  - A click: the lights, FUEL PUMP, PITOT HEAT, the parking brake (its handle stands upright when set and lies across
    when released), ALT STATIC AIR. MAGNETOS and WING FLAPS go to the position clicked, or a step a notch of
    the wheel. MAGNETOS is a slider and can also be dragged left or right.
  - START on the MAGNETOS runs the starter while it is held; let go, the key returns to BOTH.
  - THROTTLE, MIXTURE, CABIN HT, CABIN AIR and the elevator trim wheel are dragged up and down, or turned with the
    mouse wheel. The button in the knobs of the MIXTURE and the CABIN levers goes in while they are moved, as in the
    cockpit. The trim wheel, dragged and held, stays where it is, whatever the autopilot trims.
  - The knobs at the lower left of the airspeed indicator, attitude indicator and altimeter set the TAS scale, the
    reference bars and the pressure (the wheel, dragging left or right, or a click on either half). The attitude
    indicator shows a GYRO flag while the vacuum is low.
  - The blue triangle by the flap lever is where the flaps are. CABIN PWR 12V has no function in the sim and is only
    drawn.
- Pop-outs are dropped onto the slots as on the A320; one whose title has PFD or MFD goes to its slot by itself.
- The window's place and full screen are kept under keys of its own (`c172.`); the first time it opens where the
  A320's panel was.
- The plate at the top is where the window buttons (aircraft picker, window mode, close) appear in full screen, so
  that they do not cover the knobs under it.
- Until an aircraft with the G1000 is found it shows "WAITING FOR THE SKYHAWK G1000".

### The A320v2 panel (FlyByWire A32NX)

Another layout for the same A32NX. The four displays (PFD, ND, E/WD, SD) are on the left; on the right every control has
one fixed place, and the whole 16:9 picture scales with the window. What the A320 panel has too is worked the same way
and sends the same commands (dragging, clicks, the wheel, typing a frequency or a squawk).

- From top to bottom: the EXT LT and INT LT switches in one row (one LAND switch moves the left and right
  ones together and shows the left one's position) / RMP 1, the ECAM control panel, landing gear with
  autobrake and brakes / speed brake, thrust levers with the pitch trim, flaps / weather radar, parking brake, ENG 1,
  ENG MODE and ENG 2 over the rudder trim, ATC and TCAS.
- The thrust levers' positions (TO GA .. 0, REV) and the pitch trim are on the left only. ENG 1 / 2 show their state only,
  ON or OFF; as in the A320 panel a click is on and a double click off.
- RMP 1 has ACTIVE, STBY, the transfer key and VHF 1 / 2 / 3 only.
- The ECAM keys are where the cockpit's panel has them, with CLR (on both sides), STS and RCL added. CLR and STS light
  as in the cockpit.
- ATC: MODE (STBY / AUTO / ON), SYS (1 / 2), ALT RPTG (OFF / ON), the code's window and the IDENT button. TCAS: traffic
  (THRT / ALL / ABV / BLW) and mode (STBY / TA / TA/RA). ATC FAIL lights in the A32NX only in the lamp test, so here it
  is always dark.
- Weather radar: MULTISCAN, GCS, MODE (WX / WX+T / TURB / MAP), SYS (1 / OFF / 2) and PWS. They move the cockpit's own
  switches, but most of them are not read by the A32NX yet, so nothing changes on the displays.
- The selectors, and the switches that lie to a side: click a position's name, drag left or right, or turn the wheel
  (a position a notch, up to the right).
- Not in this panel (the A320 panel has them): the RMP's LOAD and STBY NAV, moving the panels about, and layouts that
  follow the window's shape.
- The two panels hand their pop-outs on to each other. The window's place is kept in `MSFS_PAP.ini` under `a320v2.`; the
  first time it opens where the A320 panel's window was.

### The A380 panel (FlyByWire A380X)

Four upright (3:4) display slots, PFD, ND, E/WD and SD, in a row, and the thrust levers under them in the middle, with
the overhead switches, the trims and the speed brake on their left and the flaps, the ECAM keys, the RMP, the landing gear
panel, ENG START and the parking brake on their right.

- Thrust levers: dragged up and down by the handle, all four together while the 1-4 lamp is lit (as at start; a click
  toggles it). By the handle they stop at IDLE.
- Reverse: the REV levers on levers 2 and 3, the engines with a reverser, dragged on below IDLE (from
  IDLE to CL they go in behind the handles); engines 1 and 4 stay
  at IDLE. A lever moved alone goes into reverse only with the others at IDLE, and none goes forward meanwhile.
- Mouse wheel: as the A320's thrust levers. It never sets reverse; turned up it takes it out, to IDLE.
- The red buttons at the ends disconnect the A/THR while held; the A/THR lamp, left of
  the ENG buttons, is the FCU's A/THR key.
- ENG 1 .. 4 (ENG MASTER): buttons that show ON or OFF; a click turns one on, a double click off.
- Speed brake: dragged, or a quarter a notch of the mouse wheel. Pulled up at RET, or with a click on GND SPLRS ARMED, it
  arms; moved down or clicked again it disarms.
- Flaps: dragged, or a position a notch of the wheel.
- Pitch trim: a switch in the A380, not a wheel. Its upper half held is NOSE DN, its lower half NOSE UP; the mouse wheel
  moves it for a moment. The number beside it is the stabilizer's angle (the cockpit's panel has none).
- Rudder trim: the knob's left or right half held is NOSE L or NOSE R; RESET puts it back to 0. The window shows what the
  cockpit's does.
- Parking brake: the handle dragged right (ON) or left (OFF), or a click on ON or OFF. It does not take the wheel.
- Overhead switches: only the lights and signs the A320's strip has. Dragged up or down, or a position a notch of the
  wheel. As in the A380X, NAV and LOGO are two switches, LAND is one (no RETRACT) and SEAT BELTS has AUTO.
- ECAM keys: a page key puts its page on the SD, and pressed again gives it back to the automatic choice (the key of the
  page asked for has a green line). STS turns to the next page when STATUS has several, and MORE works only when STATUS
  has more to show. ALL held goes through the pages; CLEAR is lit while there is a warning to clear. EMER CANC does
  nothing yet, as nothing in the A380X reads it.
- RMP: a reduced one, with VHF 1 .. 3 and the squawk. Click a STBY window or the SQWK window, type on the
  keyboard, and Enter sets it; Backspace takes a digit back, Esc or a click elsewhere drops it. The leading 1
  can be left out (215 is 121.500); what cannot be set stays, in amber. The arrows key swaps ACTIVE and STBY. The mouse
  wheel over a STBY window's left half changes the MHz, over its right half the kHz. VHF1 .. 3 select what transmits (a
  green line), IDENT is the transponder's, and STBY under SQWK says the transponder is on standby. With RMP 1 off it shows
  RMP 1 OFF and does nothing.
- Landing gear lever: dragged up or down; it takes neither a click nor the wheel. The lights are the nose gear and two for
  each side, which light together, as the A380X gives one position for a side.
- AUTO BRK: a click on RTO ARM; the selector by a click on a position's name, dragged left or right, or with the wheel.
- A-SKID: dragged up (ON) or down (OFF).
- BRK gauge: what the cockpit's gauge shows (the accumulator to 4000 psi, the left and right brakes to 3000).
- ENG START: CRANK / NORM / IGN START, worked as the selector.
- Pop-outs go to their slots by their titles (A380X_PFD_1, WASMINSTRUMENT (the ND), A380X_EWD, SD). The MFD has no slot:
  the A380X's two MFDs pop out as one wide window.
- The window's place and full screen are kept under keys of its own (`a380.`). Until an aircraft with four engines is
  found it shows "WAITING FOR THE A380X".

### The B747 panel (Salty 747-8i)

Four display slots on the left (2 x 2: PFD, ND, EICAS, LOWER EICAS); on the right the exterior lights along the top,
under them the stabilizer trim with the autopilot disengage button, the radio and the landing gear with the autobrake, then the speed brake, the thrust levers with the fuel
control switches and the flaps, and at the bottom, from the left, the parking
brake over the seat belts, the rudder trim (its scale over the aileron trim and the rudder knob) and TCAS.

- Lights: LANDING OUTBD, LANDING INBD, RWY TURNOFF, TAXI, BEACON, NAV, STROBE, WING, LOGO. As in the aircraft, OFF is up
  and ON down. Where the cockpit has a left and a right switch (OUTBD, INBD, RWY TURNOFF) one works both, and shows ON
  with either lit. BEACON has LWR, OFF and BOTH, and goes a position towards the half clicked. Click them, or drag them.
- STAB TRIM: the yoke's trim switch. It trims while its upper half (NOSE DN) or lower half (NOSE UP) is held and stops when
  let go. The value under it is in the EICAS's units. The cockpit's switch moves along.
- A/P DISENG: disengages the autopilot. Its name is green while the autopilot is on, and amber while the disengage warning is
  up, which another click cancels.
- Landing gear: the lever is dragged. As in the cockpit it does not go to UP on the ground.
- Autobrake: RTO, OFF, DISARM, 1 to 4, MAX AUTO: click a position's name, or drag the knob left or right. The sim does not
  tell DISARM from OFF, so DISARM shows only when it was chosen on the panel.
- Radio: VHF L, C and R are COM 1, 2 and 3. The VHF key, or the letters L, C and R, choose the one shown; the wheel over
  the standby frequency (the lower line) tunes it, 1 MHz a notch left of the point and a channel (25 kHz when spun
  quickly) right of it; the arrow key swaps it with the active one. MIC chooses the radio to transmit on. The radio
  shown is the panel's own choice, apart from the cockpit radio's display. A click on the frequency lets you type the
  standby one: digits without the point, then Enter or the ACT/STBY key; Esc drops it. Zeros at the end may be left out
  (1215 is 121.500).
- Parking brake: a click on the handle sets or releases it; pulled down it is set (SET), pushed up released (OFF).
- Seat belts: OFF, AUTO, ON: click a position's name, or drag the knob left or right. At AUTO the aircraft works the signs
  by its flaps, gear and altitude. If the aircraft's signs are out of step with the knob, choosing a position puts them
  right, which can take a second or so.
- Rudder trim: a click on the knob's left or right half is 0.1 unit, and it goes on while held, a unit a second (two after three seconds). Dragged back while held, it turns the other way (so do
  the aileron trim and STAB TRIM). A click on the scale
  sets it to 0. The cockpit's own seat belt and rudder trim knobs turn along.
- Aileron trim: a click on the switches' left half (LEFT WING DOWN) or right half (RIGHT WING DOWN), or holding it, by the
  same amounts as the rudder trim. As in the cockpit the two switches move together. The value stands on the side of the
  wing that goes down; a click on it sets it to 0.
- TCAS: ABV, N, BLW on the upper knob, STBY, XPNDR, TA, TA/RA, ALT RPTG OFF on the lower one: click a position's name, or
  drag the knob left or right; the cockpit's knobs turn along. For the squawk, click the display, type four digits 0 to 7
  and press Enter; Esc drops it.
- FUEL CONTROL: a click goes to RUN. CUTOFF takes a double click or a drag down, so that a stray click stops no engine.
- Four thrust levers, dragged by their handles. The 747 has no detents between IDLE and full, so a handle shows the
  lever's place in percent. While the THR 1-4 lamp at the top is lit (at first it is; a click toggles it) all four move together.
- Reverse: with the lever at IDLE, the small reverse lever in front of (above) its handle is pulled down. Pushed up, or clicked, it goes back. In the air, or with the engine
  stopped, the aircraft holds it at REV IDLE (10 %). Moved together, all four levers have to be at IDLE.
- Reverse buttons: with a throttle quadrant whose reverse is a button, choose "리버스 버튼 지정..." (choose the reverse
  buttons) in the right-click menu and press the left and then the right one. With a TCA Quadrant Boeing and none chosen
  yet, the panel asks by itself when it starts on the ground. While held, the left gives engines 1 and 2 full
  reverse and the right 3 and 4; let go, they return to IDLE. It takes the levers at IDLE. Better remove the reverse thrust
  function from these buttons in the sim's controls (left there, the panel undoes what it does): the 747's avionics do not handle what it sends, so it neither tells left
  from right nor returns to IDLE.
- Speed brake: DN, ARM, UP. Put down near ARM it goes to ARM, whose name turns green when the spoilers are armed. On the
  ground the aircraft moves the lever itself: to UP with reverse, to DN with thrust. FLIGHT DETENT is only
  marked, midway from ARM to UP: no such detent was found in this aircraft.
- Flaps: 0, 1, 5, 10, 20, 25, 30.
- Mouse wheel: a thrust lever 2 % a notch (5 when spun quickly), stopping at IDLE; never into reverse, but up out of it
  to IDLE. The speed brake DN, ARM and then a quarter a notch, the flaps, the lights,
  the gear lever, the autobrake, the seat belts, the parking brake and the TCAS knobs a position a notch, the rudder and aileron trims 0.2 unit, the stabilizer trim a little (up is NOSE DN); the fuel control
  switches do not answer the wheel.
- While the autothrottle moves the levers, one has to be pushed far before manual control takes over (the aircraft's doing).
- Pop-outs go to their slots by their titles: WTB748_PFD_1, WTB748_MFD_1 (the ND), WTB748_MFD_3 (EICAS), WTB748_MFD_4
  (LOWER EICAS).
- The sim's own 747-8i, with the same Working Title avionics, takes the same values and events. The window's place and
  full screen are kept under keys of its own (`b747.`). Until a 747-8 is found it shows "WAITING FOR THE 747-8".

### Running

1. Start MSFS 2020 with an aircraft it has a panel for (the FlyByWire A32NX, the Skyhawk G1000, the
   FlyByWire A380X or the Salty 747-8i).
2. Run `dist\MSFS_PAP\MSFS_PAP.exe` (the first time, pick the aircraft). The panel connects by itself (again after the
   sim restarts) and shows "WAITING FOR MSFS2020" until then. The exe is the whole app and can be copied anywhere;
   it keeps its settings in `MSFS_PAP.ini` beside itself. It carries the SimConnect libraries: each run writes
   them (with its `SimConnect.cfg`) to `%LOCALAPPDATA%\MSFS_PAP\run-<process id>`, and a second, windowless
   MSFS_PAP process deletes that folder once the panel has ended, closed or not. A folder left anyway (both
   processes killed, the PC switched off) is deleted when the panel next starts.
3. Pop out the displays in the sim and drop them onto the slots.

With the environment variable `MSFS_PAP_DRYRUN` set to a file (for tests), the app writes its commands there
instead of sending them, and leaves the sim's pop-out windows alone. `MSFS_PAP_DRYRUN_POPUPS` can then name a
process whose pop-out-like windows (class AceApp, owned) stand in for the sim's.

### Building

Run `MSFS_PAP\build.cmd`: it compiles `MSFS_PAP.cs` (C# 5, .NET Framework 4, x64) into a single
`dist\MSFS_PAP\MSFS_PAP.exe` with the SimConnect libraries from `MSFS_PAP\lib` embedded in it, and removes copies
of them that older builds left beside the exe. Close MSFS_PAP first. `build.cmd <folder>` builds into another
folder.

### Files

- `MSFS_PAP.cs`: the whole app, in sections: start (common to all aircraft: the app, settings, libraries, the
  aircraft list and picker), then the A320's: window, controls, overhead (the strip's switches and keys), pop-out
  windows, sim (SimConnect), art (the images of the column and the overhead strip, drawn when the app starts); the
  last four sections (skyhawk, a380, a320v2, b747) are the C172's, the A380's, the A320v2's and the B747's panels
- `MSFS_PAP.ico`: the app's icon (the exe's and the windows'), embedded in the exe by the build; drawn by
  `icon\MakeIcon.cs`
- `build.cmd`: the build
- `lib\`: the SimConnect libraries (and the C++ runtime they use), embedded in the exe by the build

### Copyright

Copyright (c) 2026 [github.com/tr43wq](https://github.com/tr43wq). Free for anyone to use; distributing copies or modified versions, selling it, or
including it in another project requires the author's permission. Provided as is, without warranty. Details:
[LICENSE](../LICENSE)
