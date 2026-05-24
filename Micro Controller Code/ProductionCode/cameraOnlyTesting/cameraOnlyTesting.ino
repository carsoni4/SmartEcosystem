/*
 * ArduCAM Serial Image Streamer
 * For Arduino Uno R4 WiFi + OV5642
 * 
 * Frame format:
 *   [0xFF, 0xAA, 0xBB, 0xCC]  -- start marker (4 bytes)
 *   [size: 4 bytes, big-endian]
 *   [JPEG data: size bytes]
 *   [0xFF, 0xFF, 0xDD, 0xEE]  -- end marker (4 bytes)
 */

#include <Wire.h>
#include <SPI.h>
#include <ArduCAM.h>
#include "memorysaver.h"

ArduCAM myCAM(OV5642, CS);

const size_t CHUNK_SIZE = 512;
byte buffer[CHUNK_SIZE];

const byte START_MARKER[] = {0xFF, 0xAA, 0xBB, 0xCC};
const byte END_MARKER[]   = {0xFF, 0xFF, 0xDD, 0xEE};

const unsigned long CAPTURE_INTERVAL = 3000; // ms between frames
unsigned long lastCapture = 0;

uint8_t vid, pid;

void setup() {
  Serial.begin(921600);
  while (!Serial);

  Wire.begin();
  SPI.begin();
  myCAM.wrSensorReg8_8(0xff, 0x01);
myCAM.rdSensorReg8_8(0x0a, &vid);
myCAM.rdSensorReg8_8(0x0b, &pid);

Serial.print("VID: "); Serial.println(vid, HEX);
Serial.print("PID: "); Serial.println(pid, HEX);

  myCAM.set_format(JPEG);
  myCAM.InitCAM();
  myCAM.set_bit(ARDUCHIP_TIM, VSYNC_LEVEL_MASK);


  // Options: OV5642_320x240, OV5642_640x480, OV5642_1024x768, OV5642_1920x1080
  myCAM.OV5642_set_JPEG_size(OV5642_1600x1200);
  myCAM.clear_fifo_flag();
  delay(1000);
  Serial.println("CAM_READY");
}

void loop() {
  unsigned long now = millis();
  if (now - lastCapture >= CAPTURE_INTERVAL) {
    lastCapture = now;
    captureAndSend(); 
  }
}

void captureAndSend() {
  myCAM.flush_fifo();
  myCAM.clear_fifo_flag();
  myCAM.start_capture();

  unsigned long start = millis();
  while (!myCAM.get_bit(ARDUCHIP_TRIG, CAP_DONE_MASK)) {
    if (millis() - start > 3000) return;
    delayMicroseconds(100);
  }

  uint32_t len = myCAM.read_fifo_length();
  if (len == 0 || len > 2000000) return;

  Serial.write(START_MARKER, 4);
  Serial.write((byte)(len >> 24));
  Serial.write((byte)(len >> 16));
  Serial.write((byte)(len >> 8));
  Serial.write((byte)(len));

  myCAM.CS_LOW();
  myCAM.set_fifo_burst();

  uint32_t remaining = len;
  while (remaining > 0) {
    size_t chunk = (remaining > CHUNK_SIZE) ? CHUNK_SIZE : remaining;
    for (size_t i = 0; i < chunk; i++) {
      buffer[i] = SPI.transfer(0x00);
    }
    Serial.write(buffer, chunk);
    remaining -= chunk;
  }

  myCAM.CS_HIGH();
  myCAM.clear_fifo_flag();
  Serial.write(END_MARKER, 4);
}