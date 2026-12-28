/*
 * Тестовый стенд для отладки протокола VAZ-2114 PC Dashboard
 * 
 * Настройки платы в Arduino IDE:
 * - Плата: LOLIN(WEMOS) D1 R2 & mini (выбирать LOLIN(WEMOS) D1 R2)
 * - Ядро: esp8266 by ESP8266 Community
 * - Upload Speed: 921600
 * - CPU Frequency: 80 MHz
 */

#include <LiquidCrystal.h>

// === ПИНЫ ДИСПЛЕЯ (НЕ ТРОГАТЬ! Подобраны под распайку стенда) ===
const int PIN_LCD_RS    = 12; // D6 на плате Wemos
const int PIN_LCD_EN    = 13; // D7
const int PIN_LCD_D4    = 4;  // D2
const int PIN_LCD_D5    = 0;  // D3
const int PIN_LCD_D6    = 2;  // D4
const int PIN_LCD_D7    = 14; // D5
const int PIN_BACKLIGHT = 15; // D8

LiquidCrystal lcd(PIN_LCD_RS, PIN_LCD_EN, PIN_LCD_D4, PIN_LCD_D5, PIN_LCD_D6, PIN_LCD_D7);

// === СТРУКТУРА 11-БАЙТОВОГО ПАКЕТА (см. docs/02_protocol.md) ===
#pragma pack(push, 1)
struct DashPacket {
  uint8_t  header1;  // 0xAA
  uint8_t  header2;  // 0x55
  uint16_t rpm;      // 0..8000
  uint16_t speed;    // 0..200
  uint8_t  temp;     // 40..130
  uint8_t  fuel;     // 0..100
  uint16_t lights;   // Битовая маска 16 ламп
  uint8_t  flags;    // Служебные флаги
};
#pragma pack(pop)

// Служебные флаги
#define FLAG_BACKLIGHT_ON   (1U << 0)
#define FLAG_MODE_BEAMNG    (1U << 2)
#define FLAG_MODE_CS2       (1U << 3)
#define FLAG_MODE_PC        (1U << 4)
#define FLAG_DEMO_TEST      (1U << 5)

DashPacket dash;
uint8_t rxBuf[sizeof(DashPacket)];
uint8_t rxIdx = 0;

void setup() {
  pinMode(PIN_BACKLIGHT, OUTPUT);
  digitalWrite(PIN_BACKLIGHT, HIGH);

  Serial.begin(115200);

  lcd.begin(16, 2);
  lcd.clear();
  lcd.setCursor(0, 0);
  lcd.print("VAZ-2114 Bridge ");
  lcd.setCursor(0, 1);
  lcd.print("Waiting PC...   ");
}

// Бит Check Engine (из docs/02_protocol.md)
#define LIGHT_CHECK_ENGINE  (1U << 10)

void updateDisplay() {
  // Управление подсветкой экрана по флагу из ПК
  digitalWrite(PIN_BACKLIGHT, (dash.flags & FLAG_BACKLIGHT_ON) ? HIGH : LOW);

  char line1[17];
  char line2[17];

  if (dash.flags & FLAG_DEMO_TEST) {
    snprintf(line1, sizeof(line1), "=== DEMO TEST ==");
    snprintf(line2, sizeof(line2), "ALL GAUGES MAX! ");
  }
  else if (dash.flags & FLAG_MODE_PC) {
    int cpuLoad = dash.rpm / 80;
    int gpuLoad = dash.speed / 2;
    int gpuTemp = 35 + (dash.fuel / 2);

    snprintf(line1, sizeof(line1), "CPU:%3d%% %3dC  P", cpuLoad, dash.temp);
    snprintf(line2, sizeof(line2), "GPU:%3d%% %3dC   ", gpuLoad, gpuTemp);
  }
  else if (dash.flags & FLAG_MODE_CS2) {
    int ammo  = (dash.rpm + 50) / 100;         // 0..8000 -> точные штуки (0..80)
    int hp    = dash.speed / 2;                // 0..200  -> 0..100 HP
    int armor = ((dash.temp - 40) * 100) / 90; // 40..130 -> 0..100 брони
    int c4Sec = (dash.fuel * 40 + 50) / 100;   // 0..100% -> 0..40 сек.

    // Если горит лампа CheckEngine (мигает при бомбе) — показываем "C4!"
    const char* c4Warn = (dash.lights & LIGHT_CHECK_ENGINE) ? "C4!" : "   ";

    snprintf(line1, sizeof(line1), "HP:%3d AMMO:%2d C", hp, ammo);
    snprintf(line2, sizeof(line2), "ARM:%3d T:%2ds %s", armor, c4Sec, c4Warn);
  }
  else {
    // Режим BeamNG.drive
    snprintf(line1, sizeof(line1), "R:%-4u S:%-3u   B", dash.rpm, dash.speed);
    snprintf(line2, sizeof(line2), "T:%-3u F:%-3u %04X", dash.temp, dash.fuel, dash.lights);
  }

  lcd.setCursor(0, 0);
  lcd.print(line1);
  lcd.setCursor(0, 1);
  lcd.print(line2);
}


void loop() {
  while (Serial.available() > 0) {
    uint8_t b = Serial.read();

    if (rxIdx == 0) {
      if (b == 0xAA) rxBuf[rxIdx++] = b;
    }
    else if (rxIdx == 1) {
      if (b == 0x55) rxBuf[rxIdx++] = b;
      else rxIdx = (b == 0xAA) ? 1 : 0;
    }
    else {
      rxBuf[rxIdx++] = b;
      if (rxIdx == sizeof(DashPacket)) {
        memcpy(&dash, rxBuf, sizeof(DashPacket));
        updateDisplay();
        rxIdx = 0;
      }
    }
  }
}
