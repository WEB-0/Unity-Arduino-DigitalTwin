/*
 * ServoLesson.ino — 유니티와 짝을 이루는 아두이노 스케치
 *
 * [배선]
 *   서보1 신호선(주황/노랑) -> 9번 핀
 *   서보2 신호선            -> 11번 핀   (확장 과제용, 없어도 됨)
 *   서보 빨간선 -> 5V,  갈색/검정선 -> GND
 *
 * [통신 규칙 = 프로토콜]
 *   유니티가 보내는 것:
 *      SERVO1:45     -> 서보1을 45도로
 *      SERVO2:120    -> 서보2를 120도로
 *   아두이노가 답하는 것:
 *      READY         -> 스케치가 시작됨
 *      OK:SERVO1=45  -> 명령을 처리함
 *      ERR:...       -> 모르는 명령
 *
 *   ※ 프로토콜은 "양쪽이 합의한 약속"입니다.
 *      명령을 새로 만들려면 아두이노와 유니티 양쪽을 모두 고쳐야 합니다.
 *
 * [확인 방법]
 *   업로드 후 시리얼 모니터(9600 baud)를 열고 아래를 직접 입력해 보세요.
 *      SERVO1:0     엔터
 *      SERVO1:180   엔터
 *   서보가 움직이면 하드웨어는 정상입니다.
 *   ※ 확인이 끝나면 시리얼 모니터를 반드시 닫으세요.
 *      열려 있으면 유니티가 포트를 못 엽니다.
 */

#include <Servo.h>

const int PIN_SERVO1 = 9;
const int PIN_SERVO2 = 11;

Servo servo1;
Servo servo2;

String buffer = "";

void setup() {
  Serial.begin(9600);

  servo1.attach(PIN_SERVO1);
  servo2.attach(PIN_SERVO2);

  // 가운데(90도)에서 시작 — 유니티 쪽 초기값과 맞춤
  servo1.write(90);
  servo2.write(90);

  buffer.reserve(24);
  Serial.println("READY");
}

void loop() {
  while (Serial.available() > 0) {
    char c = (char)Serial.read();

    if (c == '\r') continue;      // 윈도우/맥 줄바꿈 차이 흡수

    if (c == '\n') {
      handleCommand(buffer);
      buffer = "";
    } else if (buffer.length() < 20) {
      buffer += c;
    } else {
      buffer = "";               // 너무 길면 버림
    }
  }
}

void handleCommand(String cmd) {
  cmd.trim();
  if (cmd.length() == 0) return;

  if (cmd.startsWith("SERVO1:")) {
    int angle = cmd.substring(7).toInt();
    angle = constrain(angle, 0, 180);
    servo1.write(angle);
    Serial.print("OK:SERVO1=");
    Serial.println(angle);
    return;
  }

  if (cmd.startsWith("SERVO2:")) {
    int angle = cmd.substring(7).toInt();
    angle = constrain(angle, 0, 180);
    servo2.write(angle);
    Serial.print("OK:SERVO2=");
    Serial.println(angle);
    return;
  }

  // ===== 확장 과제 =====
  // 여기에 새 명령을 추가해 보세요. 예를 들어 LED를 켜는 명령:
  //
  //   if (cmd == "LED:ON")  { digitalWrite(13, HIGH); Serial.println("OK:LED=ON");  return; }
  //   if (cmd == "LED:OFF") { digitalWrite(13, LOW);  Serial.println("OK:LED=OFF"); return; }
  //
  // (setup()에 pinMode(13, OUTPUT); 도 넣어야 합니다)
  // 그리고 유니티에서 Send("LED:ON") 을 불러야 실제로 동작합니다.

  Serial.print("ERR:UNKNOWN:");
  Serial.println(cmd);
}
