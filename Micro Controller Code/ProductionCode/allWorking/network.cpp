#include <Arduino.h>
#include <WiFi.h>
#include <WiFiSSLClient.h>
#include "config.h"
#include "network.h"
#include "camera.h"
#include "database.h"
#include "light.h"

WiFiSSLClient client;

void connectToWifi(bool firstTime)
{
  Serial.println("Connecting to wifi...");

  String name = db.get("SSID");
  String pass = db.get("PASS");

  Serial.print("SSID from DB: ");
  Serial.println(name);

  Serial.print("PASS from DB: ");
  Serial.println(pass);

  const char* nameF = name.c_str();
  const char* passF = pass.c_str();

  WiFi.begin(nameF, passF);

  unsigned long start = millis();
  const unsigned long timeout = 60000;

  while (WiFi.status() != WL_CONNECTED && millis() - start < timeout)
  {
      delay(500);
      Serial.print(".");
  }

  //Dont want this to block
  if(WiFi.status() != WL_CONNECTED && !firstTime) {
    Serial.println();
    Serial.println("WiFi failed, but not blocking because firstTime is false");
    return;
  }

  if(WiFi.status() != WL_CONNECTED && firstTime) {
    Serial.println();
    Serial.println("WiFi failed during first-time setup");
    while(1) {
        generalError(NotificationType::SETUP);
    }
  }

  Serial.println("\nWifi connected");
  Serial.println(WiFi.localIP());

  client.setCACert(root_ca);
}

String getEndpoint(NotificationType type) {
    switch (type) {
        case NotificationType::FILTER:   return "/api/notification/FILTER";
        case NotificationType::PH:       return "/api/notification/PH";
        case NotificationType::TURB:     return "/api/notification/TURB";
        case NotificationType::OXYGEN:   return "/api/notification/OXYGEN";
        case NotificationType::TEMP:     return "/api/notification/TEMP";
        case NotificationType::RTC:      return "/api/notification/RTC";
        default: return "/api/notification/test";
    }
}

void sendNotification(sensorReading reading) {
    if(reading.type == NotificationType::SDCARD || reading.type == NotificationType::SETUP)
        return; //Should not be here :)

    String postData = "{";
    postData += "\"reading\":" + String(reading.value, 2);
    postData += "}";

    String endpoint = getEndpoint(reading.type);
    String auth = db.get("KEY");

    if (client.connect(server, port)) {
        client.println("POST " + endpoint + " HTTP/1.1");
        client.println("Host: " + String(server));
        client.println("Content-Type: application/json");
        client.println("Authorization: " + auth);
        client.print("Content-Length: ");
        client.println(postData.length());
        client.println();
        client.print(postData);

        unsigned long timeout = millis();

        while (!client.available() && millis() - timeout < 3000)
        {
            delay(10);
        }

        while (client.available())
        {
            Serial.write(client.read());
        }

        client.stop();
    }
    else {
        Serial.println("Notification Send Failed");
    }
}

