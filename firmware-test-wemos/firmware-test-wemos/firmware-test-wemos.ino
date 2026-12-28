/*
 * Тестовый стенд для отладки протокола VAZ-2114 PC Dashboard
 *
 * Настройки платы в Arduino IDE:
 * - Плата: LOLIN(WEMOS) D1 R2
 * - Ядро: esp8266 by ESP8266 Community
 * - Upload Speed: 921600
 * - CPU Frequency: 80 MHz
 */

#include <LiquidCrystal.h>

// === ПИНЫ ДИСПЛЕЯ (НЕ ТРОГАТЬ! Подобраны под распайку стенда) ===
const int PIN_LCD_RS = 12;    // D6 на плате Wemos
const int PIN_LCD_EN = 13;    // D7
const int PIN_LCD_D4 = 4;     // D2
const int PIN_LCD_D5 = 0;     // D3
const int PIN_LCD_D6 = 2;     // D4
const int PIN_LCD_D7 = 14;    // D5
const int PIN_BACKLIGHT = 15; // D8

LiquidCrystal lcd(PIN_LCD_RS, PIN_LCD_EN, PIN_LCD_D4, PIN_LCD_D5, PIN_LCD_D6, PIN_LCD_D7);

// === СТРУКТУРА 11-БАЙТОВОГО ПАКЕТА (см. docs/02_protocol.md) ===
#pragma pack(push, 1)
struct DashPacket
{
    uint8_t header1; // 0xAA
    uint8_t header2; // 0x55
    uint16_t rpm;    // 0..8000
    uint16_t speed;  // 0..200
    uint8_t temp;    // 40..130
    uint8_t fuel;    // 0..100
    uint16_t lights; // Битовая маска 16 ламп
    uint8_t flags;   // Служебные флаги
};
#pragma pack(pop)

// Служебные флаги
#define FLAG_BACKLIGHT_ON (1U << 0)
#define FLAG_MODE_BEAMNG (1U << 2)
#define FLAG_MODE_CS2 (1U << 3)
#define FLAG_MODE_PC (1U << 4)

DashPacket dash;
uint8_t rxBuf[sizeof(DashPacket)];
uint8_t rxIdx = 0;

void setup()
{
    pinMode(PIN_BACKLIGHT, OUTPUT);
    digitalWrite(PIN_BACKLIGHT, HIGH); // Включаем подсветку при старте

    Serial.begin(115200);

    lcd.begin(16, 2);
    lcd.clear();
    lcd.setCursor(0, 0);
    lcd.print("R:---- S:---   -");
    lcd.setCursor(0, 1);
    lcd.print("T:-- F:--- L:----");
}

void updateDisplay()
{
    // Управление подсветкой экрана по флагу из ПК
    digitalWrite(PIN_BACKLIGHT, (dash.flags & FLAG_BACKLIGHT_ON) ? HIGH : LOW);

    // Определяем букву текущего режима
    char modeChar = '-';
    if (dash.flags & FLAG_MODE_BEAMNG)
        modeChar = 'B';
    else if (dash.flags & FLAG_MODE_CS2)
        modeChar = 'C';
    else if (dash.flags & FLAG_MODE_PC)
        modeChar = 'P';

    // Строка 1 (16 символов): "R:4500 S:120   B"
    char line1[17];
    snprintf(line1, sizeof(line1), "R:%-4u S:%-3u   %c", dash.rpm, dash.speed, modeChar);
    lcd.setCursor(0, 0);
    lcd.print(line1);

    // Строка 2 (16 символов): "T:92 F:75 L:0401"
    char line2[17];
    snprintf(line2, sizeof(line2), "T:%-3u F:%-3u %04X", dash.temp, dash.fuel, dash.lights);
    lcd.setCursor(0, 1);
    lcd.print(line2);
}

void loop()
{
    while (Serial.available() > 0)
    {
        uint8_t b = Serial.read();

        // Поиск первого байта заголовка (0xAA)
        if (rxIdx == 0)
        {
            if (b == 0xAA)
                rxBuf[rxIdx++] = b;
        }
        // Поиск второго байта заголовка (0x55)
        else if (rxIdx == 1)
        {
            if (b == 0x55)
                rxBuf[rxIdx++] = b;
            else
                rxIdx = (b == 0xAA) ? 1 : 0;
        }
        // Накопление остальных 9 байт пакета
        else
        {
            rxBuf[rxIdx++] = b;
            if (rxIdx == sizeof(DashPacket))
            {
                memcpy(&dash, rxBuf, sizeof(DashPacket));
                updateDisplay();
                rxIdx = 0;
            }
        }
    }
}
