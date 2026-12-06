# Digital Twin · Unity와 Arduino로 서보 2개 제어하기

Unity 슬라이더로 각도를 바꾸면 화면 속 3D 모델이 회전하고 Arduino Uno에 연결된 서보에도 같은 목표각을 보냅니다. 화면이 표시하는 것은 명령한 각도이며, 실물에서 측정한 각도는 아닙니다.

## 어떤 폴더를 열면 되나요?

| 목적 | 편집기에서 열 위치 | 보드에 올릴 스케치 |
| --- | --- | --- |
| 교사용 미로판 시연 | Unity Hub → 저장소 루트 | [DigitalTwin.ino](Arduino/DigitalTwin/DigitalTwin.ino) |
| 학생용 서보 실습 | Unity Hub → [lessons/ServoLesson](lessons/ServoLesson/) | [ServoLesson.ino](lessons/ServoLesson/Arduino/ServoLesson/ServoLesson.ino) |

**학생은** 저장소를 내려받아 압축을 풀고 Unity Hub에서 `lessons/ServoLesson`을 추가합니다. [수업 슬라이드(PPTX)](lessons/ServoLesson/수업슬라이드_유니티로_서보모터_움직이기.pptx) 또는 [단계별 실습서(DOCX)](lessons/ServoLesson/실습서_유니티로_서보모터_움직이기.docx)를 열고 [학생 시작 씬](lessons/ServoLesson/Assets/ServoLesson/Scenes/ServoLesson.unity)에서 시작하세요. [완성본 씬](lessons/ServoLesson/Assets/ServoLesson/Scenes/ServoLesson_완성본.unity)은 비교·시연용입니다. 별도로 새 URP 프로젝트를 만들 필요는 없습니다.

두 Unity 프로젝트의 배선은 같지만 서보1을 45도로 보내는 명령은 **시연용 `SERVO1_ANGLE:45` / 실습용 `SERVO1:45`**로 다릅니다. 프로젝트를 바꿀 때는 해당 스케치를 다시 업로드하세요.

## 교사용 시연본 처음 실행하기

1. Unity Hub에서 이 저장소의 루트 폴더를 추가하고 **Unity 6000.5.4f1**로 엽니다. 처음 열면 패키지 다운로드와 에셋 임포트에 시간이 걸립니다.
2. 전원을 끈 상태에서 서보 신호선을 각각 **D9**와 **D11**에 연결합니다. 서보 두 개에는 정격에 맞는 별도 5V 전원을 권장합니다. 외부 전원의 GND와 Uno의 GND를 공통으로 연결하세요.
3. Arduino IDE에서 **Servo** 라이브러리를 설치하고 [DigitalTwin.ino](Arduino/DigitalTwin/DigitalTwin.ino)를 엽니다. 보드를 **Arduino Uno**로 선택하고 해당 USB 포트에 업로드한 뒤 시리얼 모니터를 닫습니다. 별도 수업 프로젝트인 ServoLesson의 스케치는 명령 형식이 다릅니다.
4. Unity에서 [Scene_DT.unity](Assets/Project_DT/Scene_DT.unity)를 열고 **Play**를 누릅니다. 포트 목록에서 보드를 선택하고 **Connect**를 누릅니다. Windows는 `COM…`, macOS는 보통 `/dev/cu.usbmodem…`입니다.
5. 보드 초기화가 끝나면 LED 버튼으로 연결을 확인한 뒤 각 슬라이더를 90° 부근에서 조금씩 움직입니다. 첫 번째 슬라이더는 D9, 두 번째는 D11의 서보와 해당 3D 모델을 제어합니다.

## 소스 구성

| 경로 | 내용 |
| --- | --- |
| [Assets/Project_DT/](Assets/Project_DT/) | 시연 씬, 서보 모델·프리팹, 시리얼 및 UI 스크립트 |
| [Assets/Editor/](Assets/Editor/) | 씬 UI 연결 및 Windows 빌드 메뉴 |
| [Arduino/DigitalTwin/](Arduino/DigitalTwin/) | Unity와 통신하는 Uno 펌웨어 (9600 baud) |
| [Packages/](Packages/), [ProjectSettings/](ProjectSettings/) | 패키지 버전 및 프로젝트 설정 |

Unity 에셋과 같은 이름의 `.meta` 파일도 함께 관리합니다. 씬이 모델이나 스크립트를 찾는 데 쓰이므로 삭제하지 마세요.

## Windows 실행본 배포

Unity Hub에서 해당 에디터의 **Windows Build Support (Mono)** 모듈을 설치한 뒤 Unity 메뉴 **Tools → Digital Twin → Build Windows**를 실행합니다. 결과는 `Build/Windows/`에 생성됩니다. 학생이 Unity 없이 실행하려면 `.exe`만이 아니라 데이터 폴더와 DLL을 포함한 배포 ZIP을 풀어야 합니다. ZIP은 소스 커밋 대신 GitHub Releases에 첨부하고, 보드에는 위 스케치를 별도로 업로드하세요.

공개할 때는 서보 모델의 원본 재배포 조건을 확인하고, 포함된 폰트의 라이선스 고지를 함께 배포하세요.