void getFeedInfo()
{
    if (WiFi.status() != WL_CONNECTED)
    {
        Serial.println("WiFi disconnected");
        return;
    }

    int interval = db.get("INTERVAL").toInt();
    int rotations = db.get("FEEDROTATIONS").toInt();
    String auth = db.get("KEY");
    String endpoint = "/api/feed/get/" + String(rotations) + "/" + String(interval);

    Serial.println();
    Serial.println("===== getFeedInfo START =====");
    Serial.println("Endpoint: " + endpoint);

    if (client.connect(server, port))
    {
        client.println("GET " + endpoint + " HTTP/1.1");
        client.println("Host: " + String(server));
        client.println("Authorization: " + auth);
        client.println("Connection: close");
        client.println();

        unsigned long timeout = millis();
        String response = "";

        while (!client.available() && millis() - timeout < 5000)
        {
            delay(10);
        }

        while (client.available())
        {
            char c = client.read();
            response += c;
        }

        client.stop();

        Serial.println("Feed response:");
        Serial.println(response);

        int bodyStart = response.indexOf("\r\n\r\n");
        if (bodyStart == -1)
        {
            Serial.println("No body found");
            Serial.println("===== getFeedInfo END FAIL =====");
            return;
        }

        String body = response.substring(bodyStart + 4);

        Serial.println("Feed body:");
        Serial.println(body);

        String parsedInterval = "";
        String parsedRotations = "";

        int intervalStart = body.indexOf("\"interval\":");
        if (intervalStart != -1)
        {
            intervalStart += 11;
            int intervalEnd = body.indexOf(",", intervalStart);
            if (intervalEnd == -1)
                intervalEnd = body.indexOf("}", intervalStart);

            if (intervalEnd != -1)
                parsedInterval = body.substring(intervalStart, intervalEnd);
        }

        int rotationsStart = body.indexOf("\"rotations\":");
        if (rotationsStart != -1)
        {
            rotationsStart += 12;
            int rotationsEnd = body.indexOf(",", rotationsStart);
            if (rotationsEnd == -1)
                rotationsEnd = body.indexOf("}", rotationsStart);

            if (rotationsEnd != -1)
                parsedRotations = body.substring(rotationsStart, rotationsEnd);
        }

        parsedInterval.trim();
        parsedRotations.trim();

        Serial.print("Parsed interval: ");
        Serial.println(parsedInterval);

        Serial.print("Parsed rotations: ");
        Serial.println(parsedRotations);
        if(parsedInterval.toInt() != interval) {
            db.set("INTERVAL", parsedInterval);
        }
        if(parsedRotations.toInt() != rotations) {
            db.set("FEEDROTATIONS", parsedRotations);
        }
        Serial.println("===== getFeedInfo END =====");
    }
    else
    {
        Serial.println("Feed request failed");
        Serial.println("===== getFeedInfo END FAIL =====");
    }
}
void sendSensorData(sensorReading TEMP, sensorReading PH, sensorReading OXYGEN, sensorReading TURB) {

    String postData = "{";
    postData += "\"phValue\":" + String(PH.value,2) + ",";
    postData += "\"turbValue\":" + String(TURB.value,2) + ",";
    postData += "\"oxygenValue\":" + String(OXYGEN.value,2) + ",";
    postData += "\"tempValue\":" + String(TEMP.value,2);
    postData += "}";

    //If an alert needs sent, send it :)
    if(TEMP.alert)
        sendNotification(TEMP);
    if(PH.alert)
        sendNotification(PH);
    if(OXYGEN.alert)
        sendNotification(OXYGEN);
    if(TURB.alert)
        sendNotification(TURB);

    if (client.connect(server, port))
    {

        String auth = db.get("KEY");
        client.println("POST /api/post HTTP/1.1");
        client.println("Host: " + String(server));
        client.println("Content-Type: application/json");
        client.println("Authorization: " + auth);

        client.print("Content-Length: ");
        client.println(postData.length());

        client.println();
        client.print(postData);

        unsigned long timeout = millis();

        while (!client.available() && millis() - timeout < 3000)
        {
            delay(10);
        }

        while (client.available())
        {
            Serial.write(client.read());
        }

        client.stop();
    }
}

void pairDevice(String code)
{
    code.trim();
    String postData = "\"" + code + "\"";

    if (client.connect(server, port))
    {
        client.println("POST /api/device/register HTTP/1.1");
        client.println("Host: " + String(server));
        client.println("Content-Type: application/json");
        client.print("Content-Length: ");
        client.println(postData.length());
        client.println();

        client.print(postData);

        unsigned long timeout = millis();
        String response = "";

        while (!client.available() && millis() - timeout < 5000)
        {
            delay(10);
        }

        while (client.available())
        {
            char c = client.read();
            response += c;
        }

        client.stop();

        Serial.println("Register response:");
        Serial.println(response);

        int bodyStart = response.indexOf("\r\n\r\n");
        if (bodyStart == -1)
        {
            Serial.println("No body found");
            return;
        }

        String body = response.substring(bodyStart + 4);

        int start = body.indexOf("\"token\":\"");
        if (start == -1)
        {
            Serial.println("Token not found");
            return;
        }

        start += 9;
        int end = body.indexOf("\"", start);

        if (end == -1)
        {
            Serial.println("Token parse error");
            return;
        }

        String token = body.substring(start, end);

        Serial.println("Extracted token:");
        Serial.println(token);

        db.set("KEY", "Bearer " + token);

    }
    else
    {
        Serial.println("Register failed");
    }
}

