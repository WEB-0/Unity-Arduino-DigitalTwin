/*
 * DigitalTwin.ino — Unity의 ArduinoSerialController와 짝을 이루는 스케치
 *
 * 보드: Arduino Uno
 * 배선:
 *   - Servo1  -> 핀 9   (신호선)
 *   - Servo2  -> 핀 11  (신호선)
 *   - LED     -> 핀 13  (보드 내장 LED)
 *   - 서보의 VCC는 5V, GND는 GND에 연결. 서보 2개를 동시에 움직이면
 *     USB 전원(500mA)으로는 부족할 수 있으므로 외부 5V 전원 권장.
 *
 * 통신: 9600 baud, 명령은 개행(\n)으로 끝남.
 *
 * 프로토콜 (Unity ArduinoSerialController.cs와 일치해야 함):
 *   LED_ON / LED_OFF
 *   servo1on  (0도)  / servo1off  (90도)
 *   servo2on  (0도)  / servo2off  (90도)
 *   servoon / servooff          - 구버전 호환, servo1에 적용
 *   SERVO1_ANGLE:<0-180>
 *   SERVO2_ANGLE:<0-180>
 *   allservoon (둘 다 0도) / allservooff (둘 다 90도)
 *   RESET                       - 서보를 detach 후 재attach하고 90도로 재초기화, LED OFF
 */

#include <Servo.h>

const uint8_t PIN_SERVO1 = 9;
const uint8_t PIN_SERVO2 = 11;
const uint8_t PIN_LED    = 13;

const int ANGLE_MIN = 0;
const int ANGLE_MAX = 180;

Servo servo1;
Servo servo2;

String buffer = "";

void setup() {
  Serial.begin(9600);

  pinMode(PIN_LED, OUTPUT);
  digitalWrite(PIN_LED, LOW);

  servo1.attach(PIN_SERVO1);
  servo2.attach(PIN_SERVO2);

  // 중앙으로 초기화 — Unity 쪽 초기값(90도)과 맞춤
  servo1.write(90);
  servo2.write(90);

  buffer.reserve(32);

  Serial.println("READY");  // Unity Console에서 스케치 기동을 확인할 수 있음
}

void loop() {
  while (Serial.available() > 0) {
    char c = (char)Serial.read();

    // \r\n, \n 어느 쪽으로 와도 동작하도록 \r는 버림
    if (c == '\r') continue;

    if (c == '\n') {
      handleCommand(buffer);
      buffer = "";
    } else if (buffer.length() < 31) {
      buffer += c;
    } else {
      // 개행 없이 너무 길면 버림 (버퍼 폭주 방지)
      buffer = "";
    }
  }
}

void setServo1(int angle) {
  angle = constrain(angle, ANGLE_MIN, ANGLE_MAX);
  servo1.write(angle);
  Serial.print("SERVO1=");
  Serial.println(angle);
}

void setServo2(int angle) {
  angle = constrain(angle, ANGLE_MIN, ANGLE_MAX);
  servo2.write(angle);
  Serial.print("SERVO2=");
  Serial.println(angle);
}

void handleCommand(String cmd) {
  cmd.trim();
  if (cmd.length() == 0) return;

  if (cmd == "LED_ON") {
    digitalWrite(PIN_LED, HIGH);
    Serial.println("LED=ON");
    return;
  }
  if (cmd == "LED_OFF") {
    digitalWrite(PIN_LED, LOW);
    Serial.println("LED=OFF");
    return;
  }

  // 각도 지정: SERVO1_ANGLE:<n> / SERVO2_ANGLE:<n>
  if (cmd.startsWith("SERVO1_ANGLE:")) {
    setServo1(cmd.substring(13).toInt());
    return;
  }
  if (cmd.startsWith("SERVO2_ANGLE:")) {
    setServo2(cmd.substring(13).toInt());
    return;
  }

  if (cmd == "servo1on")  { setServo1(0);  return; }
  if (cmd == "servo1off") { setServo1(90); return; }
  if (cmd == "servo2on")  { setServo2(0);  return; }
  if (cmd == "servo2off") { setServo2(90); return; }

  // 구버전 호환 — servo1에 적용
  if (cmd == "servoon")  { setServo1(0);  return; }
  if (cmd == "servooff") { setServo1(90); return; }

  if (cmd == "allservoon")  { setServo1(0);  setServo2(0);  return; }
  if (cmd == "allservooff") { setServo1(90); setServo2(90); return; }

  // 프로그램 리셋 — 서보를 떼었다 다시 붙여 확실히 초기 상태(90도)로 되돌린다.
  // 신호가 어긋나 굳은 서보도 재attach로 살아나는 경우가 있다.
  if (cmd == "RESET") {
    servo1.detach();
    servo2.detach();
    servo1.attach(PIN_SERVO1);
    servo2.attach(PIN_SERVO2);
    servo1.write(90);
    servo2.write(90);
    digitalWrite(PIN_LED, LOW);
    Serial.println("RESET=OK");
    return;
  }

  Serial.print("ERR:UNKNOWN:");
  Serial.println(cmd);
}
