#include <Arduino.h>
#include <Wire.h>
#include <SPI.h>
#include <ArduCAM.h>
#include "memorysaver.h"

#include "camera.h"
#include "config.h"

ArduCAM myCAM(OV5642, CAMERA_CS);

void initCamera()
{
    Serial.println();
    Serial.println("Initializing camera...");

    Wire.begin();
    SPI.begin();

    pinMode(CAMERA_CS, OUTPUT);
    digitalWrite(CAMERA_CS, HIGH);

    pinMode(SD_CS, OUTPUT);
    digitalWrite(SD_CS, HIGH);

    Serial.print("Camera CS pin: ");
    Serial.println(CAMERA_CS);

    Serial.print("SD CS pin: ");
    Serial.println(SD_CS);

    myCAM.set_format(JPEG);
    myCAM.InitCAM();

    myCAM.set_bit(ARDUCHIP_TIM, VSYNC_LEVEL_MASK);
    myCAM.clear_fifo_flag();

    myCAM.OV5642_set_JPEG_size(OV5642_1600x1200);

    Serial.println("Camera initialized");
}

uint32_t cameraCapture()
{
    digitalWrite(SD_CS, HIGH);

    myCAM.flush_fifo();
    myCAM.clear_fifo_flag();

    Serial.println("cameraCapture: starting capture");

    myCAM.start_capture();

    unsigned long start = millis();

    while (!myCAM.get_bit(ARDUCHIP_TRIG, CAP_DONE_MASK))
    {
        if (millis() - start > 10000)
        {
            Serial.println("Camera capture timeout");
            myCAM.clear_fifo_flag();
            digitalWrite(CAMERA_CS, HIGH);
            digitalWrite(SD_CS, HIGH);
            return 0;
        }

        delayMicroseconds(100);
        yield();
    }

    uint32_t len = myCAM.read_fifo_length();

    Serial.print("cameraCapture: FIFO length = ");
    Serial.println(len);

    if (len == 0 || len >= 0x7FFFFF)
    {
        Serial.println("Invalid image length");
        myCAM.clear_fifo_flag();
        digitalWrite(CAMERA_CS, HIGH);
        digitalWrite(SD_CS, HIGH);
        return 0;
    }

    digitalWrite(CAMERA_CS, HIGH);
    digitalWrite(SD_CS, HIGH);

    return len;
}

bool cameraStartRead()
{
    digitalWrite(SD_CS, HIGH);

    myCAM.CS_LOW();
    myCAM.set_fifo_burst();

    // Verify JPEG header
    uint8_t first = SPI.transfer(0x00);
    uint8_t second = SPI.transfer(0x00);

    Serial.print("JPEG header byte 1: 0x");
    Serial.println(first, HEX);

    Serial.print("JPEG header byte 2: 0x");
    Serial.println(second, HEX);

    if (first != 0xFF || second != 0xD8)
    {
        Serial.println("Invalid JPEG header");
        myCAM.CS_HIGH();
        myCAM.clear_fifo_flag();
        digitalWrite(SD_CS, HIGH);
        return false;
    }

    return true;
}

uint8_t cameraReadByte()
{
    return SPI.transfer(0x00);
}

void cameraEndRead()
{
    myCAM.CS_HIGH();
    myCAM.clear_fifo_flag();

    digitalWrite(CAMERA_CS, HIGH);
    digitalWrite(SD_CS, HIGH);
}

bool debugCameraSPI()
{
    Serial.println();
    Serial.println("===== CAMERA SPI DEBUG =====");

    SPI.begin();
    Wire.begin();

    pinMode(CAMERA_CS, OUTPUT);
    pinMode(SD_CS, OUTPUT);

    digitalWrite(SD_CS, HIGH);
    digitalWrite(CAMERA_CS, HIGH);
    delay(100);

    Serial.print("Camera CS pin: ");
    Serial.println(CAMERA_CS);

    Serial.print("SD CS pin: ");
    Serial.println(SD_CS);

    Serial.println("Testing ArduCAM SPI register...");

    myCAM.write_reg(ARDUCHIP_TEST1, 0x55);
    uint8_t testValue = myCAM.read_reg(ARDUCHIP_TEST1);

    Serial.print("ArduCAM TEST1 register read: 0x");
    Serial.println(testValue, HEX);

    if (testValue != 0x55)
    {
        Serial.println("CAMERA SPI FAIL: Expected 0x55");
        Serial.println("Possible causes:");
        Serial.println("- Bad SPI wiring");
        Serial.println("- Wrong camera CS pin");
        Serial.println("- SD module holding MISO");
        Serial.println("- Camera not powered correctly");
        Serial.println("============================");
        return false;
    }

    Serial.println("CAMERA SPI PASS");

    Serial.println("Initializing camera for capture test...");

    myCAM.set_format(JPEG);
    myCAM.InitCAM();
    myCAM.set_bit(ARDUCHIP_TIM, VSYNC_LEVEL_MASK);
    myCAM.clear_fifo_flag();
    myCAM.OV5642_set_JPEG_size(OV5642_1600x1200);

    Serial.println("Testing camera capture...");

    uint32_t len = cameraCapture();

    Serial.print("Camera image length: ");
    Serial.println(len);

    if (len == 0)
    {
        Serial.println("CAMERA CAPTURE FAIL");
        Serial.println("============================");
        return false;
    }

    Serial.println("CAMERA CAPTURE PASS");

    if (!cameraStartRead())
    {
        Serial.println("CAMERA JPEG HEADER FAIL");
        Serial.println("============================");
        return false;
    }

    uint8_t b3 = cameraReadByte();
    uint8_t b4 = cameraReadByte();

    cameraEndRead();

    Serial.print("JPEG bytes after header: 0x");
    Serial.print(b3, HEX);
    Serial.print(" 0x");
    Serial.println(b4, HEX);

    Serial.println("CAMERA JPEG READ PASS");
    Serial.println("============================");

    return true;
}