void sendImage()
{
    Serial.println();
    Serial.println("===== sendImage START =====");

    if (WiFi.status() != WL_CONNECTED)
    {
        Serial.println("WiFi disconnected");
        Serial.println("===== sendImage END FAIL =====");
        return;
    }

    Serial.println("sendImage: starting camera capture");

    uint32_t imageLength = cameraCapture();

    Serial.print("sendImage: cameraCapture returned ");
    Serial.println(imageLength);

    if (imageLength == 0)
    {
        Serial.println("Image capture failed");
        Serial.println("===== sendImage END FAIL =====");
        return;
    }

    Serial.print("Image size: ");
    Serial.println(imageLength);

    Serial.println("sendImage: connecting to server");

    if (!client.connect(server, port))
    {
        Serial.println("Connection failed");
        Serial.println("===== sendImage END FAIL =====");
        return;
    }

    Serial.println("sendImage: connected to server");

    String auth = db.get("KEY");

    client.print("POST /api/image HTTP/1.1\r\n");
    client.print("Host: "); client.println(server);
    client.println("Content-Type: image/jpeg");
    client.println("Authorization: " + auth);
    client.print("Content-Length: "); client.println(imageLength);
    client.println("Connection: close");
    client.println();

    Serial.println("sendImage: starting camera FIFO read");

    if (!cameraStartRead())
    {
        Serial.println("Camera read failed");
        client.stop();
        Serial.println("===== sendImage END FAIL =====");
        return;
    }

    static uint8_t buffer[CHUNK_SIZE];

    uint32_t bytesLeft = imageLength - 2;  // first two bytes already consumed

    // Send JPEG header first
    buffer[0] = 0xFF;
    buffer[1] = 0xD8;

    if (client.write(buffer, 2) != 2)
    {
        Serial.println("Header write failed");
        cameraEndRead();
        client.stop();
        Serial.println("===== sendImage END FAIL =====");
        return;
    }

    uint32_t bytesSent = 2;

    while (bytesLeft > 0)
    {
        if (!client.connected())
        {
            Serial.println("Connection lost");
            break;
        }

        size_t chunk = (bytesLeft > CHUNK_SIZE) ? CHUNK_SIZE : bytesLeft;

        for (size_t i = 0; i < chunk; i++)
        {
            buffer[i] = cameraReadByte();
        }

        size_t written = client.write(buffer, chunk);

        if (written != chunk)
        {
            Serial.print("Write error. Expected chunk: ");
            Serial.print(chunk);
            Serial.print(" wrote: ");
            Serial.println(written);
            break;
        }

        bytesLeft -= chunk;
        bytesSent += chunk;

        if (bytesSent % 4096 == 0)
        {
            Serial.print("Bytes sent so far: ");
            Serial.println(bytesSent);
        }

        yield();
    }

    cameraEndRead();

    Serial.print("Bytes sent: ");
    Serial.println(bytesSent);

    client.flush();

    unsigned long timeout = millis();

    Serial.println("sendImage: waiting for server response");

    while (!client.available() && millis() - timeout < 3000)
    {
        delay(10);
    }

    Serial.println("sendImage: server response:");

    while (client.available())
    {
        Serial.write(client.read());
    }

    client.stop();

    Serial.println();
    Serial.println("Image upload finished");
    Serial.println("===== sendImage END =====");
}