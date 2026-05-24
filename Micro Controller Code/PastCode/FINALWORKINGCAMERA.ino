#include <Wire.h>
#include <SPI.h>
#include <ArduCAM.h>
#include <WiFi.h>
#include "memorysaver.h"

// OV5642 camera
ArduCAM myCAM(OV5642, CS);

const char* ssid = "Cyclone!";
const char* password = "Power!!!";
const char* serverHost = "163.192.223.121";  
const int serverPort = 5000;               
const char* serverPath = "/image";      

WiFiClient client;

const size_t CHUNK_SIZE = 1024; // 1 KB chunks
byte buffer[CHUNK_SIZE];

const unsigned long interval = 60000; // 1 minute in milliseconds
unsigned long lastCaptureTime = 0;

void setup() {
  Serial.begin(921600);
  Wire.begin();
  SPI.begin();

  // Connect Wi-Fi
  Serial.print("Connecting to Wi-Fi");
  WiFi.begin(ssid, password);
  while (WiFi.status() != WL_CONNECTED) {
    delay(500);
    Serial.print(".");
  }
  Serial.println("\nWi-Fi connected!");

  // Initialize camera
  myCAM.set_format(JPEG);
  myCAM.InitCAM();
  myCAM.set_bit(ARDUCHIP_TIM, VSYNC_LEVEL_MASK);
  myCAM.clear_fifo_flag();

  // Set smaller resolution to save RAM / speed up Wi-Fi
  myCAM.OV5642_set_JPEG_size(OV5642_1280x960);
  delay(1000);

  Serial.println("Camera ready. Capturing and uploading every 1 minute.");
}

void loop() {
  unsigned long currentMillis = millis();
  if (currentMillis - lastCaptureTime >= interval) {
    lastCaptureTime = currentMillis;

    // Start capture
    myCAM.flush_fifo();
    myCAM.clear_fifo_flag();
    myCAM.start_capture();

    // Wait for capture to complete
    while (!myCAM.get_bit(ARDUCHIP_TRIG, CAP_DONE_MASK));

    uint32_t length = myCAM.read_fifo_length();
    if (length == 0 || length >= MAX_FIFO_SIZE) {
      Serial.println("Capture error.");
      myCAM.clear_fifo_flag();
      return;
    }

    Serial.print("JPEG size: ");
    Serial.println(length);

    // Connect to server
    if (!client.connect(serverHost, serverPort)) {
      Serial.println("Connection failed.");
      return;
    }

    // Send HTTP POST headers
    client.print("POST ");
    client.print(serverPath);
    client.println(" HTTP/1.1");
    client.print("Host: ");
    client.println(serverHost);
    client.println("Connection: close");
    client.println("Content-Type: image/jpeg");
    client.print("Content-Length: ");
    client.println(length);
    client.println(); // End of headers

    // Stream JPEG bytes in chunks
    myCAM.CS_LOW();
    myCAM.set_fifo_burst();
    uint32_t bytesLeft = length;

    while (bytesLeft > 0) {
      size_t toSend = (bytesLeft > CHUNK_SIZE) ? CHUNK_SIZE : bytesLeft;
      for (size_t i = 0; i < toSend; i++) {
        buffer[i] = SPI.transfer(0x00);
      }
      client.write(buffer, toSend);
      bytesLeft -= toSend;
      delay(1); // brief delay to prevent Wi-Fi timeout
    }

    myCAM.CS_HIGH();
    myCAM.clear_fifo_flag();

    client.println(); // End of body

    // Read and print server response
    Serial.println("Upload complete, server response:");
    while (client.connected() || client.available()) {
      while (client.available()) {
        char c = client.read();
        Serial.write(c);
      }
    }

    client.stop();
    Serial.println("\nNext capture will occur in 1 minute.");
  }
}
